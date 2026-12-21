class_name TestEndgameBossAI
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for BOSS-ENDGAME-AI: vanilla 1.4.8.5 endgame boss AI.
# 1. Assets + Lunatic Cultist Classic/Expert/Master stats.
# 2. Empress of Light (NPC 636, AI_120): exact classic/Expert phase-1/2 attack cycles,
#    Prismatic Bolts 20-bolt classic cadence, Sun Dance 3 waves x 6 rays, Death Aurora 40
#    fixed damage (not scaled by Expert or daytime enrage).
# 3. Duke Fishron (NPC 370, AI_069): hover/dash durations and ai[3] counters, 20-bubble
#    spit, 30-bubble vortex, phase transition only after hover with 180-tick immunity,
#    phase-2 stats, Classic never final enrage, Expert state 4->5->9->10, 25-tick 27-speed
#    final dash and 1/4/8 teleport pattern.
# 4. Lunatic Cultist (NPC 439, AI_084): phase-1/phase-2 ai[3] cycle tables (orbit /
#    Fireball 467 / IceMist 464 / Lightning 465 / AncientLight 522 / CloneRitual), exact
#    classic volley/event counts and phase-2 defense 65%.
# 5. Cultist natural CloneRitual: 2 clones (3 candidates) in ring at tick 30, invulnerable
#    before tick 120, ritual sigil, Phantasm Dragon at tick 330, completion at 420,
#    interrupts by real hit / clone hit and 120-tick state 6 cooldown.
# 6. Celestial Pillars (NPC 517/422/507/493, aiStyle 94): 100-point shield aura, immunity
#    and break visuals, faction kill depletion, periodic enemy spawns, 200 HP/s regen
#    beyond 2000 px.
# 7. Moon Lord (NPC 396/397/398/400): attack cycle tables, fixed single-shot 462 events
#    (3 per state), hand 7 eyes + 6 spheres + 6 redirects, True Eye 3 bolts + 6 spheres +
#    dash/redirect + 180-tick charge 50-damage deathray, core immunity until Head+Hands down
#    and 600-tick core death sequence start.

func _spawn_world(minutes: float = 30.0, difficulty: String = "Classic") -> Array:
	Engine.time_scale = 1.0
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	world.SetWorldDifficulty(difficulty)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(minutes)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _clear_boss_stuff() -> void:
	Engine.time_scale = 1.0
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "phantasmal_deathray",
			"cultist_ritual", "lunar_enemy", "summon_minion", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame


func _clear_hazards() -> void:
	for group in ["boss_projectile", "phantasmal_deathray"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _parts_of(kind: String) -> Array:
	var result := []
	for part in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and not part.is_queued_for_deletion() and str(part.PartKind) == kind:
			result.append(part)
	return result


func _only_tick_part(target: Node) -> void:
	for part in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(part):
			part.set_physics_process(false)
	if target != null and is_instance_valid(target):
		target.set_physics_process(true)


func _spawn_boss(world: Node, player: CharacterBody3D, type_id: String, offset: Vector3 = Vector3(0, 5, -12)) -> Node:
	var boss = world.SpawnManager.SpawnBossAt(type_id, player.global_position + offset)
	await get_tree().physics_frame
	await get_tree().physics_frame
	return boss


func _find_hazard(sprite_name: String, kind: String = "") -> Node:
	for hazard in get_tree().get_nodes_in_group("boss_projectile"):
		if not is_instance_valid(hazard) or hazard.is_queued_for_deletion():
			continue
		if str(hazard.get("SpriteName")) != sprite_name:
			continue
		if not kind.is_empty() and str(hazard.get("Kind")) != kind:
			continue
		return hazard
	return null


func test_endgame_assets_and_cultist_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	for asset in ["Projectile_464", "Projectile_465", "Projectile_467", "Projectile_468",
			"NPC_522", "NPC_523", "NPC_521", "NPC_439", "NPC_440", "NPC_454",
			"NPC_517", "NPC_422", "NPC_507", "NPC_493", "NPC_396", "NPC_397", "NPC_398", "NPC_400"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % asset)).override_failure_message(
			"Missing endgame boss asset " + asset).is_true()

	# Lunatic Cultist (NPC 439): 32000 HP / 42 defense / 50 contact; Expert x2*0.75,
	# Master x3*0.75*0.85, no defense tweak.
	var classic = await _spawn_boss(world, player, "LunaticCultist")
	assert_object(classic).is_not_null()
	if classic != null:
		classic.set_physics_process(false)
		assert_str(classic.TypeId).is_equal("LunaticCultist")
		assert_int(classic.Health.MaxHealth).is_equal(32000)
		assert_int(classic.Health.Defense).is_equal(42)
		assert_int(classic.ContactDamage).is_equal(50)
		assert_object(classic.MainSprite).is_not_null()
	await _clear_boss_stuff()

	world.SetWorldDifficulty("Expert")
	var expert = await _spawn_boss(world, player, "LunaticCultist")
	assert_object(expert).is_not_null()
	if expert != null:
		expert.set_physics_process(false)
		assert_int(expert.Health.MaxHealth).is_equal(48000)
		assert_int(expert.Health.Defense).is_equal(42)
		assert_int(expert.ContactDamage).is_equal(75)
	await _clear_boss_stuff()

	world.SetWorldDifficulty("Master")
	var master = await _spawn_boss(world, player, "LunaticCultist")
	assert_object(master).is_not_null()
	if master != null:
		master.set_physics_process(false)
		assert_int(master.Health.MaxHealth).is_equal(61200)
		assert_int(master.Health.Defense).is_equal(42)
		assert_int(master.ContactDamage).is_equal(112)
	world.SetWorldDifficulty("Classic")
	await Helper.dispose_world(self, world)


