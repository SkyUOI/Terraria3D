extends SceneTree

# Rendered Vulkan visual showcase for the 228 3D voxel hairstyles:
# - 01_archetypes_front_3q: sunlit front 3/4 hero shot (#168 twin buns, vivid magenta)
# - 01b_hair_16_bald_front_3q: #16 bald head (Head_Hair hidden, zero custom mesh)
# - 01c_hair_53_mohawk_side_3q: #53 mohawk (vivid crimson, side 3/4 silhouette)
# - 01d_hair_87_ponytail_back_3q: #87 long ponytail (vivid cyan, back 3/4 torso clearance)
# - 01e_hair_17_afro_front_3q: #17 afro (vivid purple, front 3/4 volume & 4-tone shading)
# - 01f_hair_24_spiky_front_3q: #24 spiky (vivid gold, front 3/4)
# - 01g_hair_209_beard_front_3q: #209 long beard (vivid orange, front 3/4 facial clearance)
# - 01h_hair_178_eyecover_front_3q: #178 long eye-cover hair (vivid teal, front 3/4)
# - 02_character_creation_3d_hair: start_game -> SinglePlayer -> New -> Hair tab (#168 live 3D SubViewport)
# - 03_stylist_live_hair_swap: in-game Stylist Hair Window open while previewing swapped 3D hair & shifted HSL color

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.22).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _set_hair_showcase(style_id: int, hair_hex: String) -> void:
	player.SetCharacterStyleColorsForTest(
		hair_hex, "22aaee", "fac79e", "5ca88f", "806b57", "3d5ca3", "5c3824")
	player.SetHairStyleForTest(style_id)

func _ensure_stylist() -> Node:
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and not npc.is_queued_for_deletion() and str(npc.TypeId) == "Stylist":
			return npc
	if world.SpawnManager != null:
		world.SpawnManager.SpawnNpcNearSpawn("Stylist", 6, -6)
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and not npc.is_queued_for_deletion() and str(npc.TypeId) == "Stylist":
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
			return npc
	return null

func _press_ui_button(root_node: Node, button_name: String) -> bool:
	var btn := root_node.find_child(button_name, true, false) as Button
	if btn == null or not btn.is_visible_in_tree():
		return false
	btn.emit_signal("pressed")
	await process_frame
	await process_frame
	return true

func _click_hair_bar(root_node: Node, bar_name: String, local_x: float) -> bool:
	var bar := root_node.find_child(bar_name, true, false) as Control
	if bar == null or not bar.is_visible_in_tree():
		return false
	var down := InputEventMouseButton.new()
	down.button_index = MOUSE_BUTTON_LEFT
	down.pressed = true
	down.position = Vector2(local_x, 12.0)
	bar.emit_signal("gui_input", down)
	await process_frame
	var up := InputEventMouseButton.new()
	up.button_index = MOUSE_BUTTON_LEFT
	up.pressed = false
	up.position = Vector2(local_x, 12.0)
	bar.emit_signal("gui_input", up)
	await process_frame
	await process_frame
	return true

func _capture_stylist_live_swap(ppos: Vector3) -> void:
	var stylist := _ensure_stylist()
	if stylist == null:
		push_warning("Stylist NPC unavailable for 03_stylist_live_hair_swap")
		return
	var far := ppos + Vector3(220.0, 0.0, 0.0)
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and npc != stylist:
			npc.global_position = far
			npc.visible = false
	stylist.visible = true
	stylist.velocity = Vector3.ZERO
	if stylist.has_node("Ai"):
		stylist.get_node("Ai").set_physics_process(false)
	stylist.set_physics_process(false)
	stylist.global_position = ppos + Vector3(1.7, 0.0, -2.0)
	await physics_frame
	await physics_frame

	# Talk to Stylist in first-person raycast (mirrors test_stylist_hair_window.gd).
	var player_cam := player.get_node("FollowPlayer") as Camera3D
	player_cam.current = true
	player.SetThirdPersonView(false)
	player_cam.look_at(stylist.global_position + Vector3.UP * 0.35)
	await process_frame
	await process_frame
	var center := root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		push_warning("Failed to open Stylist dialog for 03_stylist_live_hair_swap")
		return
	await process_frame
	await _press_ui_button(ui, "HairStyle")
	if not ui.HairWindowOpen:
		push_warning("Failed to open Stylist HairWindow")
		return

	# Advance a page and pick a distinct hairstyle + shift HSL Hue bar so the live swap is obvious.
	await _press_ui_button(ui, "HairNext")
	await _press_ui_button(ui, "HairSlot_8")
	await _click_hair_bar(ui, "HairHueBar", 4.0 + 178.0 * 0.72)

	# Switch back to sunlit external front 3/4 camera framing player beside the open Stylist window.
	player.rotation = Vector3.ZERO
	player.SetThirdPersonView(true)
	stylist.visible = false
	cam.current = true
	cam.global_position = ppos + Vector3(1.35, 0.45, -2.95)
	cam.look_at(ppos + Vector3(-0.35, 0.10, 0.0), Vector3.UP)
	await shot("03_stylist_live_hair_swap")

	await _press_ui_button(ui, "HairCancel")

