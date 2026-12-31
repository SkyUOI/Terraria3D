extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLDGEN-REMIX-NATURAL-LIFE-CRYSTALS:
# Vanilla WorldGen.LifeCrystals / AddLifeCrystal generates natural LifeCrystalBlock
# (TileID 12) cave-floor hearts in Remix worlds in the random Y range worldSurface..
# maxTilesY-400 (excluded from the Remix mushroom layer and Underworld).
# Compressed 3D mapping: deterministic point-wise placement on cave floors below the
# worldSurface line Y=6 in the inverted roof (depth 0..191) and the relocated surface
# band (depth 221..329), evaluated with RemixBaseBlock for exact chunk seams.

func _write_world_file() -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_world_file()
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for Remix player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _gen(world: Node, origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return buf

func _id(progress: Node, m: int) -> String:
	return "Air" if m == 0 else str(progress.GetBlockIdForModel(m))

func _scan_crystals(world: Node, progress: Node, origin: Vector3i, size: Vector3i) -> Dictionary:
	var buf := _gen(world, origin, size)
	var anchor_model := int(world.GetBlockModel("LifeCrystalBlock"))
	var part_model := int(world.GetBlockModel("LifeCrystalBlockPart"))
	var count := 0
	var bad_surface := 0
	var bad_band := 0
	var bad_support := 0
	var bad_structure := 0
	var first_cell := Vector3i.ZERO
	var first_found := false
	for z in size.z:
		for x in size.x:
			for y in size.y:
				# Count 2x2 tile objects once via the bottom-left anchor cell model.
				# Cropped anchors at the buffer edge are validated by the overlap-seam test.
				if int(buf.get_voxel(x, y, z, 0)) != anchor_model:
					continue
				if x + 1 >= size.x or y + 1 >= size.y:
					continue
				count += 1
				var cell := origin + Vector3i(x, y, z)
				if int(buf.get_voxel(x + 1, y, z, 0)) != part_model or \
						int(buf.get_voxel(x, y + 1, z, 0)) != part_model or \
						int(buf.get_voxel(x + 1, y + 1, z, 0)) != part_model:
					bad_structure += 1
				for offset in [Vector2i(0, 0), Vector2i(1, 0), Vector2i(0, 1), Vector2i(1, 1)]:
					var c := cell + Vector3i(offset.x, offset.y, 0)
					var depth := int(progress.GetSurfaceHeightAt(c.x, c.z)) - c.y
					var in_roof := depth >= 0 and depth < 192 and c.y <= 6
					var in_band := depth > 220 and depth < 330
					if not in_roof and not in_band:
						if depth <= 0 or depth > 220:
							bad_surface += 1
						else:
							bad_band += 1
				if not first_found:
					first_found = true
					first_cell = cell
					# Probe the supporting floor under both bottom-row columns in the buffer.
					if y == 0 or x + 1 >= size.x or \
							int(buf.get_voxel(x, y - 1, z, 0)) == 0 or \
							int(buf.get_voxel(x + 1, y - 1, z, 0)) == 0:
						bad_support += 1
	return {
		"count": count, "bad_surface": bad_surface, "bad_band": bad_band,
		"bad_support": bad_support, "bad_structure": bad_structure,
		"first": first_cell if first_found else Vector3i.ZERO,
	}

func _assert_overlap_equal(world: Node, origin: Vector3i, size: Vector3i, label: String) -> void:
	var full := _gen(world, origin, size)
	var off := Vector3i(3, 3, 3)
	var sub_size := Vector3i(10, 10, 10)
	var sub := _gen(world, origin + off, sub_size)
	for z in sub_size.z:
		for x in sub_size.x:
			for y in sub_size.y:
				if sub.get_voxel(x, y, z, 0) != full.get_voxel(x + off.x, y + off.y, z + off.z, 0):
					assert_bool(false).override_failure_message(
						"%s LifeCrystal chunk seam mismatch at (%d,%d,%d)" % [label, x, y, z]).is_true()
					return

func test_remix_natural_life_crystals_roof_surface_band_and_seams() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_true()
	var playable := int(progress.GetPlayableSurfaceHeightAt(0, 0))
	assert_int(playable).is_equal(-170)

	# 1. Inverted roof caves below worldSurface line Y=6 (depth 107..154 around center).
	var roof_stats := _scan_crystals(world, progress,
		Vector3i(-48, -120, -32), Vector3i(96, 48, 64))
	assert_int(int(roof_stats["count"])).override_failure_message(
		"Remix inverted roof caves below worldSurface line must generate LifeCrystalBlock hearts").is_greater(0)
	assert_int(int(roof_stats["bad_surface"]) + int(roof_stats["bad_band"])).is_equal(0)
	assert_int(int(roof_stats["bad_support"])).is_equal(0)
	assert_int(int(roof_stats["bad_structure"])).override_failure_message(
		"every Remix roof crystal anchor must have its three 2x2 part cells").is_equal(0)

	# 2. Relocated surface-band caves (depth 271..318 around center).
	var band_stats := _scan_crystals(world, progress,
		Vector3i(-48, -270, -32), Vector3i(96, 48, 64))
	assert_int(int(band_stats["count"])).override_failure_message(
		"Remix relocated surface-band caves must generate LifeCrystalBlock hearts").is_greater(0)
	assert_int(int(band_stats["bad_surface"]) + int(band_stats["bad_band"])).is_equal(0)
	assert_int(int(band_stats["bad_support"])).is_equal(0)
	assert_int(int(band_stats["bad_structure"])).override_failure_message(
		"every Remix surface-band crystal anchor must have its three 2x2 part cells").is_equal(0)

	# 3. Relocated surface top and mushroom layer must stay clear of natural crystals.
	var surface_probe := _gen(world, Vector3i(-16, playable + 1, -16), Vector3i(32, 4, 32))
	var surface_top_crystals := 0
	for z in 32:
		for x in 32:
			for y in 4:
				if _id(progress, int(surface_probe.get_voxel(x, y, z, 0))) == "LifeCrystalBlock":
					surface_top_crystals += 1
	assert_int(surface_top_crystals).override_failure_message(
		"Remix natural LifeCrystals must not replace the relocated surface top air layer").is_equal(0)
	var mushroom_stats := _scan_crystals(world, progress,
		Vector3i(-32, -292, -32), Vector3i(64, 32, 64))
	# The mushroom band test region around worldY -292..-261 at center depth 311..342 overlaps
	# the top of the mushroom layer only when depth >=330; reject rows that ended up there via
	# bad_band (allowed bands are roof or relocated surface band only).
	assert_int(int(mushroom_stats["bad_band"]) + int(mushroom_stats["bad_surface"])).is_equal(0)

	# 4. Sub-buffer seam equality around both bands (including crystal floor support).
	_assert_overlap_equal(world, Vector3i(-48, -120, -32), Vector3i(24, 24, 24), "RemixRoof")
	_assert_overlap_equal(world, Vector3i(-24, -264, -16), Vector3i(24, 24, 24), "RemixSurfaceBand")

	print("Remix LifeCrystal test: roof=%d band=%d roof_first=%s band_first=%s bad_surface=%d bad_band=%d bad_support=%d bad_structure=%d" % [
		int(roof_stats["count"]), int(band_stats["count"]), str(roof_stats["first"]),
		str(band_stats["first"]), int(roof_stats["bad_surface"]) + int(band_stats["bad_surface"]),
		int(roof_stats["bad_band"]) + int(band_stats["bad_band"]),
		int(roof_stats["bad_support"]) + int(band_stats["bad_support"]),
		int(roof_stats["bad_structure"]) + int(band_stats["bad_structure"])])
	await Helper.dispose_world(self, world)
