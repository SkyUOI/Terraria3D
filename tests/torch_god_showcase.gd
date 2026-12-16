extends SceneTree

# Rendered Vulkan showcase for COM-20C Torch God:
# 01: authentic vanilla icons/localized names for Torch God's Favor (5043) and all biome
#     torch styles (Torch 8, Demon 433, Ice 974, Bone 3004, Desert 4383, Corrupt 4385,
#     Crimson 4386, Hallowed 4387, Jungle 4388, Mushroom 5293, Shimmer 5353).
# 02: active Torch God minigame: 101 placed torches, extinguished torches, hostile
#     Projectile 949 flames (TorchID.Dust trails/light), Blackout buff icon on the HUD and
#     the Torch hotbar selection in a dark arena.
# 03: Torch God's Favor inventory tooltip + unlocked biome torch swap toggle (Extra_211).
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var torch_god
var cam: Camera3D
var stage := Vector3.ZERO

const TORCH_ENTRIES := [
	["Item_5043.png", "Items.ItemName.TorchGodsFavor"],
	["Item_8.png", "Items.ItemName.Torch"],
	["Item_974.png", "Items.ItemName.IceTorch"],
	["Item_4383.png", "Items.ItemName.DesertTorch"],
	["Item_4385.png", "Items.ItemName.CorruptTorch"],
	["Item_4386.png", "Items.ItemName.CrimsonTorch"],
	["Item_4387.png", "Items.ItemName.HallowedTorch"],
	["Item_4388.png", "Items.ItemName.JungleTorch"],
	["Item_5293.png", "Items.ItemName.MushroomTorch"],
	["Item_5353.png", "Items.ItemName.ShimmerTorch"],
	["Item_433.png", "Items.ItemName.DemonTorch"],
	["Item_3004.png", "Items.ItemName.BoneTorch"],
]

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.45).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _style_label(label: Label, size: int, color: Color = Color.WHITE) -> void:
	label.add_theme_font_size_override("font_size", size)
	label.add_theme_color_override("font_color", color)
	label.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.9))
	label.add_theme_constant_override("outline_size", 2)

func build_icon_panel() -> CanvasLayer:
	var layer := CanvasLayer.new()
	layer.layer = 20
	var dim := ColorRect.new()
	dim.color = Color(0.025, 0.035, 0.06, 0.94)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(center)
	var panel := PanelContainer.new()
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.075, 0.095, 0.14, 0.98)
	style.border_color = Color(0.96, 0.73, 0.36, 0.95)
	style.set_border_width_all(3)
	style.set_corner_radius_all(6)
	style.content_margin_left = 24
	style.content_margin_right = 24
	style.content_margin_top = 18
	style.content_margin_bottom = 18
	panel.add_theme_stylebox_override("panel", style)
	center.add_child(panel)
	var columns := VBoxContainer.new()
	columns.add_theme_constant_override("separation", 12)
	panel.add_child(columns)

	var title_text := str(TranslationServer.translate("Items.ItemName.TorchGodsFavor"))
	var title := Label.new()
	title.text = "%s  ·  %s" % [title_text, str(TranslationServer.translate("Game.BuffName.Blackout"))]
	_style_label(title, 24, Color(1.0, 0.86, 0.55))
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	columns.add_child(title)

	var grid := GridContainer.new()
	grid.columns = 4
	grid.add_theme_constant_override("h_separation", 22)
	grid.add_theme_constant_override("v_separation", 12)
	columns.add_child(grid)
	for entry in TORCH_ENTRIES:
		var item := HBoxContainer.new()
		item.add_theme_constant_override("separation", 10)
		item.custom_minimum_size = Vector2(186, 56)
		var icon := TextureRect.new()
		icon.texture = load("res://resources/images/" + str(entry[0]))
		icon.custom_minimum_size = Vector2(48, 48)
		icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		icon.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
		item.add_child(icon)
		var label := Label.new()
		label.text = str(TranslationServer.translate(str(entry[1])))
		_style_label(label, 16, Color(0.94, 0.96, 1.0))
		label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		item.add_child(label)
		grid.add_child(item)

	var footer := Label.new()
	footer.text = str(TranslationServer.translate("Items.ItemTooltip.TorchGodsFavor"))
	_style_label(footer, 13, Color(0.72, 0.8, 0.93))
	footer.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	columns.add_child(footer)
	return layer

func setup_world(minutes: float = 1320.0, allow_player_process: bool = false) -> Vector3:
	if cam != null and is_instance_valid(cam):
		cam.queue_free()
	if world != null and is_instance_valid(world):
		world.queue_free()
		await create_timer(0.25).timeout
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	torch_god = scene.TorchGod
	torch_god.set_physics_process(false)
	player = scene.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	if not allow_player_process:
		player.set_process(false)
	player.PlayerModel.visible = false
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(minutes)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)
	stage = player.global_position + Vector3(0.0, 18.0, -10.0)
	player.global_position = stage + Vector3(0.0, -2.5, 7.0)
	player.ClearMainInventory()
	await process_frame
	cam = Camera3D.new()
	cam.fov = 58.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 2.2, 11.5)
	cam.look_at(stage + Vector3(0.0, 0.9, 0.0), Vector3.UP)
	await process_frame
	return stage

func place_screen_norm(node: Node3D, nx: float, ny: float, depth: float) -> void:
	if node == null or not is_instance_valid(node):
		return
	var aspect: float = root.size.x / maxf(root.size.y, 1.0)
	var half_h: float = depth * tan(deg_to_rad(cam.fov * 0.5))
	var half_w: float = half_h * aspect
	var center: Vector3 = cam.global_position - cam.global_basis.z * depth
	node.global_position = center + cam.global_basis.x * (nx * half_w) + cam.global_basis.y * (ny * half_h)

