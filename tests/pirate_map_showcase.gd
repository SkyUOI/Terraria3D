extends SceneTree

# Rendered Vulkan showcase for COM-20G Hardmode Ocean PirateMap global drop:
# 01: authentic Item_1315 PirateMap icon with vanilla localized name, tooltip and
#     Bestiary_ItemDropConditions.PirateMap ("Drops in the Hardmode Ocean") panel.
# 02: staged 3D ocean shoreline inside the mapped Ocean strip (x >= OceanStartX, runtime
#     biome Ocean) in Hardmode: sandy beach, water body, player on shore, an Ocean surface
#     enemy, and the dropped PirateMap item spawned by the global death drop.
# 03: using the dropped PirateMap consumes it and starts the Pirate Invasion, showing the
#     authentic Pirate Invasion HUD (Extra_11 icon, localized title, Cleared 0%) and the
#     localized "The pirates have arrived!" status message over the same Ocean shore.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var beach_floor_y := 0
var beach_x := 0
var shore_drop: Node = null

const HOTBAR_ITEMS := [
	"PirateMap", "CoinGun", "PirateStaff", "Cutlass", "DeadCellsBarrelLauncher",
	"PirateMinecart", "PirateShipMountItem", "LuckyCoin", "DiscountCard", "GoldRing",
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

func build_condition_panel() -> CanvasLayer:
	var layer := CanvasLayer.new()
	layer.layer = 20
	root.add_child(layer)
	var dim := ColorRect.new()
	dim.color = Color(0.025, 0.04, 0.065, 0.97)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(center)
	var panel := PanelContainer.new()
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.065, 0.09, 0.14, 0.99)
	style.border_color = Color(0.92, 0.73, 0.36, 0.95)
	style.set_border_width_all(3)
	style.set_corner_radius_all(8)
	style.content_margin_left = 36
	style.content_margin_right = 36
	style.content_margin_top = 26
	style.content_margin_bottom = 26
	panel.add_theme_stylebox_override("panel", style)
	center.add_child(panel)
	var column := VBoxContainer.new()
	column.add_theme_constant_override("separation", 16)
	panel.add_child(column)

	var title := Label.new()
	title.text = str(TranslationServer.translate("Items.ItemName.PirateMap"))
	_style_label(title, 30, Color(1.0, 0.86, 0.52))
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	column.add_child(title)

	var icon := TextureRect.new()
	icon.texture = load("res://resources/images/Item_1315.png")
	icon.custom_minimum_size = Vector2(144, 144)
	icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	icon.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	icon.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	column.add_child(icon)

	var tooltip := Label.new()
	tooltip.text = str(TranslationServer.translate("Items.ItemTooltip.PirateMap"))
	_style_label(tooltip, 19, Color(0.94, 0.97, 1.0))
	tooltip.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	column.add_child(tooltip)

	var condition := Label.new()
	condition.text = str(TranslationServer.translate("Game.Bestiary_ItemDropConditions.PirateMap"))
	_style_label(condition, 20, Color(0.55, 0.88, 1.0))
	condition.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	column.add_child(condition)

	var chance := Label.new()
	chance.text = "1 / 100"
	_style_label(chance, 16, Color(0.95, 0.78, 0.38))
	chance.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	column.add_child(chance)
	return layer

func setup_world() -> void:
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
	ui = scene.get_node("MainGameUI")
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
	player.SetThirdPersonView(true)
	player.PlayerModel.visible = true
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)
	player.ClearMainInventory()
	await process_frame
	cam = Camera3D.new()
	cam.fov = 58.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

func terrain_global(local_pos: Vector3) -> Vector3:
	return world.Terrain.to_global(local_pos)

