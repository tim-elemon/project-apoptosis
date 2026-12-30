namespace Apoptosis.Rules;

// One place for the look-and-feel choices that are still open. Change a value, build, play.
// Lengths in studs, times in seconds, speeds in studs per second. Not constants, so that tests can change them.
public static class Tuning
{
	// Speeds are studs per second. The hub always uses a calm HubSpeed walk without slide, dash or wall jump.
	public static class Movement
	{
		public static double RunSpeed = 38;
		public static double AimSpeed = 26;
		public static double HubSpeed = 24;
		public static double GroundAccel = 260; // how hard the ground run starts and turns; lower feels heavier
		public static double GroundStop = 130; // how hard you brake when you let go of the keys; lower slides further
		public static double AirAccel = 150; // steering strength in the air
		// Speed above a run fades by this share per second: 1 loses about two thirds of the extra in a second.
		public static double GroundDrag = 1.1;
		public static double AirDrag = 0.12;
		public static double MaxSpeed = 95; // sliding and jumping build up to this; a dash or a swing may go over it for a moment
		public static double OverDrag = 2.5; // how quickly that part above MaxSpeed fades
		public static double WalkableSlope = 58; // steeper ground (degrees) counts as a wall you can jump off

		public static double JumpSpeed = 64;
		public static bool AutoHop = true; // holding jump keeps hopping; false: one jump per press
		public static double JumpBuffer = 0.14; // a jump pressed this early still happens on contact
		public static double Coyote = 0.12; // a jump pressed this late after leaving a ledge or wall still counts
		public static double SurfaceLift = 1; // how much of a rising surface's speed a jump off it keeps

		public static double SlideSpeed = 56; // slowest slide; faster landings keep their speed
		public static double SlideTurn = 110;
		public static double SlideDrag = 0.25; // share of the speed above SlideSpeed lost per second
		public static double SlideSlopePull = 70; // speed gained per second on a slope that drops 1 stud per stud
		public static double SlideJumpBoost = 6; // speed added by jumping out of a slide
		public static double SlideJumpSpeed = 56;

		public static int WallJumps = 4; // before you must touch the ground
		public static double WallJumpUp = 58;
		public static double WallJumpPush = 46;
		public static double WallJumpSteer = 16; // how much the held direction bends a wall jump
		public static double WallReach = 3.6;
		public static double WallFallSpeed = 16; // fall speed while pushing against a wall

		public static int Dashes = 2; // 0 turns the dash off
		public static double DashSpeed = 120; // you keep it afterwards, and it fades like any other speed
		public static double DashTime = 0.14; // how long a dash flies dead straight
		public static double DashRefill = 1.1; // seconds per dash

		public static double HookSpeed = 150; // how fast the grapple flies you to what it hit
		public static double HookStop = 1.5; // it lets go this close to the spot
		public static double SwingReel = 14; // how fast the rope shortens while you swing
		public static double SwingSteer = 60;
		public static double SwingMax = 130;
		public static double HookExit = 30; // speed you keep on arrival; jump on the way to let go early and keep it all
	}

	// 1 is the intended strength for each of these and 0 turns it off (useful for motion sickness).
	public static class Feel
	{
		public static double Recoil = 1; // camera kick per shot, most of which settles back
		public static double GunKick = 1;
		public static double GunSway = 1; // the gun trailing behind your aim and movement
		public static double Bob = 1;
		public static double Tilt = 1; // camera lean when strafing, sliding and jumping off walls
		public static double Landing = 1;
		public static double SpeedFov = 1;
		public static double FieldOfView = 84;
		public static double Squirm = 1; // how much the hand-drawn HUD wriggles; also off with reduced motion
	}

	// The small status chips above the ability: which cards and perks work right now.
	public static class Chips
	{
		public static double Size = 1; // 0 hides them
		public static int Most = 6; // at once; the busy ones come first
	}

	// The lobby and the trip to a patient. Times are in seconds.
	public static class Lobby
	{
		public static double Wait = 15; // from the first player on a bed's pad until the trip
		public static double FullWait = 5; // the same once the pad is full
		public static double LabWait = 5;
		public static double ArriveWait = 20; // a match waits this long for the rest of the squad to load
		public static double ReportTime = 12; // how long the final report stays before everyone goes back to the lobby
	}

