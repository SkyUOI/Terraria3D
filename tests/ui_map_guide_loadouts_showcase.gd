extends SceneTree

# Rendered Vulkan showcase for UI-MAP-GUIDE-LOADOUTS-POLISH:
# 01 Loadouts F1/F2/F3 switch armor/defense and equipment UI active state.
# 02 Fullscreen map with original Extra_182 pylon markers + wheel zoom/drag pan.
# 03 Clicking the destination pylon map marker teleports and closes the map.
# 04 Guide material lookup via inventory right-click populates recipe grid/details.
# 05 Goblin Tinkerer Reforge UI panel.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _push_key(keycode: int) -> void:
	var ev := InputEventKey.new()
	ev.keycode = keycode
	ev.physical_keycode = keycode
	ev.pressed = true
	root.push_input(ev, true)
	await process_frame
	await process_frame

func _push_mouse(pos: Vector2, button: int, pressed: bool) -> void:
	var ev := InputEventMouseButton.new()
	ev.position = pos
	ev.global_position = pos
	ev.button_index = button
	ev.pressed = pressed
	root.push_input(ev, true)
	await process_frame

func _push_motion(pos: Vector2) -> void:
	var ev := InputEventMouseMotion.new()
	ev.position = pos
	ev.global_position = pos
	root.push_input(ev, true)
	await process_frame

