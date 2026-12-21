class_name TestMidHardmodeBossAI
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for BOSS-MECH-PLANTERA-GOLEM-AI: vanilla 1.4.8.5 mid-Hardmode AI:
# - Retinazer (NPC 125, aiStyle 30): EyeLaser 83 / DeathLaser 100, 600-tick dash cycle,
#   40% HP 200-tick spin transition, phase-2 defDamage x1.5 / defense +10.
# - Spazmatism (NPC 126, aiStyle 31): CursedFlame 96 / EyeFire 101, dash cycle, 40% HP
#   transition, phase-2 defDamage x1.5 / defense +18.
# - Skeletron Prime (NPC 127, arms 128-131 aiStyle 33-36): 4 independent arms, Cannon
#   BombSkeletronPrime 102, Laser DeathLaser 100, Saw/Vice dives, head 600/400 spin cycle
#   with x2 defense/damage, daytime 9999 enrage.
# - The Destroyer (NPC 134-136 aiStyle 37): 80 body + tail segments, 44*scale px spacing,
#   burrow charge / air arc, body DeathLaser 100 (22/18 damage), 1/25 Probe (NPC 139) on
#   body hits, Probe PinkLaser 84.
# - Plantera (NPC 262-264 aiStyle 51-53): 3 hooks, non-jungle defense x2 / damage x2,
#   36/50 phase 1 -> 10/70 phase 2, seeds 275/276/277, 8 tentacles + Expert hook tethers,
#   Spore NPC 265, bouncy ThornBall 277.
# - Golem (NPC 245-249 aiStyle 45-48): head-protected body, out-of-temple x2 speed,
#   300-tick jump cycle, Fireball 258 / EyeBeam 259, attached head free-fire at &lt;50%,
#   head death spawns invulnerable Free Head (dontTakeDamage), fist wind-up/launch/700 px return.
# - Queen Slime (NPC 657): Projectile_922 slam shockwave sprite parity.
# - Expert difficulty scaling across the mid-Hardmode roster.

const MID_PROJECTILE_ASSETS := [
	"Projectile_83", "Projectile_84", "Projectile_96", "Projectile_100", "Projectile_101",
	"Projectile_102", "Projectile_258", "Projectile_259", "Projectile_275",
	"Projectile_276", "Projectile_277", "Projectile_922",
]


func _spawn_world(minutes: float = 180.0, difficulty: String = "Classic") -> Array:
	var world := Helper.spawn_world(self)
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
	player.Health = 100000
	player.HealthMax = 100000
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
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "summon_minion",
			"dropped_item", "worm_segment", "plantera_spore"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _clear_projectiles() -> void:
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _parts_of(kind: String) -> Array:
	var result: Array = []
	for part in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and str(part.PartKind) == kind and not part.is_queued_for_deletion():
			result.append(part)
	return result


