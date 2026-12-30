extends SceneTree

# Rendered showcase for MINING-HAMMER-ROTATE-MECHANISMS:
# Two rows of vanilla wiring mechanisms (tile 137 traps, tile 424 junction box,
# tile 442 projectile pressure pads) before and after real WoodenHammer rotations.
# Cyan markers show each device's current frameX facing.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D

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

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	var ui = world.get_node("MainGameUI")
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 32
	viewer.view_distance_vertical_ratio = 0.8
	var grounded := 0
	for _i in range(1200):
		await physics_frame
		grounded = grounded + 1 if player.is_on_floor() else 0
		if grounded >= 20:
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	ui.visible = false
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	player.visible = false
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	for _i in range(30):
		await physics_frame

	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var stage := base + Vector3i(1, 24, 5)
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(stage.x - 10, stage.y - 5, stage.z - 6), Vector3(20, 14, 16))):
			break
		await physics_frame
	# Clear a compact stage, build a stone backdrop and a deep front apron floor.
	for x in range(stage.x - 9, stage.x + 10):
		for y in range(stage.y - 4, stage.y + 8):
			for z in range(stage.z - 5, stage.z + 8):
				tool.set_voxel(Vector3i(x, y, z), 0)
	var stone := int(world.GetBlockModel("Stone"))
	for x in range(stage.x - 8, stage.x + 9):
		for z in range(stage.z - 2, stage.z + 7):
			tool.set_voxel(Vector3i(x, stage.y - 1, z), stone)
		for y in range(stage.y - 1, stage.y + 7):
			tool.set_voxel(Vector3i(x, y, stage.z - 2), stone)
	var wiring = world.Wiring
	var top_z := stage.z
	var cells := {}
	var specs := [
		[-5, 1, "DartTrap"],
		[-2, 1, "SuperDartTrap"],
		[1, 1, "SpikyBallTrap"],
		[4, 1, "SpearTrap"],
		[-5, 3, "JunctionBox"],
		[-2, 3, "ProjectilePressurePad"],
		[1, 3, "ProjectilePressurePad"],
		[4, 3, "VenomDartTrap"],
	]
	for spec in specs:
		var cell := Vector3i(stage.x + int(spec[0]), stage.y + int(spec[1]), top_z)
		cells[str(spec[2]) + str(spec[0])] = cell
		if not bool(wiring.AddDevice(cell, str(spec[2]))):
			print("Hammer rotation showcase failed adding ", spec[2])
			quit(1)
			return
	# Pad supports: right solid for one, up solid for the other, so each can rotate.
	tool.set_voxel(cells["ProjectilePressurePad-2"] + Vector3i.RIGHT, stone)
	tool.set_voxel(cells["ProjectilePressurePad1"] + Vector3i.UP, stone)

	var center: Vector3 = world.Terrain.to_global(
		Vector3(stage.x - 0.5, stage.y + 2.5, top_z + 0.5))
	var cam := Camera3D.new()
	cam.fov = 42.0
	cam.keep_aspect = Camera3D.KEEP_WIDTH
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = center + Vector3(0.0, 1.2, 10.6)
	cam.look_at(center + Vector3(0.0, 0.1, 0.0), Vector3.UP)
	cam.make_current()
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 2.4
	fill.omni_range = 16.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = world.Terrain.to_global(Vector3(stage.x - 0.5, stage.y + 4.5, top_z + 4.0))
	await create_timer(4.0).timeout
	for _i in range(30):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(15):
		await physics_frame
	await shot("01_before_hammer_rotation")

	player.ClearMainInventory()
	player.GiveItem("WoodenHammer", 1)
	player.SelectItemById("WoodenHammer")
	# Real Player hammer calls produce the visible frame changes.
	var strikes := {
		"DartTrap-5": 1,
		"SuperDartTrap-2": 2,
		"SpikyBallTrap1": 1,
		"SpearTrap4": 2,
		"JunctionBox-5": 2,
		"ProjectilePressurePad-2": 1,
		"ProjectilePressurePad1": 1,
		"VenomDartTrap4": 3,
	}
	for key in strikes:
		var cell: Vector3i = cells[key]
		for _n in range(int(strikes[key])):
			if not bool(player.HammerVoxelAt(cell)):
				print("Hammer rotation showcase failed striking ", key)
				quit(1)
				return
		await process_frame
	await shot("02_after_hammer_rotation")
	print("Hammer rotation showcase complete frames=",
		wiring.GetDeviceFrameXAt(cells["DartTrap-5"]), ",",
		wiring.GetDeviceFrameXAt(cells["SuperDartTrap-2"]), ",",
		wiring.GetDeviceFrameXAt(cells["SpikyBallTrap1"]), ",",
		wiring.GetDeviceFrameXAt(cells["SpearTrap4"]), ",",
		wiring.GetDeviceFrameXAt(cells["JunctionBox-5"]), ",",
		wiring.GetDeviceFrameXAt(cells["ProjectilePressurePad-2"]), ",",
		wiring.GetDeviceFrameXAt(cells["ProjectilePressurePad1"]), ",",
		wiring.GetDeviceFrameXAt(cells["VenomDartTrap4"]))
	quit(0)