func _find_npc(type_id: String) -> Node:
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _talk_to(type_id: String) -> bool:
	var npc := _find_npc(type_id)
	if npc == null:
		return false
	for other in get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 8.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.velocity = Vector3.ZERO
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await physics_frame
	await physics_frame
	player.SetThirdPersonView(false)
	var camera := root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await process_frame
	await process_frame
	var center := root.get_visible_rect().size * 0.5
	return ui.TryTalkAt(center)

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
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
	ui.visible = true
	await create_timer(2.0).timeout
	await process_frame
	var initial_pos := player.global_position
	var map = ui.find_child("MinimapWidget", true, false)

	# 01: Equip Gold set on loadout 0, Copper set on loadout 1, then exercise F1/F2/F3.
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	for piece in ["GoldHelmet", "GoldChainmail", "GoldGreaves"]:
		player.GiveItem(piece, 1)
		player.EquipSelectedArmor(piece)
	var gold_def := int(player.EffectiveDefense)
	await _push_key(KEY_F2)
	var active_f2 := int(player.ActiveLoadout)
	for piece in ["CopperHelmet", "CopperChainmail", "CopperGreaves"]:
		player.GiveItem(piece, 1)
		player.EquipSelectedArmor(piece)
	var copper_def := int(player.EffectiveDefense)
	await _push_key(KEY_F1)
	var active_f1 := int(player.ActiveLoadout)
	var def_f1 := int(player.EffectiveDefense)
	await _push_key(KEY_F3)
	var active_f3 := int(player.ActiveLoadout)
	await _push_key(KEY_F2)
	var def_f2 := int(player.EffectiveDefense)
	var loadout_ok: bool = active_f2 == 1 and active_f1 == 0 and active_f3 == 2 \
		and def_f1 == gold_def and def_f2 == copper_def and gold_def > copper_def
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await shot("01_equipment_loadouts_f1f2f3")
	var loadout_active_icon := ui.find_child("Loadout_1", true, false) as TextureButton
	print("UIPolish loadouts: gold_def=%d copper_def=%d f1=%d f2=%d f3=%d active_icon=%s ok=%s" % [
		gold_def, copper_def, active_f1, active_f2, active_f3,
		str(loadout_active_icon != null and loadout_active_icon.visible), str(loadout_ok)])
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 02/03: Pylon map markers + click-to-teleport.
	var local_player: Vector3 = world.Terrain.to_local(player.global_position)
	var base_cell := Vector3i(local_player.floor())
	var source_cell := base_cell + Vector3i(1, 0, 0)
	var source_pos: Vector3 = world.Terrain.to_global(Vector3(source_cell.x + 0.5, source_cell.y, source_cell.z + 0.5))
	var dest_cell := source_cell + Vector3i(12, 0, 0)
	var dest_pos: Vector3 = world.Terrain.to_global(Vector3(dest_cell.x + 0.5, dest_cell.y, dest_cell.z + 0.5))
	var residents: Array = []
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and not npc.IsDead and residents.size() < 2:
			residents.append(npc)
		if residents.size() >= 2:
			break
	for npc in residents:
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
	await process_frame
	await process_frame

	# Reveal a bit of overhead map around spawn plus the destination pylon cell.
	for pos in [Vector3(-8, 0, 0), Vector3(8, 0, 0), Vector3(0, 0, -8), Vector3(0, 0, 8)]:
		player.global_position = initial_pos + pos
		map.RefreshMapForTest()
	player.global_position = dest_pos + Vector3.UP * 1.0
	map.RefreshMapForTest()
	player.global_position = source_pos + Vector3.UP * 1.0
	map.RefreshMapForTest()
	await process_frame
	map.ToggleFullscreenMap()
	await process_frame
	await process_frame
	map.RefreshMapForTest()
	var victory_index := -1
	for i in range(int(map.PylonMarkerCount)):
		if str(map.PylonMarkerTypeForTest(i)) == "Victory":
			victory_index = i
	var map_ok: bool = bool(map.FullscreenOpen) and int(map.PylonMarkerCount) >= 2 and victory_index >= 0 \
		and str(map.PylonMarkerTexturePath(victory_index if victory_index >= 0 else 0)).ends_with("Extra_182.png")
	# Zoom + drag proof before capturing the map.
	await _push_mouse(root.get_visible_rect().size * 0.5, MOUSE_BUTTON_WHEEL_DOWN, true)
	var zoom_after := int(map.FullscreenZoomFactor)
	await _push_mouse(root.get_visible_rect().size * 0.5, MOUSE_BUTTON_WHEEL_UP, true)
	await shot("02_fullscreen_map_pylon_markers")
	print("UIPolish map: markers=%d victory_index=%d zoom_after=%d coords=%s ok=%s" % [
		int(map.PylonMarkerCount), victory_index, zoom_after, str(map.CoordinatesText), str(map_ok)])

	# Click the destination pylon marker -> teleport + close map.
	map.RefreshMapForTest()
	victory_index = -1
	for i in range(int(map.PylonMarkerCount)):
		if str(map.PylonMarkerTypeForTest(i)) == "Victory":
			victory_index = i
	var pylon_ok := false
	if victory_index >= 0:
		var marker_rect: Rect2 = map.PylonMarkerGlobalRect(victory_index)
		await _push_motion(marker_rect.get_center())
		await _push_mouse(marker_rect.get_center(), MOUSE_BUTTON_LEFT, true)
		await process_frame
		await process_frame
		pylon_ok = not bool(map.FullscreenOpen) \
			and player.global_position.distance_to(dest_pos + Vector3.UP * 1.1) < 0.8 \
			and str(ui.LastPylonErrorKey).is_empty()
		var camera := root.get_camera_3d()
		camera.look_at(dest_pylon.global_position + Vector3.UP * 0.5)
		await process_frame
		await process_frame
	await shot("03_map_pylon_teleport_result")
	print("UIPolish pylon teleport=%s pos=%s err=%s" % [
		str(pylon_ok), str(player.global_position), str(ui.LastPylonErrorKey)])

	# 04: Guide material lookup via right-click inventory slot.
	player.global_position = initial_pos
	player.ClearMainInventory()
	player.GiveItem("Wood", 2)
	player.SelectHotbarSlot(0)
	await process_frame
	await process_frame
	var guide_ok := false
	var lookup_text := ""
	if await _talk_to("Guide"):
		var craft_button := ui.find_child("Craft", true, false) as Button
		if craft_button != null:
			craft_button.emit_signal("pressed")
			await process_frame
			await process_frame
			var slot0 := ui.find_child("InvSlot_0", true, false) as Control
			if slot0 != null:
				var right_click := InputEventMouseButton.new()
				right_click.button_index = MOUSE_BUTTON_RIGHT
				right_click.pressed = true
				slot0.gui_input.emit(right_click)
				await process_frame
				await process_frame
			ui.RefreshAllHud()
			await process_frame
			lookup_text = str(ui.LookupHintText) + " | " + str(ui.RecipeDetailsText).replace("\n", " / ")
			guide_ok = bool(ui.RecipePanelOpen) and str(ui.LookupMaterialId) == "Wood" \
				and int(ui.LookupResultCount) > 0 and not str(ui.RecipeDetailsText).is_empty() \
				and int(player.CountInventoryItem("Wood")) == 2
	await shot("04_guide_material_lookup")
	print("UIPolish guide lookup=%s text=%s" % [str(guide_ok), lookup_text])
	ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await process_frame
	await process_frame

	# 05: Goblin Tinkerer Reforge panel.
	var reforge_ok := false
	if await _talk_to("GoblinTinkerer"):
		var reforge_button := ui.find_child("Reforge", true, false) as Button
		if reforge_button != null:
			reforge_button.emit_signal("pressed")
			await process_frame
			await process_frame
			ui.RefreshAllHud()
			await process_frame
			reforge_ok = bool(ui.ReforgeOpen) and bool(ui.PlayerInventoryOpen)
			await shot("05_goblin_reforge_panel")
			var close_reforge := ui.find_child("CloseReforgeButton", true, false) as Button
			if close_reforge != null:
				close_reforge.emit_signal("pressed")
				await process_frame
	print("UIPolish reforge=%s" % str(reforge_ok))

	var all_ok: bool = loadout_ok and map_ok and pylon_ok and guide_ok and reforge_ok and zoom_after == 2
	print("UI map/guide/loadouts showcase complete: loadouts=%s map=%s pylon=%s guide=%s reforge=%s" % [
		str(loadout_ok), str(map_ok), str(pylon_ok), str(guide_ok), str(reforge_ok)])
	world.queue_free()
	await create_timer(1.0).timeout
	quit(0 if all_ok else 1)
