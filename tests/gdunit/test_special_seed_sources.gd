extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-MOONLORDLEGS-WAFFLEIRON-SPECIAL-SEED-SOURCES:
# - Drunk seed text (05162020) persists secret flags and places MoonLordLegs 1 in Surface1.
# - Get Fixed Boi (GetGood+Remix) enables Mechdusa; WaffleIron drops 1 from the last
#   surviving target mechanical boss (Destroyer/Retinazer/Spazmatism/SkeletronPrime).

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
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _surface1(world: Node) -> Node:
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and str(node.ChestKey) == "Surface1":
			return node
	return null

func _clear_group(group: String) -> void:
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _count_dropped(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func _kill_boss(boss: Node) -> void:
	if boss == null or not is_instance_valid(boss):
		return
	boss.set_physics_process(false)
	boss.set_process(false)
	boss.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame

func test_special_seed_detection_drunk_chest_and_mechdusa_waffleiron() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	world.SetSpecialSeedFlagsForTest(false, false, false)
	await get_tree().process_frame

	# Text detection and persisted WldData flags.
	assert_str(str(world.DetectSpecialSeedTextForTest("05162020"))).is_equal("100")
	assert_str(str(world.DetectSpecialSeedTextForTest("drunk"))).is_equal("100")
	assert_str(str(world.DetectSpecialSeedTextForTest("for the worthy"))).is_equal("010")
	assert_str(str(world.DetectSpecialSeedTextForTest("don't dig up"))).is_equal("001")
	assert_str(str(world.DetectSpecialSeedTextForTest("get fixed boi"))).is_equal("011")
	assert_str(str(world.DetectSpecialSeedTextForTest("12345"))).is_equal("000")

	assert_str(str(world.CreateAndReadSpecialSeedWorldForTest(
		"SpecialSeedProbeDrunk", "05162020"))).is_equal("100:5162020")
	var mech_info := str(world.CreateAndReadSpecialSeedWorldForTest(
		"SpecialSeedProbeMechdusa", "get fixed boi"))
	assert_bool(mech_info.begins_with("011:")).override_failure_message(
		"Mechdusa world flags expected 011, got " + mech_info).is_true()

	# Normal world Surface1 chest does not contain MoonLordLegs.
	var chest := _surface1(world)
	assert_object(chest).override_failure_message("Missing Surface1 chest").is_not_null()
	if chest == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(int(chest.CountItem("MoonLordLegs"))).is_equal(0)

	# Drunk world flag adds MoonLordLegs x1 once to Surface1 (FinishDrunkGen mapping).
	world.SetSpecialSeedFlagsForTest(true, false, false)
	await get_tree().process_frame
	assert_bool(bool(world.DrunkWorldActiveForTest)).is_true()
	assert_bool(bool(world.MechdusaActiveForTest)).is_false()
	assert_int(int(chest.CountItem("MoonLordLegs"))).override_failure_message(
		"Drunk world Surface1 must contain one MoonLordLegs").is_equal(1)
	world.SetSpecialSeedFlagsForTest(true, false, false)
	assert_int(int(chest.CountItem("MoonLordLegs"))).is_equal(1)

	# Non-Mechdusa world: last mechanical boss does not drop WaffleIron.
	world.SetSpecialSeedFlagsForTest(false, false, false)
	await _clear_group("boss")
	await _clear_group("boss_minion")
	await _clear_group("boss_projectile")
	await _clear_group("dropped_item")
	var solo = world.SpawnManager.SpawnBossAt("TheDestroyer",
		player.global_position + Vector3(0.0, 12.0, -8.0))
	assert_object(solo).override_failure_message("Could not spawn TheDestroyer").is_not_null()
	await get_tree().physics_frame
	await _kill_boss(solo)
	assert_int(_count_dropped("WaffleIron")).override_failure_message(
		"WaffleIron must require Mechdusa seed").is_equal(0)
	await _clear_group("boss")
	await _clear_group("dropped_item")

	# Mechdusa (GetGood+Remix): Destroyer killed while Prime alive gives no drop;
	# killing the last target boss drops exactly one WaffleIron.
	world.SetSpecialSeedFlagsForTest(false, true, true)
	assert_bool(bool(world.MechdusaActiveForTest)).override_failure_message(
		"GetGood+Remix must enable Mechdusa").is_true()
	var destroyer = world.SpawnManager.SpawnBossAt("TheDestroyer",
		player.global_position + Vector3(0.0, 12.0, -8.0))
	await get_tree().physics_frame
	var prime = world.SpawnManager.SpawnBossAt("SkeletronPrime",
		player.global_position + Vector3(6.0, 12.0, -8.0))
	assert_object(destroyer).override_failure_message("Missing Destroyer").is_not_null()
	assert_object(prime).override_failure_message("Missing SkeletronPrime").is_not_null()
	await get_tree().physics_frame
	await _kill_boss(destroyer)
	assert_int(_count_dropped("WaffleIron")).override_failure_message(
		"WaffleIron must not drop while another target mech boss is alive").is_equal(0)
	await _kill_boss(prime)
	assert_int(_count_dropped("WaffleIron")).override_failure_message(
		"Last Mechdusa target boss must drop WaffleIron x1").is_equal(1)

	await _clear_group("boss")
	await _clear_group("boss_minion")
	await _clear_group("boss_projectile")
	await _clear_group("dropped_item")
	world.SetSpecialSeedFlagsForTest(false, false, false)
	await Helper.dispose_world(self, world)