	// The testing lab.
	public static class Lab
	{
		public static int Most = 40; // enemies at once
		public static int[] Amounts = [1, 5, 10, 20]; // how many one press of SPAWN brings
		public static double Health = 2; // times their usual health, so there is something to shoot at; a sample wave is as strong as the real one
		public static double Glass = 110; // studs from the floor to the rim; nobody gets over it
		public static double Ahead = 40; // studs in front of you where the first one stands
		public static double Gap = 14; // studs between them
		public static double LeaveHold = 1; // seconds to hold LEAVE THE LAB
		public static double Watch = 1; // how much the scientist follows you and sways; 0 holds them still
	}

	public static class Sound
	{
		public static double Volume = 1;
		public static double Guns = 1; // your own shots against everything else
		public static double Cards = 1; // the sounds of pickups and buffs, and the thud of being hit; 0 is silent
		public static double Ward = 1; // the lobby's beeps, ventilators, chime and hum; 0 is silent
		public static double CutAbove = 16000; // nothing above this pitch (Hz) is ever heard; lower is more muffled
	}

	// The patient you are inside of. Shares are of the organ's full health.
	public static class Patient
	{
		public static double Unstable = 0.65; // the trace turns amber
		public static double Critical = 0.4; // alarm and PATIENT CRITICAL
		public static double Arrest = 0.22; // the doctors reach for the defibrillator
		public static double ShockEvery = 14; // seconds from one shock to the next
		public static double Monitor = 1; // loudness of the beeps, which also grow louder as the organ fails; 0 is silent
		public static double Doctors = 1; // loudness of voices and shocks
		public static double Alarm = 1;
		public static double Outside = 1500; // how much of their sound (Hz) gets through the body; lower is more muffled
		public static double Height = 170; // studs above the organ these sounds come from
		public static bool Captions = true; // what the doctors say, in writing
	}

	// The flesh around the screen.
	public static class Border
	{
		public static double Show = 1; // share of the drawn flesh that is on screen; 0 takes the border away
		public static double Thin = 0.5; // times that, for players who choose THIN at the bed
		public static double ClassTint = 0.3; // 0 is the drawing's own colours, 1 the colour of your class
		public static double SwaySpeed = 6; // pictures a second of the tongue and tentacles; 16 make a round
		public static double GazeRest = 2; // seconds the eye rests on something, on average
	}

	// The damage numbers.
	public static class Numbers
	{
		public static double Size = 22; // of an average one
		public static double Small = 0.7; // times that, for players who choose SMALL at the bed
		public static double Large = 1.5;
		public static double Life = 0.9; // seconds after the last hit that counts towards it
		public static double Merge = 0.45; // hits on one enemy that follow each other faster than this share a number
		public static int Most = 24; // at once
	}

	// What you see and hear when you are hurt.
	public static class Hurt
	{
		public static double Flash = 1; // strength of the red flash; 0 turns it off
		public static double Full = 0.5; // of that, how much covers the whole screen; the rest is at the edges
		public static double Apart = 0.34; // seconds between two flashes of the whole screen, for players sensitive to flicker
		public static double Jolt = 1; // how hard the view is knocked aside; also off with reduced motion
		public static double Thud = 1; // loudness
		public static double Low = 0.35; // share of your health where the edge closes in and your heart beats
		public static double Edge = 1; // strength of that edge
		public static double Heartbeat = 1; // loudness
	}

	// How many enemies come and from how far. One "share" is the wave list in WaveState, multiplied by the difficulty.
	public static class Waves
	{
		public static double Ranged = 0.08; // share of a wave that shoots; it was about 0.15
		public static double Solo = 0.6; // share of the wave list one player faces
		public static double PerExtraPlayer = 0.5; // added for each teammate
		public static int AliveSolo = 20; // the most enemies alive at once; the others wait until some have died
		public static int AlivePerExtraPlayer = 10;
		public static int AliveMax = 60; // however hard the match is; lower it if weak PCs struggle
		public static double SafeDistance = 135; // studs between the organ and the nearest hole enemies come out of
		public static double PlayerDistance = 70; // holes closer than this to a player stay shut
		public static double FarFrom = 125; // enemies further than this from their target swim FarSpeed times as fast
		public static double FarSpeed = 1.6;
	}