func test_empress_attack_cycles_classic_and_expert() -> void:
	var holder: Array = await _spawn_world(30.0, "Classic")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var boss = await _spawn_boss(world, player, "EmpressOfLight", Vector3(0, 6, -13))
	assert_object(boss).is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return

	# Phase 1 Classic (10-step cycle, ai[2] increments each dash completion). State 8 is
	# flipped to 9 when the player is on the boss's right side, so normalize 9->8.
	Engine.time_scale = 4.0
	var observed_p1 := []
	for _step in range(10):
		boss.ForceEmpressAttack("Dash")
		var selected := -1
		for _i in range(60):
			await get_tree().physics_frame
			if int(boss.EmpressState) != 1:
				selected = int(boss.EmpressState)
				break
		if selected == 9:
			selected = 8
		observed_p1.append(selected)
	assert_array(observed_p1).override_failure_message(
		"Classic Empress phase-1 pattern mismatch: %s" % str(observed_p1)).is_equal(
		[2, 8, 6, 8, 5, 2, 8, 4, 8, 5])

	# Phase 2 Expert cycle (10 entries including LanceSpiral 11) and defense 50*1.2=60.
	world.SetWorldDifficulty("Expert")
	boss.ForceEmpressPhase2(false)
	assert_int(boss.Health.Defense).is_equal(60)
	var observed_p2 := []
	for _step in range(10):
		boss.ForceEmpressAttack("Dash")
		var selected := -1
		for _i in range(60):
			await get_tree().physics_frame
			if int(boss.EmpressState) != 1:
				selected = int(boss.EmpressState)
				break
		if selected == 9:
			selected = 8
		observed_p2.append(selected)
	assert_array(observed_p2).override_failure_message(
		"Expert Empress phase-2 pattern mismatch: %s" % str(observed_p2)).is_equal(
		[7, 2, 8, 11, 5, 2, 6, 4, 8, 12])
	Engine.time_scale = 1.0
	await Helper.dispose_world(self, world)


func test_empress_prismatic_bolts_sun_dance_and_fixed_aurora() -> void:
	var holder: Array = await _spawn_world(30.0, "Classic")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var boss = await _spawn_boss(world, player, "EmpressOfLight", Vector3(0, 6, -13))
	assert_object(boss).is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return

	Engine.time_scale = 4.0
	# Prismatic Bolts (state 2): Classic phase 1 fires 20 Projectile_873 bolts (every 3 ticks).
	var bolts_before := int(boss.EmpressBoltsSpawned)
	boss.ForceEmpressAttack("PrismaticBolts")
	var saw_bolt := false
	for _i in range(120):
		await get_tree().physics_frame
		var bolt = _find_hazard("Projectile_873", "Bolt")
		if bolt != null and not saw_bolt:
			saw_bolt = true
			assert_int(int(bolt.Damage)).is_equal(45)
		if int(boss.EmpressState) != 2:
			break
	assert_bool(saw_bolt).override_failure_message(
		"Prismatic Bolts did not spawn a Projectile_873 bolt").is_true()
	assert_int(int(boss.EmpressBoltsSpawned) - bolts_before).override_failure_message(
		"Classic phase-1 Prismatic Bolts should fire 20 bolts").is_equal(20)

	# Sun Dance (state 6): 3 waves (ticks 0/60/120) x 6 rays Classic = 18 rays.
	var rays_before := int(boss.EmpressRaysSpawned)
	boss.ForceEmpressAttack("SunDance")
	for _i in range(160):
		await get_tree().physics_frame
		if int(boss.EmpressState) != 6:
			break
	assert_int(int(boss.EmpressRaysSpawned) - rays_before).override_failure_message(
		"Classic phase-1 Sun Dance should spawn 3 waves x 6 rays").is_equal(18)

	# Death Aurora (Projectile 874): vanilla num5 = 40 fixed, never Expert-scaled or 9999.
	await _clear_hazards()
	world.SetWorldDifficulty("Expert")
	boss.ForceEmpressAttack("DeathAurora")
	for _i in range(12):
		await get_tree().physics_frame
		if _find_hazard("Projectile_874", "Aurora") != null:
			break
	var aurora = _find_hazard("Projectile_874", "Aurora")
	assert_object(aurora).override_failure_message(
		"Expert Death Aurora did not spawn Projectile_874").is_not_null()
	if aurora != null:
		assert_int(int(aurora.Damage)).override_failure_message(
			"Death Aurora damage is fixed 40 in vanilla AI_120").is_equal(40)

	await _clear_hazards()
	world.DayCycleNode.SetMinutes(600.0) # daytime so the enraged Empress does not despawn
	boss.ForceEmpressPhase2(true)
	assert_bool(boss.EmpressEnraged).is_true()
	boss.ForceEmpressAttack("DeathAurora")
	for _i in range(12):
		await get_tree().physics_frame
		if _find_hazard("Projectile_874", "Aurora") != null:
			break
	aurora = _find_hazard("Projectile_874", "Aurora")
	assert_object(aurora).is_not_null()
	if aurora != null:
		assert_int(int(aurora.Damage)).override_failure_message(
			"Day-enraged Death Aurora stays at 40 (not 9999 in vanilla AI_120)").is_equal(40)
	assert_int(boss.ContactDamage).override_failure_message(
		"Day-enraged Empress contact damage should remain 9999").is_equal(9999)

	Engine.time_scale = 1.0
	await Helper.dispose_world(self, world)


