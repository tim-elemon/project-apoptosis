namespace Apoptosis.Rules;

using W = Tuning.Waves;

public enum Phase { Hub, Testing, Waiting, Wave, Adaptation, Victory, Defeat }

public enum ObjectiveState { None, Active, Won, Lost }

public sealed record Spawn(string EnemyId, int Count); // a pack counts as one

public sealed record Wave(List<Spawn> Spawns, double SpawnInterval);

// Where a match stands: phase, wave, organ health, who still comes and who still has to pick a card.
public sealed class WaveState(int squadSize)
{
	public const double AdaptationDuration = 25;
	public const double ShiftWaitDuration = 10;
	public const double OrganMaxHpAtFirst = 360;

	// How many come in each wave and how fast. Which ones is up to the organ's `Mix`.
	private static readonly int[] Totals = [8, 11, 14, 17, 20, 23, 26, 29, 32, 35, 38, 41, 44, 48, 52];
	private static readonly double[] Intervals =
		[0.90, 0.82, 0.74, 0.68, 0.62, 0.57, 0.53, 0.50, 0.47, 0.44, 0.42, 0.40, 0.37, 0.34, 0.32];

	public Phase Phase { get; set; } = Phase.Hub;
	public string StageId { get; private set; } = "heart";
	public int WaveIndex { get; private set; }
	public int TotalWaves { get; private set; } = Totals.Length;
	public double OrganHp { get; private set; } = OrganMaxHpAtFirst;
	public double OrganMaxHp { get; private set; } = OrganMaxHpAtFirst;
	public int SquadSize { get; private set; } = Math.Clamp(squadSize, 1, 4);
	public Queue<string> RemainingSpawns { get; private set; } = new();
	public double SpawnInterval { get; private set; } = 1.5;
	public int MaxAlive { get; private set; } = W.AliveMax;
	public int ActiveEnemies { get; private set; }
	public HashSet<int> PendingPicks { get; } = [];
	public double AdaptationTimer { get; private set; }
	public string? LastOrganAttackerId { get; private set; }
	public Level Level { get; set; } = Difficulty.Of("heart");
	public ObjectiveState Objective { get; private set; } // of this wave
	public int Length { get; init; } = Totals.Length; // fewer waves make a short match

	private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

	// Shares `total` out by weight, in whole enemies.
	private static IEnumerable<Spawn> Deal(int total, List<Mix> pool)
	{
		var weight = pool.Sum(m => m.Share);
		double soFar = 0;
		var given = 0;
		foreach (var m in pool)
		{
			soFar += m.Share;
			var upTo = Round(total * soFar / weight);
			if (upTo > given)
			{
				yield return new Spawn(m.Id, upTo - given);
				given = upTo;
			}
		}
	}

	public static List<Wave> WavesFor(string stageId)
	{
		var waves = new List<Wave>();
		for (var n = 1; n <= Totals.Length; n++)
		{
			var here = Stages.GetById(stageId).Mix.Where(m => n >= m.From).ToLookup(m => Enemies.All[m.Id].AttackKind);
			List<Mix> melee = [.. here[AttackKind.Melee]], ranged = [.. here[AttackKind.Ranged]];
			var total = Totals[n - 1];
			var shooters = ranged.Count > 0 ? Round(total * W.Ranged) : 0;
			waves.Add(new Wave([.. Deal(total - shooters, melee), .. Deal(shooters, ranged)], Intervals[n - 1]));
		}
		return waves;
	}

	// How many times the wave list a squad faces.
	public static double Crowd(int squadSize, Level level) =>
		(W.Solo + W.PerExtraPlayer * (Math.Clamp(squadSize, 1, 4) - 1)) * level.Count;

	public void SetStage(string stageId, string? difficulty = null)
	{
		var def = Stages.GetById(stageId);
		StageId = def.Id;
		Level = Difficulty.Of(def.Id, difficulty);
		OrganMaxHp = def.OrganMaxHp;
		OrganHp = def.OrganMaxHp;
		LastOrganAttackerId = null;
	}

	public void EnterTesting()
	{
		Phase = Phase.Testing;
		WaveIndex = 0;
		RemainingSpawns.Clear();
		ActiveEnemies = 0;
		PendingPicks.Clear();
		AdaptationTimer = 0;
	}

	// Every enemy of a wave in the order they come, the species taking turns. `crowd` multiplies the list.
	public static List<string> LineUp(Wave wave, double crowd)
	{
		var line = new List<string>();
		var left = wave.Spawns.Select(s => Math.Max(1, Round(s.Count * crowd))).ToArray();
		while (left.Any(n => n > 0))
			for (var i = 0; i < left.Length; i++)
				if (left[i]-- > 0)
					line.AddRange(Enumerable.Repeat(wave.Spawns[i].EnemyId, Enemies.All[wave.Spawns[i].EnemyId].Pack ?? 1));
		return line;
	}

