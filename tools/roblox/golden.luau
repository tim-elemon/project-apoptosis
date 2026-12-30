-- Runs the original rules and writes their tables and answers as JSON. Started by golden.sh.
local fs = require("@lune/fs")
local process = require("@lune/process")
local serde = require("@lune/serde")
local out = process.args[1]
local function load(name)
	return require("./src/shared/" .. name)
end
local Adaptations, Boarding, Chips, Classes = load("Adaptations"), load("Boarding"), load("Chips"), load("Classes")
local CombatMath, Difficulty, MoveMath, Objectives = load("CombatMath"), load("Difficulty"), load("MoveMath"), load("Objectives")
local OrganMotion, Patients, Progression, Stages = load("OrganMotion"), load("Patients"), load("Progression"), load("Stages")
local Tuning, WaveState = load("Tuning"), load("WaveState")

-- Without functions, and with text keys where a table is no plain list.
local function plain(v)
	if type(v) ~= "table" then
		return v
	end
	local t = {}
	for k, x in v do
		if type(x) ~= "function" then
			t[if #v > 0 then k else tostring(k)] = plain(x)
		end
	end
	return t
end
local function save(name, data)
	fs.writeFile(`{out}/{name}.json`, serde.encode("json", data))
end

-- The tables ----------------------------------------------------------------------------------------------------------
local guns, reports, waves = {}, {}, {}
for classId, track in Progression.TRACKS do
	local gun = track.choices[9][1].id
	guns[gun] = {}
	for modeId in Classes.getClass(classId).modes do
		guns[gun][modeId] = Classes.getMode(classId, modeId, gun)
	end
end
for id in WaveState.ENEMIES do
	local headline, detail = WaveState.getFatalityReport("heart", id)
	reports[id] = { headline = headline, detail = detail }
end
for _, extra in { "Hemorrhage", "nobody" } do
	local headline, detail = WaveState.getFatalityReport("heart", extra)
	reports[extra] = { headline = headline, detail = detail }
end
for _, stage in Stages.LIST do
	waves[stage.id] = WaveState.wavesFor(stage.id)
end
save(
	"tables",
	plain({
		Tuning = Tuning,
		CombatMath = CombatMath,
		Classes = Classes.ROSTER,
		Guns = guns,
		Adaptations = Adaptations.POOL,
		Weight = Adaptations.WEIGHT,
		Stages = Stages.LIST,
		Difficulty = Difficulty.LIST,
		Objectives = Objectives.LIST,
		Progression = Progression,
		Illnesses = Patients.ILLNESSES,
		Look = Chips.LOOK,
		Sounds = Chips.SOUND,
		Enemies = WaveState.ENEMIES,
		Reports = reports,
		Waves = waves,
	})
)

-- The calculations: rows of { questions, answers } ---------------------------------------------------------------------
-- The same simple dice as in GoldenTests.cs.
local function dice(seed)
	local k = seed
	return function()
		k = (k * 16807) % 2147483647
		return k / 2147483647
	end
end
local rnd = dice(7)
local function r(a, b)
	return a + (b - a) * rnd()
end
local function int(a, b)
	return a + math.floor(rnd() * (b - a + 1))
end
local function coin(p)
	return rnd() < (p or 0.5)
end
local function pick(list)
	return list[int(1, #list)]
end
local function dir()
	local a = r(0, 2 * math.pi)
	return math.cos(a), math.sin(a)
end
local function orNil(v)
	return if v == nil then "nil" else v
end
local calls = {}
local function rows(name, n, make)
	calls[name] = {}
	for i = 1, n do
		local question, answer = make(i)
		table.insert(calls[name], { q = question, a = answer })
	end
end
local function ask(name, n, fn, questions)
	rows(name, n, function(i)
		local q = questions(i)
		return q, { fn(table.unpack(q)) }
	end)
end

ask("bleed", 100, MoveMath.bleed, function()
	return { r(0, 140), r(0, 100), r(0, 3), r(0.001, 0.05) }
end)
ask("steer", 600, MoveMath.steer, function(i)
	local x, z = dir()
	if i % 6 == 0 then
		x, z = 0, 0
	end
	local size = if i % 5 == 0 then r(0, 5) else r(0, 130)
	local vx, vz = dir()
	return { vx * size, vz * size, x, z, pick({ 24, 26, 38 }), pick({ 260, 130, 150 }), pick({ 1.1, 0.12 }), r(0.002, 0.05) }
end)
ask("clip", 100, MoveMath.clip, function()
	local x, z = dir()
	return { r(-90, 90), r(-90, 90), x, z }
end)
ask("wallJump", 300, MoveMath.wallJump, function(i)
	local x, z = dir()
	local wx, wz = dir()
	if i % 4 == 0 then
		wx, wz = 0, 0
	end
	return { r(-90, 90), r(-90, 90), x, z, wx, wz, 46, 16, 95 }
end)
ask("slideSpeed", 200, MoveMath.slideSpeed, function()
	return { r(20, 140), r(-1, 1), 56, 70, 0.25, 95, r(0.002, 0.05) }
end)
ask("spring", 200, MoveMath.spring, function()
	return { r(-2, 2), r(-9, 9), r(-1, 1), r(0.5, 8), r(0.1, 0.95), r(0.002, 0.1) }
end)

local ORGANS = { "heart", "lungs", "liver" }
ask("pulse", 300, OrganMotion.pulse, function(i)
	return { pick(ORGANS), if i % 3 == 0 then r(-3, 3) else r(0, 4000) }
end)
ask("relief", 100, OrganMotion.relief, function()
	return { int(1, 4), r(-200, 200), r(-200, 200) }
end)
ask("floorHeight", 400, OrganMotion.floorHeight, function(i)
	return { pick(ORGANS), r(-200, 200), r(-200, 200), if i % 5 == 0 then r(0, 3) else r(0, 4000) }
end)
ask("offset", 900, OrganMotion.offset, function(i)
	local wide = if i % 20 == 0 then 1 else 200
	return { pick(ORGANS), pick({ "floor", "wall", "ceiling" }), r(-wide, wide), r(0, 160), r(-wide, wide), if i % 5 == 0 then r(0, 3) else r(0, 4000) }
end)

local function owned(ids)
	local list, set = {}, {}
	for _, id in ids do
		if coin() then
			table.insert(list, id)
			set[id] = true
		end
	end
	return list, set
end
local HIT_CARDS = { "sticky_pseudopods", "triage_splash", "cross_presentation", "repair_conduit", "myeloperoxidase", "adrenal_siphon" }
rows("resolveHit", 800, function()
	local def = pick(Classes.ROSTER)
	local mode = pick(def.modeOrder)
	local gun = if coin(0.3) then Progression.TRACKS[def.id].choices[9][1].id else ""
	local list, set = owned(HIT_CARDS)
	local target = { kind = pick({ "enemy", "enemy", "enemy", "organ", "ally" }), slowed = coin(), weakpoint = coin() }
	return { def.id, mode, gun, list, target.kind, target.slowed, target.weakpoint },
		{ CombatMath.resolveHit(Classes.getMode(def.id, mode, gun), set, target) }
end)
rows("reload", 100, function()
	local list, set = owned({ "catalytic_reload" })
	local base, share, rally = r(0.5, 3), r(-0.1, 1.1), coin()
	local time, catalytic = CombatMath.getReloadDuration(base, set, share, rally)
	return { base, list, share, rally }, { time, catalytic, CombatMath.getEffectiveFireCooldown(base, rally, set, share) }
end)
ask("respawn", 6, CombatMath.getRespawnDuration, function(i)
	return { i - 1 }
end)
ask("abilityFrac", 40, CombatMath.getBCellAbilityFrac, function(i)
	return { i * 5 - 5 }
end)
rows("chain", 40, function()
	local list, set = owned({ "chain_resonance", "pure_line" })
	local distance = r(60, 180)
	return { list, distance }, { CombatMath.getBCellChainParams(set, distance) }
end)
rows("refund", 60, function(i)
	local at = if i % 6 == 0 then nil else r(5, 12)
	return { orNil(at), 10 }, { CombatMath.shouldRefundHook(at, 10) }
end)
rows("acceptShot", 100, function()
	local now, last, wait = r(0, 2), r(0, 2), r(0.05, 1)
	return { now, last, wait }, { orNil(CombatMath.acceptShot(now, last, wait)) }
end)
ask("canPay", 40, CombatMath.canPayAbilityHp, function(i)
	return { i, pick({ 0, 18, 23, i }) }
end)
ask("swim", 200, CombatMath.sampleSwimPose, function()
	return { r(0, 500), coin(), coin(0.3) }
end)
rows("steerAround", 1500, function(i)
	local cover, given = {}, {}
	for _ = 1, int(0, 5) do
		local o = { x = r(-40, 40), z = r(-40, 40), radius = r(4, 20), topY = if coin(0.2) then nil else r(8, 45) }
		table.insert(cover, o)
		table.insert(given, { o.x, o.z, o.radius, orNil(o.topY) })
	end
	local q = { r(-45, 45), r(0, 50), r(-45, 45), r(-60, 60), r(-40, 40), r(-60, 60) }
	if i % 50 == 0 then
		q[4], q[5], q[6] = 0, 0, 0
	end
	local sign = if coin() then 1 else -1
	if i % 40 == 0 then
		sign = 0
	end
	if i % 30 == 0 and cover[1] then -- almost in the middle of it
		q[1], q[3] = cover[1].x + 0.01, cover[1].z - 0.02
	end
	local x, y, z = CombatMath.steerAroundObstacles3D(q[1], q[2], q[3], q[4], q[5], q[6], cover, sign)
	return { q, given, sign }, { x, y, z }
end)
rows("target", 300, function()
	local players, given = {}, {}
	for _ = 1, int(0, 4) do
		local p = { x = r(-60, 60), z = r(-60, 60), aggroRange = 24 + pick({ 0, 18, 36 }) }
		table.insert(players, p)
		table.insert(given, { p.x, p.z, p.aggroRange })
	end
	local x, z, sees = r(-60, 60), r(-60, 60), pick({ 0, 0, 36, 56 })
	local _, index = CombatMath.pickEnemyTarget(x, z, players, 24, sees)
	return { x, z, given, sees }, { orNil(index) }
end)
ask("apoptosis", 40, CombatMath.applyApoptosis, function()
	return { r(0, 120), pick({ 0, 4, 9 }), r(0.01, 12) }
end)

rows("roster", 200, function()
	local function some()
		local list = {}
		for id = 1, 7 do
			if coin() then
				table.insert(list, int(1, #list + 1), id)
			end
		end
		return list
	end
	local waiting, onPad = some(), some()
	while #waiting > 4 do
		table.remove(waiting)
	end
	return { waiting, onPad }, { Boarding.roster(waiting, onPad) }
end)
rows("boardTick", 100, function()
	local left = if coin(0.3) then nil else r(0, 15)
	local count, dt = int(0, 4), r(0.01, 1)
	return { orNil(left), count, dt, 15, 5 }, { orNil(Boarding.tick(left, count, dt, 15, 5)), Boarding.sign(count, left) }
end)

local ids = {}
for id in Chips.LOOK do
	table.insert(ids, id)
end
for id in Chips.SOUND do
	table.insert(ids, id)
end
table.sort(ids)
rows("chip", 1500, function()
	local function state()
		if coin(0.2) then
			return nil
		end
		return { have = int(0, 5) / pick({ 1, 1, 2 }), need = pick({ 1, 3, 5, 12, 1.2 }), ends = if coin() then 0 else r(3, 9) }
	end
	local function flat(s)
		return if s then { s.have, s.need, s.ends } else "nil"
	end
	local id, before, after = pick(ids), state(), state()
	local on, share, text = Chips.show(after, 5)
	local heard, speed = Chips.heard(id, before, after, 5)
	return { id, flat(before), flat(after), 5 }, { on, share, text, heard, speed }
end)

rows("mode", 200, function()
	local def = pick(Classes.ROSTER)
	local slot, delta = int(1, 4), int(-3, 3)
	local current = pick({ "Phagocyte", "Cytokine", "Repair", "Burst", "Antibody", "Perforin" })
	return { def.id, slot, current, delta },
		{ orNil(Classes.getModeBySlot(def.id, slot)), Classes.cycleMode(def.id, current, delta), Classes.isValidMode(def.id, current) }
end)
rows("cards", 1000, function(i)
	local def = pick(Classes.ROSTER)
	local list, set = {}, {}
	for _, card in Adaptations.getForClass(def.id) do
		if coin(i % 10 / 10) then
			table.insert(list, card.id)
			set[card.id] = true
		end
	end
	local solo, mutations = coin(), coin()
	local names = {}
	for _, card in Adaptations.pickThree(set, dice(i), def.id, solo, mutations) do
		table.insert(names, card.id)
	end
	return { i, def.id, list, solo, mutations }, { names }
end)
rows("objective", 200, function()
	local list, set = {}, {}
	for _, def in Objectives.LIST do
		if coin(0.6) then
			table.insert(list, def.id)
			set[def.id] = true
		end
	end
	local roll = pick({ 0, 1, rnd(), rnd() })
	local def = Objectives.choose(set, roll)
	return { list, roll }, { if def then def.id else "nil" }
end)
ask("level", 300, Progression.levelOf, function(i)
	return { if i % 3 == 0 then pick({ 0, 150, 400, 800, 1400, 2200, 3200, 4500, 6100, 8100, 99999 }) else r(0, 9000) }
end)
rows("climb", 40, function(i)
	local classId, level = Classes.ROSTER[(i - 1) % 4 + 1].id, math.ceil(i / 4)
	local b = Progression.bonus(classId, level)
	local kind, text = Progression.describe(classId, level)
	return { classId, level }, { b.fire, b.move, b.reload, Progression.rerolls(level), kind, text }
end)
rows("canPick", 1500, function()
	local track = Progression.TRACKS[pick(Classes.ROSTER).id]
	local id = if coin(0.15) then "" else pick(track.choices[pick(Progression.CHOICE_LEVELS)]).id
	local classId, level = pick({ "Macrophage", "Neutrophil", "BCell", "NKT", "Nobody" }), pick({ 3, 5, 9, 10, 4 })
	local dna = pick({ 0, 400, 1400, 6100, 8100, 9000 })
	return { classId, level, dna, id }, { Progression.canPick(classId, level, dna, id) }
end)
rows("bed", 12, function(i)
	local stage, bed = pick({ "heart", "lungs", "liver" }), ({ "easy", "medium", "hard", "nonsense" })[(i - 1) % 4 + 1]
	local level = Difficulty.of(stage, bed)
	return { stage, bed }, { level.id, level.count, level.health, level.harm, level.speed, level.regain, level.dna }
end)
rows("patient", 600, function(i)
	local next = dice(i)
	local stage, severity = pick(ORGANS), int(1, 3)
	local p = Patients.admit(stage, severity, function(a, b)
		return a + math.floor(next() * (b - a + 1))
	end)
	return { i, stage, severity }, { p.name, p.age, p.bpm, p.illnesses }
end)
ask("vitals", 60, Patients.vitals, function(i)
	return { pick({ r(-0.1, 1.1), 0.22, 0.4, 0.65, i / 60 }) }
end)

-- Matches played with random moves. Each move is a list, its answer the whole state afterwards.
rows("match", 24, function(n)
	local squad = int(1, 4)
	local st = WaveState.new(squad)
	local players = {}
	for id = 1, squad do
		players[id] = id
	end
	local moves, states = {}, {}
	local function does(name, a, b)
		local answer: any = "nil"
		if name == "stage" then
			WaveState.setStage(st, a, b)
		elseif name == "test" then
			WaveState.enterTesting(st)
		elseif name == "next" then
			answer = WaveState.startNextWave(st, a)
		elseif name == "pop" then
			for _ = 1, a do
				answer = orNil(WaveState.popSpawn(st))
			end
		elseif name == "split" then
			WaveState.onEnemySplit(st, a)
		elseif name == "remove" then
			for _ = 1, a do
				WaveState.onEnemyRemoved(st, players)
			end
		elseif name == "damage" then
			WaveState.damageOrgan(st, a, b)
		elseif name == "heal" then
			WaveState.healOrgan(st, a)
		elseif name == "objective" then
			WaveState.endObjective(st, a, players)
		elseif name == "pick" then
			answer = WaveState.recordPick(st, a)
		elseif name == "tick" then
			answer = WaveState.tickAdaptation(st, a)
		end
		table.insert(moves, { name, orNil(a), orNil(b) })
		local picks = 0
		for _ in st.pendingPicks do
			picks += 1
		end
		table.insert(states, {
			answer, st.phase, st.stageId, st.waveIndex, st.totalWaves, st.organHp, st.organMaxHp, st.squadSize,
			#st.remainingSpawns, orNil(st.remainingSpawns[1]), st.spawnInterval, st.maxAlive, st.activeEnemies, picks,
			st.adaptationTimer, orNil(st.lastOrganAttackerId), orNil(st.objective),
			if name == "next" then table.concat(st.remainingSpawns, " ") else "",
		})
	end
	does("stage", pick(ORGANS), pick({ "easy", "medium", "hard" }))
	if n % 10 == 0 then
		does("test")
		does("damage", 50, "EColi")
	end
	for _ = 1, 16 do
		does("next", int(1, squad))
		does("pop", int(1, 70))
		does("damage", r(0, if n % 4 == 0 then 90 else 12), pick({ "EColi", "Salmonella", "" }))
		does("remove", int(1, 9))
		if coin(0.3) then
			does("split", 2)
		end
		if coin(0.4) then
			does("objective", coin(0.7))
		end
		does("heal", r(0, 9))
		for _ = 1, 5 do
			does("pop", 60)
			does("remove", 60)
		end
		does("objective", coin(0.7))
		does("tick", 3)
		for id = 1, squad do
			if coin(0.8) then
				does("pick", id)
			end
		end
		does("tick", 30)
		if coin(0.1) then
			does("damage", -5, "Salmonella")
			does("heal", -5)
		end
		if n % 6 == 0 and coin(0.3) then
			does(pick({ "test", "stage" }), pick(ORGANS), "medium")
		end
	end
	return { squad, moves }, states
end)
-- Every organ, bed and squad, wave by wave.
rows("lineUps", 36, function(i)
	local stage, bed = ORGANS[(i - 1) % 3 + 1], ({ "easy", "medium", "hard" })[math.floor((i - 1) / 3) % 3 + 1]
	local squad = math.ceil(i / 9)
	local st = WaveState.new(squad)
	WaveState.setStage(st, stage, bed)
	local waves = {}
	while WaveState.startNextWave(st, squad) do
		local count = {}
		for _, id in st.remainingSpawns do
			count[id] = (count[id] or 0) + 1
		end
		table.insert(waves, { st.maxAlive, st.spawnInterval, count })
	end
	return { stage, bed, squad }, waves
end)
save("calls", calls)
print("golden results written to " .. out)