func test_duke_three_phase_vanilla_timing_and_patterns() -> void:
	var holder: Array = await _spawn_world(30.0, "Classic")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var boss = await _spawn_boss(world, player, "DukeFishron", Vector3(0, 6, -14))
	assert_object(boss).is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return

	# Vanilla initial hover 30 ticks Classic, then 30-tick state 1 dash; ai[3] += 2.
	Engine.time_scale = 4.0
	var saw_dash := false
	for _i in range(90):
		await get_tree().physics_frame
		if int(boss.DukeFishronState) == 1:
			saw_dash = true
			assert_str(boss.LastDukeAttack).is_equal("Dash")
			assert_int(boss.DukeDashDurationTicks).override_failure_message(
				"Classic state-1 dash should last 30 ticks").is_equal(30)
			break
	assert_bool(saw_dash).override_failure_message(
		"Duke Fishron did not naturally leave its 30-tick initial hover into Dash").is_true()
	for _i in range(80):
		await get_tree().physics_frame
		if int(boss.DukeFishronState) != 1:
			break
	assert_int(boss.DukeFishronAttackCounter).override_failure_message(
		"Completing a Classic state-1 dash should add 2 to ai[3]").is_equal(2)

	# BubbleSpit (state 2): 80 ticks, one NPC_371 every 4 ticks = 20 bubbles, damage 100.
	var bubbles_before := int(boss.DukeBubblesSpawned)
	boss.ForceDukeFishronAttack("BubbleSpit")
	var saw_bubble := false
	for _i in range(80):
		await get_tree().physics_frame
		var bubble = _find_hazard("NPC_371")
		if bubble != null and not saw_bubble:
			saw_bubble = true
			assert_int(int(bubble.Damage)).is_equal(100)
		if int(boss.DukeFishronState) != 2:
			break
	assert_bool(saw_bubble).override_failure_message(
		"BubbleSpit did not spawn NPC_371 bubbles").is_true()
	assert_int(int(boss.DukeBubblesSpawned) - bubbles_before).override_failure_message(
		"Classic BubbleSpit should emit 20 bubbles over 80 ticks").is_equal(20)
	assert_int(boss.DukeFishronState).is_equal(0)

	# BubbleVortex (state 7): 120 ticks, 30 bubbles while orbiting; then state 5.
	var vortex_bubbles := int(boss.DukeBubblesSpawned)
	boss.ForceDukeFishronAttack("BubbleVortex")
	for _i in range(100):
		await get_tree().physics_frame
		if int(boss.DukeFishronState) != 7:
			break
	assert_int(int(boss.DukeBubblesSpawned) - vortex_bubbles).override_failure_message(
		"Classic BubbleVortex should emit 30 spiralling bubbles over 120 ticks").is_equal(30)
	assert_int(boss.DukeFishronState).is_equal(5)

	# Sharknado (state 3): 2 Projectile_385 at tick 60; Cthulhunado (state 8): 1 at tick 60.
	var tornados_before := int(boss.DukeTornadoesSpawned)
	boss.ForceDukeFishronAttack("Sharknado")
	for _i in range(80):
		await get_tree().physics_frame
		if int(boss.DukeFishronState) != 3:
			break
	assert_int(int(boss.DukeTornadoesSpawned) - tornados_before).is_equal(2)
	tornados_before = int(boss.DukeTornadoesSpawned)
	boss.ForceDukeFishronAttack("Cthulhunado")
	for _i in range(80):
		await get_tree().physics_frame
		if int(boss.DukeFishronState) != 8:
			break
	assert_int(int(boss.DukeTornadoesSpawned) - tornados_before).is_equal(1)
	assert_int(boss.DukeFishronState).is_equal(5)
	await _clear_boss_stuff()

	# Classic phase transition only starts when the hover finishes (<=50% HP), state 4 is
	# invulnerable for 180 ticks; state 5 has 80% defense = 40 and 1.2x damage = 120.
	boss = await _spawn_boss(world, player, "DukeFishron", Vector3(0, 6, -14))
	boss.Health.CurrentHealth = int(boss.Health.MaxHealth * 0.45)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(boss.DukeFishronState).override_failure_message(
		"Phase transition must wait for the active hover to finish").is_equal(0)
	assert_bool(boss.DamageImmune).is_false()
	Engine.time_scale = 4.0
	var saw_transition := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(boss.DukeFishronState) == 4:
			saw_transition = true
			break
	assert_bool(saw_transition).override_failure_message(
		"Classic Duke did not enter state 4 after hover completion").is_true()
	assert_bool(boss.DamageImmune).override_failure_message(
		"State 4 PhaseTransition must be invulnerable (dontTakeDamage)").is_true()
	assert_str(boss.LastDukeAttack).is_equal("PhaseTransition")
	var during_transition_hp := int(boss.Health.CurrentHealth)
	boss.TakeDamage(500, Vector3.ZERO, 0.0, 0)
	assert_int(int(boss.Health.CurrentHealth)).is_equal(during_transition_hp)
	var saw_state5 := false
	for _i in range(160):
		await get_tree().physics_frame
		if int(boss.DukeFishronState) == 5:
			saw_state5 = true
			break
	assert_bool(saw_state5).override_failure_message(
		"Classic Duke did not finish the 180-tick transition into state 5").is_true()
	assert_bool(boss.DamageImmune).is_false()
	assert_int(boss.CurrentPhaseIndex).is_equal(1)
	assert_int(boss.Health.Defense).is_equal(40)
	assert_int(boss.ContactDamage).is_equal(120)

	# Phase 2 classic dash (state 6) lasts 30 ticks; Classic has no final enrage, even at
	# <=15% HP state 5 always selects the next state 6 dash rather than state 9/10.
	for _i in range(100):
		await get_tree().physics_frame
		if int(boss.DukeFishronState) == 6:
			break
	assert_int(boss.DukeFishronState).is_equal(6)
	assert_int(boss.DukeDashDurationTicks).is_equal(30)
	boss.Health.CurrentHealth = int(boss.Health.MaxHealth * 0.05)
	for _i in range(120):
		await get_tree().physics_frame
		if int(boss.DukeFishronState) == 5:
			break
	assert_int(boss.DukeFishronState).is_equal(5)
	var next_from_hover := -1
	for _i in range(80):
		await get_tree().physics_frame
		if int(boss.DukeFishronState) != 5:
			next_from_hover = int(boss.DukeFishronState)
			break
	assert_int(next_from_hover).override_failure_message(
		"Classic Duke must never enter the Expert-only final enrage").is_equal(6)
	assert_bool(boss.DukeFishronFinalPhase).is_false()
	await _clear_boss_stuff()

	# Expert final phase: 10% HP -> 4 -> 5 -> 9 -> 10; states 4/9/12 are invulnerable,
	# state 10 has defense 0 and contact damage 140 * 1.2 * 1.1 = 185.
	world.SetWorldDifficulty("Expert")
	boss = await _spawn_boss(world, player, "DukeFishron", Vector3(0, 6, -14))
	assert_int(boss.Health.MaxHealth).is_equal(78000)
	assert_int(boss.ContactDamage).is_equal(140)
	boss.Health.CurrentHealth = int(boss.Health.MaxHealth * 0.10)
	Engine.time_scale = 4.0
	var saw4 := false
	var saw9 := false
	var saw10 := false
	for _i in range(260):
		await get_tree().physics_frame
		var state := int(boss.DukeFishronState)
		if state == 4:
			saw4 = true
			assert_bool(boss.DamageImmune).is_true()
		elif state == 9:
			saw9 = true
			assert_bool(boss.DamageImmune).is_true()
		elif state == 10:
			saw10 = true
			break
	assert_bool(saw4 and saw9 and saw10).override_failure_message(
		"Expert Duke did not traverse state 4 -> 5 -> 9 -> 10").is_true()
	assert_bool(boss.DukeFishronFinalPhase).is_true()
	assert_int(boss.CurrentPhaseIndex).is_equal(2)
	assert_int(boss.Health.Defense).is_equal(0)
	assert_int(boss.ContactDamage).override_failure_message(
		"Expert final contact damage should be 185").is_equal(185)
	assert_bool(boss.DamageImmune).is_false()

	# Final hover 30 -> state 11 (25 ticks, 27 speed) -> counter 1 -> hover 30 ->
	# slot 1 teleports to state 12 (15 ticks) -> state 10.
	var saw11 := false
	for _i in range(80):
		await get_tree().physics_frame
		if int(boss.DukeFishronState) == 11:
			saw11 = true
			assert_int(boss.DukeDashDurationTicks).override_failure_message(
				"Final state-11 dash should last 25 ticks").is_equal(25)
			break
	assert_bool(saw11).override_failure_message(
		"Expert final hover did not start state 11 dash").is_true()
	var saw_teleport := false
	for _i in range(160):
		await get_tree().physics_frame
		if int(boss.DukeFishronState) == 12:
			saw_teleport = true
			assert_bool(boss.DamageImmune).override_failure_message(
				"State 12 teleport must be invulnerable").is_true()
			assert_str(boss.LastDukeAttack).is_equal("Teleport")
			break
	assert_bool(saw_teleport).override_failure_message(
		"Expert final ai[3] slot 1 did not select state 12 teleport").is_true()

	Engine.time_scale = 1.0
	await _clear_boss_stuff()
	world.SetWorldDifficulty("Classic")
	await Helper.dispose_world(self, world)


