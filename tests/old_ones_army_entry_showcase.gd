extends SceneTree

# Rendered Vulkan showcase for COM-18A Old One's Army entry:
# 01: Tavernkeep goods (Ale, Eternia Crystal Stand, Eternia Crystal) + portrait
# 02: Tavernkeep NPC_550 and placed Eternia Crystal Stand (Tiles_466)
# 03: Tavernkeep dialog with vanilla portrait/name/actions
# 04: Tavernkeep shop with vanilla stock and coin prices
# 05: Eternia Crystal (NPC_548) on the stand with Old One's Army / Betsy active
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var custom_cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func find_npc(type_id: String) -> CharacterBody3D:
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func park_all_far() -> void:
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.velocity = Vector3.ZERO
		npc.global_position = far
		npc.HomePosition = far
		npc.HasMovedIn = false

func close_ui() -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await process_frame

func talk_to(type_id: String) -> CharacterBody3D:
	var npc := find_npc(type_id)
	if npc == null:
		return null
	for other in get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 10.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.velocity = Vector3.ZERO
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	npc.HomePosition = npc.global_position
	npc.HasMovedIn = true
	await physics_frame
	await physics_frame
	player.SetThirdPersonView(false)
	custom_cam.current = false
	var camera := root.get_camera_3d()
	camera.current = true
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await process_frame
	await process_frame
	if not ui.TryTalkAt(root.get_visible_rect().size * 0.5):
		return null
	return npc

func emit_named(node_name: String) -> bool:
	var button = ui.find_child(node_name, true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await process_frame
	await process_frame
	return true

func find_air_above_solid(radius: int, center_offset: Vector3i) -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor()) + center_offset
	for r in range(0, radius + 1):
		for dx in range(-r, r + 1):
			for dz in range(-r, r + 1):
				if abs(dx) != r and abs(dz) != r:
					continue
				for y in range(base.y + 4, base.y - 12, -1):
					var solid_cell := Vector3i(base.x + dx, y, base.z + dz)
					if scene.GetVoxelModel(solid_cell) != 0:
						var air_cell := Vector3i(solid_cell.x, y + 1, solid_cell.z)
						if scene.GetVoxelModel(air_cell) == 0 and bool(scene.WorldEvents.IsOldOnesArmyArenaValid(air_cell)):
							return air_cell
	return base + Vector3i(0, 2, 0)

func ground_y(x: float, z: float, fallback: float) -> float:
	var space := player.get_world_3d().direct_space_state
	var q := PhysicsRayQueryParameters3D.create(Vector3(x, fallback + 8.0, z), Vector3(x, fallback - 12.0, z))
	q.exclude = [player.get_rid()]
	var hit := space.intersect_ray(q)
	return hit.position.y if hit.has("position") else fallback

func point_npc_at_camera(npc: Node3D, camera_pos: Vector3) -> void:
	var dir := camera_pos - npc.global_position
	dir.y = 0.0
	if dir.length_squared() > 0.0001:
		npc.rotation = Vector3(0.0, atan2(dir.x, dir.z), 0.0)
	await process_frame

