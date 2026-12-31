extends SceneTree

# Verifies WLD-03: deterministic macro plan sites, Aether/Shimmer generation,
# Hardmode V-strip conversion (both arms + outside band), block conversion tables,
# live progression node and deterministic local biome spread.

var player: CharacterBody3D
var frames_on_floor := 0
var finishing := false
var start_ms := 0
var progress = null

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

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 60000:
		fail("Timed out waiting for player to settle.")
	return false

func generate(origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buffer := VoxelBuffer.new()
	buffer.create(size.x, size.y, size.z)
	current_scene.Terrain.generator.generate_block(buffer, origin, 0)
	return buffer

func count_ids(buffer: VoxelBuffer, ids: Array) -> int:
	var total := 0
	var size: Vector3i = buffer.get_size()
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var id: String = progress.GetBlockIdForModel(buffer.get_voxel(x, y, z, 0))
				if id in ids:
					total += 1
	return total

func air_cell(offset: Vector3i) -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor())
	for dy in range(4, 24):
		var c := base + offset + Vector3i(0, dy, 0)
		if current_scene.GetVoxelModel(c) == 0:
			return c
	return base + offset + Vector3i(0, 12, 0)

func run_checks():
	progress = current_scene.get_node_or_null("WorldProgress")
	if progress == null:
		return fail("WorldProgress node missing from Main scene.")
	var terrain = current_scene.Terrain

	# 1. Deterministic plan metadata and legacy-compatible anchors.
	if progress.PlanSeed != 2111255746:
		return fail("Unexpected plan seed: %d" % progress.PlanSeed)
	if progress.PlanEvil != "Corruption":
		return fail("Fixture Test.wld should use Corruption, got %s." % progress.PlanEvil)
	# Seed-oriented, jittered structure anchors for Test.wld seed 2111255746.
	if progress.DungeonSite != Vector2i(120, -38) or progress.TempleSite != Vector2i(-84, -78) or \
			progress.CorruptionSite != Vector2i(121, 31) or progress.CrimsonSite != Vector2i(-128, 44) or \
			progress.SkyIslandSite != Vector2i(100, -99) or progress.PondSite != Vector2i(-1, 23):
		return fail("Seed-derived structure anchors do not match WorldPlan.")
	var aether: Vector2i = progress.AetherSite
	if abs(aether.x) > 180 or abs(aether.y) > 150:
		return fail("Aether site lies outside macro bounds: %s." % str(aether))
	for site in [progress.DungeonSite, progress.TempleSite, progress.CorruptionSite, progress.CrimsonSite, progress.SkyIslandSite, progress.PondSite, Vector2i.ZERO]:
		if Vector2(aether - site).length() < 28.0:
			return fail("Aether site overlaps another macro site: %s near %s." % [str(aether), str(site)])
	if progress.AetherRadiusXZ < 16 or progress.AetherRadiusY < 8:
		return fail("Aether plan radius is too small.")
	if progress.PlanHardmodeActive:
		return fail("Fresh world should not start in Hardmode progression state.")

	# 2. New progression block models and biome conversion table.
	for block_id in ["Pearlstone", "Pearlsand", "HallowedGrass", "CorruptGrass", "CrimsonGrass", "ShimmerBlock"]:
		if current_scene.GetBlockModel(block_id) <= 0:
			return fail("Missing progression block model: %s." % block_id)
	if progress.ConvertBlockForBiome("Stone", "Hallow") != "Pearlstone" or \
			progress.ConvertBlockForBiome("Grass", "Hallow") != "HallowedGrass" or \
			progress.ConvertBlockForBiome("Sand", "Hallow") != "Pearlsand":
		return fail("Hallow conversion table is incorrect.")
	if progress.ConvertBlockForBiome("Stone", "Corruption") != "Ebonstone" or \
			progress.ConvertBlockForBiome("Grass", "Corruption") != "CorruptGrass":
		return fail("Corruption conversion table is incorrect.")
	if progress.ConvertBlockForBiome("Stone", "Crimson") != "Crimstone" or \
			progress.ConvertBlockForBiome("Grass", "Crimson") != "CrimsonGrass":
		return fail("Crimson conversion table is incorrect.")
	if progress.ConvertBlockForBiome("Wood", "Hallow") != "Wood" or \
			progress.ConvertBlockForBiome("Wood", "Corruption") != "Wood":
		return fail("Non-convertible wood must remain unchanged.")

	# 3. Aether/Shimmer cavern generation is deterministic across overlapping buffers.
	var cy: int = progress.AetherCenterY
	var size := Vector3i(24, 20, 24)
	var origin := Vector3i(aether.x - 12, cy - 10, aether.y - 12)
	var aether_a := generate(origin, size)
	var aether_b := generate(origin, size)
	var overlap_origin := origin + Vector3i(4, 4, 4)
	var aether_c := generate(overlap_origin, Vector3i(12, 10, 12))
	for z in 12:
		for x in 12:
			for y in 10:
				if aether_c.get_voxel(x, y, z, 0) != aether_a.get_voxel(x + 4, y + 4, z + 4, 0):
					return fail("Aether generation mismatch across overlapping buffers.")
	# WORLD-SHIMMER-AETHER: vanilla Aether uses a Pearlstone shell/floor around a recessed
	# Shimmer liquid pool (static FluidType 4 volume), not solid ShimmerBlock terrain.
	var pearl_count := count_ids(aether_a, ["Pearlstone"])
	if pearl_count < 200:
		return fail("Aether cavern is missing Pearlstone shell/floor volume (pearl=%d)." % pearl_count)
	var center_model: int = aether_a.get_voxel(12, 10, 12, 0)
	if center_model != 0:
		return fail("Aether cavern center should be open air above the Shimmer pool.")
	if aether_a.get_voxel(12, 4, 12, 0) != 0:
		return fail("Aether pool surface cell should be a recessed liquid basin.")
	if progress.GetBlockIdForModel(aether_a.get_voxel(12, 0, 12, 0)) != "Pearlstone":
		return fail("Aether pool floor and basement must be Pearlstone.")
	var aether_pool_world: Vector3 = terrain.to_global(Vector3(aether.x + 0.5, cy - 8.0, aether.y + 0.5))
	if int(current_scene.FluidSystem.GetFluidTypeAt(aether_pool_world)) != 4:
		return fail("Aether Shimmer pool static fluid volume is missing (FluidType 4 expected).")
	# Spawn surface must stay free of progression blocks in non-Hardmode generation.
	var spawn_buf := generate(Vector3i(-8, 44, -8), Vector3i(16, 16, 16))
	if count_ids(spawn_buf, ["Pearlstone", "ShimmerBlock", "HallowedGrass", "CorruptGrass", "CrimsonGrass"]) > 0:
		return fail("Spawn area unexpectedly contains Hardmode/Aether progression blocks.")

	# 4. Hardmode V-strip conversion in newly generated chunks: Hallow arm + evil arm, outside Z band untouched.
	var v_hallow: int = progress.VHallowSide
	var v_evil: int = progress.VEvilSide
	var arm_depth := 48
	var arm_width: int = progress.VSurfaceHalfWidth
	var arm_depth_max: int = progress.VDepth
	var arm_x: int = int(round(arm_width - arm_depth * float(arm_width) / arm_depth_max))
	var hx := v_hallow * arm_x
	var ex := v_evil * arm_x
	var surface_h: int = progress.GetSurfaceHeightAt(hx, 0)
	var surface_e: int = progress.GetSurfaceHeightAt(ex, 0)
	var hallow_origin := Vector3i(hx - 8, surface_h - arm_depth - 8, -4)
	var evil_origin := Vector3i(ex - 8, surface_e - arm_depth - 8, -4)
	var hsize := Vector3i(16, 16, 9)
	var hallow_before := generate(hallow_origin, hsize)
	var evil_before := generate(evil_origin, hsize)
	if count_ids(hallow_before, ["HallowedGrass", "Pearlstone", "Pearlsand"]) > 0:
		return fail("Hallow V-strip blocks existed before Hardmode activation.")
	var evil_blocks := ["Ebonstone", "CorruptGrass"] if progress.PlanEvil == "Corruption" else ["Crimstone", "CrimsonGrass"]
	if count_ids(evil_before, evil_blocks) > 0:
		return fail("Evil V-strip blocks existed before Hardmode activation.")

	progress.ApplyHardmodeNow()
	if not progress.HardmodeApplied or not progress.PlanHardmodeActive:
		return fail("ApplyHardmodeNow did not activate progression.")
	progress.ProcessPendingVStrip(1000000)
	if progress.PendingVStripCount != 0:
		return fail("Hardmode live V-strip queue did not drain.")

	var hallow_after := generate(hallow_origin, hsize)
	var hallow_after2 := generate(hallow_origin, hsize)
	var hallow_converted := count_ids(hallow_after, ["HallowedGrass", "Pearlstone", "Pearlsand"])
	if hallow_converted < 8:
		return fail("Hallow V-strip arm did not convert generated terrain (converted=%d)." % hallow_converted)
	if hallow_converted != count_ids(hallow_after2, ["HallowedGrass", "Pearlstone", "Pearlsand"]):
		return fail("Hardmode V-strip generation is not deterministic.")
	var evil_after := generate(evil_origin, hsize)
	var evil_converted := count_ids(evil_after, evil_blocks)
	if evil_converted < 8:
		return fail("Evil V-strip arm did not convert generated terrain (converted=%d)." % evil_converted)

	var outside_origin := Vector3i(hx - 8, surface_h - arm_depth - 8, 12)
	var outside := generate(outside_origin, hsize)
	if count_ids(outside, ["HallowedGrass", "Pearlstone", "Pearlsand"]) > 0:
		return fail("Hardmode V-strip converted cells outside its 3D Z band.")

	# 5. Deterministic local biome spread converts adjacent base blocks and protects wood.
	var tool: VoxelTool = terrain.get_voxel_tool()
	var evil_grass := "CorruptGrass" if progress.PlanEvil == "Corruption" else "CrimsonGrass"
	var evil_stone := "Ebonstone" if progress.PlanEvil == "Corruption" else "Crimstone"
	var spread_center := air_cell(Vector3i(4, 4, 6))
	var evil_row_ids := [evil_stone, "Stone", "Grass", "Wood", "Stone"]
	var evil_row_cells: Array[Vector3i] = []
	for i in range(evil_row_ids.size()):
		var c := spread_center + Vector3i(i, 0, 0)
		tool.set_voxel(c, current_scene.GetBlockModel(evil_row_ids[i]))
		evil_row_cells.append(c)
	var hallow_center := spread_center + Vector3i(0, 0, 5)
	var hallow_row_ids := ["Pearlstone", "Stone", "Sand", "Grass", "Dirt", "Wood"]
	var hallow_cells: Array[Vector3i] = []
	for i in range(hallow_row_ids.size()):
		var c := hallow_center + Vector3i(i, 0, 0)
		tool.set_voxel(c, current_scene.GetBlockModel(hallow_row_ids[i]))
		hallow_cells.append(c)

	var spread_a: int = progress.SpreadAroundCells(spread_center, 6, 128)
	var spread_b: int = progress.SpreadAroundCells(hallow_center, 6, 128)
	if spread_a + spread_b <= 0:
		return fail("Hardmode spread converted no cells in the seeded test rows.")
	if current_scene.GetVoxelBlockId(evil_row_cells[0]) != evil_stone:
		return fail("Evil spread seed changed unexpectedly.")
	if current_scene.GetVoxelBlockId(evil_row_cells[1]) != evil_stone:
		return fail("Evil spread did not convert adjacent Stone to %s." % evil_stone)
	if current_scene.GetVoxelBlockId(evil_row_cells[2]) != evil_grass:
		return fail("Evil spread did not convert adjacent Grass to %s." % evil_grass)
	if current_scene.GetVoxelBlockId(evil_row_cells[3]) != "Wood":
		return fail("Evil spread converted protected Wood.")
	if current_scene.GetVoxelBlockId(evil_row_cells[4]) != "Stone":
		return fail("Evil spread crossed protected Wood to convert separated Stone.")
	if current_scene.GetVoxelBlockId(hallow_cells[1]) != "Pearlstone":
		return fail("Hallow spread did not convert adjacent Stone to Pearlstone.")
	if current_scene.GetVoxelBlockId(hallow_cells[2]) != "Pearlsand":
		return fail("Hallow spread did not convert adjacent Sand to Pearlsand.")
	if current_scene.GetVoxelBlockId(hallow_cells[3]) != "HallowedGrass":
		return fail("Hallow spread did not convert adjacent Grass to HallowedGrass.")
	if current_scene.GetVoxelBlockId(hallow_cells[4]) != "HallowedGrass":
		return fail("Hallow spread did not convert Dirt next to HallowedGrass.")
	if current_scene.GetVoxelBlockId(hallow_cells[5]) != "Wood":
		return fail("Hallow spread converted protected Wood.")
	if progress.SpreadConvertedCells <= 0:
		return fail("SpreadConvertedCells did not increment.")

	print("Macro world plan, deterministic Aether, Hardmode V-strip and biome spread passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("WORLD_PLAN_FAIL: " + reason)
	quit(1)
