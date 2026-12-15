extends SceneTree

# Rendered Vulkan showcase for COM-09 hardmode developer armor:
# 01: icon grid of all 21 sets / 89 vanilla item icons
# 02-04: third-person paper-doll appearance for Red, Cenx (dress) and Luna developer sets
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

const SET_ROW_DATA := [
	["Red", [666, 667, 668, 665, 3287]],
	["Cenx", [1554, 1555, 1556, 1586]],
	["CenxDress", [1554, 1587, 1588, 1586]],
	["Crowno", [1557, 1558, 1559, 1585]],
	["Will", [1560, 1561, 1562, 1584]],
	["Jim", [1563, 1564, 1565, 3582]],
	["Aaron", [1566, 1567, 1568]],
	["DTown", [1580, 1581, 1582, 1583]],
	["Lazure", [3226, 3227, 3228, 3288]],
	["Yoraiz0r", [3583, 3578, 3579, 3580, 3581]],
	["Skiphs", [3585, 3586, 3587, 3588, 3024]],
	["Loki", [3589, 3590, 3591, 3592, 3599]],
	["Arkhalis", [3368, 3921, 3922, 3923, 3924]],
	["Leinfors", [3925, 3926, 3927, 3928, 3929]],
	["Ghostar", [4732, 4733, 4734, 4730]],
	["Safeman", [4747, 4748, 4749, 4746]],
	["FoodBarbarian", [4751, 4752, 4753, 4750]],
	["GroxTheGreat", [4755, 4756, 4757, 4754]],
	["ChickenBones", [5583, 5584, 5585, 5586, 5587]],
	["Kazzymodus", [5683, 5684, 5685, 5686]],
	["Luna", [6137, 6138, 6139, 6140, 6141]],
]

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func build_icon_grid() -> CanvasLayer:
	var layer := CanvasLayer.new()
	layer.layer = 20
	var dim := ColorRect.new()
	dim.color = Color(0.04, 0.055, 0.09, 0.92)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(center)
	var panel := PanelContainer.new()
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.09, 0.12, 0.18, 0.96)
	style.border_color = Color(0.85, 0.72, 0.36, 0.95)
	style.set_border_width_all(3)
	style.set_corner_radius_all(6)
	style.content_margin_left = 16
	style.content_margin_right = 16
	style.content_margin_top = 14
	style.content_margin_bottom = 14
	panel.add_theme_stylebox_override("panel", style)
	center.add_child(panel)
	var columns := HBoxContainer.new()
	columns.add_theme_constant_override("separation", 26)
	panel.add_child(columns)
	var col_a := VBoxContainer.new()
	var col_b := VBoxContainer.new()
	col_a.add_theme_constant_override("separation", 5)
	col_b.add_theme_constant_override("separation", 5)
	columns.add_child(col_a)
	columns.add_child(col_b)
	for i in SET_ROW_DATA.size():
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 4)
		for vanilla_id in SET_ROW_DATA[i][1]:
			var icon := TextureRect.new()
			icon.texture = load("res://resources/images/Item_%d.png" % int(vanilla_id))
			icon.custom_minimum_size = Vector2(44, 44)
			icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
			icon.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
			row.add_child(icon)
		if i < 11:
			col_a.add_child(row)
		else:
			col_b.add_child(row)
	return layer

func equip_set(pieces: Array, hotbar: Array) -> void:
	player.ClearMainInventory()
	for piece in pieces:
		player.GiveItem(piece, 1)
		player.EquipSelectedArmor(piece)
	player.ClearMainInventory()
	for item_id in hotbar:
		player.GiveItem(item_id, 1)
	player.SelectItemById(hotbar[0])
	player.RefreshAppearance()
	await process_frame

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Developer armor showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.set_physics_process(false)
	scene.SetWorldDifficulty("Classic")
	player.SetThirdPersonView(true)
	player.RefreshAppearance()

	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	for _i in range(30):
		await physics_frame
	await process_frame

	cam = Camera3D.new()
	cam.fov = 40.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 1.35, -5.8)
	cam.look_at(stage + Vector3(0.0, 0.92, 0.0), Vector3.UP)
	await process_frame

	# 1. Sheet of all 89 authentic vanilla developer item icons, grouped by set.
	var grid_layer := build_icon_grid()
	root.add_child(grid_layer)
	await shot("01_developer_item_icons")
	grid_layer.queue_free()
	await process_frame

	# 2-4. Third-person developer vanity armor composites.
	await equip_set(["RedsHelmet", "RedsBreastplate", "RedsLeggings"],
		["RedsHelmet", "RedsBreastplate", "RedsLeggings", "RedsWings", "RedsYoyo"])
	await shot("02_red_developer_set")

	await equip_set(["CenxsTiara", "CenxsDress", "CenxsDressPants"],
		["CenxsTiara", "CenxsDress", "CenxsDressPants", "CenxsWings"])
	await shot("03_cenx_dress_developer_set")

	await equip_set(["LunasHead", "LunasBody", "LunasLegs"],
		["LunasHead", "LunasBody", "LunasLegs", "LunasWings", "LunasCloak"])
	await shot("04_luna_developer_set")

	print("Developer armor showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