	// The last wave is a plain fight: a card won there would come too late.
	public static bool HasObjective(int wave, int total) =>
		wave > 0 && wave < total && wave % Tuning.Objectives.Every == 0;

	public bool StartNextWave(int squadSize)
	{
		if (Phase is Phase.Victory or Phase.Defeat)
			return false;
		var waves = WavesFor(StageId).Take(Length).ToList();
		TotalWaves = waves.Count;
		if (WaveIndex >= waves.Count)
			return false;

		if (WaveIndex > 0)
			HealOrgan((OrganMaxHp - OrganHp) * Level.Regain);
		var wave = waves[WaveIndex++];
		SquadSize = Math.Clamp(squadSize, 1, 4);
		Phase = Phase.Wave;
		var crowd = Crowd(SquadSize, Level);
		SpawnInterval = wave.SpawnInterval / crowd; // a bigger wave comes in faster, not for longer
		MaxAlive = Math.Min(W.AliveMax, Round((W.AliveSolo + W.AlivePerExtraPlayer * (SquadSize - 1)) * Level.Count));
		PendingPicks.Clear();
		AdaptationTimer = 0;
		ActiveEnemies = 0;
		RemainingSpawns = new Queue<string>(LineUp(wave, crowd));
		Objective = HasObjective(WaveIndex, TotalWaves) ? ObjectiveState.Active : ObjectiveState.None;
		return true;
	}

	public string? PopSpawn()
	{
		if (Phase != Phase.Wave || RemainingSpawns.Count == 0 || ActiveEnemies >= MaxAlive)
			return null;
		ActiveEnemies++;
		return RemainingSpawns.Dequeue();
	}

	// Enemies outside the wave list, such as the buds of a dead one. Call this before the parent is removed, or the
	// wave may end too early.
	public void OnEnemySplit(int count) => ActiveEnemies += count;

	public void DamageOrgan(double amount, string? attackerEnemyId = null)
	{
		if (Phase is Phase.Defeat or Phase.Victory or Phase.Testing)
			return;
		if (!(amount > 0)) // also NaN, which would make the organ immortal
			return;
		if (!string.IsNullOrEmpty(attackerEnemyId))
			LastOrganAttackerId = attackerEnemyId;
		OrganHp = Math.Max(0, OrganHp - amount);
		if (OrganHp == 0)
		{
			Phase = Phase.Defeat;
			RemainingSpawns.Clear();
		}
	}

	public void HealOrgan(double amount)
	{
		if (Phase is Phase.Defeat or Phase.Victory || !(amount > 0))
			return;
		OrganHp = Math.Min(OrganMaxHp, OrganHp + amount);
	}

	// The wave is over once everything is dead and its objective is won or lost. Only a won one brings adaptations.
	private void EndIfOver(IEnumerable<int> playerIds)
	{
		if (ActiveEnemies > 0 || RemainingSpawns.Count > 0 || Objective == ObjectiveState.Active)
			return;
		if (WaveIndex >= TotalWaves)
			Phase = Phase.Victory;
		else if (Objective == ObjectiveState.Won)
		{
			Phase = Phase.Adaptation;
			AdaptationTimer = AdaptationDuration;
			PendingPicks.Clear();
			PendingPicks.UnionWith(playerIds);
		}
		else
			Phase = Phase.Waiting;
	}

	public void OnEnemyRemoved(IEnumerable<int> playerIds)
	{
		if (Phase != Phase.Wave)
			return;
		ActiveEnemies = Math.Max(0, ActiveEnemies - 1);
		EndIfOver(playerIds);
	}

	public void EndObjective(bool won, IEnumerable<int> playerIds)
	{
		if (Phase != Phase.Wave || Objective != ObjectiveState.Active)
			return;
		Objective = won ? ObjectiveState.Won : ObjectiveState.Lost;
		EndIfOver(playerIds);
	}

	// True once everybody has picked.
	public bool RecordPick(int playerId)
	{
		if (Phase != Phase.Adaptation)
			return false;
		PendingPicks.Remove(playerId);
		return PendingPicks.Count == 0;
	}

	// True once the time to pick is up.
	public bool TickAdaptation(double dt)
	{
		if (Phase != Phase.Adaptation)
			return false;
		AdaptationTimer = Math.Max(0, AdaptationTimer - dt);
		return AdaptationTimer == 0;
	}
}