func test_cultist_natural_cycle_elemental_patterns() -> void:
	var holder: Array = await _spawn_world(30.0, "Classic")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var boss = await _spawn_boss(world, player, "LunaticCultist", Vector3(0, 4, -11))
	assert_object(boss).is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	Engine.time_scale = 1.0

	# Vanilla phase-1 ai[3] cycle: 0:Orbit 1:Fireball 2:Orbit 3:IceMist 4:Orbit
	# 5:Lightning 6:Orbit 7:Fireball 8:Orbit 9:IceMist 10:Orbit 11:CloneRitual.
	var p1_states := [1, 3, 1, 2, 1, 4, 1, 3, 1, 2, 1, 5]
	var p1_names := ["", "Fireball", "", "IceMist", "", "Lightning", "", "Fireball", "", "IceMist", "", "CloneRitual"]
	for step in p1_states.size():
		boss.ForceCultistCycleStepForTest(step)
		await get_tree().physics_frame
		await get_tree().process_frame
		assert_int(boss.CultistAiState).override_failure_message(
			"Phase-1 Cultist cycle step %d state mismatch" % step).is_equal(p1_states[step])
		if not str(p1_names[step]).is_empty():
			assert_str(boss.LastCultistAttack).is_equal(p1_names[step])

	# Phase 2 defense is 65% of 42 = 27 and uses the 14-step cycle:
	# 0:Orbit 1:Fireball 2:Orbit 3:AncientLight 4:Orbit 5:Lightning 6:Orbit 7:AncientLight
	# 8:Orbit 9:IceMist 10:Orbit 11:Lightning 12:Orbit 13:CloneRitual.
	boss.Health.CurrentHealth = int(boss.Health.MaxHealth * 0.45)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(boss.CurrentPhaseIndex).is_equal(1)
	assert_int(boss.Health.Defense).override_failure_message(
		"Phase-2 Cultist defense should be 42 * 0.65 = 27").is_equal(27)
	var p2_states := [1, 3, 1, 7, 1, 4, 1, 7, 1, 2, 1, 4, 1, 5]
	var p2_names := ["", "Fireball", "", "AncientLight", "", "Lightning", "", "AncientLight",
		"", "IceMist", "", "Lightning", "", "CloneRitual"]
	for step in p2_states.size():
		boss.ForceCultistCycleStepForTest(step)
		await get_tree().physics_frame
		await get_tree().process_frame
		assert_int(boss.CultistAiState).override_failure_message(
			"Phase-2 Cultist cycle step %d state mismatch" % step).is_equal(p2_states[step])
		if not str(p2_names[step]).is_empty():
			assert_str(boss.LastCultistAttack).is_equal(p2_names[step])
	await _clear_boss_stuff()

	# Classic phase-1 elemental event counts.
	boss = await _spawn_boss(world, player, "LunaticCultist", Vector3(0, 4, -11))
	Engine.time_scale = 4.0
	# Fireball (state 3): 4+18*3 = 58 ticks, volleys at 4/22/40 = 3 Projectile_467.
	var volleys_before := int(boss.CultistFireballVolleys)
	boss.ForceCultistCycleStepForTest(1)
	for _i in range(80):
		await get_tree().physics_frame
		if int(boss.CultistAiState) != 3:
			break
	assert_int(int(boss.CultistFireballVolleys) - volleys_before).override_failure_message(
		"Classic Cultist Fireball should fire 3 volleys over 58 ticks").is_equal(3)
	assert_str(boss.LastCultistAttack).is_equal("Fireball")
	await _clear_hazards()

	# IceMist (state 2): 4+120 ticks, one Projectile_464 volley at tick 4.
	var ice_before := int(boss.CultistIceMistVolleys)
	boss.ForceCultistCycleStepForTest(3)
	var saw_ice := false
	for _i in range(140):
		await get_tree().physics_frame
		if _find_hazard("Projectile_464") != null:
			saw_ice = true
		if int(boss.CultistAiState) != 2:
			break
	assert_bool(saw_ice).override_failure_message(
		"IceMist did not spawn authentic Projectile_464").is_true()
	assert_int(int(boss.CultistIceMistVolleys) - ice_before).is_equal(1)
	await _clear_hazards()

	# LightningOrb (state 4): 20+80 ticks, one Projectile_465 at tick 20 (damage 45).
	var orbs_before := int(boss.CultistLightningOrbs)
	boss.ForceCultistCycleStepForTest(5)
	var saw_orb := false
	for _i in range(120):
		await get_tree().physics_frame
		var orb = _find_hazard("Projectile_465")
		if orb != null and not saw_orb:
			saw_orb = true
			assert_int(int(orb.Damage)).is_equal(45)
		if int(boss.CultistAiState) != 4:
			break
	assert_bool(saw_orb).override_failure_message(
		"Lightning state did not spawn Projectile_465").is_true()
	assert_int(int(boss.CultistLightningOrbs) - orbs_before).is_equal(1)
	await _clear_hazards()

	# AncientLight (state 7, phase-2 cycle step 3): 4+20*2 = 44 ticks, 2 volleys x 5
	# NPC_522 Ancient Lights (120 classic contact damage).
	boss.Health.CurrentHealth = int(boss.Health.MaxHealth * 0.45)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var light_before := int(boss.CultistAncientLightSpawns)
	boss.ForceCultistCycleStepForTest(3)
	for _i in range(80):
		await get_tree().physics_frame
		if int(boss.CultistAiState) != 7:
			break
	assert_int(int(boss.CultistAncientLightSpawns) - light_before).override_failure_message(
		"Classic AncientLight should spawn 2 volleys x 5 NPC_522").is_equal(10)
	await _clear_hazards()

	# AncientDoom (state 8): 4+20*3 = 64 ticks, 3 volleys x (clones+1 capped at 3) = 3
	# NPC_523 with no clones alive; each deals 30 classic contact damage.
	var doom_before := int(boss.CultistAncientDoomSpawns)
	boss.ForceCultistActionForTest(6)
	var saw_doom := false
	for _i in range(90):
		await get_tree().physics_frame
		var doom = _find_hazard("NPC_523")
		if doom != null and not saw_doom:
			saw_doom = true
			assert_int(int(doom.Damage)).is_equal(30)
		if int(boss.CultistAiState) != 8:
			break
	assert_bool(saw_doom).override_failure_message(
		"AncientDoom state did not spawn NPC_523").is_true()
	assert_int(int(boss.CultistAncientDoomSpawns) - doom_before).override_failure_message(
		"Classic AncientDoom should spawn 3 volleys x 1 NPC_523").is_equal(3)

	Engine.time_scale = 1.0
	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)