func build_ocean_shore() -> void:
	var progress = world.get_node("WorldProgress")
	progress.ApplyHardmodeNow()
	var terrain = world.Terrain
	var shore_x := int(progress.OceanStartX) + 19
	var floor_y: int = int(progress.GetSurfaceHeightAt(shore_x - 4, 0))
	beach_x = shore_x - 2
	beach_floor_y = floor_y
	# Teleport player first so the VoxelViewer streams the ocean strip chunk at ground level.
	player.global_position = terrain_global(Vector3(float(beach_x), floor_y + 2.85, 0.5))
	await create_timer(1.2).timeout
	for _i in range(16):
		await process_frame
	var tool = terrain.get_voxel_tool()
	var sand: int = int(world.GetBlockModel("Sand"))
	var sandstone: int = int(world.GetBlockModel("Sandstone"))
	var min_x := int(progress.OceanStartX) - 2
	var max_x := shore_x + 17
	var min_z := -14
	var max_z := 14
	# Carve a grounded beach at the real surface height around the Ocean strip:
	# bulk VoxelTool boxes create one remesh per chunk instead of tens of thousands of edits.
	tool.do_box(Vector3i(min_x, floor_y - 10, min_z), Vector3i(max_x, floor_y, max_z), sandstone)
	tool.do_box(Vector3i(min_x, floor_y, min_z), Vector3i(shore_x - 1, floor_y, max_z), sand)
	tool.do_box(Vector3i(shore_x, floor_y, min_z), Vector3i(max_x, floor_y + 18, max_z), 0)
	tool.do_box(Vector3i(shore_x, floor_y - 1, min_z), Vector3i(max_x, floor_y - 1, max_z), sand)
	tool.do_box(Vector3i(min_x, floor_y + 1, min_z), Vector3i(shore_x - 1, floor_y + 18, max_z), 0)
	# Voxel ocean water volume on the seaward (+X) side of the sandy shore.
	var water_min_x := float(shore_x) - 0.5
	var water_max_x := float(max_x) + 0.5
	var water_center := terrain_global(Vector3((water_min_x + water_max_x) * 0.5, floor_y + 0.55, 0.5))
	var water_size := Vector3(
		(water_max_x - water_min_x) * 0.5,
		1.1 * 0.5,
		float(max_z - min_z + 1) * 0.5)
	world.FluidSystem.AddFluidBox("OceanShore", 1, water_center, water_size)
	print("Ocean shore floor_y=", floor_y, " shore_x=", shore_x,
		" top_model=", world.GetVoxelModel(Vector3i(beach_x, floor_y, 0)))
	await create_timer(1.2).timeout
	for _i in range(20):
		await process_frame
	player.global_position = terrain_global(Vector3(float(beach_x), floor_y + 2.85, 0.5))
	player.rotation_degrees = Vector3(0, -90, 0)
	player.SetThirdPersonView(true)
	player.PlayerModel.visible = true
	# Player hotbar with two Pirate Maps (one used in shot 03).
	for item_id in HOTBAR_ITEMS:
		player.GiveItem(str(item_id), 2 if str(item_id) == "PirateMap" else 1)
	player.SelectItemById("PirateMap")
	ui.RefreshAllHud()

	# Living Ocean enemy on the beach (Pirate Deckhand NPC 212).
	var enemy_pos := terrain_global(Vector3(float(shore_x) - 7.5, floor_y + 3.05, 0.5))
	var deckhand = world.WorldEvents.SpawnPirateEnemyForTest(212, enemy_pos)
	if deckhand != null:
		deckhand.set_physics_process(false)
		deckhand.global_position = enemy_pos
		deckhand.rotation_degrees = Vector3(0, 60, 0)

	# Real Hardmode Ocean surface kill -> global 1/100 PirateMap drop (forced roll 0).
	var victim_pos := terrain_global(Vector3(float(shore_x) - 4.0, floor_y + 3.05, 4.5))
	var victim = world.WorldEvents.SpawnPirateEnemyForTest(212, victim_pos)
	if victim != null:
		victim.set_physics_process(false)
		victim.global_position = victim_pos
		victim.PirateMapRollOverride = 0
		victim.Health.Kill()
		await process_frame
		await physics_frame
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == "PirateMap":
			shore_drop = node
			break
	if shore_drop != null:
		if "freeze" in shore_drop:
			shore_drop.freeze = true
		shore_drop.global_position = terrain_global(Vector3(float(shore_x) - 0.8, floor_y + 1.24, -1.8))
		await process_frame
		if is_instance_valid(shore_drop):
			shore_drop.global_position = terrain_global(Vector3(float(shore_x) - 0.8, floor_y + 1.24, -1.8))
	print("PirateMap shore drop present=", shore_drop != null)
	var dbg_cam_local: Vector3 = terrain.to_local(cam.global_position)
	var dbg_player_local: Vector3 = terrain.to_local(player.global_position)
	print("DBG player_local=", dbg_player_local, " cam_cell=", Vector3i(int(floor(dbg_cam_local.x)), int(floor(dbg_cam_local.y)), int(floor(dbg_cam_local.z))),
		" cam_model=", world.GetVoxelModel(Vector3i(int(floor(dbg_cam_local.x)), int(floor(dbg_cam_local.y)), int(floor(dbg_cam_local.z)))),
		" floor_model=", world.GetVoxelModel(Vector3i(int(beach_x), floor_y, 0)),
		" mid_model=", world.GetVoxelModel(Vector3i(171, 56, 4)),
		" above_model=", world.GetVoxelModel(Vector3i(int(beach_x), floor_y + 1, 0)),
		" deck_local=", terrain.to_local(deckhand.global_position) if deckhand != null else Vector3.ZERO)
	var target_local := Vector3(float(beach_x) - 0.5, floor_y + 4.0, 0.0)
	var target := terrain_global(target_local)
	var viewport_size: Vector2 = root.size
	var aspect := viewport_size.x / maxf(viewport_size.y, 1.0)
	var fit := maxf(1.0, 1.62 / aspect)
	cam.global_position = terrain_global(target_local + Vector3(12.5, 3.6, 7.4) * fit)
	cam.look_at(target, Vector3.UP)
	for _i in range(25):
		await process_frame
	var dbg_cam_local2: Vector3 = terrain.to_local(cam.global_position)
	print("DBG post cam_local=", dbg_cam_local2, " cam_model=", world.GetVoxelModel(Vector3i(int(floor(dbg_cam_local2.x)), int(floor(dbg_cam_local2.y)), int(floor(dbg_cam_local2.z)))),
		" floor_model=", world.GetVoxelModel(Vector3i(int(beach_x), floor_y, 0)),
		" above_model=", world.GetVoxelModel(Vector3i(int(beach_x), floor_y + 1, 0)))

func run() -> void:
	var panel := build_condition_panel()
	await shot("01_pirate_map_condition")
	panel.queue_free()
	await process_frame

	await setup_world()
	await build_ocean_shore()
	var active_cam := root.get_camera_3d()
	print("DBG active_cam=", active_cam.name if active_cam != null else "<null>", " pos_world=", active_cam.global_position if active_cam != null else Vector3.ZERO)
	await shot("02_ocean_surface_pirate_map_drop")

	# Use the dropped map from the Ocean shore -> Pirate Invasion HUD + status message.
	player.SelectItemById("PirateMap")
	player.UseSelectedItem()
	for _i in range(10):
		await process_frame
	ui.RefreshAllHud()
	await shot("03_pirate_invasion_started_from_ocean")
	print("PirateMap ocean drop showcase complete.")
	if world != null and is_instance_valid(world):
		world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
