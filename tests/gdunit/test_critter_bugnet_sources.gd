extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-CRITTER-BUGNET-SOURCES:
# All 34 remaining critter items spawn as natural AmbientCritter entities and
# can be caught with Bug Net/Golden Bug Net into their matching dropped items.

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
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _count_drops(item_id: String) -> int:
	var total := 0
	for drop in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(drop) and str(drop.ItemId) == item_id:
			total += int(drop.Amount)
	return total

func test_all_34_critters_spawn_and_are_caught_with_bug_net() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawner = world.SpawnManager
	var types: Array = spawner.CritterCatalogTypesForTest()
	assert_int(types.size()).is_equal(34)
	var camera := get_tree().root.get_camera_3d()
	assert_object(camera).override_failure_message("Missing player camera").is_not_null()
	if camera == null:
		await Helper.dispose_world(self, world)
		return
	player.ClearMainInventory()
	player.GiveItem("BugNet", 1)
	for type_id in types:
		var item_id := str(spawner.CritterCatchItemForTest(str(type_id)))
		assert_bool(item_id != "").override_failure_message(
			"No catch item for %s" % str(type_id)).is_true()
		var critter = spawner.SpawnAmbientCritterForTest(str(type_id), player.global_position + Vector3(0, 1, 1))
		assert_object(critter).override_failure_message(
			"Could not spawn critter %s" % str(type_id)).is_not_null()
		if critter == null:
			continue
		critter.set_physics_process(false)
		var forward: Vector3 = -camera.global_basis.z.normalized()
		critter.global_position = camera.global_position + forward * 1.5
		critter.velocity = Vector3.ZERO
		assert_bool(player.SelectItemById("BugNet")).is_true()
		var before := _count_drops(item_id)
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(_count_drops(item_id) - before).override_failure_message(
			"Bug Net did not catch %s -> %s" % [str(type_id), item_id]).is_equal(1)
		assert_bool(not is_instance_valid(critter) or critter.is_queued_for_deletion()).override_failure_message(
			"Caught critter %s should be removed" % str(type_id)).is_true()
	# Golden Bug Net also catches naturally spawned ambient critters.
	world.DayCycleNode.SetMinutes(600.0)
	var spawned_naturally: bool = spawner.AttemptAmbientCritterSpawnForTest()
	assert_bool(spawned_naturally).override_failure_message(
		"Ambient critter spawner produced no Forest daytime critter").is_true()
	assert_bool(str(spawner.LastAmbientCritterTypeId) != "").is_true()
	var natural = null
	for node in get_tree().get_nodes_in_group("ambient_critters"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			natural = node
			break
	assert_object(natural).override_failure_message("Natural ambient critter missing").is_not_null()
	if natural != null:
		natural.set_physics_process(false)
		var forward: Vector3 = -camera.global_basis.z.normalized()
		natural.global_position = camera.global_position + forward * 1.5
		natural.velocity = Vector3.ZERO
		var natural_type := str(natural.TypeId)
		var expected_item := str(spawner.CritterCatchItemForTest(natural_type))
		player.ClearMainInventory()
		player.GiveItem("GoldenBugNet", 1)
		assert_bool(player.SelectItemById("GoldenBugNet")).is_true()
		var before := _count_drops(expected_item)
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(_count_drops(expected_item) - before).override_failure_message(
			"Golden Bug Net did not catch %s -> %s" % [natural_type, expected_item]).is_equal(1)
	await Helper.dispose_world(self, world)
