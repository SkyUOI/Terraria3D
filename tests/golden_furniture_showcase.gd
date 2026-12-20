extends SceneTree

# Rendered Vulkan showcase for COM-20E Golden furniture / GoldenPlatform / GoldenChest /
# Pirate Minecart. All three shots share one staged golden gallery room:
# 01: all 18 golden furniture drops + GoldenChest placed with authentic Item_* pixel
#     billboards/chest_gold model on a hammerable GoldenPlatform floor with stone wall.
# 02: third-person player riding the Pirate Minecart (Extra_127 3-frame sheet) on the
#     GoldenPlatform gallery floor.
# 03: Golden Chest 40-slot storage UI opened in the gallery room.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var golden_chest: Node = null
var room_origin := Vector3i.ZERO

# 18 golden furniture drops + GoldenChest arranged as 7 + 7 + 5 across the gallery.
const GOLDEN_ROWS := [
	[["GoldenBed", 3], ["GoldenDresser", 7], ["GoldenPiano", 11], ["GoldenBookcase", 15],
		["GoldenSofa", 19], ["GoldenBathtub", 23], ["GoldenTable", 27]],
	[["GoldenWorkbench", 3], ["GoldenClock", 7], ["GoldenSink", 11], ["GoldenChandelier", 15],
		["GoldenLamp", 19], ["GoldenToilet", 23], ["GoldenDoor", 27]],
	[["GoldenChest", 3], ["GoldenChair", 7], ["GoldenLantern", 11],
		["GoldenCandelabra", 15], ["GoldenCandle", 19]],
]

const ROW_Z := [2, 10, 18]