	// The tasks that come with some waves. Winning one is the only way to an adaptation. Distances in studs, times in
	// seconds. Amounts marked * are for one player on an easy bed; harder beds and "PerExtra" teammates add to them.
	public static class Objectives
	{
		public static int Every = 3; // waves
		public static string Only = ""; // an id from Objectives.luau: always this one, to try it out
		public static double Warn = 6; // the pause before such a wave
		// While one is running and the wave has run out, this many enemies * keep coming. They give no DNA.
		public static int Refill = 6;
		public static int RefillPerExtra = 3;
		public static double RefillEvery = 1.8;
		// Second Front
		public static double FrontTime = 70;
		public static double FrontHealth = 90; // about four enemies; it falls if nobody helps
		public static double FrontHealthPerExtra = 45;
		public static double FrontShare = 0.5; // of all enemies, that go for the lymph node
		// Hemorrhage
		public static double WoundTime = 75;
		public static int Wounds = 4; // *
		public static int WoundsPerExtra = 2;
		public static double WoundBleed = 0.7; // organ HP a second, each
		public static double WoundHold = 1.2;
		public static double WoundShut = 420; // damage that shoots one shut
		public static double WoundRepair = 0.34; // share of that, for one of the Macrophage's Repair shots
		// Oxygen Run
		public static double CellTime = 85;
		public static int Cells = 5; // *
		public static int CellsPerExtra = 3;
		public static int Arteries = 3;
		public static double CellReach = 20; // of the organ
		public static double CellDrop = 15; // a hit this hard knocks the cell out of your hands: a Staph, a charge, a burst, a giant
		// Tumor
		public static double TumorTime = 90;
		public static int Seeds = 3; // *
		public static int SeedsPerExtra = 1;
		public static int Spreads = 2; // times it comes back somewhere else after the last cell died
		public static int SpreadMore = 1; // cells more each time
		public static double Divide = 14; // between two divisions of one cell
		public static double DivideFirst = 2.5; // a cell that has just come divides after about this long, so nobody is too fast to see it
		public static int TumorMost = 16; // * cells at once lose it
		public static int TumorMostPerExtra = 5;
		public static int TumorCap = 36; // however hard the match is; lower it if weak PCs struggle
		// Gene Splice
		public static double SpliceTime = 75;
		public static int Gaps = 10; // *
		public static int GapsPerExtra = 4;
		public static double GapSlip = 5; // seconds a wrong base costs
		public static double RnaChance = 0.5; // that the strand is copied into RNA instead, where A goes with U
		public static double PadsApart = 15; // from the strand to each of the four bases
		// Nerve Relay
		public static double RelayTime = 75;
		public static int Nerves = 6; // *
		public static int NervesPerExtra = 2;
		public static double RelayStart = 2.5; // how long the signal lasts, plus one second for every RelayPace studs to the next nerve
		public static double RelayPace = 28; // a run is 38 studs a second, but nobody runs in a straight line
		public static double RelayReach = 14;
		public static double RelayPass = 70; // it jumps this far to a teammate who is ahead of you
		// Plaque
		public static double PlaqueTime = 80;
		public static int Plaques = 3; // *
		public static int PlaquesPerExtra = 2;
		public static double PlaqueHealth = 480;
		public static double PlaqueWait = 2.6; // seconds without a hit until it grows back; longer than every reload
		public static double PlaqueGrow = 0.16; // of its health a second
		// Pacemaker
		public static double PaceTime = 80;
		public static double PaceHold = 36; // seconds somebody has to stand by it, in all
		public static double PaceReach = 30;
		public static double PaceFar = 42; // how far a beat runs over the ground
		public static double PaceSpeed = 40;
		public static double PaceSlow = 3; // seconds between two beats at first
		public static double PaceFast = 1.7; // and at the end
		public static double PaceHop = 3.5; // feet this high above the ground are safe
		public static double PaceHarm = 14;
		public static double PaceSlip = 0.04; // of the progress, lost for each player it catches
	}

	// What the special enemies do. Distances in studs, times in seconds.
	public static class Enemies
	{
		public static double BiteFrom = 7; // everybody stops this far from a player instead of filling the screen; a bite reaches 9.5
		public static double BurstReach = 13; // Aspergillus starts to swell this close to a player
		public static double BurstFuse = 0.7; // time to get away
		public static double BurstRadius = 17;
		public static double BurstHarm = 45; // to other enemies, when a player shoots it
		public static double ChargeReach = 60; // Trypanosoma
		public static double ChargeAim = 0.55; // stands still and stares before it charges
		public static double ChargeTime = 0.8;
		public static double ChargeSpeed = 85;
		public static double ChargeWait = 3.5;
		public static int Buds = 2; // that a dead Candida leaves behind
	}

