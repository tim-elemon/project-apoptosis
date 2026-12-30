namespace Apoptosis.Rules;

public enum TargetKind { Enemy, Organ, Ally }

public readonly record struct Target(TargetKind Kind, bool Slowed = false, bool Weakpoint = false);

public readonly record struct HitResult
{
	public double Damage { get; init; }
	public double Heal { get; init; }
	public bool Weakpoint { get; init; }
	public double SlowDuration { get; init; }
	public double SlowFactor { get; init; }
	public double RootDuration { get; init; }
	public double SplashRadius { get; init; }
	public double TriageDamage { get; init; }
	public bool DetonatedMark { get; init; }
	public int BurnStacks { get; init; }
	public double SelfHealSip { get; init; }
	public double PullCdTrim { get; init; }
}

// A circle of cover that enemies steer around, up to the height TopY.
public readonly record struct Obstacle(double X, double Z, double Radius, double TopY = 14);

public static class CombatMath
{
	public const double WeakpointMult = 2.0;
	public const double AggroRange = 24;
	public const double RootDuration = 1.25;
	public const double TrapRadius = 14;
	public const double TrapMaxRange = 52;
	public const double TrapProjSpeed = 78;
	public const double TrapHitRadius = 5.0;
	public const double TrapStunDuration = 2.8;
	public const double TrapLifetime = 14;
	public const int TrapMaxActive = 2;
	public const double TrapOverchargeDamage = 26;
	public const double TrapOverchargeGrowth = 0.5; // of that, more for every leap
	public const int TrapOverchargeMost = 6; // enemies one shock runs through
	public const double TrapAnchorSize = 1.5; // times the usual radius with NETosis Anchor
	public const double TrapSlowDuration = 3.5;
	public const double NetHpCost = 18;
	public const double NetDebounce = 0.35;
	public const double RallyRadius = 42;
	public const double RallyDuration = 6.0;
	public const double RallyFireMult = 1.45;
	public const double RallySpeedMult = 1.32;
	public const double RallyReloadMult = 1.55;
	public const double SurgeRadius = 34;
	public const double SurgeDamage = 40;
	public const double SurgeShove = 20;
	public const double RallyKillExtend = 1.0;
	public const double PuddleDuration = 6.0;
	public const double MucusNetRadius = 11;
	public const double TriageDamage = 40;
	public const double TriageRadius = 24;
	public const double MarkBonusDamage = 22;
	public const int EchoEvery = 3;
	public const double EchoDamage = 45; // on top of the usual hit, to everything in the beam
	public const double EchoWidth = 5; // studs from its middle to its edge
	// What Antigen Reclaim's pickup gives, how close you must be, and how long it lies there.
	public const double AntigenHeal = 25;
	public const double AntigenCdTrim = 4;
	public const double AntigenReach = 9;
	public const double AntigenLifetime = 12;
	public const double PinTime = 3; // how long a pinned enemy still answers to the next one
	public const double PinReach = 60;
	public const double PinDragSpeed = 90;
	public const double OxidativeDamage = 28;
	public const double OxidativeRadius = 13;
	public const double CascadeDamage = 45;
	public const double CascadeRadius = 32;
	public const int CascadeMaxDepth = 3;
	public const int ChainCount = 2;
	public const double ChainSlowDuration = 3.0;
	public const double ChainSlowFactor = 0.55;
	public const int LastRounds = 10;
	public const int LastRoundsRefund = 12;
	public const double WebSpreadRadius = 16;
	public const double WebSpreadStun = 1.6;
	public const double BurnDpsPerStack = 4;
	public const double BurnDuration = 3.5;
	public const int BurnMax = 5;
	public const double BurnBlastDamage = 45;
	public const double BurnBlastRadius = 13;
	public const double AdrenalSipHp = 4;
	public const double AdrenalMissHp = 1;
	public const double PullCdTrim = 3.0;
	public const double BloodlustWindow = 4.0;
	public const double BloodlustDuration = 2.5;
	public const double CatalyticMaxFireBonus = 0.75;
	public const double CatalyticMaxReloadBonus = 0.85;