func _make_torch(style: int) -> Node3D:
	var torch = load("res://src/PlacedTorch.cs").new()
	torch.TorchStyle = style
	torch.add_to_group("placed_torch")
	world.add_child(torch)
	return torch

func _add_extra_torches(count: int) -> void:
	for i in range(count):
		var torch = _make_torch(0)
		torch.global_position = cam.global_position + cam.global_basis.z * 45.0 + Vector3(i * 0.3, -60.0, 0.0)

func _hover_control(control: Control) -> void:
	if control == null:
		return
	var pos := control.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)
	await process_frame
	await process_frame

func run() -> void:
	# 1. Authentic Torch God's Favor + biome torch item icons and localized names.
	await setup_world(600.0)
	var panel := build_icon_panel()
	root.add_child(panel)
	await shot("01_torch_god_biome_torches")
	panel.queue_free()
	await process_frame

	# 2. Active Torch God minigame: lit/unlit torches, Projectile 949 flames and Blackout HUD.
	await setup_world(1320.0)
	for existing in get_nodes_in_group("placed_torch"):
		if is_instance_valid(existing):
			existing.queue_free()
	await process_frame
	var rows := [-0.44, 0.0, 0.44]
	var cols := [-0.78, -0.52, -0.26, 0.0, 0.26, 0.52, 0.78]
	var col_styles := [0, 0, 0, 0, 9, 16, 21]
	var visible_torches: Array = []
	var row_depths := [6.8, 7.7, 8.6]
	for r in range(3):
		for c in range(7):
			var torch = _make_torch(int(col_styles[c]))
			place_screen_norm(torch, float(cols[c]), float(rows[r]), float(row_depths[r]))
			visible_torches.append(torch)
	_add_extra_torches(80)
	torch_god.StartEventForTest()
	player.ClearMainInventory()
	player.GiveItem("Torch", 64)
	player.GiveItem("TorchGodsFavor", 1)
	player.SelectItemById("Torch")
	player.ApplyBuff("Blackout", 0.02)
	world.get_node("MainGameUI").RefreshAllHud()
	await process_frame

	# Extinguish a spread of visible torches and freeze their flames mid-flight toward the player.
	var flame_indices := [2, 4, 9, 12, 16, 18, 3, 11]
	var flame_norm := [
		[-0.64, -0.18, 4.9], [-0.36, 0.2, 4.3], [-0.08, -0.28, 5.2],
		[0.18, 0.11, 4.1], [0.45, -0.2, 4.7], [0.68, 0.27, 4.4],
		[-0.23, -0.58, 5.4], [0.31, 0.55, 5.1],
	]
	var flames: Array = []
	for idx in range(flame_indices.size()):
		var torch = visible_torches[int(flame_indices[idx])]
		var proj = torch_god.AttackTorchForTest(torch, true)
		if proj != null:
			proj.TargetPlayer = null
			proj.TileCollide = false
			proj.TravelRemaining = 999.0
			proj.Velocity = Vector3(0.55, -0.22, 0.42).normalized() * 15.0
			flames.append(proj)
	await physics_frame
	await physics_frame
	for i in range(flames.size()):
		var flame = flames[i]
		flame.set_physics_process(false)
		var spec = flame_norm[min(i, flame_norm.size() - 1)]
		place_screen_norm(flame, float(spec[0]), float(spec[1]), float(spec[2]))
	# Corrupt/check that a couple of torches are visibly extinguished.
	var unlit_visible := 0
	for torch in visible_torches:
		if not bool(torch.IsLit):
			unlit_visible += 1
	print("Torch God showcase unlit visible torches: %d, flames: %d" % [unlit_visible, flames.size()])
	for _i in range(12):
		await process_frame
	await shot("02_torch_god_event")

	# 3. Torch God's Favor inventory tooltip + unlocked Extra_211 biome torch swap toggle.
	await setup_world(600.0, true)
	player.ClearMainInventory()
	player.GiveItem("TorchGodsFavor", 1)
	player.SelectItemById("TorchGodsFavor")
	player.UseSelectedItem()
	player.ClearMainInventory()
	player.GiveItem("TorchGodsFavor", 1)
	player.GiveItem("Torch", 64)
	player.GiveItem("Wood", 30)
	player.GiveItem("Gel", 12)
	player.GiveItem("CopperPickaxe", 1)
	player.GiveItem("CopperShortsword", 1)
	player.SelectItemById("TorchGodsFavor")
	# Show a few lit biome torches behind the inventory layer.
	var styles := [0, 9, 16, 21]
	for i in range(styles.size()):
		var torch = _make_torch(int(styles[i]))
		place_screen_norm(torch, -0.2 + i * 0.16, -0.08, 5.2)
	var ui = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var slot = ui.find_child("InvSlot_0", true, false)
	await _hover_control(slot)
	var tip = ui.find_child("Tooltip", true, false)
	var toggle = ui.find_child("TorchTypeSwapper", true, false)
	print("Torch God inventory tooltip visible: %s, torch toggle visible: %s" % [
		str(tip != null and tip.visible and tip.is_visible_in_tree()),
		str(toggle != null and toggle.visible and toggle.is_visible_in_tree())])
	for _i in range(8):
		await process_frame
	await shot("03_torch_god_favor_inventory")

	print("Torch God showcase complete.")
	if world != null and is_instance_valid(world):
		world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