const HOTBAR_ITEMS := [
	"GoldenChair", "GoldenDoor", "GoldenTable", "GoldenBed", "GoldenChest",
	"GoldenLamp", "GoldenChandelier", "GoldenClock", "PirateMinecart", "GoldenPlatform",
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

func setup_world() -> void:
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
	player.SetThirdPersonView(false)
	player.PlayerModel.visible = false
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

func build_golden_room(width: int, depth: int, wall_height: int) -> void:
	var terrain = world.Terrain
	var p_local: Vector3 = terrain.to_local(player.global_position)
	# Build well above the forest canopy so the gallery reads cleanly against the sky.
	var origin := Vector3i(int(floor(p_local.x)) - width / 2, int(floor(p_local.y)) + 90, int(floor(p_local.z)) - 3)
	room_origin = origin
	# Move the hidden player up first so the VoxelViewer streams the sky chunk before edits.
	player.global_position = terrain_global(Vector3(origin.x + width * 0.5, origin.y + 3.0, origin.z + depth * 0.5))
	await create_timer(0.8).timeout
	var tool = terrain.get_voxel_tool()
	var platform_model: int = int(world.GetBlockModel("GoldenPlatform"))
	var stone_model: int = int(world.GetBlockModel("Stone"))
	for x in range(width):
		for z in range(depth):
			tool.set_voxel(Vector3i(origin.x + x, origin.y, origin.z + z), platform_model)
	for x in range(width):
		for y in range(1, wall_height + 1):
			tool.set_voxel(Vector3i(origin.x + x, origin.y + y, origin.z), stone_model)
	await create_timer(0.8).timeout
	for _i in range(8):
		await process_frame
	# Hammer two front corners into vanilla GoldenPlatform slope shapes (0 -> 2 -> 3).
	player.GiveItem("WoodenHammer", 1)
	player.SelectItemById("WoodenHammer")
	for _i in range(20):
		await physics_frame
	var corner_a := Vector3i(origin.x, origin.y, origin.z + depth - 1)
	var corner_b := Vector3i(origin.x + width - 1, origin.y, origin.z + depth - 1)
	player.HammerVoxelAt(corner_a)
	player.HammerVoxelAt(corner_a)
	player.HammerVoxelAt(corner_b)
	player.ClearMainInventory()

func place_golden_item(item_id: String, cell: Vector3i) -> void:
	# Ensure the placement cell is air even if terrain/foliage reaches this height.
	var tool = world.Terrain.get_voxel_tool()
	if item_id == "GoldenDoor":
		tool.set_voxel(cell + Vector3i.DOWN, world.GetBlockModel("Stone"))
		tool.set_voxel(cell + Vector3i.UP * 3, world.GetBlockModel("Stone"))
		for y in 3:
			tool.set_voxel(cell + Vector3i.RIGHT + Vector3i.UP * y, 0)
	tool.set_voxel(cell, 0)
	tool.set_voxel(cell + Vector3i(0, 1, 0), 0)
	tool.set_voxel(cell + Vector3i(0, 1, 0) * 2, 0)
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectItemById(item_id)
	if not player.PlaceSelectedBlockAt(cell):
		push_error("Showcase could not place " + item_id)
		return
	if item_id == "GoldenChest":
		for node in get_nodes_in_group("placed_chest"):
			if is_instance_valid(node) and str(node.ChestKey) == "Golden":
				golden_chest = node

func fill_hotbar(selected_id: String) -> void:
	player.ClearMainInventory()
	for item_id in HOTBAR_ITEMS:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById(selected_id)
	ui.RefreshAllHud()

func build_gallery() -> void:
	await setup_world()
	await build_golden_room(30, 24, 6)
	var origin := room_origin
	var floor_y: int = origin.y
	for row in range(GOLDEN_ROWS.size()):
		for entry in GOLDEN_ROWS[row]:
			var item_id := str(entry[0])
			var cx: int = int(entry[1])
			var cell := Vector3i(origin.x + cx, floor_y + 1, origin.z + int(ROW_Z[row]))
			place_golden_item(item_id, cell)
	for _i in range(4):
		await process_frame
	# Keep the hidden player near the room so the voxel light grid centers on it.
	player.global_position = terrain_global(Vector3(origin.x + 15.0, floor_y + 3.0, origin.z + 17.0))
	fill_hotbar("GoldenTable")
	set_gallery_camera()
	await create_timer(0.8).timeout
	for _i in range(20):
		await process_frame

func set_gallery_camera() -> void:
	var origin := room_origin
	var floor_y: int = origin.y
	cam.fov = 58.0
	var target := Vector3(origin.x + 15.0, floor_y + 2.4, origin.z + 10.0)
	var viewport_size: Vector2 = root.size
	var aspect := viewport_size.x / maxf(viewport_size.y, 1.0)
	# Pull back on 4:3 viewports so all seven gallery columns stay inside the frame.
	var fit := maxf(1.0, 1.62 / aspect)
	cam.global_position = terrain_global(target + Vector3(0.0, 4.6, 21.5) * fit)
	cam.look_at(terrain_global(target), Vector3.UP)

func stage_minecart_shot() -> void:
	var origin := room_origin
	var floor_y: int = origin.y
	# Front-center of the golden gallery floor, clear of all furniture rows.
	var p_local := Vector3(origin.x + 15.5, floor_y + 2.85, origin.z + 21.4)
	player.global_position = terrain_global(p_local)
	player.SetThirdPersonView(true)
	player.PlayerModel.visible = true
	fill_hotbar("PirateMinecart")
	player.UseSelectedItem()
	await physics_frame
	await physics_frame
	# Re-select the minecart for the HUD (does not toggle the mount off).
	player.SelectItemById("PirateMinecart")
	ui.RefreshAllHud()
	cam.fov = 56.0
	var viewport_size: Vector2 = root.size
	var aspect := viewport_size.x / maxf(viewport_size.y, 1.0)
	var fit := maxf(1.0, 1.62 / aspect)
	cam.global_position = terrain_global(p_local + Vector3(6.4, 2.5, 10.4) * fit)
	cam.look_at(terrain_global(p_local + Vector3(0.0, -0.1, 0.0)), Vector3.UP)
	await create_timer(0.5).timeout
	for _i in range(15):
		await process_frame

func run() -> void:
	await build_gallery()
	await shot("01_golden_furniture_room")
	await stage_minecart_shot()
	await shot("02_pirate_minecart_golden_platform")
	# Open the Golden Chest UI last so mouse mode only switches Visible and never
	# recaptures on a minimized X11 capture window.
	if player.SpecialEquip.IsMounted:
		player.ToggleMount()
	player.SetThirdPersonView(false)
	fill_hotbar("GoldenTable")
	set_gallery_camera()
	await create_timer(0.4).timeout
	if golden_chest != null:
		ui.OpenChest(golden_chest)
		for _i in range(6):
			await process_frame
		await shot("03_golden_chest_storage")
	print("Golden furniture showcase complete: mounted=%s kind=%s cart_visible=%s sprite=%s parent=%s" % [
		str(player.SpecialEquip.IsMounted), str(player.SpecialEquip.ActiveMountKind),
		str(player.SpecialEquip.PirateMinecartMountVisible),
		str(player.SpecialEquip.PirateMinecartMountSpriteName),
		str(player.SpecialEquip.get_node_or_null("PirateMinecartMount"))])
	if world != null and is_instance_valid(world):
		world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