	// The living arena. All players and the server must share these values.
	public static class Arena
	{
		public static double Motion = 1; // how far floor, walls and ceiling move; 0 holds them still
		public static double Speed = 1; // how fast
		public static double LayoutTime = 7; // seconds the floor takes to change shape between waves
	}

	// Things to climb and jump off in every organ. A plain jump is about 10 studs high.
	public static class Climb
	{
		public static int WallPairs = 6; // pairs of parallel walls to wall-jump up between
		public static double WallGap = 17; // studs between the two
		public static double WallLow = 28; // height of the lower wall
		public static double WallHigh = 42;
		public static double ShelfStep = 8; // each shelf around a pillar is this much higher than the last
		public static int Shelves = 6; // per pillar
	}

	// 1 is the intended look for each of these and 0 turns that layer off.
	public static class Visuals
	{
		public static double Grade = 1; // organ colour grade: saturation, contrast and tint
		public static double Bloom = 1; // glow around veins, lipid beads, lamps and weakpoints
		public static double VeinGlow = 1.2; // brightness of the capillaries inside the wall material
		public static double VeinPulse = 0.5; // how far that brightness swings with the heartbeat
		public static double LightShafts = 1; // opacity of the baked light shafts
		public static double Gore = 1; // amount of flesh, membrane and splats from hits, kills and blasts; lower it if weak PCs struggle
		public static double Detail = 1; // amount of villi, capillaries, tendons and beads; lower it if weak PCs struggle
	}