func build_icon_panel() -> CanvasLayer:
	var layer := CanvasLayer.new()
	layer.layer = 20
	var dim := ColorRect.new()
	dim.color = Color(0.04, 0.055, 0.09, 0.93)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(center)
	var panel := PanelContainer.new()
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.09, 0.12, 0.18, 0.97)
	style.border_color = Color(1.0, 0.72, 0.32, 0.95)
	style.set_border_width_all(3)
	style.set_corner_radius_all(6)
	style.content_margin_left = 22
	style.content_margin_right = 22
	style.content_margin_top = 18
	style.content_margin_bottom = 18
	panel.add_theme_stylebox_override("panel", style)
	center.add_child(panel)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 14)
	panel.add_child(row)
	var ale_atlas := AtlasTexture.new()
	ale_atlas.atlas = load("res://resources/images/Item_353.png")
	ale_atlas.region = Rect2(0, 0, 18, 20)
	for entry in [
		[ale_atlas, 84],
		[load("res://resources/images/Item_3816.png"), 84],
		[load("res://resources/images/Item_3828.png"), 84],
		[load("res://resources/images/Item_3817.png"), 84],
		[load("res://resources/images/TownNPCs/Portraits/Portrait_Tavernkeep.png"), 120],
	]:
		var icon := TextureRect.new()
		icon.texture = entry[0]
		icon.custom_minimum_size = Vector2(entry[1], entry[1])
		icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		icon.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
		row.add_child(icon)
	return layer

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Old One's Army showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.ClearMainInventory()
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.MarkBossDefeated("BrainOfCthulhu")
	scene.TrySpawnTavernkeep()
	await process_frame
	await physics_frame

	# 1. Item icons + Tavernkeep portrait.
	var icons := build_icon_panel()
	root.add_child(icons)
	await shot("01_old_ones_army_items")
	icons.queue_free()
	await process_frame

	# 2. Tavernkeep NPC next to the placed Eternia Crystal Stand.
	park_all_far()
	var npc := find_npc("Tavernkeep")
	if npc == null:
		push_error("Tavernkeep did not spawn for showcase.")
		world.queue_free()
		quit(1)
		return
	player.set_physics_process(false)
	var stand_cell := find_air_above_solid(6, Vector3i(0, 0, 0))
	player.GiveItem("DD2ElderCrystalStand", 1)
	player.SelectItemById("DD2ElderCrystalStand")
	if not player.PlaceSelectedBlockAt(stand_cell):
		push_error("Showcase could not place Eternia Crystal Stand.")
		world.queue_free()
		quit(1)
		return
	await process_frame
	var stand: Node = null
	for node in get_nodes_in_group("placed_eternia_stand"):
		if is_instance_valid(node) and node.VoxelPos == stand_cell:
			stand = node
			break
	if stand == null:
		push_error("Showcase stand missing.")
		world.queue_free()
		quit(1)
		return
	var stand_pos: Vector3 = stand.global_position
	var npc_pos := Vector3(stand_pos.x - 2.1, player.global_position.y, stand_pos.z - 0.4)
	npc.global_position = npc_pos
	npc.HomePosition = npc_pos
	npc.HasMovedIn = true
	player.PlayerModel.visible = false
	custom_cam = Camera3D.new()
	custom_cam.fov = 46.0
	custom_cam.near = 0.05
	root.add_child(custom_cam)
	custom_cam.current = true
	custom_cam.global_position = stand_pos + Vector3(0.9, 2.25, -5.8)
	custom_cam.look_at(stand_pos + Vector3(-0.45, 1.15, 0.0), Vector3.UP)
	for _i in range(12):
		await physics_frame
	await shot("02_tavernkeep_and_stand")

	# 3. Tavernkeep dialog.
	npc_pos = player.global_position + Vector3(1.7, 0.0, -2.0)
	if await talk_to("Tavernkeep") == null:
		push_error("Showcase could not talk to Tavernkeep.")
	else:
		await shot("03_tavernkeep_dialog")
		# 4. Tavernkeep shop.
		if await emit_named("Shop"):
			await create_timer(0.15).timeout
			await shot("04_tavernkeep_shop")
	await close_ui()
	player.PlayerModel.visible = true

	# 5. Eternia Crystal on the stand with Old One's Army / Betsy active.
	player.set_physics_process(false)
	await close_ui()
	player.PlayerModel.visible = true
	player.global_position = stand_pos + Vector3(1.6, 1.0, 1.6)
	scene.MarkBossDefeated("Golem")
	player.ClearMainInventory()
	player.GiveItem("DD2ElderCrystal", 1)
	player.SelectItemById("DD2ElderCrystal")
	player.UseSelectedItem()
	await process_frame
	await physics_frame
	for node in get_nodes_in_group("eternia_crystal"):
		if node is Node3D:
			node.global_position = stand.global_position + Vector3.UP * 1.55
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "Betsy":
			node.set_physics_process(false)
			node.global_position = stand_pos + Vector3(0.5, 4.15, -1.0)
			node.MainSprite.ShowFrame(0)
	if npc != null and is_instance_valid(npc):
		var ground := ground_y(stand_pos.x - 2.2, stand_pos.z - 0.4, stand_pos.y)
		npc.global_position = Vector3(stand_pos.x - 2.2, ground + 1.05, stand_pos.z - 0.4)
		npc.visible = true
		await point_npc_at_camera(npc, stand_pos + Vector3(0.9, 2.4, -5.8))
	custom_cam.fov = 68.0
	custom_cam.current = true
	custom_cam.global_position = stand_pos + Vector3(0.9, 2.95, -5.8)
	custom_cam.look_at(stand_pos + Vector3(-0.2, 3.15, 0.0), Vector3.UP)
	for _i in range(16):
		await physics_frame
	for _i in range(4):
		await process_frame
	await shot("05_eternia_crystal_stand_betsy")

	print("Old One's Army entry showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
