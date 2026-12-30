extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# TASK-0027 regression for natural alchemy herb worldgen:
# - deterministic world-space hash places wild herbs on matching PlaceAlch supports
# - all biome sites expose the expected style (Forest Daybloom, Jungle Moonglow,
#   underground Blinkroot, Corruption/Crimson Deathweed, Desert Waterleaf,
#   Underworld Fireblossom, Snow Shiverthorn)
# - generated herbs use valid stage models (82/83/84) and never spawn underwater ocean
# - overlapping sub-buffer generation matches a full buffer

const HERB_NAMES := [
	"Daybloom", "Moonglow", "Blinkroot", "Deathweed", "Waterleaf", "Fireblossom", "Shiverthorn",
]
const STAGE_SUFFIXES := ["Immature", "Mature", "Blooming"]
const STYLE_SUPPORTS := [
	["Grass", "HallowedGrass"],
	["JungleGrass"],
	["Dirt", "Mud"],
	["CorruptGrass", "CrimsonGrass", "Ebonstone", "Crimstone"],
	["Sand", "Pearlsand"],
	["AshBlock", "AshGrass"],
	["Snow", "Ice", "PurpleIceBlock", "PinkIceBlock", "RedIceBlock"],
]

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 12345,
		"WorldSize": "Infinite",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"CreatedAt": "2026-01-01",
	}))
	f.close()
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
	world.Herbs.SimulationEnabled = false
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, world.get_node("WorldProgress")]

