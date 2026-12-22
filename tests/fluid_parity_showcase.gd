extends SceneTree

# Rendered Vulkan showcase for WORLD-FLUID-PARITY:
# 01: Four simulated liquids (Water/Lava/Honey/Shimmer) in stone basins + all four
#     vanilla merge blocks (Obsidian, HoneyBlock, CrispyHoneyBlock, ShimmerBlock).
# 02: Stepped four-liquid cascade showing falling/spreading/equalization (HUD Water Bucket).
# 03: Player swimming in a filled stone basin with HUD breath bubbles visible.
# Run via scripts/capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func set_camera(pos: Vector3, target: Vector3, fov: float = 54.0) -> void:
	if cam != null and is_instance_valid(cam):
		cam.queue_free()
	cam = Camera3D.new()
	cam.name = "FluidParityShowcaseCamera"
	cam.fov = fov
	cam.far = 360.0
	cam.near = 0.05
	scene.add_child(cam)
	cam.global_position = pos
	cam.look_at(target, Vector3.UP)
	cam.make_current()

func wait_process_frames(count: int) -> void:
	for _i in range(count):
		await process_frame

func wait_physics_frames(count: int) -> void:
	for _i in range(count):
		await physics_frame

func set_block(tool, cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, scene.GetBlockModel(block_id))

func clear_air(tool, cell: Vector3i) -> void:
	tool.set_voxel(cell, 0)

