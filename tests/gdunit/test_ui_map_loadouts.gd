extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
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

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _push_key(keycode: int) -> void:
	var ev := InputEventKey.new()
	ev.keycode = keycode
	ev.physical_keycode = keycode
	ev.pressed = true
	get_tree().root.push_input(ev, true)
	await get_tree().process_frame
	await get_tree().process_frame

func _push_mouse(pos: Vector2, button: int, pressed: bool) -> void:
	var ev := InputEventMouseButton.new()
	ev.position = pos
	ev.global_position = pos
	ev.button_index = button
	ev.pressed = pressed
	get_tree().root.push_input(ev, true)
	await get_tree().process_frame

func _push_motion(pos: Vector2) -> void:
	var ev := InputEventMouseMotion.new()
	ev.position = pos
	ev.global_position = pos
	get_tree().root.push_input(ev, true)
	await get_tree().process_frame

func _find_npc(type_id: String) -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _talk_to(ui: Control, player: CharacterBody3D, type_id: String) -> bool:
	var npc := _find_npc(type_id)
	if npc == null:
		return false
	for other in get_tree().get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 8.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.velocity = Vector3.ZERO
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	return ui.TryTalkAt(center)

func test_map_loadouts_guide_lookup_pylon_markers_and_hotkeys() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var map = ui.find_child("MinimapWidget", true, false)
	assert_object(map).is_not_null()
	var initial_pos := player.global_position

	# F1/F2/F3 switch between the three equipment loadouts and update defense/UI.
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	var base_def := int(player.EffectiveDefense)
	player.GiveItem("GoldHelmet", 1)
	assert_bool(player.EquipSelectedArmor("GoldHelmet")).is_true()
	var helmet_def := int(player.EffectiveDefense)
	assert_bool(helmet_def > base_def).override_failure_message(
		"GoldHelmet should raise defense").is_true()
	await _push_key(KEY_F2)
	assert_int(int(player.ActiveLoadout)).is_equal(1)
	assert_int(int(player.EffectiveDefense)).is_equal(base_def)
	await _push_key(KEY_F3)
	assert_int(int(player.ActiveLoadout)).is_equal(2)
	assert_int(int(player.EffectiveDefense)).is_equal(base_def)
	await _push_key(KEY_F1)
	assert_int(int(player.ActiveLoadout)).is_equal(0)
	assert_int(int(player.EffectiveDefense)).is_equal(helmet_def)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await _push_key(KEY_F3)
	assert_int(int(player.ActiveLoadout)).is_equal(2)
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await _push_key(KEY_F1)
	assert_int(int(player.ActiveLoadout)).is_equal(0)
	player.ClearMainInventory()

	# Fullscreen map pylon markers (original Extra_182 atlas), wheel zoom, drag pan,
	# and click-to-teleport with vanilla PylonNetwork validation.
	var local_player: Vector3 = world.Terrain.to_local(player.global_position)
	var base_cell := Vector3i(local_player.floor())
	var source_cell := base_cell + Vector3i(1, 0, 0)
	var source_pos: Vector3 = world.Terrain.to_global(Vector3(source_cell.x + 0.5, source_cell.y, source_cell.z + 0.5))
	var dest_cell := source_cell + Vector3i(12, 0, 0)
	var dest_pos: Vector3 = world.Terrain.to_global(Vector3(dest_cell.x + 0.5, dest_cell.y, dest_cell.z + 0.5))
	var npcs: Array = []
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and not npc.IsDead and npcs.size() < 2:
			npcs.append(npc)
	assert_int(npcs.size()).is_equal(2)
	for npc in npcs:
		npc.HasMovedIn = true
		npc.global_position = source_pos
		npc.HomePosition = source_pos
		npc.velocity = Vector3.ZERO
	var source_pylon = load("res://src/PlacedPylon.cs").new()
	source_pylon.PylonType = "Purity"
	source_pylon.VoxelPos = source_cell
	source_pylon.position = source_pos
	world.add_child(source_pylon)
	var dest_pylon = load("res://src/PlacedPylon.cs").new()
	dest_pylon.PylonType = "Victory"
	dest_pylon.VoxelPos = dest_cell
	dest_pylon.position = dest_pos
	world.add_child(dest_pylon)
	await get_tree().process_frame
	await get_tree().process_frame

	# Explore the destination map cell, then return next to the source pylon.
	player.global_position = dest_pos + Vector3.UP * 1.0
	map.RefreshMapForTest()
	player.global_position = source_pos + Vector3.UP * 1.0
	map.RefreshMapForTest()
	await get_tree().process_frame
	map.ToggleFullscreenMap()
	await get_tree().process_frame
	await get_tree().process_frame
	map.RefreshMapForTest()
	assert_bool(map.FullscreenOpen).is_true()
	assert_int(int(map.PylonMarkerCount)).is_equal(2).override_failure_message(
		"Expected 2 pylon map markers, got %d" % int(map.PylonMarkerCount))
	var purity_index := -1
	var victory_index := -1
	for i in range(int(map.PylonMarkerCount)):
		var marker_type := str(map.PylonMarkerTypeForTest(i))
		if marker_type == "Purity":
			purity_index = i
		elif marker_type == "Victory":
			victory_index = i
		assert_str(str(map.PylonMarkerTexturePath(i))).ends_with("Extra_182.png")
	assert_bool(purity_index >= 0 and victory_index >= 0).override_failure_message(
		"Missing Purity/Victory marker").is_true()

	# Wheel zoom and drag pan on fullscreen map.
	var viewport_size: Vector2 = get_tree().root.get_visible_rect().size
	var center := viewport_size * 0.5
	await _push_mouse(center, MOUSE_BUTTON_WHEEL_DOWN, true)
	assert_int(int(map.FullscreenZoomFactor)).is_equal(2)
	await _push_mouse(center, MOUSE_BUTTON_WHEEL_UP, true)
	assert_int(int(map.FullscreenZoomFactor)).is_equal(1)
	var drag_start := Vector2(viewport_size.x * 0.25, viewport_size.y * 0.25)
	await _push_mouse(drag_start, MOUSE_BUTTON_LEFT, true)
	await _push_motion(drag_start + Vector2(48.0, 30.0))
	await _push_mouse(drag_start + Vector2(48.0, 30.0), MOUSE_BUTTON_LEFT, false)
	assert_bool(map.MapPan != Vector2i.ZERO).override_failure_message(
		"Fullscreen map drag should pan overhead map").is_true()
	assert_bool(str(map.CoordinatesText).contains("X")).is_true()
	# Reopen the map to reset the tiny-viewport pan before clicking markers.
	map.CloseFullscreenMap()
	await get_tree().process_frame
	map.ToggleFullscreenMap()
	await get_tree().process_frame
	await get_tree().process_frame

	# Click the destination pylon icon -> vanilla validation succeeds, teleports, closes map.
	map.RefreshMapForTest()
	assert_bool(map.FullscreenOpen).is_true()
	victory_index = -1
	for i in range(int(map.PylonMarkerCount)):
		if str(map.PylonMarkerTypeForTest(i)) == "Victory":
			victory_index = i
	assert_bool(victory_index >= 0).is_true()
	if victory_index >= 0:
		var marker_rect: Rect2 = map.PylonMarkerGlobalRect(victory_index)
		var click_point := marker_rect.get_center()
		await _push_motion(click_point)
		await _push_mouse(click_point, MOUSE_BUTTON_LEFT, true)
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(not map.FullscreenOpen).override_failure_message(
			"Clicking a valid pylon marker should close the fullscreen map").is_true()
		assert_bool(player.global_position.distance_to(dest_pos + Vector3.UP * 1.1) < 0.8).override_failure_message(
			"Pylon marker click did not teleport player: pos=%s expected=%s err=%s" % [
				str(player.global_position), str(dest_pos + Vector3.UP * 1.1), str(ui.LastPylonErrorKey)]).is_true()
		assert_bool(str(ui.LastPylonErrorKey).is_empty()).is_true()

	# Clicking a pylon marker while not near a source pylon reports vanilla error and keeps map open.
	player.global_position = initial_pos + Vector3(25.0, 6.0, 18.0)
	await get_tree().process_frame
	if map.FullscreenOpen:
		map.CloseFullscreenMap()
		await get_tree().process_frame
	map.RefreshMapForTest()
	map.ToggleFullscreenMap()
	await get_tree().process_frame
	await get_tree().process_frame
	map.RefreshMapForTest()
	assert_bool(map.FullscreenOpen).override_failure_message(
		"Fullscreen map should be open for far pylon click").is_true()
	victory_index = -1
	for i in range(int(map.PylonMarkerCount)):
		if str(map.PylonMarkerTypeForTest(i)) == "Victory":
			victory_index = i
	assert_bool(victory_index >= 0).override_failure_message(
		"Victory marker missing after reopening map (count=%d)" % int(map.PylonMarkerCount)).is_true()
	if victory_index >= 0:
		var marker_rect2: Rect2 = map.PylonMarkerGlobalRect(victory_index)
		await _push_motion(marker_rect2.get_center())
		await _push_mouse(marker_rect2.get_center(), MOUSE_BUTTON_LEFT, true)
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(map.FullscreenOpen).override_failure_message(
			"Failed pylon teleport should keep fullscreen map open").is_true()
		assert_str(str(ui.LastPylonErrorKey)).contains("NotNearAPylon")
	map.CloseFullscreenMap()
	source_pylon.queue_free()
	dest_pylon.queue_free()
	await get_tree().process_frame

	# Guide material lookup complete slot flow: talk -> Craft -> right-click inventory
	# slot -> recipe grid/details/hint populated without consuming material.
	player.global_position = initial_pos
	player.ClearMainInventory()
	player.GiveItem("Wood", 2)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(await _talk_to(ui, player, "Guide")).override_failure_message(
		"Could not talk to Guide").is_true()
	var craft_button := ui.find_child("Craft", true, false) as Button
	assert_object(craft_button).is_not_null()
	if craft_button != null:
		craft_button.emit_signal("pressed")
		await get_tree().process_frame
		await get_tree().process_frame
	assert_bool(ui.PlayerInventoryOpen).is_true()
	assert_bool(ui.RecipePanelOpen).is_true()
	await get_tree().process_frame
	var slot0 := ui.find_child("InvSlot_0", true, false) as Control
	assert_object(slot0).is_not_null()
	if slot0 != null:
		var right_click := InputEventMouseButton.new()
		right_click.button_index = MOUSE_BUTTON_RIGHT
		right_click.pressed = true
		slot0.gui_input.emit(right_click)
		await get_tree().process_frame
		await get_tree().process_frame
	assert_str(str(ui.LookupMaterialId)).is_equal("Wood")
	assert_bool(int(ui.LookupResultCount) > 0).override_failure_message(
		"Guide lookup for Wood should list recipes").is_true()
	assert_bool(str(ui.LookupHintText).contains(_tr("Items.ItemName.Wood"))).is_true()
	assert_bool(not str(ui.RecipeDetailsText).is_empty()).is_true()
	assert_int(int(player.CountInventoryItem("Wood"))).is_equal(2)
	var grid0 := ui.find_child("CraftGrid_0", true, false) as Control
	assert_object(grid0).is_not_null()
	if grid0 != null:
		assert_bool(grid0.visible).is_true()
	ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame
	player.ClearMainInventory()
	await Helper.dispose_world(self, world)
