extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-CRITTER-BUGNET-SOURCES + remaining critter NPCs:
# All 42 critter catalog entries (incl. DuckWhite 364 and PenguinBlack 149) spawn as natural AmbientCritter entities.
# Catchable critters drop their matching item; Dolphin/Sea Turtle/Owl mimic are
# uncatchable; Mystic Frog teleports away instead of dropping a Frog item.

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

func _place_in_front(critter: Node, camera: Camera3D) -> void:
	critter.set_physics_process(false)
	var forward: Vector3 = -camera.global_basis.z.normalized()
	critter.global_position = camera.global_position + forward * 1.5
	critter.velocity = Vector3.ZERO

func test_all_40_critters_spawn_and_follow_vanilla_bug_net_rules() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawner = world.SpawnManager
	var types: Array = spawner.CritterCatalogTypesForTest()
	assert_int(types.size()).is_equal(42)
	var camera := get_tree().root.get_camera_3d()
	assert_object(camera).override_failure_message("Missing player camera").is_not_null()
	if camera == null:
		await Helper.dispose_world(self, world)
		return
	player.ClearMainInventory()
	player.GiveItem("BugNet", 1)
	for type_id in types:
		for drop in get_tree().get_nodes_in_group("dropped_item"):
			if is_instance_valid(drop):
				drop.queue_free()
		await get_tree().process_frame
		var type_name := str(type_id)
		var catchable := bool(spawner.CritterCatchableForTest(type_name))
		var item_id := str(spawner.CritterCatchItemForTest(type_name))
		var critter = spawner.SpawnAmbientCritterForTest(type_name, player.global_position + Vector3(0, 1, 1))
		assert_object(critter).override_failure_message(
			"Could not spawn critter %s" % type_name).is_not_null()
		if critter == null:
			continue
		_place_in_front(critter, camera)
		assert_bool(player.SelectItemById("BugNet")).is_true()
		if not catchable:
			assert_str(item_id).override_failure_message(
				"Uncatchable %s must have no catch item" % type_name).is_equal("")
			var before_uncatchable := _count_drops("Frog")
			player.UseSelectedItem()
			await get_tree().process_frame
			assert_int(_count_drops("Frog")).is_equal(before_uncatchable)
			assert_bool(is_instance_valid(critter) and not critter.is_queued_for_deletion()).override_failure_message(
				"Uncatchable critter %s should remain after bug net swing" % type_name).is_true()
			if is_instance_valid(critter):
				critter.queue_free()
			await get_tree().process_frame
			continue
		assert_str(item_id).override_failure_message(
			"No catch item for catchable %s" % type_name).is_not_equal("")
		if type_name == "BoundTownSlimeYellow":
			# Vanilla NPC.CatchNPC special-cases Mystic Frog: no item drop, teleports away/poofs.
			var before_frog := _count_drops("Frog")
			var origin: Vector3 = critter.global_position
			player.UseSelectedItem()
			await get_tree().process_frame
			assert_int(_count_drops("Frog")).override_failure_message(
				"Mystic Frog must not drop a Frog item").is_equal(before_frog)
			assert_bool(not is_instance_valid(critter) or critter.is_queued_for_deletion()
				or critter.global_position.distance_to(origin) > 2.0).override_failure_message(
				"Mystic Frog should teleport away or poof when caught").is_true()
			if is_instance_valid(critter) and not critter.is_queued_for_deletion():
				critter.queue_free()
			await get_tree().process_frame
			continue
		var before := _count_drops(item_id)
		var before_inv := int(player.CountInventoryItem(item_id))
		player.UseSelectedItem()
		await get_tree().process_frame
		# Under heavy load a frame delta can exceed DroppedItem.PickupDelay (0.15s),
		# so the catch drop may already be auto-picked into the inventory; count both.
		var gained := (_count_drops(item_id) - before) + \
			(int(player.CountInventoryItem(item_id)) - before_inv)
		assert_int(gained).override_failure_message(
			"Bug Net did not catch %s -> %s" % [type_name, item_id]).is_equal(1)
		assert_bool(not is_instance_valid(critter) or critter.is_queued_for_deletion()).override_failure_message(
			"Caught critter %s should be removed" % type_name).is_true()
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
		if bool(natural.Catchable) and natural_type != "BoundTownSlimeYellow":
			player.ClearMainInventory()
			player.GiveItem("GoldenBugNet", 1)
			assert_bool(player.SelectItemById("GoldenBugNet")).is_true()
			var before := _count_drops(expected_item)
			var before_inv := int(player.CountInventoryItem(expected_item))
			player.UseSelectedItem()
			await get_tree().process_frame
			var gained := (_count_drops(expected_item) - before) + \
				(int(player.CountInventoryItem(expected_item)) - before_inv)
			assert_int(gained).override_failure_message(
				"Golden Bug Net did not catch %s -> %s" % [natural_type, expected_item]).is_equal(1)
	await Helper.dispose_world(self, world)
