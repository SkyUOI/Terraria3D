extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# TASK-0020 regression suite for natural moss biomes + LongMoss worldgen:
# - three distinct primary moss colors (Green..Purple) mapped by world X thirds
# - seeded neon moss type among Argon/Xenon/Krypton/Violet (TileIDs 539/536/534/625)
# - deterministic cavern moss blobs convert exposed Stone into the styled moss block
# - LongMoss pass places TileID 184 cutouts in air cells adjacent to moss with expected
#   style/support and valid frame variants
# - chunk overlap/sub-buffer generation is seam-consistent; shallow surface chunks stay moss-free

const MOSS_BLOCKS := [
	"GreenMoss", "BrownMoss", "RedMoss", "BlueMoss", "PurpleMoss", "LavaMoss",
	"KryptonMoss", "XenonMoss", "ArgonMoss", "VioletMoss", "RainbowMoss",
]
const MOSS_BRICKS := [
	"GreenMossBrick", "BrownMossBrick", "RedMossBrick", "BlueMossBrick", "PurpleMossBrick",
	"LavaMossBrick", "KryptonMossBrick", "XenonMossBrick", "ArgonMossBrick",
	"VioletMossBrick", "RainbowMossBrick",
]

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.set_physics_process(false)
	world.MossSystem.SimulationEnabled = false
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _gen(world: Node, origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return buf

func _find_blob(gen, neon: bool, min_gx: int, max_gx: int, min_gz: int, max_gz: int) -> Dictionary:
	var best := {}
	var best_dist := 1.0e18
	for gz in range(min_gz, max_gz + 1):
		for gx in range(min_gx, max_gx + 1):
			var info: Dictionary = gen.NaturalMossBlobForTest(gx, gz, neon)
			if not bool(info.get("found", false)):
				continue
			var d := float(info["x"]) * float(info["x"]) + float(info["z"]) * float(info["z"])
			if d < best_dist:
				best = info
				best_dist = d
	return best

func _scan_buffer(world: Node, buf: VoxelBuffer, expected_moss_model: int) -> Dictionary:
	var sz: Vector3i = buf.get_size()
	var ms = world.MossSystem
	var moss_count := 0
	var long_moss_count := 0
	var long_moss_bad_style := 0
	var long_moss_orphans := 0
	var long_moss_variants := {}
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				var m: int = buf.get_voxel(x, y, z, 0)
				if m == 0:
					continue
				if m == expected_moss_model:
					moss_count += 1
					continue
				if not bool(ms.IsLongMossModelForTest(m)):
					continue
				long_moss_count += 1
				long_moss_variants[str(ms.LongMossFrameVariantForModelForTest(m))] = true
				if int(ms.LongMossStyleForModelForTest(m)) != int(ms.LongMossStyleForTileForTest(int(ms.TileIdForBlockForTest(MOSS_BLOCKS[ms.LongMossStyleForModelForTest(m)])))):
					long_moss_bad_style += 1
				var supported := false
				for d in [Vector3i.UP, Vector3i.DOWN, Vector3i.LEFT, Vector3i.RIGHT, Vector3i.FORWARD, Vector3i.BACK]:
					var nx: int = x + d.x
					var ny: int = y + d.y
					var nz: int = z + d.z
					if nx < 0 or ny < 0 or nz < 0 or nx >= sz.x or ny >= sz.y or nz >= sz.z:
						continue
					var nm: int = buf.get_voxel(nx, ny, nz, 0)
					if nm > 0 and int(ms.LongMossStyleForModelForTest(nm)) < 0:
						var support_id := str(ms.BlockIdForModelForTest(nm))
						if support_id in MOSS_BLOCKS or support_id in MOSS_BRICKS:
							supported = true
							break
				if not supported:
					long_moss_orphans += 1
	return {
		"moss": moss_count,
		"long_moss": long_moss_count,
		"bad_style": long_moss_bad_style,
		"orphans": long_moss_orphans,
		"variants": long_moss_variants,
	}

func _count_all_moss_and_long_moss(world: Node, buf: VoxelBuffer) -> int:
	var sz: Vector3i = buf.get_size()
	var moss_models := {}
	for id in MOSS_BLOCKS:
		moss_models[int(world.GetBlockModel(id))] = true
	for id in MOSS_BRICKS:
		moss_models[int(world.GetBlockModel(id))] = true
	var count := 0
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				var m: int = buf.get_voxel(x, y, z, 0)
				if m > 0 and (moss_models.has(m) or bool(world.MossSystem.IsLongMossModelForTest(m))):
					count += 1
	return count

func test_natural_moss_colors_and_patch_generation() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var gen = world.Terrain.generator

	# Vanilla setMoss X-thirds: three distinct primary colors among Green..Purple.
	var left_style := int(gen.PrimaryMossStyleForXForTest(-120))
	var mid_style := int(gen.PrimaryMossStyleForXForTest(0))
	var right_style := int(gen.PrimaryMossStyleForXForTest(120))
	assert_int(left_style).is_between(0, 4)
	assert_int(mid_style).is_between(0, 4)
	assert_int(right_style).is_between(0, 4)
	assert_int(left_style).is_not_equal(mid_style)
	assert_int(left_style).is_not_equal(right_style)
	assert_int(mid_style).is_not_equal(right_style)
	var neon_style := int(gen.NeonMossStyleForTest())
	assert_bool(neon_style in [6, 7, 8, 9]).override_failure_message(
		"Neon moss must be Krypton/Xenon/Argon/Violet (got %d)" % neon_style).is_true()

	# Find a primary blob near the map center; find a blob that actually converts Stone.
	var primary := _find_blob(gen, false, -5, 5, -5, 5)
	assert_bool(primary.get("found", false)).is_true()
	assert_int(int(primary["style"])).is_equal(int(gen.PrimaryMossStyleForXForTest(int(primary["x"]))))
	var primary_style := int(primary["style"])
	var primary_model := int(world.GetBlockModel(MOSS_BLOCKS[primary_style]))
	var p_size := Vector3i(32, 40, 32)
	var p_origin := Vector3i(int(primary["x"]) - 16, int(primary["y"]) - 20, int(primary["z"]) - 16)
	var p_buf := _gen(world, p_origin, p_size)
	var p_scan := _scan_buffer(world, p_buf, primary_model)
	assert_int(int(p_scan["moss"])).override_failure_message(
		"Primary moss blob must convert exposed cavern Stone: %s" % str(primary)).is_greater(0)
	assert_int(int(p_scan["long_moss"])).override_failure_message(
		"LongMoss pass must place fronds around natural moss").is_greater(0)
	assert_int(int(p_scan["orphans"])).override_failure_message(
		"Every generated LongMoss must have an adjacent moss support").is_equal(0)
	assert_int((p_scan["variants"] as Dictionary).size()).is_greater_equal(1)

	# Seam consistency: a 16^3 sub-buffer inside the same region must equal the full buffer.
	var sub_origin := p_origin + Vector3i(8, 8, 8)
	var sub_size := Vector3i(16, 16, 16)
	var sub_buf := _gen(world, sub_origin, sub_size)
	var mismatches := 0
	for z in sub_size.z:
		for x in sub_size.x:
			for y in sub_size.y:
				var full_m: int = p_buf.get_voxel(x + 8, y + 8, z + 8, 0)
				var sub_m: int = sub_buf.get_voxel(x, y, z, 0)
				if full_m != sub_m:
					mismatches += 1
	assert_int(mismatches).override_failure_message(
		"Natural moss/LongMoss chunk overlap mismatch").is_equal(0)

	# Neon moss blob uses the seeded neon style and also receives LongMoss.
	var neon := _find_blob(gen, true, -2, 2, -2, 2)
	assert_bool(neon.get("found", false)).is_true()
	assert_int(int(neon["style"])).is_equal(neon_style)
	var neon_model := int(world.GetBlockModel(MOSS_BLOCKS[neon_style]))
	var n_origin := Vector3i(int(neon["x"]) - 16, int(neon["y"]) - 22, int(neon["z"]) - 16)
	var n_buf := _gen(world, n_origin, Vector3i(32, 44, 32))
	var n_scan := _scan_buffer(world, n_buf, neon_model)
	assert_int(int(n_scan["moss"])).override_failure_message(
		"Neon moss blob must generate its seeded neon moss block").is_greater(0)
	assert_int(int(n_scan["long_moss"])).is_greater(0)
	assert_int(int(n_scan["orphans"])).is_equal(0)

	# Shallow surface/above-ground chunk remains free of natural moss and LongMoss.
	var shallow := _gen(world, Vector3i(-16, 55, -16), Vector3i(32, 24, 32))
	assert_int(_count_all_moss_and_long_moss(world, shallow)).override_failure_message(
		"Shallow surface chunk must not contain natural moss/LongMoss").is_equal(0)

	await Helper.dispose_world(self, world)
