extends SceneTree

# Compares independently generated buffers and checks the real streamed collider.
# Use a disposable XDG_DATA_HOME. The main scene creates a world on first load.
var terrain: VoxelTerrain
var player: CharacterBody3D
var frames_on_floor := 0
var landing_y := 0.0
var has_landed := false
var finishing := false
var start := Time.get_ticks_msec()

func _initialize():
	call_deferred("check_world")

func check_world():
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	terrain = world.get_node("Terrarin")
	player = world.get_node("Player")
	# Keep the player undisturbed by natural spawns while checking streamed floor collision.
	world.get_node("SpawnManager/SpawnTimer").stop()
	player.Health = 100000
	player.HealthMax = 100000
	if root.get_camera_3d() != player.get_node("FollowPlayer") or not terrain.scale.is_equal_approx(Vector3.ONE * 0.5):
		return fail("The player camera or terrain scale is incorrect.")
	var surface = generate(Vector3i(-25, 25, -23), Vector3i(50, 64, 48))
	var inset = generate(Vector3i(-17, 36, -11), Vector3i(32, 32, 32))
	for x in 32:
		for z in 32:
			for y in 32:
				if inset.get_voxel(x, y, z, 0) != surface.get_voxel(x + 8, y + 11, z + 12, 0):
					return fail("Tree or terrain mismatch where chunks overlap.")
	var library = terrain.mesher.library
	var grass = library.get_model_index_from_resource_name("grass")
	var dirt = library.get_model_index_from_resource_name("dirt")
	if surface.get_voxel(25, 25, 23, 0) != grass or surface.get_voxel(25, 26, 23, 0) != 0:
		return fail("Expected a clear spawn above ground at Y=50.")
	for depth in range(1, 5):
		if surface.get_voxel(25, 25 - depth, 23, 0) != dirt:
			return fail("Broken topsoil at depth %s." % depth)
	var trees = count_voxels(surface)
	for id in ["trunk", "leaves"]:
		if trees.get(library.get_model_index_from_resource_name(id), 0) == 0:
			return fail("No %s in the forest." % id)
	var origin = Vector3i(-32, -96, -32)
	var deep = generate(origin, Vector3i(64, 64, 64))
	var underground = count_voxels(deep)
	if underground.get(grass, 0) != 0 or underground.get(0, 0) == 0:
		return fail("Expected caves and no grass below the surface.")
	for id in [current_scene.Tier1Ore.to_lower(), current_scene.Tier2Ore.to_lower(), current_scene.Tier3Ore.to_lower(), current_scene.Tier4Ore.to_lower()]:
		if underground.get(library.get_model_index_from_resource_name(id), 0) == 0:
			return fail("No vein of %s generated." % id)
	var lod1 = generate(origin, Vector3i(32, 32, 32), 1)
	# LOD1 intentionally samples only base terrain (features such as natural moss,
	# herbs and FinalSeedCleanup hardening are LOD0-only passes), so compare the
	# sampled coordinates against the same base terrain at full resolution.
	var base = VoxelBuffer.new()
	base.create(64, 64, 64)
	terrain.generator.InitBaseTerrainForTest(base, origin, 0)
	for z in 32:
		for x in 32:
			for y in 32:
				if lod1.get_voxel(x, y, z, 0) != base.get_voxel(x * 2, y * 2, z * 2, 0):
					return fail("LOD sampling moved an underground feature.")
	# Sky island terrain must exist under the skyware chest at its deterministic height.
	var sky_top: int = current_scene.SkyIslandTopY
	var sky = generate(Vector3i(86, sky_top - 8, -104), Vector3i(24, 16, 16))
	if sky.get_voxel(10, 8, 8, 0) != grass:
		return fail("Sky island top block missing at chest column.")
	if sky.get_voxel(10, 9, 8, 0) != 0:
		return fail("Sky island chest cell should be air above the island top.")
	var sky_dirt = 0
	for yy in range(0, 8):
		if sky.get_voxel(10, yy, 8, 0) == dirt:
			sky_dirt += 1
	if sky_dirt < 1:
		return fail("Sky island has no dirt subsurface.")
	# Starter pond carve: water basin air above a solid floor, bank rim at surface, water volume registered.
	var pond_center: Vector3 = current_scene.StarterPondWorldCenter
	if current_scene.FluidSystem.GetFluidTypeAt(pond_center) != 1:
		return fail("Starter pond water volume is missing at carved basin.")
	# The pond is placed at a seed-derived position near spawn; derive the carved
	# basin and bank cells from the reported world center instead of fixed coords.
	var pond_local: Vector3 = current_scene.Terrain.to_local(pond_center)
	var pond_cx := int(floor(pond_local.x))
	var pond_cz := int(floor(pond_local.z))
	var pond_top := int(round(pond_local.y)) + 1
	var pond_origin := Vector3i(pond_cx - 10, pond_top - 5, pond_cz - 10)
	var pond_gen = generate(pond_origin, Vector3i(24, 10, 24))
	# Interior basin cell at surface level is carved air, the solid floor is three
	# cells below it, and the bank ring at x = pond_cx - 4 is grass at the surface.
	var local_x := pond_cx - pond_origin.x
	var local_z := pond_cz - pond_origin.z
	var local_top := pond_top - pond_origin.y
	if pond_gen.get_voxel(local_x, local_top, local_z, 0) != 0:
		return fail("Starter pond interior was not carved out.")
	if pond_gen.get_voxel(local_x, local_top - 3, local_z, 0) == 0:
		return fail("Starter pond floor is missing.")
	if pond_gen.get_voxel(pond_cx - 4 - pond_origin.x, local_top, local_z, 0) != grass:
		return fail("Starter pond bank rim is not grass at surface.")

	# Vanilla-inspired structures: Dungeon tower + shaft, Jungle Temple, Corruption and Crimson chasms.
	# Site anchors are seed-derived (WorldPlan); structure offsets are relative to each site.
	var progress = current_scene.get_node("WorldProgress")
	var blue_brick = library.get_model_index_from_resource_name("bluedungeonbrick")
	var pink_brick = library.get_model_index_from_resource_name("pinkdungeonbrick")
	var green_brick = library.get_model_index_from_resource_name("greendungeonbrick")
	var lihzahrd = library.get_model_index_from_resource_name("lihzahrdbrick")
	var ebonstone = library.get_model_index_from_resource_name("ebonstone")
	var crimstone = library.get_model_index_from_resource_name("crimstone")
	var flesh = library.get_model_index_from_resource_name("fleshblock")

	var dungeon_site: Vector2i = progress.DungeonSite
	var dungeon_top: int = current_scene.DungeonTopY
	# Dungeon entrance styles vary by seed (legacy keep / tower / dome) and any palette;
	# check the broad entrance volume plus the two subterranean catacomb vault rooms.
	var entrance = generate(Vector3i(dungeon_site.x - 24, dungeon_top - 2, dungeon_site.y - 24), Vector3i(49, 50, 49))
	var entrance_counts = count_voxels(entrance)
	var total_bricks: int = entrance_counts.get(blue_brick, 0) + entrance_counts.get(pink_brick, 0) + entrance_counts.get(green_brick, 0)
	if total_bricks < 500:
		return fail("Dungeon entrance brick structure was not generated (found %d)." % total_bricks)
	var d_pink = generate(Vector3i(dungeon_site.x - 16, dungeon_top - 40, dungeon_site.y - 2), Vector3i(18, 10, 18))
	if count_voxels(d_pink).get(pink_brick, 0) < 40:
		return fail("Dungeon pink catacomb vault was not generated.")
	var d_green = generate(Vector3i(dungeon_site.x, dungeon_top - 62, dungeon_site.y - 14), Vector3i(18, 10, 18))
	if count_voxels(d_green).get(green_brick, 0) < 40:
		return fail("Dungeon green catacomb vault was not generated.")

	var temple_site: Vector2i = progress.TempleSite
	var temple_top: int = current_scene.TempleTopY
	var temple = generate(Vector3i(temple_site.x - 14, temple_top - 12, temple_site.y - 12), Vector3i(26, 14, 24))
	if count_voxels(temple).get(lihzahrd, 0) < 30:
		return fail("Subterranean Jungle Temple LihzahrdBrick structure was not generated.")
	if temple.get_voxel(4, 4, 12, 0) != 0:
		return fail("Subterranean Jungle Temple entrance corridor should be air.")

	var expected_chest_keys := ["Dungeon", "DungeonPink", "DungeonGreen", "JungleTemple"]
	if progress.PlanHasCorruption:
		var corr_site: Vector2i = progress.CorruptionSite
		var corr_top: int = current_scene.CorruptionSurfaceY
		var corr = generate(Vector3i(corr_site.x - 8, corr_top - 12, corr_site.y - 8), Vector3i(17, 16, 17))
		if count_voxels(corr).get(ebonstone, 0) < 20:
			return fail("Corruption Ebonstone chasm was not generated.")
		if corr.get_voxel(8, 7, 8, 0) != 0:
			return fail("Corruption chasm interior should be air.")
		expected_chest_keys.append("Shadow")
	if progress.PlanHasCrimson:
		var crim_site: Vector2i = progress.CrimsonSite
		var crim_top: int = current_scene.CrimsonSurfaceY
		var crim = generate(Vector3i(crim_site.x - 9, crim_top - 12, crim_site.y - 9), Vector3i(19, 18, 19))
		var crim_counts = count_voxels(crim)
		if crim_counts.get(crimstone, 0) < 10 or crim_counts.get(flesh, 0) < 10:
			return fail("Crimson Crimstone/Flesh chasm was not generated.")
		if crim.get_voxel(9, 7, 9, 0) != 0:
			return fail("Crimson chasm interior should be air.")
		expected_chest_keys.append("Crimson")

	# Structure treasure chests sit in air cells above solid structure floors and contain vanilla loot.
	var structure_chests := {}
	for node in get_nodes_in_group("placed_chest"):
		if node.ChestKey in expected_chest_keys:
			structure_chests[node.ChestKey] = node
	for key in expected_chest_keys:
		if not structure_chests.has(key):
			return fail("Missing structure treasure chest: %s." % key)
		var chest = structure_chests[key]
		var vp: Vector3i = chest.VoxelPos
		var cell = generate(vp - Vector3i(1, 1, 1), Vector3i(3, 3, 3))
		if cell.get_voxel(1, 1, 1, 0) != 0:
			return fail("%s chest cell is not air." % key)
		if cell.get_voxel(1, 0, 1, 0) == 0:
			return fail("%s chest has no solid floor beneath it." % key)
		if chest.CountItem("GoldCoin") < 5:
			return fail("%s chest is missing expected loot." % key)
		if chest.get_node_or_null("ChestModel") == null:
			return fail("%s chest is missing its Blender 3D ChestModel." % key)
	if get_nodes_in_group("placed_torch").size() < 8:
		return fail("Structure torches were not placed.")

	# PERF-01: generation uploads the Z-X-Y channel in one bulk byte-array call and
	# remains within a practical frame budget for streaming chunks.
	var generator = terrain.generator
	var batch_before: int = generator.BatchUploadCount
	var fallback_before: int = generator.PerVoxelFallbackCount
	var t0 := Time.get_ticks_usec()
	var timed_chunks := 24
	for i in timed_chunks:
		var timing_origin := Vector3i(-40 + (i % 4) * 16, 20 + ((i / 4) % 3) * 16, -40 + (i / 12) * 16)
		var timed_buffer := generate(timing_origin, Vector3i(16, 16, 16))
		if timed_buffer.get_channel_depth(0) != VoxelBuffer.DEPTH_16_BIT:
			return fail("Timed chunk did not use 16-bit type channel.")
	var elapsed_ms := (Time.get_ticks_usec() - t0) / 1000.0
	if generator.BatchUploadCount - batch_before < timed_chunks:
		return fail("Generator did not use SetChannelFromByteArray for every timed chunk.")
	if generator.PerVoxelFallbackCount != fallback_before:
		return fail("Generator fell back to per-voxel writes.")
	if generator.LastUploadDepthBytes != 2:
		return fail("Timed 16-bit chunks did not report the 2-byte upload path.")
	# Wall-clock budget is only a coarse sanity guard; shared CI hosts running
	# other Godot jobs can slow wall time by an order of magnitude. The structural
	# bulk-upload assertions above are the real PERF-01 correctness check.
	if elapsed_ms / timed_chunks > 500.0:
		return fail("Chunk generation too slow: %.2f ms/chunk" % (elapsed_ms / timed_chunks))
	print("Chunk generation bulk upload: %.3f ms/chunk (%d chunks, 16-bit path)" % [
		elapsed_ms / timed_chunks, timed_chunks])
	var buffer8 := VoxelBuffer.new()
	buffer8.create(16, 16, 16)
	buffer8.set_channel_depth(0, VoxelBuffer.DEPTH_8_BIT)
	var batch8_before: int = generator.BatchUploadCount
	terrain.generator.generate_block(buffer8, Vector3i(-16, 16, -16), 0)
	if generator.BatchUploadCount != batch8_before + 1:
		return fail("8-bit chunk did not use bulk byte-array upload.")
	if generator.PerVoxelFallbackCount != fallback_before:
		return fail("8-bit chunk fell back to per-voxel writes.")
	if generator.LastUploadDepthBytes != 1:
		return fail("8-bit upload did not report the 1-byte path.")

	# PERF-01: WorldSaver packs multiple chunks per region file and avoids loose .chunk files.
	_remove_tree(ProjectSettings.globalize_path("user://Worlds/PerfTest/Chunks"))
	if not current_scene.TestRegionBatchRoundTrip("PerfTest", Vector3i(0, 0, 0), 8):
		return fail("WorldSaver region batch round-trip failed (regions=%d legacy=%d)." % [
			current_scene.LastRegionFileCount, current_scene.LastLegacyChunkFileCount])
	if current_scene.LastRegionBatchChunkCount != 8:
		return fail("WorldSaver batch chunk count mismatch.")
	if current_scene.LastRegionFileCount != 1:
		return fail("Expected 8 chunks packed into 1 region file, got %d." % current_scene.LastRegionFileCount)
	if current_scene.LastLegacyChunkFileCount != 0:
		return fail("WorldSaver wrote loose .chunk files (%d)." % current_scene.LastLegacyChunkFileCount)
	print("WorldSaver region packing: %d chunks -> %d region file(s), %.3f ms, legacy=%d" % [
		current_scene.LastRegionBatchChunkCount, current_scene.LastRegionFileCount,
		current_scene.LastRegionBatchMilliseconds, current_scene.LastLegacyChunkFileCount])

	print("Surface, trees, ores, caves, pond, sky island, dungeon, temple, evil chasms, structure chests, LOD, overlapping buffers and PERF-01 passed")
	# Start the collision-stream wait clock after the synchronous generation checks so
	# slow hosts do not burn the entire budget before physics/collision streaming begins.
	start = Time.get_ticks_msec()

