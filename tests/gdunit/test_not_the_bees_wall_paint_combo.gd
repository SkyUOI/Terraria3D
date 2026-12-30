extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"
const DIRS := [
	Vector3i.LEFT, Vector3i.RIGHT, Vector3i.UP, Vector3i.DOWN, Vector3i.BACK, Vector3i.FORWARD,
]

# Regression for NOT-THE-BEES-WALL-PAINT-COMBO-OVERRIDES:
# Vanilla finish order on Not the Bees structure walls:
# - NotTheBees: dungeon walls DeepOrange(14), temple walls unpainted.
# - FinishGetGoodWorld: dungeon wall paint skipped when NotBees (stays 14); temple wall 87 Black(25).
# - FinishDrunkGen: dungeon walls Black(25); temple wall 87 DeepLime(16).
# - FinishRemixWorld: dungeon walls Black(25); temple wall 87 Black(25).

func _write_world(drunk: bool, get_good: bool, remix: bool) -> void:
	var wld_path := ProjectSettings.globalize_path(WLD_PATH)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": drunk,
		"GetGoodWorld": get_good,
		"RemixWorld": remix,
		"NotTheBeesWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world(drunk: bool, get_good: bool, remix: bool) -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_world(drunk, get_good, remix)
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

func _find_wall_sample(world: Node, origin: Vector3i, size: Vector3i, solid_ids: Array, target_wall: String) -> Array:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	var progress = world.get_node("WorldProgress")
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				if not (str(progress.GetBlockIdForModel(m)) in solid_ids):
					continue
				var solid := origin + Vector3i(x, y, z)
				for dir in DIRS:
					var n: Vector3i = Vector3i(x, y, z) + dir
					if n.x < 0 or n.x >= size.x or n.y < 0 or n.y >= size.y or n.z < 0 or n.z >= size.z:
						continue
					if int(buf.get_voxel(n.x, n.y, n.z, 0)) != 0:
						continue
					var normal: Vector3i = -dir
					if bool(world.Walls.HasWall(solid, normal)) and str(world.Walls.GetWallId(solid, normal)) == target_wall:
						return [solid, normal]
	return []

func _dungeon_sample(world: Node) -> Array:
	var progress = world.get_node("WorldProgress")
	var ds: Vector2i = progress.DungeonSite
	return _find_wall_sample(world,
		Vector3i(ds.x - 16, int(world.DungeonTopY) - 72, ds.y - 16), Vector3i(33, 83, 33),
		["BlueDungeonBrick", "CrackedBlueBrick"], "BlueBrickWallUnsafe")

func _temple_sample(world: Node) -> Array:
	return _find_wall_sample(world,
		Vector3i(int(world.TempleCenterX) - 14, int(world.TempleTopY) - 33, int(world.TempleCenterZ) - 14),
		Vector3i(29, 35, 29), ["LihzahrdBrick"], "LihzahrdWallUnsafe")

func _cleanup_world_files() -> void:
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)

func _check_combo(drunk: bool, get_good: bool, remix: bool, dungeon_expected: int, temple_expected: int) -> void:
	var holder: Array = await _spawn_world(drunk, get_good, remix)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_bool(bool(world.NotTheBeesStructureWallsSeededForTest)).is_true()
	var ds := _dungeon_sample(world)
	assert_bool(ds.size() == 2).override_failure_message(
		"Dungeon wall sample missing for combo D=%s G=%s R=%s" % [str(drunk), str(get_good), str(remix)]).is_true()
	if ds.size() == 2:
		assert_int(int(player.WallPaintColorForTest(ds[0], ds[1]))).override_failure_message(
			"Dungeon wall color for D=%s G=%s R=%s expected %d" % [str(drunk), str(get_good), str(remix), dungeon_expected]
			).is_equal(dungeon_expected)
	var ts := _temple_sample(world)
	assert_bool(ts.size() == 2).override_failure_message(
		"Temple wall sample missing for combo D=%s G=%s R=%s" % [str(drunk), str(get_good), str(remix)]).is_true()
	if ts.size() == 2:
		assert_int(int(player.WallPaintColorForTest(ts[0], ts[1]))).override_failure_message(
			"Temple wall color for D=%s G=%s R=%s expected %d" % [str(drunk), str(get_good), str(remix), temple_expected]
			).is_equal(temple_expected)
	await Helper.dispose_world(self, world)
	_cleanup_world_files()

func test_not_the_bees_getgood_wall_paint_combo() -> void:
	# NotTheBees dungeon 14 kept because GetGood skips wall repaint when NotBees; temple wall -> 25.
	await _check_combo(false, true, false, 14, 25)

func test_not_the_bees_drunk_wall_paint_combo() -> void:
	# FinishDrunkGen overrides dungeon walls to 25 and temple wall to 16.
	await _check_combo(true, false, false, 25, 16)

func test_not_the_bees_remix_wall_paint_combo() -> void:
	# FinishRemixWorld overrides dungeon and temple walls to 25.
	await _check_combo(false, true, true, 25, 25)