func _find_boss(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == type_id and not node.IsDead:
			return node
	return null


func _hazard_present(sprite_name: String, min_damage: int, max_damage: int = -1) -> bool:
	for hazard in get_tree().get_nodes_in_group("boss_projectile"):
		if not is_instance_valid(hazard) or hazard.is_queued_for_deletion():
			continue
		if str(hazard.get("SpriteName")) != sprite_name:
			continue
		var dmg := int(hazard.get("Damage"))
		if dmg >= min_damage and (max_damage < 0 or dmg <= max_damage):
			return true
	return false


func _hazard_damage_seen(sprite_name: String) -> int:
	for hazard in get_tree().get_nodes_in_group("boss_projectile"):
		if not is_instance_valid(hazard) or hazard.is_queued_for_deletion():
			continue
		if str(hazard.get("SpriteName")) == sprite_name:
			return int(hazard.get("Damage"))
	return -1


func _wait_for_hazard(sprite_name: String, max_frames: int, min_damage: int = 1,
		max_damage: int = -1, track_damage: bool = false) -> Array:
	var seen := false
	var seen_damage := -1
	for _i in range(max_frames):
		await get_tree().physics_frame
		for hazard in get_tree().get_nodes_in_group("boss_projectile"):
			if not is_instance_valid(hazard) or hazard.is_queued_for_deletion():
				continue
			if str(hazard.get("SpriteName")) != sprite_name:
				continue
			var dmg := int(hazard.get("Damage"))
			if dmg >= min_damage and (max_damage < 0 or dmg <= max_damage):
				seen = true
				if track_damage or seen_damage < 0:
					seen_damage = dmg
		if seen:
			break
	return [seen, seen_damage]


func test_assets_and_twins_vanilla_ai() -> void:
	for asset in MID_PROJECTILE_ASSETS:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % asset)).override_failure_message(
			"Missing mid-Hardmode projectile sprite " + asset).is_true()

	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	Engine.time_scale = 1.0
	var pc: Vector3 = player.global_position + Vector3(0.0, 0.75, 0.0)

	# ----- Retinazer -----
	var ret = world.SpawnManager.SpawnBossAt("Retinazer", pc + Vector3(0.0, 9.375, -9.375))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(ret).override_failure_message("Retinazer failed to spawn").is_not_null()
	if ret != null:
		assert_int(int(ret.Health.MaxHealth)).override_failure_message(
			"Retinazer Classic HP should be 20000").is_equal(20000)
		assert_int(int(ret.RetinazerAiState)).is_equal(0)
		Engine.time_scale = 4.0
		var laser_83 := await _wait_for_hazard("Projectile_83", 70, 20, 20, true)
		assert_bool(bool(laser_83[0])).override_failure_message(
			"Retinazer phase 1 did not fire EyeLaser 83 (20 damage)").is_true()
		assert_int(int(ret.RetinazerLasersFired)).is_greater_equal(1)

		ret.ForceRetinazerAttack("Dash")
		for _i in range(2):
			await get_tree().physics_frame
		assert_int(int(ret.RetinazerDashes)).override_failure_message(
			"Retinazer did not execute the forced 600-tick dash attack").is_equal(1)
		assert_int(int(ret.RetinazerSubState)).is_equal(2)
		ret.ForceRetinazerAttack("Hover")
		for _i in range(2):
			await get_tree().physics_frame

		# <40% HP begins the 200-tick spin transition (100 up + 100 down) then phase 2.
		ret.Health.CurrentHealth = int(ret.Health.MaxHealth * 0.35)
		for _i in range(2):
			await get_tree().physics_frame
		assert_int(int(ret.CurrentPhaseIndex)).override_failure_message(
			"Retinazer did not enter phase 2 below 40% HP").is_equal(1)
		assert_bool(bool(ret.RetinazerInTransition)).override_failure_message(
			"Retinazer did not enter the 200-tick spin transition").is_true()
		var ret_phase2 := false
		for _i in range(70):
			await get_tree().physics_frame
			if bool(ret.RetinazerPhase2Active):
				ret_phase2 = true
				break
		assert_bool(ret_phase2).override_failure_message(
			"Retinazer did not finish the spin transition into phase 2").is_true()
		await get_tree().physics_frame
		assert_int(int(ret.Health.Defense)).override_failure_message(
			"Retinazer phase 2 defense should be 10 + 10").is_equal(20)
		assert_int(int(ret.ContactDamage)).override_failure_message(
			"Retinazer phase 2 defDamage x1.5 should be 67").is_equal(67)

		await _clear_projectiles()
		var laser_100 := await _wait_for_hazard("Projectile_100", 50, 25, 25, true)
		assert_bool(bool(laser_100[0])).override_failure_message(
			"Retinazer phase 2 did not fire DeathLaser 100 (25 damage)").is_true()
		assert_int(int(ret.RetinazerLasersFired)).is_greater_equal(2)
	await _clear_boss_stuff()

	# ----- Spazmatism -----
	var spaz = world.SpawnManager.SpawnBossAt("Spazmatism", pc + Vector3(0.0, 0.0, -12.5))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(spaz).override_failure_message("Spazmatism failed to spawn").is_not_null()
	if spaz != null:
		assert_int(int(spaz.Health.MaxHealth)).override_failure_message(
			"Spazmatism Classic HP should be 23000").is_equal(23000)
		Engine.time_scale = 4.0
		var flame_96 := await _wait_for_hazard("Projectile_96", 60, 25, 25, true)
		assert_bool(bool(flame_96[0])).override_failure_message(
			"Spazmatism phase 1 did not fire CursedFlame 96 (25 damage)").is_true()
		assert_int(int(spaz.SpazmatismProjectilesFired)).is_greater_equal(1)

		spaz.ForceSpazmatismAttack("Dash")
		for _i in range(2):
			await get_tree().physics_frame
		assert_int(int(spaz.SpazmatismDashes)).override_failure_message(
			"Spazmatism did not execute the forced dash").is_equal(1)
		assert_int(int(spaz.SpazmatismSubState)).is_equal(2)
		spaz.ForceSpazmatismAttack("Hover")
		for _i in range(2):
			await get_tree().physics_frame

		spaz.Health.CurrentHealth = int(spaz.Health.MaxHealth * 0.35)
		for _i in range(2):
			await get_tree().physics_frame
		assert_int(int(spaz.CurrentPhaseIndex)).override_failure_message(
			"Spazmatism did not enter phase 2 below 40% HP").is_equal(1)
		assert_bool(bool(spaz.SpazmatismInTransition)).override_failure_message(
			"Spazmatism did not enter the 200-tick spin transition").is_true()
		var spaz_phase2 := false
		for _i in range(70):
			await get_tree().physics_frame
			if bool(spaz.SpazmatismPhase2Active):
				spaz_phase2 = true
				break
		assert_bool(spaz_phase2).override_failure_message(
			"Spazmatism did not finish transition into phase 2").is_true()
		await get_tree().physics_frame
		assert_int(int(spaz.Health.Defense)).override_failure_message(
			"Spazmatism phase 2 defense should be 10 + 18").is_equal(28)
		assert_int(int(spaz.ContactDamage)).override_failure_message(
			"Spazmatism phase 2 defDamage x1.5 should be 75").is_equal(75)

		await _clear_projectiles()
		var flame_101 := await _wait_for_hazard("Projectile_101", 30, 30, 30, true)
		assert_bool(bool(flame_101[0])).override_failure_message(
			"Spazmatism phase 2 did not spray EyeFire 101 (30 damage)").is_true()

	Engine.time_scale = 1.0
	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)


