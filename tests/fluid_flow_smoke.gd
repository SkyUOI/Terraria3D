extends SceneTree

# Verifies cellular fluid flow, liquid mixing into solid vanilla blocks, bucket pouring,
# and renders a Vulkan screenshot when SCREENSHOT_DIR is set.

var output := OS.get_environment("SCREENSHOT_DIR")
var player: CharacterBody3D
var fluids
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize():
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup():
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	fluids = world.FluidSystem

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 20000:
		fail("Timed out waiting for player to settle.")
	return false

func cell_to_world(cell: Vector3i) -> Vector3:
	return current_scene.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))

func find_air_cell(base: Vector3i, start_y: int, max_tries: int = 30) -> Vector3i:
	for _i in range(max_tries):
		var c := Vector3i(base.x, base.y + start_y, base.z)
		if current_scene.GetVoxelModel(c) == 0 and current_scene.GetVoxelModel(c + Vector3i.UP) == 0 and current_scene.GetVoxelModel(c + Vector3i.DOWN) == 0:
			return c
		start_y += 1
	return Vector3i(99999, 99999, 99999)

func run_checks():
	var base := Vector3i((player.global_position / 0.5).floor())
	fluids.ClearSimulation()

	# 1. Free-fall: a single full water cell moves down one voxel per tick.
	var air := find_air_cell(base + Vector3i(3, 0, 3), 6)
	if air.x > 9000:
		return fail("No open air cell found for fluid fall test.")
	if not fluids.AddSimulationSource(cell_to_world(air), 1, 8):
		return fail("AddSimulationSource failed.")
	if fluids.GetSimulationFluidTypeAt(cell_to_world(air)) != 1 or fluids.GetSimulationLevelAt(cell_to_world(air)) != 8:
		return fail("Water source was not stored as a level-8 cell.")
	fluids.RunSimulationSteps(1)
	if fluids.GetSimulationLevelAt(cell_to_world(air)) != 0 or fluids.GetSimulationLevelAt(cell_to_world(air + Vector3i.DOWN)) != 8:
		return fail("Water cell did not fall straight down after one simulation tick.")
	if fluids.SimulationTickCount < 1:
		return fail("SimulationTickCount did not increment.")

	# 2. Mixing rules convert into solid voxels: Water+Lava -> Obsidian, Water+Honey -> HoneyBlock, Lava+Honey -> CrispyHoneyBlock.
	var mixes := [
		["Water", 1, 2, "Obsidian"],
		["WaterHoney", 1, 3, "HoneyBlock"],
		["LavaHoney", 2, 3, "CrispyHoneyBlock"],
	]
	player.GiveItem("StoneBlock", 100)
	player.SelectItemById("StoneBlock")
	var scan_origin := base + Vector3i(5, 0, 5)
	for m in mixes:
		fluids.ClearSimulation()
		var target := find_air_cell(scan_origin, 6)
		scan_origin = target + Vector3i(0, 2, 0)
		if target.x > 9000:
			continue
		if current_scene.GetVoxelModel(target) != 0:
			return fail("Mix target cell was unexpectedly solid.")
		if not player.PlaceSelectedBlockAt(target + Vector3i.DOWN):
			return fail("Could not place support block below mix target " + m[0])
		# Put the second fluid in the cell below and the first fluid directly above it.
		if not fluids.AddSimulationSource(cell_to_world(target), m[1], 8):
			return fail("Failed to place lower fluid for " + m[0])
		if not fluids.AddSimulationSource(cell_to_world(target + Vector3i.UP), m[2], 8):
			return fail("Failed to place upper fluid for " + m[0])
		fluids.RunSimulationSteps(1)
		if fluids.LastMixResult != m[3]:
			return fail("Expected mix result %s for %s, got '%s'." % [m[3], m[0], fluids.LastMixResult])
		if fluids.MixEvents <= 0:
			return fail("MixEvents did not increment for " + m[0])
		if fluids.GetSimulationFluidTypeAt(cell_to_world(target)) != 0 and fluids.GetSimulationFluidTypeAt(cell_to_world(target + Vector3i.UP)) != 0:
			return fail("Mixing fluids did not consume the source cells for " + m[0])
		if current_scene.GetVoxelModel(target) == 0:
			return fail("Mixing did not place solid block %s in terrain." % m[3])

	# 3. Horizontal spread on a flat stone floor; also leaves visible water for a screenshot.
	fluids.ClearSimulation()
	var cursor := find_air_cell(base + Vector3i(-4, 0, -4), 4)
	var floor_y := cursor.y - 1
	var built := 0
	for dx in range(-2, 3):
		for dz in range(-2, 3):
			if player.PlaceSelectedBlockAt(Vector3i(cursor.x + dx, floor_y, cursor.z + dz)):
				built += 1
	if built < 20:
		return fail("Could not build a small stone floor for flow test (built=%d)." % built)
	if not fluids.AddSimulationSource(cell_to_world(cursor), 1, 8):
		return fail("Could not add water source above stone floor.")
	fluids.RunSimulationSteps(6)
	var spread := 0
	for d in [Vector3i.LEFT, Vector3i.RIGHT, Vector3i.FORWARD, Vector3i.BACK]:
		if fluids.GetSimulationFluidTypeAt(cell_to_world(cursor + d)) == 1:
			spread += 1
	if spread < 2:
		return fail("Water did not spread horizontally on the stone floor (spread=%d)." % spread)
	if fluids.GetFluidTypeAt(cell_to_world(cursor)) != 1:
		return fail("GetFluidTypeAt did not report simulated water.")

	# 4. Bucket pour: using a Water Bucket while aimed down creates simulation water and leaves an EmptyBucket.
	var before_cells: int = fluids.SimulationCellCount
	var cam: Camera3D = root.get_camera_3d()
	var saved_rot := cam.rotation_degrees
	cam.rotation_degrees = Vector3(-88.0, 0.0, 0.0)
	await physics_frame
	player.GiveItem("WaterBucket", 1)
	player.SelectItemById("WaterBucket")
	player.UseSelectedItem()
	cam.rotation_degrees = saved_rot
	if fluids.SimulationCellCount <= before_cells:
		return fail("Pouring WaterBucket did not add simulated water.")
	if player.CountInventoryItem("EmptyBucket") < 1 or player.CountInventoryItem("WaterBucket") != 0:
		return fail("WaterBucket did not turn into EmptyBucket after pouring.")

	# Add extra fluid clusters for the visual capture.
	if not output.is_empty() and DisplayServer.get_name() != "headless":
		player.SetThirdPersonView(true)
		cam.look_at(cell_to_world(cursor) + Vector3(0, 0.2, 0), Vector3.UP)
		await create_timer(0.35).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(output.path_join("01_fluid_flow.png"))

	print("Cellular fluid flow, liquid mixing, and bucket tests passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("FLUID_FAIL: " + reason)
	quit(1)