func test_cultist_clone_ritual_dragon_and_interrupts() -> void:
	var holder: Array = await _spawn_world(30.0, "Classic")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var boss = await _spawn_boss(world, player, "LunaticCultist", Vector3(0, 4, -11))
	assert_object(boss).is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return

	# Natural ritual (vanilla state 5). Tick 0..30: no clones yet, invulnerable.
	boss.ForceCultistNaturalRitualForTest()
	assert_int(boss.CultistAiState).is_equal(5)
	assert_bool(boss.CultistNaturalRitualActive).is_true()
	assert_int(boss.CultistNaturalClonesAlive).is_equal(0)
	assert_bool(boss.CultistRitualEffectActive).is_false()
	Engine.time_scale = 4.0
	var spawned := false
	for _i in range(40):
		await get_tree().physics_frame
		if int(boss.CultistNaturalClonesAlive) >= 2:
			spawned = true
			break
	assert_bool(spawned).override_failure_message(
		"Natural CloneRitual did not spawn clones at tick 30").is_true()
	assert_int(boss.CultistNaturalClonesAlive).override_failure_message(
		"Vanilla first CloneRitual spawns 2 decoys (3 candidates total)").is_equal(2)
	assert_int(boss.CultistNaturalRitualClonesCreated).is_equal(2)
	assert_int(boss.CultistNaturalClonesTotal).is_equal(2)
	assert_bool(boss.CultistRitualEffectActive).override_failure_message(
		"Ritual sigil projectile 490 visual is missing").is_true()
	var sigils := get_tree().get_nodes_in_group("cultist_ritual")
	assert_int(sigils.size()).is_equal(1)
	# Boss and both clones are exactly R=5.0 m from the ritual centre in the XZ ring.
	var center: Vector3 = boss.global_position
	if sigils.size() == 1:
		center = (sigils[0] as Node3D).global_position
		center.y = boss.global_position.y
	var ring_radius := float(boss.CultistRitualRingRadius)
	var ring_points := [boss.global_position]
	for clone in _parts_of("CultistClone"):
		if bool(clone.NaturalClone):
			ring_points.append(clone.global_position)
	for p in ring_points:
		var horizontal := Vector2(p.x - center.x, p.z - center.z).length()
		assert_bool(absf(horizontal - ring_radius) < 0.25).override_failure_message(
			"Cultist ritual candidate not on R=5 ring: %.2f" % horizontal).is_true()
	assert_bool(ring_points.size() == 3).is_true()

	# Ticks 0..119: real Cultist and clones are invulnerable (dontTakeDamage).
	var hp_before := int(boss.Health.CurrentHealth)
	boss.TakeDamage(500, Vector3.ZERO, 0.0, 0)
	assert_int(int(boss.Health.CurrentHealth)).is_equal(hp_before)
	var natural_clone = null
	for clone in _parts_of("CultistClone"):
		if bool(clone.NaturalClone):
			natural_clone = clone
			break
	assert_object(natural_clone).is_not_null()
	if natural_clone != null:
		var clone_hp := int(natural_clone.Health.CurrentHealth)
		natural_clone.TakeDamage(50, Vector3.ZERO, 0.0, 0)
		assert_int(int(natural_clone.Health.CurrentHealth)).is_equal(clone_hp)

	# Tick 120: both real Cultist and decoys become vulnerable; tick 330 summons the
	# Phantasm Dragon; tick 420 ends the ritual with clones persisting invulnerable.
	for _i in range(80):
		await get_tree().physics_frame
		if int(boss.CultistNaturalRitualTicks) >= 124:
			break
	assert_bool(boss.CultistNaturalRitualActive).is_true()
	assert_bool(boss.DamageImmune).override_failure_message(
		"Real Cultist must become vulnerable at ritual tick 120").is_false()
	for clone in _parts_of("CultistClone"):
		if bool(clone.NaturalClone):
			assert_bool(clone.DamageImmune).is_false()
	var saw_dragon := false
	for _i in range(140):
		await get_tree().physics_frame
		if bool(boss.CultistNaturalDragonSpawned):
			saw_dragon = true
			break
	assert_bool(saw_dragon).override_failure_message(
		"Natural CloneRitual did not summon Phantasm Dragon at tick 330").is_true()
	assert_int(_parts_of("CultistDragon").size()).is_equal(1)
	assert_bool(boss.CultistNaturalRitualActive).is_true()
	var finished := false
	for _i in range(80):
		await get_tree().physics_frame
		if not bool(boss.CultistNaturalRitualActive):
			finished = true
			break
	assert_bool(finished).override_failure_message(
		"Natural CloneRitual did not complete at tick 420").is_true()
	assert_int(boss.CultistNaturalRitualCompletions).is_equal(1)
	assert_int(boss.CultistNaturalRitualInterrupts).is_equal(0)
	assert_int(boss.CultistCloneHitInterrupts).is_equal(0)
	assert_int(boss.CultistNaturalClonesAlive).is_equal(2)
	assert_bool(boss.CultistRitualEffectActive).is_false()
	assert_int(get_tree().get_nodes_in_group("cultist_ritual").size()).is_equal(0)
	assert_int(boss.CultistAiState).is_equal(0)
	assert_int(boss.CultistAiCycleStep).is_equal(0)
	assert_bool(boss.DamageImmune).is_false()
	for clone in _parts_of("CultistClone"):
		if bool(clone.NaturalClone):
			assert_bool(clone.DamageImmune).override_failure_message(
				"Clones persisting after the ritual should be invulnerable again").is_true()
	await _clear_boss_stuff()

	# Hitting the real Cultist during the vulnerable ritual window interrupts it, clears
	# the ritual clones and summons no dragon.
	boss = await _spawn_boss(world, player, "LunaticCultist", Vector3(0, 4, -11))
	Engine.time_scale = 4.0
	boss.ForceCultistNaturalRitualForTest()
	for _i in range(100):
		await get_tree().physics_frame
		if int(boss.CultistNaturalClonesAlive) >= 2 and int(boss.CultistNaturalRitualTicks) >= 124:
			break
	assert_bool(boss.DamageImmune).is_false()
	var before_hit_hp := int(boss.Health.CurrentHealth)
	boss.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().physics_frame
	assert_bool(boss.CultistNaturalRitualActive).is_false()
	assert_int(boss.CultistNaturalRitualInterrupts).is_equal(1)
	assert_int(boss.CultistNaturalClonesAlive).is_equal(0)
	assert_int(_parts_of("CultistDragon").size()).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("cultist_ritual").size()).is_equal(0)
	assert_int(int(boss.Health.CurrentHealth)).is_less(before_hit_hp)
	assert_int(boss.CultistAiState).is_equal(0)
	assert_int(boss.CultistAiCycleStep).is_equal(0)
	await _clear_boss_stuff()

	# Hitting a decoy during the vulnerable window kills only that decoy, keeps the
	# remaining one (invulnerable again) and puts the real Cultist into state 6 (120-tick
	# cooldown) — matching vanilla NPC 440's justHit branch.
	boss = await _spawn_boss(world, player, "LunaticCultist", Vector3(0, 4, -11))
	Engine.time_scale = 4.0
	boss.ForceCultistNaturalRitualForTest()
	for _i in range(100):
		await get_tree().physics_frame
		if int(boss.CultistNaturalClonesAlive) >= 2 and int(boss.CultistNaturalRitualTicks) >= 124:
			break
	var clone_to_hit = null
	for clone in _parts_of("CultistClone"):
		if bool(clone.NaturalClone):
			clone_to_hit = clone
			break
	assert_object(clone_to_hit).is_not_null()
	if clone_to_hit != null:
		Engine.time_scale = 1.0
		clone_to_hit.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
		await get_tree().physics_frame
		assert_bool(boss.CultistNaturalRitualActive).is_false()
		assert_int(boss.CultistCloneHitInterrupts).is_equal(1)
		assert_int(boss.CultistNaturalRitualInterrupts).is_equal(0)
		assert_int(boss.CultistNaturalClonesAlive).is_equal(1)
		assert_int(_parts_of("CultistDragon").size()).is_equal(0)
		assert_int(get_tree().get_nodes_in_group("cultist_ritual").size()).is_equal(0)
		assert_int(boss.CultistAiState).override_failure_message(
			"Hitting a decoy should put the real Cultist into state 6 cooldown").is_equal(6)
		for other in _parts_of("CultistClone"):
			if bool(other.NaturalClone):
				assert_bool(other.DamageImmune).is_true()
		Engine.time_scale = 4.0
		for _i in range(60):
			await get_tree().physics_frame
			if int(boss.CultistAiState) != 6:
				break
		assert_int(boss.CultistAiState).is_equal(0)
		assert_int(boss.CultistAiCycleStep).is_equal(0)

	Engine.time_scale = 1.0
	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)