	// B-Cell scaling & precision constants.
	public const double BcellAbilityBaseFrac = 0.25;
	public const double BcellAbilityStepFrac = 0.05;
	public const int BcellKillsPerStep = 10;
	public const int BcellChainCount = 1;
	public const double BcellChainRadius = 38;
	public const double BcellChainDamageFrac = 0.75;
	public const double BcellAffinityPerStack = 0.18;
	public const int BcellAffinityMaxStacks = 3;
	public const double BcellUntouchedFocusTime = 6.0;
	public const double BcellUntouchedFocusMult = 1.40;
	public const double BcellPureLineDistance = 120;
	public const int BcellResonanceCount = 2;
	public const double BcellResonanceDamageFrac = 0.95;
	public const double BcellClonalSlowDuration = 3.0;
	public const double BcellClonalSlowFactor = 0.50;
	public const double BcellCrosslinkBonus = 42;
	public const double BcellGerminalCdTrim = 2.5;
	public const int BcellRecallKills = 3;

	// Natural Killer T-Cell (shotgun + grappling hook) constants & helpers.
	public const double NktHookRange = 240;
	public const double NktHookAssist = 4; // studs an enemy may be off the crosshair and still get hooked
	public const double NktHookRefundWindow = 1.0;
	public const double NktHookPullSpeed = 150;
	public const double NktHookFaceGap = 3; // studs between your face and a pulled enemy
	public const double NktHookHold = 0.8; // seconds it stays stunned there
	public const double NktTetherHeal = 30; // for a hooked kill made at once; half as much at half the time
	public const double NktBarbPerStud = 0.5;
	public const double NktBarbMax = 60;
	public const double NktReelCut = 75;
	public const double NktReelSlow = 3;
	public const double NktReelSlowFactor = 0.5;
	// Flying all the way to terrain throws hooks at the closest enemies. A hop of a few studs does not count.
	public const int NktBurstHooks = 3;
	public const double NktBurstReach = 60;
	public const double NktBurstFlight = 25;
	public const double NktReelWidth = 13;
	public const double NktLashRadius = 18;
	public const double NktPointBlankDist = 24;
	public const int NktHookReloadShells = 2;
	public const double NktSlamRadius = 18;
	public const double NktSlamDamage = 38;
	public const int NktFuryChains = 3;
	public const double NktFuryReach = 40;
	public const double NktFuryFrac = 0.7; // of the whole shell
	public const double NktShrapnelRadius = 28;
	public const double NktShrapnelDamage = 40;
	public const int NktShrapnelCost = 4;
	public const double NktSavageWindow = 2; // seconds after a slide, wall jump or hook
	public const double NktSavageHeal = 12;
	public const double NktSavageDuration = 2.5;

	// Shots reach the server unevenly, so one may come a little early. Returns the time to store as the last
	// shot, or nil when it is too soon. An early shot is stored at its due time, so the average rate holds.
	public const double FireEarlyGrace = 0.06;

	public const double BaseRespawnSeconds = 10;
	public const double RespawnStepSeconds = 5;

	public static double GetBCellAbilityFrac(int kills) =>
		Math.Min(1, BcellAbilityBaseFrac + Math.Max(0, kills) / BcellKillsPerStep * BcellAbilityStepFrac);

	// `distance` is from the shooter to the kill.
	public static (int Count, double Radius, double DamageFrac) GetBCellChainParams(IReadOnlySet<string> owned, double distance)
	{
		var resonance = owned.Contains("chain_resonance");
		return (resonance ? BcellResonanceCount : BcellChainCount,
			BcellChainRadius * (owned.Contains("pure_line") && distance >= BcellPureLineDistance ? 2 : 1),
			resonance ? BcellResonanceDamageFrac : BcellChainDamageFrac);
	}

