extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"
const DIRS := [
	Vector3i.LEFT, Vector3i.RIGHT, Vector3i.UP, Vector3i.DOWN, Vector3i.BACK, Vector3i.FORWARD,
]

# Regression for NOT-THE-BEES-TEMPLE-DUNGEON-NATURAL-WALLS:
# Not the Bees preserves LihzahrdBrickUnsafe(87) temple walls and paints dungeon walls
# DeepOrange(14). Seed natural wall panels on generated Dungeon air faces (matching
# Blue/Green/Pink Unsafe 7/8/9 brick style, painted 14) and Jungle Temple air faces
# (LihzahrdWallUnsafe 87, unpainted) once with NotTheBeesStructureWallsSeeded.

func _write_world() -> void:
	var wld_path := ProjectSettings.globalize_path(WLD_PATH)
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
		"RemixWorld": false,
		"NotTheBeesWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_world()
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

func _scan_wall_faces(world: Node, origin: Vector3i, size: Vector3i, solid_ids: Array) -> Dictionary:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	var progress = world.get_node("WorldProgress")
	var counts := {}
	var samples := {}
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var id := str(progress.GetBlockIdForModel(m))
				if not (id in solid_ids):
					continue
				var solid := origin + Vector3i(x, y, z)
				for dir in DIRS:
					var n: Vector3i = Vector3i(x, y, z) + dir
					if n.x < 0 or n.x >= size.x or n.y < 0 or n.y >= size.y or n.z < 0 or n.z >= size.z:
						continue
					if int(buf.get_voxel(n.x, n.y, n.z, 0)) != 0:
						continue
					var normal: Vector3i = -dir
					if not bool(world.Walls.HasWall(solid, normal)):
						continue
					var wall_id := str(world.Walls.GetWallId(solid, normal))
					counts[wall_id] = int(counts.get(wall_id, 0)) + 1
					if not samples.has(wall_id):
						samples[wall_id] = [solid, normal]
	return {"counts": counts, "samples": samples}

func _cleanup_world_files() -> void:
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)

func test_not_the_bees_dungeon_and_temple_wall_layers() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_bool(bool(world.NotTheBeesStructureWallsSeededForTest)).override_failure_message(
		"Not the Bees must mark NotTheBeesStructureWallsSeeded").is_true()

	# Dungeon: all three wing wall sheets seeded on air-facing brick faces and painted 14.
	var progress = world.get_node("WorldProgress")
	var ds_site: Vector2i = progress.DungeonSite
	var dex := _scan_wall_faces(world, Vector3i(ds_site.x - 16, int(world.DungeonTopY) - 72, ds_site.y - 16), Vector3i(33, 83, 33),
		["BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick",
			"CrackedBlueBrick", "CrackedGreenBrick", "CrackedPinkBrick"])
	var dc: Dictionary = dex["counts"]
	var ds: Dictionary = dex["samples"]
	assert_int(int(dc.get("BlueBrickWallUnsafe", 0))).override_failure_message(
		"Dungeon BlueBrickWallUnsafe walls missing, got %s" % str(dc)).is_greater(20)
	assert_int(int(dc.get("GreenBrickWallUnsafe", 0))).is_greater(20)
	assert_int(int(dc.get("PinkBrickWallUnsafe", 0))).is_greater(20)
	for pair in [["BlueBrickWallUnsafe", "Wall_7.png"], ["GreenBrickWallUnsafe", "Wall_8.png"], ["PinkBrickWallUnsafe", "Wall_9.png"]]:
		if ds.has(pair[0]):
			var s: Array = ds[pair[0]]
			assert_str(str(world.Walls.GetWallTexturePathForTest(s[0], s[1]))).ends_with(pair[1])
			assert_int(int(player.WallPaintColorForTest(s[0], s[1]))).override_failure_message(
				"%s must be painted DeepOrange 14" % pair[0]).is_equal(14)

	# Jungle Temple: LihzahrdWallUnsafe(87) seeded, not converted and not dungeon-painted.
	var tex := _scan_wall_faces(world, Vector3i(int(world.TempleCenterX) - 14, int(world.TempleTopY) - 33,
		int(world.TempleCenterZ) - 14), Vector3i(29, 35, 29), ["LihzahrdBrick"])
	var tc: Dictionary = tex["counts"]
	var ts: Dictionary = tex["samples"]
	assert_int(int(tc.get("LihzahrdWallUnsafe", 0))).override_failure_message(
		"Temple LihzahrdWallUnsafe walls missing, got %s" % str(tc)).is_greater(50)
	if ts.has("LihzahrdWallUnsafe"):
		var t: Array = ts["LihzahrdWallUnsafe"]
		assert_str(str(world.Walls.GetWallTexturePathForTest(t[0], t[1]))).ends_with("Wall_87.png")
		assert_int(int(player.WallPaintColorForTest(t[0], t[1]))).is_equal(0)

	world.SaveAllState()
	var state_text := FileAccess.get_file_as_string(ProjectSettings.globalize_path(STATE_PATH))
	assert_bool(state_text.contains("NotTheBeesStructureWallsSeeded")).override_failure_message(
		"world_state.json must persist NotTheBeesStructureWallsSeeded").is_true()
	await Helper.dispose_world(self, world)
	_cleanup_world_files()