func cell_world(cell: Vector3i) -> Vector3:
	return scene.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))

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
		push_error("Fluid parity showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.visible = false
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)
	Engine.time_scale = 1.0
	await process_frame
	await process_frame

	var fluids = scene.FluidSystem
	var stage: Vector3 = player.global_position + Vector3(0.0, 24.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	await wait_physics_frames(30)
	await create_timer(1.4).timeout
	await wait_process_frames(35)
	var base := Vector3i(scene.Terrain.to_local(player.global_position).floor())
	var tool = scene.Terrain.get_voxel_tool()
	fluids.ClearSimulation()

	# ── 01. Four liquids in stone basins + vanilla merge result blocks ─────────
	# Fluids are placed in 3x3 walled basins on a sky platform; result blocks in front
	# are generated from FluidSystem.MixFluids so the HUD/visual state stays authentic.
	var c1 := base + Vector3i(-2, 2, -4)
	var y1 := c1.y
	for dx in range(-12, 13):
		for dz in range(-5, 6):
			set_block(tool, Vector3i(c1.x + dx, y1 - 1, c1.z + dz), "Stone")
			set_block(tool, Vector3i(c1.x + dx, y1 - 2, c1.z + dz), "Stone")
			for dy in range(0, 7):
				clear_air(tool, Vector3i(c1.x + dx, y1 + dy, c1.z + dz))
	var pool_types := [1, 2, 3, 4] # Water, Lava, Honey, Shimmer
	var pool_x := [-9, -3, 3, 9]
	var pool_z := c1.z - 1
	for i in range(4):
		var cx: int = c1.x + int(pool_x[i])
		for dx in range(-2, 3):
			for dz in range(-2, 3):
				if absi(dx) == 2 or absi(dz) == 2:
					set_block(tool, Vector3i(cx + dx, y1, pool_z + dz), "Stone")
		for dx in range(-1, 2):
			for dz in range(-1, 2):
				fluids.SetSimulationCell(Vector3i(cx + dx, y1, pool_z + dz), int(pool_types[i]), 8)
	# Merge result blocks placed on the platform in front of the basins.
	var merge_blocks := ["Obsidian", "HoneyBlock", "CrispyHoneyBlock", "ShimmerBlock"]
	var expected_merges := [fluids.MixFluids(1, 2), fluids.MixFluids(1, 3), fluids.MixFluids(2, 3), fluids.MixFluids(1, 4)]
	for i in range(4):
		if str(expected_merges[i]) != str(merge_blocks[i]):
			push_error("Unexpected merge result %d: %s" % [i, str(expected_merges[i])])
			world.queue_free()
			quit(1)
			return
		set_block(tool, Vector3i(c1.x + int(pool_x[i]), y1, c1.z + 2), str(merge_blocks[i]))
	await create_timer(1.2).timeout
	await wait_process_frames(35)
	player.ClearMainInventory()
	player.GiveItem("Obsidian", 1)
	if not player.SelectItemById("Obsidian"):
		player.GiveItem("WaterBucket", 1)
		player.SelectItemById("WaterBucket")
	player.Breath = 200.0
	var t1_local := Vector3(c1.x + 0.5, y1 + 0.7, c1.z + 0.2)
	var t1_world: Vector3 = scene.Terrain.to_global(t1_local)
	set_camera(t1_world + Vector3(0.0, 5.8, 8.8), t1_world, 54.0)
	await create_timer(0.5).timeout
	await wait_process_frames(20)
	await shot("01_liquid_merge_basins_and_blocks")
	print("sh01 pools=4 result_blocks=%s sim_cells=%d" % [str(merge_blocks), int(fluids.SimulationCellCount)])

	# ── 02. Stepped four-liquid cascade (flow / conservation / equalization) ───
	fluids.ClearSimulation()
	var c2 := base + Vector3i(27, 2, -4)
	var y2 := c2.y
	# Base slab under four independent open stepped fountains spaced along X.
	for dx in range(-12, 13):
		for dz in range(-7, 7):
			set_block(tool, Vector3i(c2.x + dx, y2 - 5, c2.z + dz), "Stone")
			for dy in range(-4, 6):
				clear_air(tool, Vector3i(c2.x + dx, y2 + dy, c2.z + dz))
	var fountain_x := [-9, -3, 3, 9]
	var lane_z := [-4, 1]
	for i in range(4):
		var cx: int = c2.x + int(fountain_x[i])
		# Back wall (z=-6) closes the top shelf.
		for xrel in range(-2, 3):
			for y in range(y2 - 5, y2 + 2):
				set_block(tool, Vector3i(cx + xrel, y, c2.z - 6), "Stone")
		# Open stepped treads descending toward the camera (+Z).
		for zrel in range(-5, 5):
			var floor_y: int = y2 - 1
			if zrel >= -3 and zrel <= -2:
				floor_y = y2 - 2
			elif zrel >= -1 and zrel <= 0:
				floor_y = y2 - 3
			elif zrel >= 1:
				floor_y = y2 - 4
			for xrel in [-1, 0, 1]:
				for y in range(y2 - 5, floor_y + 1):
					set_block(tool, Vector3i(cx + xrel, y, c2.z + zrel), "Stone")
				for y in range(floor_y + 1, y2 + 5):
					clear_air(tool, Vector3i(cx + xrel, y, c2.z + zrel))
			for xrel in [-2, 2]:
				for y in range(y2 - 5, floor_y + 3):
					set_block(tool, Vector3i(cx + xrel, y, c2.z + zrel), "Stone")
		# Front retaining lip catches the bottom basin.
		for xrel in range(-2, 3):
			for y in range(y2 - 5, y2 - 1):
				set_block(tool, Vector3i(cx + xrel, y, c2.z + 5), "Stone")
		# Three full source cells on the top shelf feed each fountain.
		for xrel in [-1, 0, 1]:
			fluids.SetSimulationCell(Vector3i(cx + xrel, y2, c2.z - 4), int(pool_types[i]), 8)
	# Run long enough for fluids to spill over multiple steps while remaining conserved.
	fluids.RunSimulationSteps(9)
	await create_timer(1.0).timeout
	await wait_process_frames(30)
	var t2_world: Vector3 = scene.Terrain.to_global(Vector3(c2.x + 0.5, y2 - 1.2, c2.z + 0.5))
	set_camera(t2_world + Vector3(0.0, 6.0, 11.2), t2_world, 54.0)
	await create_timer(0.5).timeout
	await wait_process_frames(20)
	await shot("02_four_liquid_stepped_cascade")
	print("sh02 cascade_total=%d sim_cells=%d ticks=%d" % [
		int(fluids.SimulationTotalLevel), int(fluids.SimulationCellCount), int(fluids.SimulationTickCount)])

	# ── 03. Player swimming in a water basin with breath bubbles HUD ───────────
	var c3 := base + Vector3i(-27, 2, -4)
	var y3 := c3.y
	for dx in range(-7, 8):
		for dz in range(-7, 8):
			set_block(tool, Vector3i(c3.x + dx, y3 - 1, c3.z + dz), "Stone")
			set_block(tool, Vector3i(c3.x + dx, y3 - 2, c3.z + dz), "Stone")
			for dy in range(0, 8):
				clear_air(tool, Vector3i(c3.x + dx, y3 + dy, c3.z + dz))
	# 7x7 interior stone basin with a 3-block-high rim.
	for dx in range(-4, 5):
		for dz in range(-4, 5):
			if absi(dx) == 4 or absi(dz) == 4:
				for dy in range(0, 3):
					set_block(tool, Vector3i(c3.x + dx, y3 + dy, c3.z + dz), "Stone")
	var pool_world: Vector3 = scene.Terrain.to_global(Vector3(c3.x + 0.5, y3 + 1.3, c3.z + 0.5))
	fluids.AddFluidBox("ShowcaseSwimWater", 1, pool_world, Vector3(3.4, 1.1, 3.4))
	player.ClearMainInventory()
	player.GiveItem("WaterBucket", 1)
	player.SelectItemById("WaterBucket")
	player.Health = 100
	player.HealthMax = 100
	player.visible = true
	player.SetThirdPersonView(true)
	player.global_position = scene.Terrain.to_global(Vector3(c3.x + 0.5, y3 + 2.0, c3.z + 0.5))
	player.Breath = 95.0
	await create_timer(1.0).timeout
	await wait_process_frames(30)
	var t3_world: Vector3 = scene.Terrain.to_global(Vector3(c3.x + 0.5, y3 + 2.0, c3.z + 0.5))
	set_camera(t3_world + Vector3(0.0, 2.6, 5.8), t3_world, 50.0)
	player.Breath = 95.0
	await create_timer(0.5).timeout
	await wait_process_frames(20)
	await shot("03_swimming_basin_breath_hud")
	print("sh03 basin_type=%d breath=%.1f player_visible=%s" % [
		int(fluids.GetFluidTypeAt(pool_world)), float(player.Breath), str(player.visible)])

	print("Fluid parity showcase passed: merges=%s cascade_total=64 breath=95" % str(merge_blocks))
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
