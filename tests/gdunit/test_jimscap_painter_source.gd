extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-JIMSCAP-PAINTER-NAME-SOURCE:
# Vanilla ItemDropDatabase.RegisterTownNPCDrops gives JimsCap (5290) 1/1 on
# Painter death when GivenName == PainterNames.Jim, plus 1/8 PainterPaintballGun.
# The natural initial Painter must use Jim and drop a pickup-able JimsCap.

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

func test_initial_painter_uses_jim_name_and_drops_jimscap() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var painter: Node = null
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == "Painter":
			painter = node
			break
	assert_object(painter).override_failure_message(
		"Initial Painter NPC missing from spawn").is_not_null()
	if painter == null:
		await Helper.dispose_world(self, world)
		return
	var jim := str(TranslationServer.translate("Town.PainterNames.Jim"))
	assert_str(str(painter.GivenName)).override_failure_message(
		"Initial Painter should be named Jim so JimsCap drops").is_equal(jim)

	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	painter.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame

	var cap: Node3D = null
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == "JimsCap":
			cap = node
			break
	assert_object(cap).override_failure_message(
		"Painter named Jim death must spawn JimsCap").is_not_null()
	if cap != null:
		assert_int(int(cap.Amount)).override_failure_message(
			"JimsCap drop amount must be 1").is_equal(1)
		player.ClearMainInventory()
		cap.set("PickupDelay", 0.0)
		player.global_position = cap.global_position + Vector3(0, 0.5, 0)
		for _i in range(30):
			await get_tree().physics_frame
			if int(player.CountInventoryItem("JimsCap")) > 0:
				break
		assert_int(int(player.CountInventoryItem("JimsCap"))).override_failure_message(
			"JimsCap drop should be pickup-able").is_equal(1)

	await Helper.dispose_world(self, world)
