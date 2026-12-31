extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func _spawn_world() -> Array:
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
			npc.velocity = Vector3.ZERO
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.WorldEvents.BloodMoonNaturalRollOverrideForTest = 1.0
	world.WorldEvents.InvasionNaturalRollOverrideForTest = 1.0
	world.DayCycleNode.SetMoonPhaseForTest(0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _find_boss(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == type_id and not node.IsDead:
			return node
	return null


func _clear_bosses() -> void:
	for group in ["boss", "boss_part", "boss_projectile", "boss_minion", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _use_item(player: CharacterBody3D, item_id: String) -> void:
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame


func test_natural_blood_moon_and_goblin_invasion_stage_conditions() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode

	# Blood Moon: needs >120 max life, moonPhase != Empty (4), roll 1/9.
	events.BloodMoonNaturalRollOverrideForTest = 0.0
	player.HealthMax = 120
	player.Health = 120
	cycle.SetMinutes(600.0)
	events.AdvanceWeatherClock(0.1)
	cycle.SetMinutes(100.0)
	events.AdvanceWeatherClock(0.1)
	assert_bool(bool(events.IsBloodMoon)).override_failure_message(
		"<=120 max life must not trigger a natural Blood Moon").is_false()

	player.HealthMax = 100000
	player.Health = 100000
	world.DayCycleNode.SetMoonPhaseForTest(4)
	cycle.SetMinutes(600.0)
	events.AdvanceWeatherClock(0.1)
	events.EndBloodMoon()
	cycle.SetMinutes(100.0)
	events.AdvanceWeatherClock(0.1)
	assert_bool(bool(events.IsBloodMoon)).override_failure_message(
		"Empty moon (phase 4) must block natural Blood Moon").is_false()

	world.DayCycleNode.SetMoonPhaseForTest(0)
	cycle.SetMinutes(600.0)
	events.AdvanceWeatherClock(0.1)
	events.EndBloodMoon()
	cycle.SetMinutes(100.0)
	events.AdvanceWeatherClock(0.1)
	assert_bool(bool(events.IsBloodMoon)).override_failure_message(
		"Natural Blood Moon should start at night with full moon and roll 0").is_true()
	events.EndBloodMoon()

	# Natural Goblin Army: requires shadowOrbSmashed and >=200 max life; roll 0 forces 1/3.
	events.BloodMoonNaturalRollOverrideForTest = 1.0
	events.InvasionNaturalRollOverrideForTest = 0.0
	world.ShadowOrbSmashedFlag = true
	player.HealthMax = 199
	player.Health = 199
	cycle.SetMinutes(600.0)
	events.AdvanceWeatherClock(0.1)
	cycle.SetMinutes(100.0)
	events.AdvanceWeatherClock(0.1)
	cycle.SetMinutes(600.0)
	events.AdvanceWeatherClock(0.1)
	assert_str(str(events.ActiveInvasion)).override_failure_message(
		"Goblin Army requires 200 max life").is_empty()

	player.HealthMax = 100000
	player.Health = 100000
	cycle.SetMinutes(100.0)
	events.AdvanceWeatherClock(0.1)
	cycle.SetMinutes(600.0)
	events.AdvanceWeatherClock(0.1)
	assert_str(str(events.ActiveInvasion)).override_failure_message(
		"Natural Goblin Army should start at dawn after Shadow Orb smash").is_equal("GoblinArmy")
	events.CancelInvasion()
	await Helper.dispose_world(self, world)


func test_summon_items_enforce_stage_location_and_night_gates() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cycle = world.DayCycleNode

	# Suspicious Looking Eye is night-only and rejected items are not consumed.
	player.ClearMainInventory()
	player.GiveItem("SuspiciousLookingEye", 1)
	cycle.SetMinutes(600.0)
	await _use_item(player, "SuspiciousLookingEye")
	assert_object(_find_boss("EyeOfCthulhu")).override_failure_message(
		"Eye of Cthulhu must not be summonable in daylight").is_null()
	assert_int(int(player.CountInventoryItem("SuspiciousLookingEye"))).override_failure_message(
		"Rejected summon item must not be consumed").is_equal(1)
	cycle.SetMinutes(100.0)
	await _use_item(player, "SuspiciousLookingEye")
	assert_object(_find_boss("EyeOfCthulhu")).override_failure_message(
		"Eye of Cthulhu should summon at night").is_not_null()
	assert_int(int(player.CountInventoryItem("SuspiciousLookingEye"))).is_equal(0)
	await _clear_bosses()

	# Mechanical bosses are night-only in vanilla.
	world.SetHardmodeForTest(true)
	player.ClearMainInventory()
	player.GiveItem("MechanicalEye", 1)
	cycle.SetMinutes(600.0)
	await _use_item(player, "MechanicalEye")
	assert_object(_find_boss("Retinazer")).override_failure_message(
		"Mechanical Eye must not be usable in daylight").is_null()
	assert_int(int(player.CountInventoryItem("MechanicalEye"))).is_equal(1)
	cycle.SetMinutes(100.0)
	await _use_item(player, "MechanicalEye")
	assert_object(_find_boss("Retinazer")).override_failure_message(
		"Mechanical Eye should summon the Twins at night").is_not_null()
	assert_int(int(player.CountInventoryItem("MechanicalEye"))).is_equal(0)
	await _clear_bosses()

	# Guide Voodoo Doll requires the Underworld.
	player.ClearMainInventory()
	player.GiveItem("GuideVoodooDoll", 1)
	cycle.SetMinutes(100.0)
	await _use_item(player, "GuideVoodooDoll")
	assert_object(_find_boss("WallOfFlesh")).override_failure_message(
		"Guide Voodoo Doll must not summon Wall of Flesh outside the Underworld").is_null()
	assert_int(int(player.CountInventoryItem("GuideVoodooDoll"))).is_equal(1)
	var spawn_pos := player.global_position
	player.global_position = Vector3(spawn_pos.x, -190.0, spawn_pos.z)
	for _i in range(4):
		await get_tree().process_frame
	await _use_item(player, "GuideVoodooDoll")
	assert_object(_find_boss("WallOfFlesh")).override_failure_message(
		"Guide Voodoo Doll should summon Wall of Flesh in the Underworld").is_not_null()
	assert_int(int(player.CountInventoryItem("GuideVoodooDoll"))).is_equal(0)
	player.global_position = spawn_pos
	await _clear_bosses()

	# Lihzahrd Power Cell requires Hardmode + Plantera + a nearby Lihzahrd Altar.
	world.MarkBossDefeated("Plantera")
	player.ClearMainInventory()
	player.GiveItem("LihzahrdPowerCell", 2)
	await _use_item(player, "LihzahrdPowerCell")
	assert_object(_find_boss("Golem")).override_failure_message(
		"Lihzahrd Power Cell must fail without a Lihzahrd Altar").is_null()
	assert_int(int(player.CountInventoryItem("LihzahrdPowerCell"))).is_equal(2)
	var altar_cell := Vector3i(world.Terrain.to_local(player.global_position).floor())
	player.AddLihzahrdAltarStationForTest(altar_cell)
	await _use_item(player, "LihzahrdPowerCell")
	assert_object(_find_boss("Golem")).override_failure_message(
		"Lihzahrd Power Cell should summon Golem at the altar in Hardmode after Plantera").is_not_null()
	assert_int(int(player.CountInventoryItem("LihzahrdPowerCell"))).is_equal(1)
	await _clear_bosses()

	# Celestial Sigil requires Golem defeated + Hardmode and no active danger.
	world.MarkBossDefeated("LunaticCultist")
	player.ClearMainInventory()
	player.GiveItem("CelestialSigil", 1)
	await _use_item(player, "CelestialSigil")
	assert_object(_find_boss("MoonLord")).override_failure_message(
		"Celestial Sigil must not work before Golem is defeated").is_null()
	assert_int(int(player.CountInventoryItem("CelestialSigil"))).is_equal(1)
	world.MarkBossDefeated("Golem")
	# A live Lunatic Cultist / active danger also blocks the Sigil.
	world.SpawnManager.SpawnBossAt("LunaticCultist", player.global_position + Vector3(0.0, 4.0, -8.0))
	await get_tree().process_frame
	await _use_item(player, "CelestialSigil")
	assert_object(_find_boss("MoonLord")).override_failure_message(
		"Celestial Sigil must be blocked while another boss is active").is_null()
	assert_int(int(player.CountInventoryItem("CelestialSigil"))).is_equal(1)
	await _clear_bosses()
	await _use_item(player, "CelestialSigil")
	assert_object(_find_boss("MoonLord")).override_failure_message(
		"Celestial Sigil should summon Moon Lord after Golem with no danger").is_not_null()
	assert_int(int(player.CountInventoryItem("CelestialSigil"))).is_equal(0)
	await _clear_bosses()
	await Helper.dispose_world(self, world)


func test_progression_critter_gates_truffle_worm_and_prismatic_lacewing() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var spawner = world.SpawnManager
	# Pre-Hardmode: neither special critter is available.
	world.SetHardmodeForTest(false)
	assert_bool(bool(spawner.CanSpawnProgressionCritterForTest("TruffleWorm", "Mushroom", false, 2))).is_false()
	assert_bool(bool(spawner.CanSpawnProgressionCritterForTest("EmpressButterfly", "Hallow", true, 0))).is_false()
	# Truffle Worm: Hardmode Glowing Mushroom underground/cavern only.
	world.SetHardmodeForTest(true)
	assert_bool(bool(spawner.CanSpawnProgressionCritterForTest("TruffleWorm", "Mushroom", false, 2))).is_true()
	assert_bool(bool(spawner.CanSpawnProgressionCritterForTest("TruffleWorm", "Mushroom", false, 0))).is_false()
	assert_bool(bool(spawner.CanSpawnProgressionCritterForTest("TruffleWorm", "Forest", false, 2))).is_false()
	# Prismatic Lacewing: Hallow surface night after Plantera.
	assert_bool(bool(spawner.CanSpawnProgressionCritterForTest("EmpressButterfly", "Hallow", true, 0))).is_false()
	world.MarkBossDefeated("Plantera")
	assert_bool(bool(spawner.CanSpawnProgressionCritterForTest("EmpressButterfly", "Hallow", true, 0))).is_true()
	assert_bool(bool(spawner.CanSpawnProgressionCritterForTest("EmpressButterfly", "Hallow", false, 0))).is_false()
	assert_bool(bool(spawner.CanSpawnProgressionCritterForTest("EmpressButterfly", "Forest", true, 0))).is_false()
	await Helper.dispose_world(self, world)
