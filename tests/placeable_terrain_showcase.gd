extends SceneTree

# Rendered Vulkan showcase for COM-PLACEABLE-TERRAIN-MAPPING (8 new block items + mapping fixes):
# 01: All 8 new placeable terrain block icons in inventory.
# 02: 3D row of the 11 placeable blocks (8 new + Ebonstone/Crimstone/Pearlstone).
# 03: Crafted Sandstone + Flesh Block result inventory with tooltip.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var floor_top := Vector3.ZERO
var fill: OmniLight3D

const NEW_ITEMS := [
	"Sandstone", "FleshBlock", "LihzahrdBrick", "ShimmerBlock", "PearlsandBlock",
	"BlueBrick", "GreenBrick", "PinkBrick",
]
const ALL_BLOCKS := [
	"Sandstone", "FleshBlock", "LihzahrdBrick", "ShimmerBlock", "PearlsandBlock",
	"BlueBrick", "GreenBrick", "PinkBrick", "EbonstoneBlock", "CrimstoneBlock", "PearlstoneBlock",
]

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless": return
	for _i in range(4): await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _hover_control(control: Control) -> void:
	if control == null: return
	var pos := control.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)
	await process_frame
	await process_frame

func setup_world() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor(): break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 100
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"): npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy): enemy.queue_free()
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
	cam = Camera3D.new()
	cam.fov = 58.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	var terrain = world.Terrain
	var p_local: Vector3 = terrain.to_local(player.global_position)
	var floor_x := int(floor(p_local.x))
	var floor_y := int(floor(p_local.y)) + 40
	var floor_z := int(floor(p_local.z)) - 6
	player.global_position = terrain.to_global(Vector3(floor_x, floor_y + 2.85, floor_z + 3))
	await create_timer(4.0).timeout
	for _i in range(20): await process_frame
	var tool = terrain.get_voxel_tool()
	tool.value = int(scene.GetBlockModel("Stone"))
	tool.do_box(Vector3i(floor_x - 42, floor_y - 3, floor_z - 28), Vector3i(floor_x + 42, floor_y, floor_z + 28))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 42, floor_y + 1, floor_z - 28), Vector3i(floor_x + 42, floor_y + 24, floor_z + 28))
	await create_timer(2.5).timeout
	for _i in range(24): await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(0.0, 0.93, 24.0)
	player.velocity = Vector3.ZERO
	player.visible = false
	fill = OmniLight3D.new()
	fill.light_color = Color(1.0, 0.94, 0.9)
	fill.light_energy = 3.2
	fill.omni_range = 34.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 7.0, -3.0)
	cam.global_position = floor_top + Vector3(0.0, 4.2, -11.5)
	cam.look_at(floor_top + Vector3(0.0, 1.4, 0.0), Vector3.UP)
	await create_timer(2.5).timeout
	for _i in range(20): await process_frame

func run() -> void:
	await setup_world()

	# 01: all 8 new block icons.
	player.ClearMainInventory()
	for item_id in NEW_ITEMS: player.GiveItem(str(item_id), 64)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_0", true, false))
	await shot("01_placeable_terrain_inventory")
	var tip = ui.find_child("Tooltip", true, false)
	var tip1: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 02: place each block into the world at floor level as a visible row.
	for i in range(ALL_BLOCKS.size()):
		player.ClearMainInventory()
		player.GiveItem(str(ALL_BLOCKS[i]), 1)
		player.SelectItemById(str(ALL_BLOCKS[i]))
		var local: Vector3 = scene.Terrain.to_local(floor_top)
		var cell := Vector3i(int(floor(local.x)) + (i - 5) * 2, int(floor(local.y)), int(floor(local.z)))
		player.PlaceSelectedBlockAt(cell)
	await create_timer(0.6).timeout
	await shot("02_placed_terrain_blocks_3d")

	# 03: craft Sandstone and Flesh Block.
	player.ClearMainInventory()
	player.GiveItem("SandBlock", 1)
	player.GiveItem("StoneBlock", 1)
	var sandstone_ok := bool(player.CraftItem("Sandstone"))
	player.GiveItem("CrimstoneBlock", 2)
	var flesh_ok := bool(player.CraftItem("FleshBlock"))
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_0", true, false))
	await shot("03_crafted_sandstone_fleshblock")
	print("Placeable terrain showcase complete: items=%d blocks=%d sandstone=%s flesh=%s tooltip=%s" % [
		NEW_ITEMS.size(), ALL_BLOCKS.size(), str(sandstone_ok), str(flesh_ok), str(tip1)])
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