	public static bool ShouldRefundHook(double? hookedAt, double now) => now - hookedAt is >= 0 and <= NktHookRefundWindow;

	public static HitResult ResolveHit(AmmoMode mode, IReadOnlySet<string> owned, Target target)
	{
		var result = new HitResult { SlowFactor = 1, SplashRadius = mode.SplashRadius };
		var repair = mode.Id == "Repair";
		if (target.Kind == TargetKind.Ally && repair)
			return result with
			{
				Heal = mode.Heal,
				TriageDamage = owned.Contains("triage_splash") ? TriageDamage : 0,
				PullCdTrim = owned.Contains("repair_conduit") ? PullCdTrim : 0,
			};
		if (target.Kind != TargetKind.Enemy || repair)
			return result;

		var crossed = mode.Id == "Phagocyte" && target.Slowed && owned.Contains("cross_presentation");
		return result with
		{
			Damage = (target.Weakpoint ? Math.Floor(mode.Damage * WeakpointMult + 0.5) : mode.Damage) + (crossed ? MarkBonusDamage : 0),
			Weakpoint = target.Weakpoint,
			DetonatedMark = crossed,
			BurnStacks = owned.Contains("myeloperoxidase") ? 1 : 0,
			SelfHealSip = target.Weakpoint && owned.Contains("adrenal_siphon") ? AdrenalSipHp : 0,
			SlowDuration = mode.SlowDuration,
			SlowFactor = mode.SlowDuration > 0 ? mode.SlowFactor : 1,
			RootDuration = mode.SlowDuration > 0 && mode.Id == "Cytokine" && owned.Contains("sticky_pseudopods") ? RootDuration : 0,
		};
	}

	// How long a reload takes, and whether Catalytic Reload made it faster.
	public static (double Duration, bool Catalytic) GetReloadDuration(
		double baseReload, IReadOnlySet<string> owned, double hpRatio, bool rallyActive = false)
	{
		var missing = owned.Contains("catalytic_reload") ? Math.Clamp(1 - hpRatio, 0, 1) : 0;
		return (baseReload / (1 + missing * CatalyticMaxReloadBonus) / (rallyActive ? RallyReloadMult : 1), missing > 0);
	}

	public static double GetEffectiveFireCooldown(
		double baseCooldown, bool rallyActive, IReadOnlySet<string> owned, double hpRatio)
	{
		var missing = owned.Contains("catalytic_reload") ? Math.Clamp(1 - hpRatio, 0, 1) : 0;
		return baseCooldown / (rallyActive ? RallyFireMult : 1) / (1 + missing * CatalyticMaxFireBonus);
	}

	// Shots reach the host unevenly, so one may come a little early. Returns the time to store as the last shot, or null
	// when it is too soon. An early shot is stored at its due time, so the average rate holds.
	public static double? AcceptShot(double now, double lastShot, double cooldown)
	{
		var due = lastShot + cooldown;
		return now < due - FireEarlyGrace ? null : Math.Max(now, due);
	}

	public static bool CanPayAbilityHp(double hp, double hpCost) => hpCost <= 0 || hp > hpCost;

	public static double GetRespawnDuration(int deathCount) =>
		BaseRespawnSeconds + (Math.Max(1, deathCount) - 1) * RespawnStepSeconds;

	// The swim pose, the same for the hitbox (body and weak point) and for what players see.
	public static (double BobY, double Pitch, double Sway, double Roll) SampleSwimPose(double phase, bool isRod, bool rooted)
	{
		if (rooted)
			return (Math.Sin(phase * 3.2) * 0.14, Math.Cos(phase * 3.8) * 0.05, Math.Sin(phase * 4.5) * 0.07, Math.Sin(phase * 5.0) * 0.10);
		if (isRod)
			return (Math.Sin(phase) * 0.72, Math.Cos(phase * 0.95) * 0.07, Math.Sin(phase * 1.45) * 0.16, Math.Sin(phase * 1.1) * 0.06);
		return (Math.Sin(phase * 0.9) * 0.95, Math.Cos(phase * 0.85) * 0.10, Math.Sin(phase * 0.7) * 0.12, Math.Sin(phase * 0.65) * 0.14);
	}

