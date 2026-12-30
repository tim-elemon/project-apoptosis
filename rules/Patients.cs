namespace Apoptosis.Rules;

// `Bpm` is the heart rate on the chart: the sicker, the faster.
public sealed record Patient(string Name, int Age, int Bpm, string[] Illnesses);

// Who lies in the lobby's beds: a random name and what is wrong with them. Every illness belongs to an enemy that
// lives in that organ, so a chart is also a warning.
public static class Patients
{
	public enum Condition { Stable, Unstable, Critical, Arrest }

	private static readonly string[] First = (
		"Ada Amos Beatrix Bruno Calla Cyrus Dalia Desmond Edith Emil Farah Felix Greta Hugo Imani Ines Jonas Juno Kaia " +
		"Kofi Leif Lucia Magnus Mina Nadia Niko Odette Omar Petra Quentin Rosa Rufus Saskia Silas Tamsin Tobias " +
		"Uma Viktor Wren Yusuf Zelda").Split(' ');
	private static readonly string[] Last = (
		"Abara Aldous Bellweather Birch Castellan Crane Dunmore Drozd Eastling Fenwick Ferro Grimsby Halloran Holm " +
		"Ibarra Jessop Kessler Kowal Lindqvist Marrow Mbeki Nightingale Okoro Pell Pemberton Quill Rask Sato " +
		"Sorrel Thorne Tran Ulrich Vance Varga Whitlock Yarrow Zeller").Split(' ');

	// organ -> enemy -> illness
	public static readonly Dictionary<string, Dictionary<string, string>> Illnesses =
	new()
	{
		["heart"] = new()
		{
			["Staphylococcus"] = "Staphylococcal endocarditis",
			["Streptococcus"] = "Rheumatic fever",
			["Salmonella"] = "Salmonella aortitis",
			["EColi"] = "E. coli sepsis",
			["Trypanosoma"] = "Chagas disease",
			["Candida"] = "Candida endocarditis",
		},
		["lungs"] = new()
		{
			["Streptococcus"] = "Pneumococcal pneumonia",
			["Staphylococcus"] = "Staphylococcal lung abscess",
			["Klebsiella"] = "Klebsiella pneumonia",
			["Tuberculosis"] = "Tuberculosis",
			["Influenza"] = "Influenza",
			["Aspergillus"] = "Invasive aspergillosis",
		},
		["liver"] = new()
		{
			["Salmonella"] = "Typhoid hepatitis",
			["Staphylococcus"] = "Staphylococcal liver abscess",
			["Streptococcus"] = "Streptococcal cholangitis",
			["Klebsiella"] = "Klebsiella liver abscess",
			["Candida"] = "Hepatic candidiasis",
			["Entamoeba"] = "Amoebic liver abscess",
		},
	};

	// `roll(a, b)` gives a whole number from a to b.
	// `severity` is 1 for the easiest bed and 3 for the hardest.
	public static Patient Admit(string stageId, int severity, Func<int, int, int> roll)
	{
		var pool = Illnesses[stageId].Values.Order(StringComparer.Ordinal).ToList();
		var illnesses = new string[roll(Math.Max(1, severity - 1), Math.Min(2, severity))];
		for (var i = 0; i < illnesses.Length; i++)
		{
			var at = roll(1, pool.Count) - 1;
			illnesses[i] = pool[at];
			pool.RemoveAt(at);
		}
		var name = $"{First[roll(1, First.Length) - 1]} {Last[roll(1, Last.Length) - 1]}";
		return new Patient(name, roll(19, 88), roll(56, 68) + 22 * severity, illnesses);
	}

	// Regeneration around a threshold must not ring the alarm again and again, or end an arrest at once: getting better takes a little more.
	// `before` is the share a moment ago; asked again without a change, the answer stays the same.
	public static Condition Next(Condition now, double before, double share)
	{
		var wanted = Vitals(share).Condition;
		return wanted < now && share >= before && Vitals(share - 0.05).Condition == now ? now : wanted;
	}

	// What the monitor shows for the share of the organ that is left: beats per minute, and how bad it is.
	public static (double Bpm, Condition Condition) Vitals(double share)
	{
		var lost = 1 - Math.Clamp(share, 0, 1);
		return (72 + 108 * Math.Pow(lost, 1.3),
			share <= Tuning.Patient.Arrest ? Condition.Arrest
			: share <= Tuning.Patient.Critical ? Condition.Critical
			: share <= Tuning.Patient.Unstable ? Condition.Unstable
			: Condition.Stable);
	}
}