func _capture_character_creation_3d_hair() -> void:
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	await process_frame
	await process_frame

	var single := menu.get_node("MainButtons/SinglePlayer") as Button
	single.emit_signal("pressed")
	await process_frame
	await process_frame

	var choose = menu.get_node("PlayerChoose")
	var new_btn := choose.find_child("NewButton", true, false) as Button
	if new_btn != null:
		new_btn.emit_signal("pressed")
	await process_frame
	await process_frame

	var hair_tab := choose.find_child("CharTab_2", true, false) as Button
	if hair_tab != null:
		hair_tab.emit_signal("pressed")
	await process_frame
	await process_frame

	var btn_168 := choose.find_child("Hair_168", true, false) as Button
	if btn_168 != null:
		btn_168.emit_signal("pressed")
	var scroll := choose.find_child("HairStyleScroll", true, false) as ScrollContainer
	if scroll != null:
		scroll.scroll_vertical = 520
	for _i in range(6):
		await process_frame
	await shot("02_character_creation_3d_hair")

	menu.queue_free()
	await process_frame
	await process_frame

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 25000:
		push_error("Timed out waiting for player floor.")
		world.queue_free()
		quit(1)
		return

	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.visible = false
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(900.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.rotation = Vector3.ZERO
	player.SetThirdPersonView(true)
	player.ClearEquippedGear()
	player.RefreshAppearance()
	await process_frame
	await process_frame

	var ppos: Vector3 = player.global_position
	cam = Camera3D.new()
	cam.fov = 36.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	var front_3q_pos := ppos + Vector3(1.05, 0.52, -2.55)
	var side_3q_pos := ppos + Vector3(2.15, 0.48, -1.45)
	var back_3q_pos := ppos + Vector3(1.25, 0.52, 2.35)
	var look_target := ppos + Vector3(0.0, 0.22, 0.0)

	# 01: Twin buns (#168) front 3/4 hero shot (vivid magenta).
	cam.global_position = front_3q_pos
	cam.look_at(look_target, Vector3.UP)
	_set_hair_showcase(168, "e048b8")
	await shot("01_archetypes_front_3q")

	# 01b: Bald (#16) front 3/4.
	_set_hair_showcase(16, "8f4d29")
	await shot("01b_hair_16_bald_front_3q")

	# 01c: Mohawk (#53) side 3/4 (vivid crimson).
	cam.global_position = side_3q_pos
	cam.look_at(look_target, Vector3.UP)
	_set_hair_showcase(53, "e03232")
	await shot("01c_hair_53_mohawk_side_3q")

	# 01d: Long ponytail (#87) back 3/4 (vivid cyan).
	cam.global_position = back_3q_pos
	cam.look_at(look_target, Vector3.UP)
	_set_hair_showcase(87, "28b8e8")
	await shot("01d_hair_87_ponytail_back_3q")

	# 01e: Afro (#17) front 3/4 (vivid purple).
	cam.global_position = front_3q_pos
	cam.look_at(look_target, Vector3.UP)
	_set_hair_showcase(17, "8248e0")
	await shot("01e_hair_17_afro_front_3q")

	# 01f: Spiky (#24) front 3/4 (vivid gold).
	_set_hair_showcase(24, "f0c028")
	await shot("01f_hair_24_spiky_front_3q")

	# 01g: Long beard (#209) front 3/4 (vivid orange).
	_set_hair_showcase(209, "e87824")
	await shot("01g_hair_209_beard_front_3q")

	# 01h: Long eye-cover hair (#178) front 3/4 (vivid teal).
	_set_hair_showcase(178, "22c890")
	await shot("01h_hair_178_eyecover_front_3q")

	# 03: In-game Stylist Hair Window live swap (before disposing world).
	await _capture_stylist_live_swap(ppos)

	cam.queue_free()
	world.queue_free()
	await create_timer(0.25).timeout

	# 02: Character Creation 3D SubViewport preview alongside Hair tab grid.
	await _capture_character_creation_3d_hair()

	print("Player hair showcase passed!")
	quit(0)