func test_celestial_pillar_shield_visuals_and_regen() -> void:
	var holder: Array = await _spawn_world(30.0, "Classic")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	var offsets := {
		"SolarPillar": Vector3(0, 7, -10),
		"VortexPillar": Vector3(6, 7, -10),
		"NebulaPillar": Vector3(-6, 7, -10),
		"StardustPillar": Vector3(0, 7, -17),
	}
	var pillars := {}
	for type_id in offsets.keys():
		var pillar = await _spawn_boss(world, player, type_id, offsets[type_id])
		assert_object(pillar).override_failure_message("Failed to spawn " + type_id).is_not_null()
		if pillar == null:
			continue
		pillars[type_id] = pillar
		pillar.set_physics_process(true)
		await get_tree().physics_frame
		assert_int(pillar.Health.MaxHealth).is_equal(20000)
		assert_int(pillar.Health.Defense).is_equal(20)
		assert_int(pillar.ContactDamage).is_equal(0)
		assert_int(pillar.ShieldStrength).is_equal(100)
		assert_bool(pillar.ShieldActive).is_true()
		assert_bool(pillar.DamageImmune).is_true()
		assert_bool(pillar.PillarShieldVisualActive).override_failure_message(
			type_id + " shield bubble visual missing").is_true()
		var aura = pillar.get_node_or_null("PillarShieldAura")
		assert_object(aura).override_failure_message(type_id + " PillarShieldAura not found").is_not_null()
		if aura != null:
			assert_bool(aura.visible).is_true()
			var mat = aura.material_override
			assert_bool(mat is StandardMaterial3D).is_true()
		var hp_before := int(pillar.Health.CurrentHealth)
		pillar.TakeDamage(5000, Vector3.ZERO, 0.0, 0)
		assert_int(int(pillar.Health.CurrentHealth)).override_failure_message(
			type_id + " took damage through its 100-point shield").is_equal(hp_before)

	# One faction kill removes one shield point only; the pillar stays immune/shielded.
	var solar = pillars["SolarPillar"]
	var enemy = world.SpawnManager.SpawnLunarEnemy("SolarCorite", player.global_position + Vector3(2, 3, -7), "SolarPillar")
	assert_object(enemy).is_not_null()
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().physics_frame
	assert_int(solar.ShieldStrength).override_failure_message(
		"Killing a Solar faction enemy should reduce the shield by 1").is_equal(99)
	assert_bool(solar.DamageImmune).is_true()
	assert_bool(solar.ShieldActive).is_true()
	assert_bool(solar.PillarShieldVisualActive).is_true()
	await _clear_hazards()

	# Depleting the shield hides the aura, removes immunity and lets real damage through.
	solar.DepletePillarShield(98)
	await get_tree().physics_frame
	assert_int(solar.ShieldStrength).is_equal(1)
	assert_bool(solar.DamageImmune).is_true()
	assert_bool(solar.PillarShieldVisualActive).is_true()
	solar.DepletePillarShield(1)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(solar.ShieldStrength).is_equal(0)
	assert_bool(solar.ShieldActive).is_false()
	assert_bool(solar.DamageImmune).is_false()
	assert_bool(solar.PillarShieldVisualActive).override_failure_message(
		"Shattered pillar shield aura is still visible").is_false()
	var aura = solar.get_node_or_null("PillarShieldAura")
	if aura != null:
		assert_bool(aura.visible).is_false()
	assert_int(solar.PillarShieldBreakEvents).override_failure_message(
		"Shield break visual event should fire once").is_equal(1)
	var hp_after_break := int(solar.Health.CurrentHealth)
	solar.TakeDamage(500, Vector3.ZERO, 0.0, 0)
	assert_bool(int(solar.Health.CurrentHealth) < hp_after_break).override_failure_message(
		"Pillar did not take damage after its shield broke").is_true()

	# Periodic faction spawning around the Nebula pillar (within 55 m).
	var nebula = pillars["NebulaPillar"]
	var spawned_before := int(nebula.PillarEnemiesSpawned)
	Engine.time_scale = 4.0
	for _i in range(80):
		await get_tree().physics_frame
		if int(nebula.PillarEnemiesSpawned) > spawned_before:
			break
	assert_int(nebula.PillarEnemiesSpawned).override_failure_message(
		"Nebula Pillar did not periodically spawn faction enemies").is_greater(spawned_before)
	var found_enemy := false
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node) and str(node.PillarTypeId) == "NebulaPillar":
			found_enemy = true
			break
	assert_bool(found_enemy).is_true()

	# Vanilla aiStyle 94: beyond 2000 px (60 m) the pillar regenerates 200 life / second.
	nebula.DepletePillarShield(100)
	await get_tree().physics_frame
	nebula.Health.CurrentHealth = nebula.Health.MaxHealth - 1200
	player.global_position = nebula.global_position + Vector3(0, 0, -90)
	Engine.time_scale = 4.0
	for _i in range(80):
		await get_tree().physics_frame
		if int(nebula.PillarHealedTotal) >= 200:
			break
	assert_bool(int(nebula.PillarHealedTotal) >= 200).override_failure_message(
		"Pillar did not regenerate 200 HP/s while the player was >60 m away").is_true()
	assert_bool(int(nebula.Health.CurrentHealth) > nebula.Health.MaxHealth - 1200).is_true()

	Engine.time_scale = 1.0
	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)


