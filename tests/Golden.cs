using System.Collections;
using System.Reflection;
using System.Text.Json;

namespace Apoptosis.Tests;

// Compares C# values with what the original wrote (tools/roblox/golden.sh).
public static class Golden
{
	public static JsonElement Load(string name) =>
		JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "golden", name + ".json"))).RootElement;

	// Every difference, as "path: theirs, ours". `ours` may be a value, a list, a dictionary, a record or a static class.
	// Names only have to match without case and underscores. `allowed` are paths that differ on purpose.
	public static List<string> Differences(JsonElement theirs, object? ours, string path, params string[] allowed)
	{
		var found = new List<string>();
		Compare(theirs, ours, path, found);
		return [.. found.Where(f => !allowed.Any(a => f.StartsWith(a + ":") || f.StartsWith(a + ".")))];
	}

	private static string Plain(string name) => name.Replace("_", "").ToLowerInvariant();

	private static void Compare(JsonElement theirs, object? ours, string path, List<string> found)
	{
		if (theirs.ValueKind == JsonValueKind.Object && ours is IList list) // Luau writes an empty list as an empty object
		{
			if (list.Count > 0 || theirs.EnumerateObject().Any())
				found.Add($"{path}: {theirs}, {list.Count} entries");
		}
		else if (theirs.ValueKind == JsonValueKind.Object)
		{
			var members = Members(ours);
			foreach (var p in theirs.EnumerateObject())
				if (members.Remove(Plain(p.Name), out var value))
					Compare(p.Value, value, $"{path}.{p.Name}", found);
				else
					found.Add($"{path}.{p.Name}: {p.Value}, missing here");
			// What only we have must be empty, such as an option that is off.
			foreach (var (name, value) in members)
				if (value is not (null or false or 0 or 0.0 or "" or Trait.None))
					found.Add($"{path}.{name}: missing there, {value}");
		}
		else if (theirs.ValueKind == JsonValueKind.Array)
		{
			var entries = ((IEnumerable)ours!).Cast<object?>().ToArray();
			if (entries.Length != theirs.GetArrayLength())
				found.Add($"{path}: {theirs.GetArrayLength()} entries, {entries.Length}");
			else
				for (var i = 0; i < entries.Length; i++)
					Compare(theirs[i], entries[i], $"{path}[{i}]", found);
		}
		else if (!Same(theirs, ours))
			found.Add($"{path}: {theirs}, {ours}");
	}

	private static Dictionary<string, object?> Members(object? ours)
	{
		if (ours is IDictionary map)
			return map.Keys.Cast<object>().ToDictionary(k => Plain(k.ToString()!), k => map[k]);
		const BindingFlags Statics = BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly;
		if (ours is Type type)
			return type.GetFields(Statics).Select(f => (f.Name, f.GetValue(null)))
				.Concat(type.GetNestedTypes().Select(t => (t.Name, (object?)t)))
				.ToDictionary(m => Plain(m.Name), m => m.Item2);
		return ours!.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
			.ToDictionary(p => Plain(p.Name), p => p.GetValue(ours));
	}

	private static bool Same(JsonElement theirs, object? ours) => theirs.ValueKind switch
	{
		JsonValueKind.Number => ours is int or double && Near(theirs.GetDouble(), Convert.ToDouble(ours)),
		JsonValueKind.True => ours is true,
		JsonValueKind.False => ours is false,
		_ when theirs.GetString() == "nil" => ours is null or ObjectiveState.None,
		_ => ours is Enum ? string.Equals(theirs.GetString(), ours.ToString(), StringComparison.OrdinalIgnoreCase) : Equals(theirs.GetString(), ours),
	};

	// The last digits of a sine differ between the two languages.
	private static bool Near(double a, double b) => Math.Abs(a - b) <= 1e-9 * Math.Max(1, Math.Abs(a));
}
