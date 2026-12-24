extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-DRESSER-PANEL-INVBACK13-TEXTURES:
# Vanilla Main.DrawClothesWindow calls Utils.DrawInvBG with default Inventory_Back13,
# ten-pixel corners and Color(63,65,151,255)*0.785f.

func _spawn_world() -> Array:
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

func _open_dresser(world: Node, player: CharacterBody3D, ui: Control) -> Array:
	var anchor: Vector3i = Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 3, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in range(-1, 2):
		for y in range(-1, 2):
			tool.set_voxel(anchor + Vector3i(x, y, 0), 0)
		tool.set_voxel(anchor + Vector3i(x, -1, 0), world.GetBlockModel("Stone"))
	player.ClearMainInventory()
	player.GiveItem("GoldenDresser", 1)
	assert_bool(player.SelectItemById("GoldenDresser")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message(
		"GoldenDresser placement should succeed").is_true()
	var box: Node3D = get_tree().get_nodes_in_group("storage_chests").back()
	assert_object(box).is_not_null()
	if box == null:
		return [null, null, false]
	player.global_position = box.global_position + Vector3(0, 0.5, 1.0)
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = box.global_position + Vector3(0.7, 0.7, 2.0)
	camera.look_at(box.global_position + Vector3.UP * 0.22)
	camera.make_current()
	await get_tree().process_frame
	await get_tree().process_frame
	var lower := camera.unproject_position(box.global_position + Vector3.UP * 0.22)
	var opened: bool = player.TryToggleFixture(lower)
	await get_tree().process_frame
	await get_tree().process_frame
	return [camera, box, opened]

func test_dresser_panel_uses_vanilla_inventory_back13_colors_and_corners() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var opened_data: Array = await _open_dresser(world, player, ui)
	assert_bool(bool(opened_data[2])).override_failure_message("Dresser clothes window did not open").is_true()
	assert_bool(ui.DresserOpen).is_true()
	var panel := ui.find_child("DresserPanel", true, false) as NinePatchRect
	assert_object(panel).override_failure_message("Missing DresserPanel").is_not_null()
	if panel != null:
		assert_bool(str(panel.texture.resource_path).ends_with("Inventory_Back13.png")).override_failure_message(
			"DresserPanel texture %s" % str(panel.texture.resource_path)).is_true()
		assert_int(panel.patch_margin_left).is_equal(10)
		assert_int(panel.patch_margin_right).is_equal(10)
		assert_int(panel.patch_margin_top).is_equal(10)
		assert_int(panel.patch_margin_bottom).is_equal(10)
		var expected := Color(63.0 / 255.0, 65.0 / 255.0, 151.0 / 255.0, 1.0) * 0.785
		assert_bool(panel.self_modulate.is_equal_approx(expected)).override_failure_message(
			"DresserPanel modulate %s != %s" % [str(panel.self_modulate), str(expected)]).is_true()
		assert_bool(panel.size.is_equal_approx(Vector2(462, 163))).is_true()
		assert_object(panel.find_child("DresserPreview", true, false)).is_not_null()
		assert_object(panel.find_child("DresserSave", true, false)).is_not_null()
		assert_object(panel.find_child("DresserCancel", true, false)).is_not_null()
	ui.HandleEscape()
	await get_tree().process_frame
	assert_bool(ui.DresserOpen).is_false()
	await Helper.dispose_world(self, world)