	// Swimming around cover: adds up the push of every circle nearby, and climbs over low cover. `dir` is the whole way to
	// the target. Returns a unit direction. `steerSign` says which way round this enemy goes.
	public static (double X, double Y, double Z) SteerAroundObstacles(
		double posX, double posY, double posZ, double dirX, double dirY, double dirZ, Obstacle[] obstacles, double steerSign)
	{
		var totalLen = Math.Sqrt(dirX * dirX + dirY * dirY + dirZ * dirZ);
		if (totalLen < 0.001)
			return (0, 0, -1);
		double ux = dirX / totalLen, uy = Math.Clamp(dirY / totalLen, -0.82, 0.82), uz = dirZ / totalLen;
		var sign = steerSign >= 0 ? 1 : -1;

		double avoidX = 0, avoidY = 0, avoidZ = 0;
		foreach (var obs in obstacles)
		{
			double dx = posX - obs.X, dz = posZ - obs.Z;
			var dist = Math.Sqrt(dx * dx + dz * dz);
			var detectR = obs.Radius + 9.5;
			// Someone standing on or between the cover is no safer there: go straight for them.
			double gx = posX + dirX - obs.X, gz = posZ + dirZ - obs.Z;
			if (dist >= detectR || gx * gx + gz * gz <= obs.Radius * obs.Radius)
				continue;
			// If already swimming cleanly over a low mound, keep cruising over it.
			if (posY >= obs.TopY + 6)
				continue;
			if (-dx * ux - dz * uz <= -2 && dist >= obs.Radius + 2)
				continue;
			var weight = Math.Clamp((detectR - dist) / Math.Max(1, detectR), 0.15, 1.0);
			double nx = 0, nz = 1;
			if (dist > 0.05)
				(nx, nz) = (dx / dist, dz / dist);
			// Glide sideways, push outward, and lift gently over shorter cover.
			double tx = -nz * sign, tz = nx * sign;
			var push = dist < obs.Radius + 2.5 ? 1.35 : 0.48;
			avoidX += (tx * 0.95 + nx * push) * weight;
			avoidZ += (tz * 0.95 + nz * push) * weight;
			if (obs.TopY < 32)
				avoidY += 0.65 * weight;
		}

		var vx = ux + avoidX;
		var vy = Math.Clamp(uy + avoidY, -0.84, 0.86);
		var vz = uz + avoidZ;
		var vLen = Math.Sqrt(vx * vx + vy * vy + vz * vz);
		return vLen < 0.001 ? (0, 0, -1) : (vx / vLen, vy / vLen, vz / vLen);
	}

	// The nearest player in range, or null for the organ. `sees`: studs this enemy notices players from further away.
	public static int? PickEnemyTarget(
		double enemyX, double enemyZ, IReadOnlyList<(double X, double Z, double AggroRange)> players, double sees = 0)
	{
		int? best = null;
		var bestDistSq = double.PositiveInfinity;
		for (var i = 0; i < players.Count; i++)
		{
			var range = players[i].AggroRange + sees;
			double dx = players[i].X - enemyX, dz = players[i].Z - enemyZ;
			var distSq = dx * dx + dz * dz;
			if (distSq <= range * range && distSq < bestDistSq)
				(best, bestDistSq) = (i, distSq);
		}
		return best;
	}

	public static double ApplyApoptosis(double hp, double drainPerSec, double dt) =>
		drainPerSec <= 0 ? hp : Math.Max(0, hp - drainPerSec * dt);
}