func test_skeletron_prime_four_arms_spin_cycle_and_day_enrage() -> void:
	Engine.time_scale = 1.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var pc: Vector3 = player.global_position + Vector3(0.0, 0.75, 0.0)

	var prime = world.SpawnManager.SpawnBossAt("SkeletronPrime", pc + Vector3(0.0, 9.375, -6.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(prime).override_failure_message("Skeletron Prime failed to spawn").is_not_null()
	if prime == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(int(prime.Health.MaxHealth)).override_failure_message(
		"Skeletron Prime Classic HP should be 28000").is_equal(28000)

	var saw = null
	var vice = null
	var expected := {
		"Cannon": [7000, 23], "Saw": [9000, 38], "Vice": [9000, 34], "Laser": [6000, 20],
	}
	for kind in expected.keys():
		var parts := _parts_of("Prime" + kind)
		assert_int(parts.size()).override_failure_message(
			"Missing Skeletron Prime arm " + kind).is_equal(1)
		if parts.size() == 1:
			var arm = parts[0]
			assert_str(str(arm.ArmKind)).is_equal(kind)
			assert_int(int(arm.Health.MaxHealth)).override_failure_message(
				"Prime %s HP mismatch" % kind).is_equal(int(expected[kind][0]))
			assert_int(int(arm.Health.Defense)).override_failure_message(
				"Prime %s defense mismatch" % kind).is_equal(int(expected[kind][1]))
			if kind == "Saw":
				saw = arm
			elif kind == "Vice":
				vice = arm

	# Natural Cannon mortar (102) and Laser DeathLaser (100); Saw orbit -> dive transition.
	Engine.time_scale = 4.0
	var saw_100 := false
	var saw_102 := false
	var saw_saw_dive := false
	for _i in range(140):
		await get_tree().physics_frame
		if _hazard_present("Projectile_100", 25, 25):
			saw_100 = true
		if _hazard_present("Projectile_102", 40, 40):
			saw_102 = true
		if saw != null and (int(saw.ArmState) == 2 or int(saw.ArmDives) > 0):
			saw_saw_dive = true
		if saw_100 and saw_102 and saw_saw_dive:
			break
	assert_bool(saw_100).override_failure_message(
		"Prime Laser arm did not fire DeathLaser 100 (25 damage)").is_true()
	assert_bool(saw_102).override_failure_message(
		"Prime Cannon arm did not fire BombSkeletronPrime 102 (40 damage)").is_true()
	assert_bool(saw_saw_dive).override_failure_message(
		"Prime Saw arm did not rise and dive at the player").is_true()

	# 600-tick hover -> 400-tick spin with x2 defense/damage.
	var spinning := false
	for _i in range(100):
		await get_tree().physics_frame
		if bool(prime.SkeletronPrimeSpinning):
			spinning = true
			break
	assert_bool(spinning).override_failure_message(
		"Skeletron Prime head never entered the 600/400 spin cycle").is_true()
	assert_int(int(prime.SkeletronPrimeSpins)).is_greater_equal(1)
	if spinning:
		await get_tree().physics_frame
		assert_int(int(prime.ContactDamage)).override_failure_message(
			"Prime spin phase contact damage should double to 94").is_equal(94)
		assert_int(int(prime.Health.Defense)).override_failure_message(
			"Prime spin phase defense should double to 48").is_equal(48)

	# Force Vice/Saw dive states to confirm the 22 / 20 px-per-tick charges.
	if saw != null:
		saw.ForceStateForTest(1)
	if vice != null:
		vice.ForceStateForTest(1)
	var saw_forced_dive := false
	var vice_forced_dive := false
	for _i in range(70):
		await get_tree().physics_frame
		if saw != null and int(saw.ArmDives) > 0:
			saw_forced_dive = true
		if vice != null and int(vice.ArmDives) > 0:
			vice_forced_dive = true
		if saw_forced_dive and vice_forced_dive:
			break
	assert_bool(saw_forced_dive).override_failure_message(
		"Prime Saw forced state 1 did not charge the player").is_true()
	assert_bool(vice_forced_dive).override_failure_message(
		"Prime Vice forced state 1 did not charge the player").is_true()

	# Daytime: vanilla ai[1] == 2 uses 9999 damage/defense enrage.
	world.DayCycleNode.SetMinutes(600.0)
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(bool(prime.SkeletronPrimeDayEnraged)).override_failure_message(
		"Skeletron Prime did not enter daytime enrage").is_true()
	assert_int(int(prime.ContactDamage)).override_failure_message(
		"Prime daytime enrage contact damage should be 9999").is_equal(9999)
	assert_int(int(prime.Health.Defense)).override_failure_message(
		"Prime daytime enrage defense should be 9999").is_equal(9999)

	Engine.time_scale = 1.0
	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)


func test_destroyer_segments_lasers_probes_and_burrow() -> void:
	Engine.time_scale = 1.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var pc: Vector3 = player.global_position + Vector3(0.0, 0.75, 0.0)

	var destroyer = world.SpawnManager.SpawnBossAt("TheDestroyer", pc + Vector3(0.0, 12.0, 0.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(destroyer).override_failure_message("The Destroyer failed to spawn").is_not_null()
	if destroyer == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(int(destroyer.Health.MaxHealth)).override_failure_message(
		"Destroyer Classic HP should be 80000").is_equal(80000)
	assert_int(int(destroyer.DestroyerVisualCount)).override_failure_message(
		"Destroyer should have 81 body/tail segment visuals").is_equal(81)
	assert_int(int(destroyer.DestroyerHitboxCount)).override_failure_message(
		"Destroyer should have 81 body/tail segment hitboxes").is_equal(81)

	var body_segments: Array = []
	var tail_count := 0
	for node in get_tree().get_nodes_in_group("destroyer_segment"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if bool(node.IsTail):
			tail_count += 1
			assert_int(int(node.Defense)).is_equal(35)
		else:
			body_segments.append(node)
			assert_int(int(node.Defense)).is_equal(30)
	assert_int(body_segments.size()).override_failure_message(
		"Destroyer should have 80 body segments").is_equal(80)
	assert_int(tail_count).override_failure_message("Destroyer should have 1 tail").is_equal(1)
	assert_int(body_segments.size() + tail_count).is_equal(81)

	# Deterministic body-segment DeathLaser 100 check (Classic 22 damage).
	await _clear_projectiles()
	var forced_laser := bool(destroyer.ForceDestroyerSegmentLaserForTest(0))
	assert_bool(forced_laser).override_failure_message(
		"Destroyer body segment 0 had no line of sight to fire a laser").is_true()
	var seg_laser := await _wait_for_hazard("Projectile_100", 12, 22, 22, true)
	assert_bool(bool(seg_laser[0])).override_failure_message(
		"Destroyer body segment did not spawn DeathLaser 100 with 22 damage").is_true()
	assert_int(int(destroyer.DestroyerSegmentLasersFired)).is_greater_equal(1)

	# Natural charge accumulator runs on every body segment (localAI[0] += rand(4)).
	Engine.time_scale = 4.0
	for _i in range(30):
		await get_tree().physics_frame
	var charged := false
	for node in body_segments:
		if is_instance_valid(node) and float(node.LaserCharge) > 0.0:
			charged = true
			break
	assert_bool(charged).override_failure_message(
		"Destroyer body segments did not accumulate natural laser charge").is_true()

	# 1/25 Probe release on body hit (forced) and Probe PinkLaser 84.
	destroyer.ResetDestroyerProbesForTest()
	var spawned_probe := bool(destroyer.TrySpawnDestroyerProbeFromHit(body_segments[0], true))
	assert_bool(spawned_probe).override_failure_message(
		"Destroyer body hit did not spawn a Probe").is_true()
	assert_int(int(destroyer.DestroyerProbesSpawned)).is_equal(1)
	assert_int(_parts_of("Probe").size()).is_greater_equal(1)
	await _clear_projectiles()
	var probe_laser := await _wait_for_hazard("Projectile_84", 60, 25, 25, true)
	assert_bool(bool(probe_laser[0])).override_failure_message(
		"Destroyer Probe did not fire PinkLaser 84 (25 damage)").is_true()

	# Burrowing: place the head near the terrain; it enters solid tiles and starts the
	# 16 px/tick burrow charge state.
	destroyer.TeleportWithParts(player.global_position + Vector3(0.0, 2.0, -2.0))
	destroyer.ResetDestroyerTrail()
	var buried := false
	for _i in range(50):
		await get_tree().physics_frame
		if bool(destroyer.DestroyerInTerrain) or int(destroyer.DestroyerBurrowTicks) > 0:
			buried = true
			break
	assert_bool(buried).override_failure_message(
		"Destroyer head never entered the terrain/burrow AI state").is_true()

	Engine.time_scale = 1.0
	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)


func test_plantera_hooks_enrage_seeds_tentacles_spores_and_thornball() -> void:
	Engine.time_scale = 1.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var pc: Vector3 = player.global_position + Vector3(0.0, 0.75, 0.0)

	var plantera = world.SpawnManager.SpawnBossAt("Plantera", pc + Vector3(0.0, 8.0, -6.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(plantera).override_failure_message("Plantera failed to spawn").is_not_null()
	if plantera == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(int(plantera.Health.MaxHealth)).override_failure_message(
		"Plantera Classic HP should be 30000").is_equal(30000)
	assert_int(_parts_of("PlanteraHook").size()).override_failure_message(
		"Plantera should spawn 3 hooks").is_equal(3)

	# Forest outside the Jungle is enraged; override checks the non-enraged vanilla stats.
	var anchors_found := 0
	for _i in range(8):
		await get_tree().physics_frame
		anchors_found = int(plantera.PlanteraHooksAnchoredCount)
	assert_bool(anchors_found >= 1).override_failure_message(
		"Plantera hooks did not lock any terrain anchors").is_true()
	assert_bool(bool(plantera.PlanteraEnraged)).override_failure_message(
		"Plantera should be enraged outside the Jungle").is_true()

	plantera.PlanteraEnrageTestOverride = 0
	await get_tree().physics_frame
	assert_bool(bool(plantera.PlanteraEnraged)).is_false()
	assert_int(int(plantera.Health.Defense)).override_failure_message(
		"Non-enraged Plantera phase 1 defense should be 36").is_equal(36)
	assert_int(int(plantera.ContactDamage)).override_failure_message(
		"Non-enraged Plantera Classic phase 1 damage should be 50").is_equal(50)
	plantera.PlanteraEnrageTestOverride = 1
	await get_tree().physics_frame
	assert_int(int(plantera.Health.Defense)).override_failure_message(
		"Enraged Plantera phase 1 defense should be 72").is_equal(72)
	assert_int(int(plantera.ContactDamage)).override_failure_message(
		"Enraged Plantera Classic phase 1 damage should be 100").is_equal(100)
	plantera.PlanteraEnrageTestOverride = 0
	await get_tree().physics_frame

	# Phase 1 SeedPlantera 275 (22 damage) fires naturally at full HP with clear LoS.
	Engine.time_scale = 4.0
	await _clear_projectiles()
	var seed_275 := await _wait_for_hazard("Projectile_275", 55, 22, 22, true)
	assert_bool(bool(seed_275[0])).override_failure_message(
		"Plantera did not fire SeedPlantera 275 (22 damage)").is_true()

	plantera.ForcePlanteraProjectileForTest("PoisonSeed")
	var poison_seen := false
	for _i in range(4):
		await get_tree().physics_frame
		if _hazard_present("Projectile_276", 27, 27):
			poison_seen = true
	assert_bool(poison_seen).override_failure_message(
		"Forced PoisonSeedPlantera 276 should deal 27 Classic damage").is_true()

	plantera.ForcePlanteraProjectileForTest("ThornBall")
	assert_int(int(plantera.PlanteraThornBallsFired)).is_greater_equal(1)
	var thorn_spawned := false
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and str(node.name) == "PlanteraThornBall":
			thorn_spawned = true
	assert_bool(thorn_spawned).override_failure_message(
		"Forced ThornBall 277 should spawn a bouncy thorn ball").is_true()

	# <=50% HP phase 2: 8 tentacles, defense 10 / damage 70, spore NPC 265.
	plantera.Health.CurrentHealth = int(plantera.Health.MaxHealth * 0.45)
	await get_tree().physics_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	assert_int(int(plantera.CurrentPhaseIndex)).override_failure_message(
		"Plantera did not enter phase 2 at 45% HP").is_equal(1)
	assert_bool(bool(plantera.PlanteraPhase2Started)).is_true()
	assert_int(_parts_of("PlanteraTentacle").size()).override_failure_message(
		"Plantera phase 2 should spawn 8 tentacles").is_equal(8)
	assert_int(int(plantera.PlanteraTentaclesSpawned)).is_equal(8)
	assert_int(int(plantera.Health.Defense)).override_failure_message(
		"Non-enraged Plantera phase 2 defense should be 10").is_equal(10)
	assert_int(int(plantera.ContactDamage)).override_failure_message(
		"Non-enraged Plantera Classic phase 2 damage should be 70").is_equal(70)

	plantera.Health.CurrentHealth = int(plantera.Health.MaxHealth * 0.35)
	var spores_seen := false
	for _i in range(130):
		await get_tree().physics_frame
		if int(plantera.PlanteraSporesSpawned) > 0 and get_tree().get_nodes_in_group("plantera_spore").size() >= 1:
			spores_seen = true
			break
	assert_bool(spores_seen).override_failure_message(
		"Plantera phase 2 did not spawn Spores (NPC 265)").is_true()

	Engine.time_scale = 1.0
	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)


func test_golem_body_head_freehead_and_fists() -> void:
	Engine.time_scale = 1.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	var golem = world.SpawnManager.SpawnBossAt("Golem", player.global_position + Vector3(0.0, 4.0, -4.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(golem).override_failure_message("Golem failed to spawn").is_not_null()
	if golem == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(int(golem.Health.MaxHealth)).override_failure_message(
		"Golem Classic HP should be 15000").is_equal(15000)
	assert_bool(bool(golem.DamageImmune)).override_failure_message(
		"Golem body must be immune while the attached head lives").is_true()
	assert_int(_parts_of("GolemHead").size()).is_equal(1)
	assert_int(_parts_of("GolemFistLeft").size()).is_equal(1)
	assert_int(_parts_of("GolemFistRight").size()).is_equal(1)
	var head = _parts_of("GolemHead")[0]
	var fist_left = _parts_of("GolemFistLeft")[0]
	var fist_right = _parts_of("GolemFistRight")[0]
	assert_int(int(head.Health.MaxHealth)).is_equal(25000)
	assert_int(int(head.Health.Defense)).is_equal(20)
	assert_int(int(fist_left.Health.MaxHealth)).is_equal(10000)
	assert_int(int(fist_left.Health.Defense)).is_equal(28)

	# Outside the temple/jungle the vanilla GetMyBalance speed factor is doubled.
	assert_float(float(golem.GolemSpeedFactor)).override_failure_message(
		"Golem should use x2 temple/jungle speed factor outside the temple").is_equal(2.0)

	Engine.time_scale = 4.0
	var landed := false
	for _i in range(160):
		await get_tree().physics_frame
		if bool(golem.GolemGrounded):
			landed = true
			break
	assert_bool(landed).override_failure_message("Golem never landed on the terrain").is_true()

	# Attached head Fireball 258 (18 damage), 300-tick jump loop, fist wind-up + launch.
	var saw_jump := false
	var saw_air := false
	var saw_fireball_18 := false
	var saw_fist_flight := false
	for _i in range(190):
		await get_tree().physics_frame
		if int(golem.GolemJumps) > 0:
			saw_jump = true
		if int(golem.GolemState) == 1:
			saw_air = true
		if _hazard_present("Projectile_258", 18, 18):
			saw_fireball_18 = true
		if int(fist_left.FistLaunches) > 0 or int(fist_right.FistLaunches) > 0:
			if int(fist_left.FistState) == 2 or int(fist_right.FistState) == 2:
				saw_fist_flight = true
		if saw_jump and saw_air and saw_fireball_18 and saw_fist_flight:
			break
	assert_bool(saw_jump).override_failure_message(
		"Golem never executed the 300-tick jump timer").is_true()
	assert_bool(saw_air).override_failure_message(
		"Golem never entered airborne jump state 1").is_true()
	assert_bool(saw_fireball_18).override_failure_message(
		"Golem attached head never fired Fireball 258 (18 damage)").is_true()
	assert_int(int(head.FireballsFired)).is_greater_equal(1)
	assert_bool(saw_fist_flight).override_failure_message(
		"Golem fist never performed the 30-tick wind-up then flight launch").is_true()
	assert_bool(int(fist_left.FistLaunches) > 0 or int(fist_right.FistLaunches) > 0).is_true()

	# <50% body life: attached head switches to aggressive Fireball 258 (24) and EyeBeam 259 (28).
	golem.Health.CurrentHealth = int(golem.Health.MaxHealth * 0.15)
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _clear_projectiles()
	var saw_fireball_24 := false
	var saw_beam_28 := false
	for _i in range(90):
		await get_tree().physics_frame
		if _hazard_present("Projectile_258", 24, 24):
			saw_fireball_24 = true
		if _hazard_present("Projectile_259", 28, 28):
			saw_beam_28 = true
		if saw_fireball_24 and saw_beam_28:
			break
	assert_bool(saw_fireball_24).override_failure_message(
		"Golem attached head did not fire aggressive Fireball 258 (24 damage)").is_true()
	assert_bool(saw_beam_28).override_failure_message(
		"Golem attached head did not fire EyeBeam 259 (28 damage)").is_true()

	# Killing the attached head spawns the invulnerable Free Head (NPC 249: 16000 HP / 32 def,
	# vanilla dontTakeDamage = true) and exposes the body.
	head.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(golem.DamageImmune)).override_failure_message(
		"Golem body should be vulnerable after the attached head dies").is_false()
	assert_int(_parts_of("GolemHead").size()).is_equal(0)
	assert_int(_parts_of("GolemHeadFree").size()).is_equal(1)
	assert_int(int(golem.GolemHeadsSpawned)).is_greater_equal(1)
	assert_bool(bool(golem.GolemHeadsSpawned >= 1)).is_true()
	if _parts_of("GolemHeadFree").size() == 1:
		var free_head = _parts_of("GolemHeadFree")[0]
		assert_int(int(free_head.Health.MaxHealth)).override_failure_message(
			"Golem Free Head should have 16000 HP").is_equal(16000)
		assert_int(int(free_head.Health.Defense)).is_equal(32)
		assert_bool(bool(free_head.DamageImmune)).override_failure_message(
			"Golem Free Head should be invulnerable like vanilla NPC 249 dontTakeDamage").is_true()
		var free_hp_before := int(free_head.Health.CurrentHealth)
		free_head.TakeDamage(5000, Vector3.ZERO, 0.0, 0)
		assert_int(int(free_head.Health.CurrentHealth)).override_failure_message(
			"Golem Free Head took damage despite dontTakeDamage").is_equal(free_hp_before)

		# Free Head fireballs (20 damage) and beams (28 or 42 no-LoS damage).
		await _clear_projectiles()
		var free_ball := false
		var free_beam := false
		for _i in range(140):
			await get_tree().physics_frame
			if _hazard_present("Projectile_258", 20, 20):
				free_ball = true
			if _hazard_present("Projectile_259", 28, 42):
				free_beam = true
			if free_ball and free_beam:
				break
		assert_bool(free_ball).override_failure_message(
			"Golem Free Head did not fire Fireball 258 (20 damage)").is_true()
		assert_bool(free_beam).override_failure_message(
			"Golem Free Head did not fire EyeBeam 259").is_true()

	Engine.time_scale = 1.0
	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)


func test_expert_scaling_and_expert_specific_behaviors() -> void:
	Engine.time_scale = 1.0
	var holder: Array = await _spawn_world(180.0, "Expert")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var pc: Vector3 = player.global_position + Vector3(0.0, 0.75, 0.0)

	# Retinazer Expert: 20000 * 2 * 0.75 = 30000 HP; 15 px/tick phase-1 dash speed.
	var ret = world.SpawnManager.SpawnBossAt("Retinazer", pc + Vector3(0.0, 9.375, -9.375))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(int(ret.Health.MaxHealth)).override_failure_message(
		"Retinazer Expert HP should be 30000").is_equal(30000)
	ret.ForceRetinazerAttack("Dash")
	await get_tree().physics_frame
	assert_float(float(ret.RetinazerVelocityPx.length())).override_failure_message(
		"Retinazer Expert dash speed should be 15 px/tick").is_between(14.0, 16.0)
	await _clear_boss_stuff()

	# Destroyer Expert: 80000 * 2 * 0.75 = 120000 HP; body DeathLaser 18*2 = 36 damage.
	var destroyer = world.SpawnManager.SpawnBossAt("TheDestroyer", pc + Vector3(0.0, 12.0, 0.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(int(destroyer.Health.MaxHealth)).override_failure_message(
		"Destroyer Expert HP should be 120000").is_equal(120000)
	await _clear_projectiles()
	assert_bool(bool(destroyer.ForceDestroyerSegmentLaserForTest(0))).is_true()
	var exp_laser := await _wait_for_hazard("Projectile_100", 12, 36, 36, true)
	assert_bool(bool(exp_laser[0])).override_failure_message(
		"Destroyer Expert body laser should deal 36 damage").is_true()
	await _clear_boss_stuff()

	# Plantera Expert: 30000 * 2 * 0.70 = 42000 HP, 8 free tentacles + 3 per hook = 17.
	var plantera = world.SpawnManager.SpawnBossAt("Plantera", pc + Vector3(0.0, 8.0, -6.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(int(plantera.Health.MaxHealth)).override_failure_message(
		"Plantera Expert HP should be 42000").is_equal(42000)
	plantera.PlanteraEnrageTestOverride = 0
	await get_tree().physics_frame
	assert_int(int(plantera.Health.Defense)).is_equal(36)
	assert_int(int(plantera.ContactDamage)).override_failure_message(
		"Plantera Expert non-enraged contact damage should be 100").is_equal(100)
	plantera.Health.CurrentHealth = int(plantera.Health.MaxHealth * 0.45)
	await get_tree().physics_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	assert_int(int(plantera.CurrentPhaseIndex)).is_equal(1)
	assert_int(_parts_of("PlanteraTentacle").size()).override_failure_message(
		"Plantera Expert phase 2 should spawn 8 free + 9 hook-attached tentacles = 17"
		).is_equal(17)
	var tethered := 0
	for part in _parts_of("PlanteraTentacle"):
		if int(part.AttachedHookSlot) >= 0:
			tethered += 1
	assert_int(tethered).override_failure_message(
		"Plantera Expert should tether 9 tentacles to the 3 hooks").is_equal(9)
	assert_int(int(plantera.ContactDamage)).override_failure_message(
		"Plantera Expert non-enraged phase-2 contact damage should be 140").is_equal(140)
	await _clear_boss_stuff()

	# Golem Expert: 15000 * 2 * 0.75 = 22500 HP.
	var golem = world.SpawnManager.SpawnBossAt("Golem", player.global_position + Vector3(0.0, 4.0, -4.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(int(golem.Health.MaxHealth)).override_failure_message(
		"Golem Expert HP should be 22500").is_equal(22500)
	await _clear_boss_stuff()

	Engine.time_scale = 1.0
	await Helper.dispose_world(self, world)


func test_queen_slime_projectile_sprite_parity() -> void:
	Engine.time_scale = 1.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for asset in ["Projectile_920", "Projectile_921", "Projectile_922", "Projectile_926"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % asset)).is_true()

	var queen = world.SpawnManager.SpawnBossAt("QueenSlime", player.global_position + Vector3(0.0, 4.0, -10.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(queen).override_failure_message("Queen Slime failed to spawn").is_not_null()
	if queen != null:
		queen.ForceQueenSlimeAttack("Slam")
		Engine.time_scale = 4.0
		var shock := await _wait_for_hazard("Projectile_922", 180, 40, 40, true)
		assert_bool(bool(shock[0])).override_failure_message(
			"Queen Slime Slam should spawn Projectile_922 shockwave (40 damage)").is_true()
		assert_int(int(queen.QueenSlimeShockwavesSpawned)).is_greater_equal(1)

	Engine.time_scale = 1.0
	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)