func _remove_tree(path: String) -> void:
	if not DirAccess.dir_exists_absolute(path):
		return
	var dir := DirAccess.open(path)
	if dir == null:
		return
	dir.list_dir_begin()
	var name := dir.get_next()
	while name != "":
		if name != "." and name != "..":
			var child := path.path_join(name)
			if dir.current_is_dir():
				_remove_tree(child)
			else:
				DirAccess.remove_absolute(child)
		name = dir.get_next()
	dir.list_dir_end()
	DirAccess.remove_absolute(path)

func generate(origin: Vector3i, size: Vector3i, lod := 0) -> VoxelBuffer:
	var buffer := VoxelBuffer.new()
	buffer.create(size.x, size.y, size.z)
	terrain.generator.generate_block(buffer, origin, lod)
	return buffer

func count_voxels(buffer: VoxelBuffer) -> Dictionary:
	var counts := {}
	var size := buffer.get_size()
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var id = buffer.get_voxel(x, y, z, 0)
				counts[id] = counts.get(id, 0) + 1
	return counts

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		if not has_landed:
			has_landed = true
			landing_y = player.global_position.y
			if landing_y < 25.5:
				fail("The player fell through the ground (landed at %.3f)." % landing_y)
				return false
		if abs(player.global_position.y - landing_y) < 0.01:
			frames_on_floor += 1
			if frames_on_floor >= 120:
				print("World smoke passed at ", player.global_position)
				finish()
		else:
			frames_on_floor = 0
	elif has_landed and player.global_position.y < landing_y - 0.05:
		fail("The player fell through the ground (%.3f -> %.3f)." % [landing_y, player.global_position.y])
	if Time.get_ticks_msec() - start > 45000:
		fail("Timed out waiting for streamed terrain collision.")
	return false

func finish():
	finishing = true
	current_scene.queue_free()
	await create_timer(0.2).timeout
	quit()

func fail(reason: String):
	push_error(reason)
	quit(1)