	// Perks (levels 3 and 5) and mutations (level 7 cards). Distances in studs, times in seconds.
	public static class Perks
	{
		// Macrophage
		public static double EngulfBelow = 0.35; // share of health
		public static double EngulfReach = 7;
		public static double EngulfPull = 18; // from here an edible enemy is drawn in
		public static double EngulfSpeed = 60;
		public static double EngulfHeal = 12;
		public static double ComboTimes = 3; // what the first shot after switching ammo counts for
		public static double ShieldReach = 15;
		public static int ShieldRounds = 4;
		public static double ShieldView = 0; // cosine of how far to the side it still catches bolts: 0 is the whole front half
		public static int Grafts = 2;
		public static double GraftRadius = 10;
		public static double GraftTime = 20;
		public static double GraftHeal = 6; // HP per second
		public static double GraftGrow = 2; // studs a kill inside adds
		public static double GraftMost = 24; // how wide it can get
		public static double BeaconRadius = 40;
		public static double BeaconTime = 12;
		public static int GiantMost = 12; // kills that count
		public static double GiantDamage = 0.04; // each
		public static double GiantGrowth = 0.025;
		public static double GiantHealth = 5; // each
		public static double GiantAggro = 3; // studs further that enemies notice you, each
		public static double GiantFade = 5; // seconds without a kill until one is lost
		public static int StormKills = 10; // of slowed enemies
		public static double StormFreeze = 4;
		// Neutrophil
		public static double RecycleReach = 90;
		public static double RecycleCost = 5; // extra HP a trap costs; taking it back returns only the usual price
		public static double RecycleHurt = 15; // HP a second to everything the trap holds
		public static double CheckReach = 9;
		public static double CheckDamage = 30;
		public static int CheckRounds = 5;
		public static double ChemoSpeed = 1.2;
		public static double ChemoDamage = 1.2;
		public static double TrapJumpUp = 105;
		public static double TrapJumpTime = 3;
		public static double TrapJumpBoost = 1.25; // to speed, fire rate, reload and damage
		public static double AcidHurt = 25; // HP a second in a trap the Acid Spray has hit
		public static double BloodPrice = 1; // HP per round
		public static double WireCore = 3.5;
		public static double WireRadius = 17;
		public static double WireDamage = 55;
		public static double WindBoost = 0.04; // to speed, fire rate, reload and damage for every kill in the stack; there is no cap
		public static double WindDrain = 0.2; // of the usual life drain, added by every kill in the stack
		public static double WindHold = 3; // seconds without a kill until the stack falls
		public static double WindFade = 0.3; // seconds between two losses
		public static double WindLoss = 0.15; // share of the stack each of them takes, one kill at least
		public static double WindLow = 0.1; // share of health where the extra drain stops and the stack falls at once
		public static double CellSpeed = 85;
		public static double CellDamage = 40;
		public static double CellTime = 6;
		// B-Cell
		public static int Marks = 3; // species Clonal Strike can hold
		public static double MarkView = 0.25; // studs an enemy may be off the crosshair for every stud it is away, and still be marked
		public static double HoldTime = 0.4; // hold the ability this long to detonate
		public static double StrikeFly = 0.32; // seconds until the first antibody lands
		public static double StrikeGap = 0.07; // and from one to the next
		public static double StrikeSpan = 0.7; // however many there are, they all land within this
		public static double BankDamage = 1.6;
		public static double BankSeek = 0.92; // cosine of how far off its path a bounced shot still turns to an enemy
		public static double BankWidth = 0.18; // of the streak it leaves
		public static double BankLinger = 0.5; // seconds that streak stays
		public static double BreathTime = 1.2;
		public static double BreathWeak = 1.5; // damage of that shot on a weak point
		public static double QuickWindow = 0.4; // 0.35 plus a little for the network
		public static double QuickDamage = 1.45;
		public static int Spikes = 4; // twice as many with Bank Shot
		public static double SpikeReach = 14;
		public static double SpikeTime = 40;
		public static double SpikeDamage = 50;
		public static double SpikeSlow = 2;
		public static double WantedTrim = 1; // seconds of recharge for each of the wanted species
		public static double AirborneFall = 7; // fall speed while aiming in the air
		// NKT
		public static int Skins = 2; // hits Flesh Shield can store
		public static double HunterLoad = 0.5; // seconds per shell
		public static double HunterHeight = 6.5; // of your middle above the ground to count as in the air
		public static double ChokeTime = 1.5;
		public static double ChokeSpread = 0.35;
		public static double ThrowTime = 1.2;
		public static double ThrowSpeed = 170;
		public static double ThrowReach = 120; // how far away the next enemy may be
		public static double ThrowRadius = 16;
		public static double ThrowDamage = 45;
		public static double ChainHookReach = 75;
		public static int GrindMost = 5;
		public static double GrindTime = 3;
		public static int GrindPellets = 2; // per quick kill
		public static double GrindSpread = 0.12;
		// Ultimates, level 10. "Wait" is the seconds until the next one.
		public static double LabWait = 5; // in the testing lab
		public static double FeverWait = 90;
		public static double FeverTime = 10;
		public static double FeverSlow = 0.5; // share of their speed
		public static double FeverBurn = 16; // damage a second, on top of one burn stack (4)
		public static double SwallowWait = 90;
		public static int SwallowMost = 8;
		public static double SwallowReach = 45;
		public static double SwallowDamage = 45; // of the blast, for each enemy inside
		public static double SwallowRadius = 26;
		public static double RegenWait = 120;
		public static double RegenOrgan = 0.3;
		public static double BloodCost = 0.5; // share of full health the Neutrophil pays
		public static double BloodWait = 15;
		public static double NetTime = 10;
		public static double NetRadius = 60;
		public static int SwarmCells = 5;
		public static double SwarmTime = 12;
		public static double SwarmRest = 0.6; // seconds between two bites of one cell
		public static double OverTime = 6;
		public static double OverKill = 0.8; // seconds a kill adds
		public static double OverMost = 12; // seconds in all
		public static double StormWait = 90;
		public static double StormTime = 8;
		public static double StormShare = 0.6; // of the shot's damage
		public static double StormView = 0.64; // cosine of half the view it covers
		public static double TurretWait = 90;
		public static double TurretTime = 20;
		public static double TurretEvery = 0.5;
		public static double TurretDamage = 24;
		public static double TurretReach = 150;
		public static double TurretSlow = 2; // seconds
		public static int TurretBounces = 2; // enemies a shot goes on to
		public static double TurretBounceReach = 45;
		public static double MatchWait = 90;
		public static double MatchTime = 8;
		public static double MatchSlow = 0.2;
		public static double GripWait = 75;
		public static double GripReach = 70;
		public static double GripGap = 11; // further from your face than one enemy on the hook
		public static double GripStun = 2.5; // seconds, the flight included
		public static double GripGuard = 3; // seconds nothing can hurt you
		public static double CordWait = 60;
		public static double CordTime = 8;
		public static double ExecWait = 75;
		public static int ExecLeaps = 6;
		public static int ExecMost = 12;
		public static double ExecDamage = 160;
		public static double ExecReach = 140;
		public static double ExecSpeed = 330;
	}
}
