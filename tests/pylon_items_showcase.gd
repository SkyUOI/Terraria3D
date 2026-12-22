extends SceneTree

# Rendered Vulkan showcase for Teleportation Pylon items:
# 01: Inventory with all 11 pylon item icons.
# 02: 3D lineup of all eleven placed pylon families.
# 03: Pylon network panel opened from the Forest Pylon (all 11 families listed).
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
const ITEMS := [
	"TeleportationPylonPurity", "TeleportationPylonJungle", "TeleportationPylonDesert",
	"TeleportationPylonSnow", "TeleportationPylonHallow", "TeleportationPylonUnderground",
	"TeleportationPylonOcean", "TeleportationPylonMushroom", "TeleportationPylonVictory",
	"TeleportationPylonUnderworld", "TeleportationPylonShimmer",
]
const FAMILIES := [
	"Purity", "Jungle", "Hallow", "Underground", "Ocean", "Desert",
	"Snow", "Mushroom", "Victory", "Underworld", "Shimmer",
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

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor(): break
	world.get_node("SpawnManager/SpawnTimer").stop()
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

	var cam := Camera3D.new()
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
	tool.value = int(world.GetBlockModel("Stone"))
	tool.do_box(Vector3i(floor_x - 42, floor_y - 3, floor_z - 28), Vector3i(floor_x + 42, floor_y, floor_z + 28))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 42, floor_y + 1, floor_z - 28), Vector3i(floor_x + 42, floor_y + 24, floor_z + 28))
	await create_timer(2.5).timeout
	for _i in range(24): await process_frame
	var floor_top: Vector3 = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(0.0, 0.93, 24.0)
	player.velocity = Vector3.ZERO
	player.visible = false
	var fill := OmniLight3D.new()
	fill.light_color = Color(1.0, 0.94, 0.9)
	fill.light_energy = 3.2
	fill.omni_range = 34.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 7.0, -3.0)
	cam.global_position = floor_top + Vector3(0.0, 4.4, -11.0)
	cam.look_at(floor_top + Vector3(0.0, 1.5, 0.0), Vector3.UP)
	await create_timer(2.5).timeout
	for _i in range(20): await process_frame

	# 01: all 11 pylon item icons in inventory.
	player.ClearMainInventory()
	for item_id in ITEMS: player.GiveItem(str(item_id), 1)
	player.SelectItemById("TeleportationPylonPurity")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await create_timer(0.35).timeout
	await shot("01_pylon_items_inventory")
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 02: all eleven 3D pylon families lined up in a single row.
	var pylons := []
	for i in range(FAMILIES.size()):
		var pylon = load("res://src/PlacedPylon.cs").new()
		pylon.PylonType = FAMILIES[i]
		pylon.VoxelPos = Vector3i(floor_x + (i - 5) * 4, floor_y + 1, floor_z)
		world.add_child(pylon)
		pylon.global_position = floor_top + Vector3((i - 5) * 1.18, 0.0, 0.0)
		pylons.append(pylon)
	cam.global_position = floor_top + Vector3(0.0, 3.2, -16.5)
	cam.look_at(floor_top + Vector3(0.0, 0.85, 0.0), Vector3.UP)
	await create_timer(0.8).timeout
	await shot("02_placed_pylon_3d_lineup")

	# 03: pylon network panel opened from the Forest Pylon.
	ui.visible = true
	ui.OpenPylonPanel(pylons[0])
	await process_frame
	await process_frame
	await shot("03_pylon_network_panel")
	var panel_entries: int = ui.find_children("PylonEntry_*", "", true, false).size()
	print("Pylon items showcase complete: items=%d families=%d entries=%d" % [ITEMS.size(), pylons.size(), panel_entries])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
