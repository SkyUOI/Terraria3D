extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-GREENCAP-GUIDE-SOURCE:
# Vanilla WorldGen names the initial Guide GuideNames.Andrew, and
# ItemDropDatabase.RegisterTownNPCDrops gives GreenCap (867) 1/1 on Guide death
# when GivenName == GuideNames.Andrew. Killing the natural initial Guide must
# spawn one GreenCap DroppedItem which the player can pick up.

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

func _find_npc(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func test_initial_guide_uses_andrew_name_and_drops_greencap() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var guide := _find_npc("Guide")
	assert_object(guide).override_failure_message(
		"Initial Guide NPC missing from spawn").is_not_null()
	if guide == null:
		await Helper.dispose_world(self, world)
		return
	var andrew := str(TranslationServer.translate("Town.GuideNames.Andrew"))
	assert_str(str(guide.GivenName)).override_failure_message(
		"Initial Guide should be named Andrew like vanilla WorldGen").is_equal(andrew)

	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	guide.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame

	var green_cap: Node3D = null
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == "GreenCap":
			green_cap = node
			break
	assert_object(green_cap).override_failure_message(
		"Guide named Andrew death must spawn GreenCap").is_not_null()
	if green_cap != null:
		assert_int(int(green_cap.Amount)).override_failure_message(
			"GreenCap drop amount must be 1").is_equal(1)
		player.ClearMainInventory()
		green_cap.set("PickupDelay", 0.0)
		player.global_position = green_cap.global_position + Vector3(0, 0.5, 0)
		for _i in range(30):
			await get_tree().physics_frame
			if int(player.CountInventoryItem("GreenCap")) > 0:
				break
		assert_int(int(player.CountInventoryItem("GreenCap"))).override_failure_message(
			"GreenCap drop should be pickup-able").is_equal(1)

	await Helper.dispose_world(self, world)