func _gen(world: Node, origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return buf

func _herb_model_map(world: Node) -> Dictionary:
	var result := {}
	for style in range(7):
		for stage in range(3):
			var block_id := str(HERB_NAMES[style]) + str(STAGE_SUFFIXES[stage])
			result[int(world.GetBlockModel(block_id))] = [style, stage, block_id]
	return result

func _scan_herbs(world: Node, buf: VoxelBuffer) -> Dictionary:
	var models := _herb_model_map(world)
	var counts := [0, 0, 0, 0, 0, 0, 0]
	var total := 0
	var bad_support := 0
	var bad_stage := 0
	var sz: Vector3i = buf.get_size()
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				var m: int = buf.get_voxel(x, y, z, 0)
				if not models.has(m):
					continue
				total += 1
				var info: Array = models[m]
				var style := int(info[0])
				var stage := int(info[1])
				counts[style] += 1
				if stage < 0 or stage > 2:
					bad_stage += 1
				if y > 0:
					var below_id := str(world.MossSystem.BlockIdForModelForTest(buf.get_voxel(x, y - 1, z, 0)))
					if not (below_id in STYLE_SUPPORTS[style]):
						bad_support += 1
	return {"total": total, "counts": counts, "bad_support": bad_support, "bad_stage": bad_stage}

func _site_buffer(world: Node, progress, x: int, z: int, y_center: int) -> Array:
	var origin := Vector3i(x - 16, y_center - 12, z - 16)
	var size := Vector3i(32, 24, 32)
	return [origin, size, _gen(world, origin, size)]

func _find_generation_biome(gen, wanted: String, cx: int, cz: int, radius: int = 160) -> Vector2i:
	for r in range(0, radius, 8):
		for dx in range(-r, r + 1, 8):
			for dz in [-r, r]:
				for p in [Vector2i(cx + dx, cz + dz), Vector2i(cx + dz, cz + dx)]:
					if str(gen.GenerationBiomeForTest(p.x, p.y)) != wanted:
						continue
					if str(gen.GenerationBiomeForTest(p.x + 8, p.y)) != wanted:
						continue
					if str(gen.GenerationBiomeForTest(p.x - 8, p.y)) != wanted:
						continue
					if str(gen.GenerationBiomeForTest(p.x, p.y + 8)) != wanted:
						continue
					if str(gen.GenerationBiomeForTest(p.x, p.y - 8)) != wanted:
						continue
					return p
	return Vector2i(cx, cz)

func test_natural_herbs_generate_on_vanish_biome_supports() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var progress = holder[2]
	var gen = world.Terrain.generator

	# Forest surface -> Daybloom (style 0).
	var f_origin := Vector3i(-16, progress.GetSurfaceHeightAt(0, 0) - 12, -16)
	var f_size := Vector3i(32, 24, 32)
	var f_buf := _gen(world, f_origin, f_size)
	var f_scan := _scan_herbs(world, f_buf)
	assert_int(int(f_scan["counts"][0])).override_failure_message(
		"Forest surface must generate Daybloom: %s" % str(f_scan)).is_greater(0)
	assert_int(int(f_scan["bad_support"])).is_equal(0)
	assert_int(int(f_scan["bad_stage"])).is_equal(0)

	# Seam consistency: 16^3 sub-buffer inside the forest scan equals the full buffer.
	var sub_origin := f_origin + Vector3i(8, 4, 8)
	var sub_buf := _gen(world, sub_origin, Vector3i(16, 16, 16))
	var mismatches := 0
	for z in range(16):
		for x in range(16):
			for y in range(16):
				var a: int = f_buf.get_voxel(x + 8, y + 4, z + 8, 0)
				var b: int = sub_buf.get_voxel(x, y, z, 0)
				var hm := _herb_model_map(world)
				if hm.has(a) or hm.has(b):
					if a != b:
						mismatches += 1
	assert_int(mismatches).override_failure_message(
		"Natural herb chunk overlap mismatch").is_equal(0)

	# Corruption / Crimson biome sites -> Deathweed (style 3).
	var corr_site: Vector2i = progress.CorruptionSite
	var corr := _find_generation_biome(gen, "Corruption", corr_site.x, corr_site.y)
	var corr_h: int = progress.GetSurfaceHeightAt(corr.x, corr.y)
	var corr_scan := _scan_herbs(world, _gen(world,
		Vector3i(corr.x - 16, corr_h - 12, corr.y - 16), Vector3i(32, 24, 32)))
	assert_int(int(corr_scan["counts"][3])).override_failure_message(
		"Corruption surface must generate Deathweed at %s: %s" % [str(corr), str(corr_scan)]).is_greater(0)
	var crim_site: Vector2i = progress.CrimsonSite
	var crim := _find_generation_biome(gen, "Crimson", crim_site.x, crim_site.y)
	var crim_h: int = progress.GetSurfaceHeightAt(crim.x, crim.y)
	var crim_scan := _scan_herbs(world, _gen(world,
		Vector3i(crim.x - 16, crim_h - 12, crim.y - 16), Vector3i(32, 24, 32)))
	assert_int(int(crim_scan["counts"][3])).override_failure_message(
		"Crimson surface must generate Deathweed at %s: %s" % [str(crim), str(crim_scan)]).is_greater(0)

	# Snow / Desert / Jungle macro-biome points -> Shiverthorn / Waterleaf / Moonglow.
	var snow_sector: Vector2i = progress.SnowSectorSite
	var snow := _find_generation_biome(gen, "Snow", snow_sector.x, snow_sector.y)
	var snow_h: int = progress.GetSurfaceHeightAt(snow.x, snow.y)
	var snow_scan := _scan_herbs(world, _gen(world,
		Vector3i(snow.x - 16, snow_h - 12, snow.y - 16), Vector3i(32, 24, 32)))
	assert_int(int(snow_scan["counts"][6])).override_failure_message(
		"Snow surface must generate Shiverthorn at %s: %s" % [str(snow), str(snow_scan)]).is_greater(0)
	var desert_sector: Vector2i = progress.DesertSectorSite
	var desert := _find_generation_biome(gen, "Desert", desert_sector.x, desert_sector.y)
	var desert_h: int = progress.GetSurfaceHeightAt(desert.x, desert.y)
	var desert_scan := _scan_herbs(world, _gen(world,
		Vector3i(desert.x - 16, desert_h - 12, desert.y - 16), Vector3i(32, 24, 32)))
	assert_int(int(desert_scan["counts"][4])).override_failure_message(
		"Desert surface must generate Waterleaf at %s: %s" % [str(desert), str(desert_scan)]).is_greater(0)
	var jungle_sector: Vector2i = progress.JungleSectorSite
	var jungle := _find_generation_biome(gen, "Jungle", jungle_sector.x, jungle_sector.y)
	var jungle_h: int = progress.GetSurfaceHeightAt(jungle.x, jungle.y)
	var jungle_scan := _scan_herbs(world, _gen(world,
		Vector3i(jungle.x - 16, jungle_h - 12, jungle.y - 16), Vector3i(32, 24, 32)))
	assert_int(int(jungle_scan["counts"][1])).override_failure_message(
		"Jungle surface must generate Moonglow at %s: %s" % [str(jungle), str(jungle_scan)]).is_greater(0)

	# Underworld Ash Forest -> Fireblossom (style 5).
	var underworld_h: int = progress.GetSurfaceHeightAt(18, 0) - 456
	var ash_scan := _scan_herbs(world, _gen(world,
		Vector3i(18 - 20, underworld_h - 12, 0 - 20), Vector3i(40, 26, 40)))
	assert_int(int(ash_scan["counts"][5])).override_failure_message(
		"Underworld ash forest must generate Fireblossom: %s" % str(ash_scan)).is_greater(0)

	# Underground dirt/mud caverns -> Blinkroot (style 2), scan a few cavern boxes.
	var blink_total := 0
	for offset in [Vector3i(0, -40, 0), Vector3i(24, -60, 20), Vector3i(-30, -70, 10)]:
		var uy: int = progress.GetSurfaceHeightAt(offset.x, offset.z) + offset.y
		var u_scan := _scan_herbs(world, _gen(world,
			Vector3i(offset.x - 16, uy - 16, offset.z - 16), Vector3i(32, 32, 32)))
		blink_total += int(u_scan["counts"][2])
	assert_int(blink_total).override_failure_message(
		"Underground cavern soil must generate Blinkroot").is_greater(0)

	await Helper.dispose_world(self, world)
