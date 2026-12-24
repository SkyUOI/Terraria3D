extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-DRESSER-PANEL-POSITION-PARITY:
# Vanilla Main.DrawClothesWindow anchors the clothes window at
# x = screenWidth/2 - width/2, y = screenHeight/2 + 60.

func _spawn_world() -> Array:
	get_tree().root.size = Vector2i(1536, 900)
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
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
	return [world, player, ui]

func _open_dresser(world: Node, player: CharacterBody3D, ui: Control) -> bool:
	var anchor: Vector3i = Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 3, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in range(-1, 2):
		for y in range(-1, 2):
			tool.set_voxel(anchor + Vector3i(x, y, 0), 0)
		tool.set_voxel(anchor + Vector3i(x, -1, 0), world.GetBlockModel("Stone"))
	player.ClearMainInventory()
	player.GiveItem("GoldenDresser", 1)
	player.SelectItemById("GoldenDresser")
	if not player.PlaceSelectedBlockAt(anchor):
		return false
	var box: Node3D = get_tree().get_nodes_in_group("storage_chests").back()
	player.global_position = box.global_position + Vector3(0, 0.5, 1.0)
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = box.global_position + Vector3(0.7, 0.7, 2.0)
	camera.look_at(box.global_position + Vector3.UP * 0.22)
	camera.make_current()
	await get_tree().process_frame
	await get_tree().process_frame
	var lower: Vector2 = camera.unproject_position(box.global_position + Vector3.UP * 0.22)
	var opened: bool = player.TryToggleFixture(lower)
	await get_tree().process_frame
	await get_tree().process_frame
	return opened

func _expected_panel_position(viewport: Vector2, panel_size: Vector2) -> Vector2:
	return Vector2(floorf((viewport.x - panel_size.x) * 0.5), floorf(viewport.y * 0.5 + 60.0))

func test_dresser_panel_uses_vanilla_centered_x_and_half_plus_60_y() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(await _open_dresser(world, player, ui)).override_failure_message(
		"Dresser clothes window did not open").is_true()
	assert_bool(ui.DresserOpen).is_true()
	var panel := ui.find_child("DresserPanel", true, false) as NinePatchRect
	assert_object(panel).override_failure_message("Missing DresserPanel").is_not_null()
	if panel != null:
		var expected := _expected_panel_position(Vector2(1536, 900), panel.size)
		assert_bool(panel.position.is_equal_approx(expected)).override_failure_message(
			"DresserPanel position %s != %s" % [str(panel.position), str(expected)]).is_true()
		assert_bool(panel.size.is_equal_approx(Vector2(510, 248))).is_true()
	# Resize check: _Process repositions the open dresser to the new viewport anchor.
	get_tree().root.size = Vector2i(1280, 720)
	await get_tree().process_frame
	await get_tree().process_frame
	if panel != null and is_instance_valid(panel):
		var resized_expected := _expected_panel_position(Vector2(1280, 720), panel.size)
		assert_bool(panel.position.is_equal_approx(resized_expected)).override_failure_message(
			"Resized DresserPanel position %s != %s" % [str(panel.position), str(resized_expected)]).is_true()
	await Helper.dispose_world(self, world)