func test_moon_lord_attack_table_counts_and_core_exposure() -> void:
	var holder: Array = await _spawn_world(30.0, "Classic")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ml = world.SpawnManager.SpawnBossNearPlayer("MoonLord")
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(ml).is_not_null()
	if ml == null:
		await Helper.dispose_world(self, world)
		return
	# Freeze the core body; each part is enabled individually so attack counts are isolated.
	ml.set_physics_process(false)
	var heads := _parts_of("MoonLordHead")
	var lefts := _parts_of("MoonLordHandLeft")
	var rights := _parts_of("MoonLordHandRight")
	assert_int(heads.size()).is_equal(1)
	assert_int(lefts.size()).is_equal(1)
	assert_int(rights.size()).is_equal(1)
	if heads.is_empty() or lefts.is_empty() or rights.is_empty():
		await Helper.dispose_world(self, world)
		return
	var head = heads[0]
	var left = lefts[0]
	var right = rights[0]

	# Head attack table: [3:180, 0:30, 2:435, 3:180, 1:375]. Slot 0 (state 3, 180
	# ticks) emits exactly 3 single Phantasmal Bolts (462, damage 30) at ticks 166/173/180.
	_only_tick_part(head)
	head.JumpToAttackSlot(0, 0.0)
	var head_bolts_before := int(head.SpriteBoltsFired)
	var saw_head_462 := false
	Engine.time_scale = 4.0
	for _i in range(90):
		await get_tree().physics_frame
		for p in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(p) and str(p.get("SpriteName")) == "Projectile_462" and int(p.get("SpriteFrames")) == 5 and int(p.get("Damage")) == 30:
				saw_head_462 = true
		if int(head.StateSlot) != 0:
			break
	assert_int(int(head.SpriteBoltsFired) - head_bolts_before).override_failure_message(
		"Head state 3 should emit one Projectile_462 per event (3 total, not a 3-bolt fan)").is_equal(3)
	assert_bool(saw_head_462).override_failure_message(
		"Head state 3 Projectile_462 bolts must use the 5-frame sprite and 30 damage").is_true()
	await _clear_hazards()
	head.set_physics_process(false)

	# Left hand table row [0:50, 1:70, 2:330, 0:60, 3:90]. Slot 1 (state 1, 70 ticks)
	# launches 7 Phantasmal Eyes (ticks 28..52); slot 2 (state 2, 330 ticks) spawns 6
	# hovering Phantasmal Spheres at ticks 30..180 and redirects all 6 at tick 292.
	_only_tick_part(left)
	left.JumpToAttackSlot(1, 0.0)
	var eyes_before := int(left.PhantasmalEyesFired)
	var spheres_before := int(left.SpheresSpawned)
	var redirects_before := int(left.SpheresRedirected)
	for _i in range(50):
		await get_tree().physics_frame
		if int(left.StateSlot) != 1:
			break
	assert_int(int(left.PhantasmalEyesFired) - eyes_before).override_failure_message(
		"Hand state 1 must launch 7 Phantasmal Eyes (28..52, stop before 56)").is_equal(7)
	assert_int(left.StateSlot).is_equal(2)
	for _i in range(180):
		await get_tree().physics_frame
		if int(left.StateSlot) != 2:
			break
	assert_int(int(left.SpheresSpawned) - spheres_before).override_failure_message(
		"Hand state 2 must spawn 6 Phantasmal Spheres (ticks 30..180)").is_equal(6)
	assert_int(int(left.SpheresRedirected) - redirects_before).override_failure_message(
		"All 6 live hand spheres must redirect at tick 292").is_equal(6)
	await _clear_hazards()
	left.set_physics_process(false)

	# True Eye table: slots [0,1,0,2,0,3,0,4,0,2]; state 1 (90) 3 single 462 bolts of
	# 35 damage; state 2 (135) 6 spheres + two dashes + redirect; state 4 (375) spawns
	# its 50-damage deathray exactly when the 180-tick charge completes.
	var eye = world.SpawnManager.SpawnMoonLordTrueEye(ml, player.global_position + Vector3(0, 10, -4), 0)
	await get_tree().physics_frame
	assert_object(eye).override_failure_message("True Eye spawn failed").is_not_null()
	if eye != null:
		_only_tick_part(eye)
		eye.JumpToAttackSlot(1, 0.0)
		var eye_bolts_before := int(eye.SpriteBoltsFired)
		for _i in range(70):
			await get_tree().physics_frame
			if int(eye.StateSlot) != 1:
				break
		assert_int(int(eye.SpriteBoltsFired) - eye_bolts_before).override_failure_message(
			"True Eye state 1 should fire three single Projectile_462 bolts").is_equal(3)
		var eye_bolt = _find_hazard("Projectile_462")
		if eye_bolt != null:
			assert_int(int(eye_bolt.Damage)).is_equal(35)
		await _clear_hazards()

		eye.JumpToAttackSlot(3, 0.0)
		var eye_spheres_before := int(eye.SpheresSpawned)
		var eye_redirects_before := int(eye.SpheresRedirected)
		var eye_dashes_before := int(eye.TrueEyeDashCount)
		for _i in range(110):
			await get_tree().physics_frame
			if int(eye.StateSlot) != 3:
				break
		assert_int(int(eye.SpheresSpawned) - eye_spheres_before).override_failure_message(
			"True Eye state 2 spawns 6 hovering Phantasmal Spheres").is_equal(6)
		assert_int(int(eye.SpheresRedirected) - eye_redirects_before).override_failure_message(
			"True Eye state 2 redirects all 6 spheres at tick 105").is_equal(6)
		assert_int(int(eye.TrueEyeDashCount) - eye_dashes_before).override_failure_message(
			"True Eye state 2 performs its upward dash and aimed dash").is_equal(2)
		await _clear_hazards()

		eye.JumpToAttackSlot(7, 179.0)
		var beams_before := int(eye.DeathraysSpawned)
		Engine.time_scale = 1.0
		await get_tree().physics_frame
		assert_int(int(eye.DeathraysSpawned) - beams_before).override_failure_message(
			"True Eye deathray must spawn at exactly 180 charge ticks").is_equal(1)
		var active_beams := get_tree().get_nodes_in_group("phantasmal_deathray")
		assert_int(active_beams.size()).is_greater_equal(1)
		if active_beams.size() >= 1:
			assert_int(int(active_beams[0].Damage)).is_equal(50)
		await get_tree().physics_frame
		assert_int(int(eye.DeathraysSpawned) - beams_before).is_equal(1)
		eye.set_physics_process(false)
	await _clear_boss_stuff()

	# Core exposure + 600-tick death sequence start: the Core is immune until Head and
	# both Hands have each hit 0 HP (each spawns one True Eye), then takes damage, and a
	# lethal hit starts the invulnerable 10 s cinematic.
	ml = world.SpawnManager.SpawnBossNearPlayer("MoonLord")
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(ml).is_not_null()
	if ml != null:
		ml.set_physics_process(false)
		for part in get_tree().get_nodes_in_group("boss_part"):
			if is_instance_valid(part):
				part.set_physics_process(false)
		assert_bool(ml.DamageImmune).override_failure_message(
			"Moon Lord core should begin shielded by its Head/Hands").is_true()
		var core_hp := int(ml.Health.CurrentHealth)
		ml.TakeDamage(2000, Vector3.ZERO, 0.0, 0)
		assert_int(int(ml.Health.CurrentHealth)).is_equal(core_hp)
		var parts_head := _parts_of("MoonLordHead")
		var parts_left := _parts_of("MoonLordHandLeft")
		var parts_right := _parts_of("MoonLordHandRight")
		parts_head[0].TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
		assert_int(_parts_of("MoonLordTrueEye").size()).is_equal(1)
		parts_left[0].TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
		assert_int(_parts_of("MoonLordTrueEye").size()).is_equal(2)
		assert_bool(ml.DamageImmune).is_true()
		parts_right[0].TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
		assert_int(_parts_of("MoonLordTrueEye").size()).is_equal(3)
		assert_bool(ml.DamageImmune).override_failure_message(
			"Moon Lord core should be exposed after Head + both Hands fall").is_false()
		assert_int(ml.CurrentPhaseIndex).is_equal(1)
		var exposed_hp := int(ml.Health.CurrentHealth)
		Engine.time_scale = 1.0
		ml.TakeDamage(500, Vector3.ZERO, 0.0, 0)
		assert_bool(int(ml.Health.CurrentHealth) < exposed_hp).is_true()
		# HealthComponent has 0.66s i-frames after the probing hit; wait them out before
		# the lethal core blow so the 600-tick death sequence is actually triggered.
		for _wait in range(45):
			await get_tree().physics_frame
		ml.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
		assert_bool(ml.MoonLordDeathStarted).override_failure_message(
			"Lethal core damage did not start the 600-tick Moon Lord death sequence").is_true()
		assert_bool(ml.DamageImmune).override_failure_message(
			"Core must be invulnerable while the death cinematic plays").is_true()
		var death_hp := int(ml.Health.CurrentHealth)
		ml.TakeDamage(99999, Vector3.ZERO, 0.0, 0)
		assert_int(int(ml.Health.CurrentHealth)).is_equal(death_hp)

	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)
