extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLDGEN-DRUNK-DUNGEON-BURIED-TREE-ENTRANCE:
# Vanilla Drunk world (seed 05162020):
# - WorldGen.cs:12328: dungeon top = worldSurface + 70 (no surface colonnade);
# - SpecialSeedFeatures.DungeonEntranceIsUnderground = true;
# - SpecialSeedFeatures.DungeonEntranceHasATree = true (DungeonUtils.GenerateDungeonTree)
#   with a hollow platform passage from the surface tree down into the dungeon roof.

func _spawn_drunk_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 5162020,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": true,
		"GetGoodWorld": false,
		"RemixWorld": false,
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


func _count_ids(progress: Node, buf: VoxelBuffer) -> Dictionary:
	var counts := {}
	var sz: Vector3i = buf.get_size()
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				var m: int = buf.get_voxel(x, y, z, 0)
				var id: String = "Air" if m == 0 else str(progress.GetBlockIdForModel(m))
				counts[id] = int(counts.get(id, 0)) + 1
	return counts


func _id_at(progress: Node, buf: VoxelBuffer, origin: Vector3i, cell: Vector3i) -> String:
	var m: int = buf.get_voxel(cell.x - origin.x, cell.y - origin.y, cell.z - origin.z, 0)
	return "Air" if m == 0 else str(progress.GetBlockIdForModel(m))


func _gen_id(world: Node, progress: Node, cell: Vector3i) -> String:
	var buf := _gen(world, cell, Vector3i(1, 1, 1))
	return _id_at(progress, buf, cell, cell)


func _find_chests() -> Dictionary:
	var map := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node):
			map[str(node.ChestKey)] = node
	return map


func _assert_chest_grounded(world: Node, progress: Node, chest: Node, key: String) -> void:
	var vp: Vector3i = chest.VoxelPos
	var probe := _gen(world, vp - Vector3i(1, 1, 1), Vector3i(3, 3, 3))
	assert_int(int(probe.get_voxel(1, 1, 1, 0))).override_failure_message(
		"%s chest cell %s must be air" % [key, str(vp)]).is_equal(0)
	assert_int(int(probe.get_voxel(1, 0, 1, 0))).override_failure_message(
		"%s chest cell %s must sit on solid floor" % [key, str(vp)]).is_greater(0)


func test_drunk_world_buried_dungeon_tree_passage_loot_and_old_man() -> void:
	var holder: Array = await _spawn_drunk_world()
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	var dungeon_site: Vector2i = progress.DungeonSite
	var cx: int = dungeon_site.x
	var cz: int = dungeon_site.y
	var surf: int = int(world.DungeonSurfaceY)
	var dtop: int = int(world.DungeonTopY)
	assert_bool(bool(world.DrunkWorldActiveForTest)).override_failure_message(
		"Written DrunkWorld metadata must activate WorldPlan.DrunkWorld").is_true()
	assert_int(int(progress.GetSurfaceHeightAt(cx, cz))).is_equal(surf)
	assert_int(surf - dtop).override_failure_message(
		"Drunk world dungeon must be buried 28 blocks below the surface (vanilla worldSurface+70 tiles compressed)").is_equal(28)

	# 1. Surface tree at dungeon center: 5x5 trunk, lush canopy, side doorway, no surface colonnade.
	var canopy_origin := Vector3i(cx - 9, surf + 18, cz - 9)
	var canopy := _gen(world, canopy_origin, Vector3i(19, 13, 19))
	var canopy_counts := _count_ids(progress, canopy)
	assert_int(int(canopy_counts.get("LivingWood", 0))).override_failure_message(
		"Dungeon tree canopy volume must contain solid LivingWood (%s)" % str(canopy_counts)
		).is_greater(40)
	assert_int(int(canopy_counts.get("Leaves", 0))).override_failure_message(
		"Dungeon tree must carry a canopy of Leaves (%s)" % str(canopy_counts)
		).is_greater(250)

	var surface_origin := Vector3i(cx - 7, surf - 9, cz - 7)
	var surface_buf := _gen(world, surface_origin, Vector3i(15, 15, 15))
	var surface_counts := _count_ids(progress, surface_buf)
	assert_int(int(surface_counts.get("BlueDungeonBrick", 0))).override_failure_message(
		"Drunk dungeon must not protrude a surface colonnade (%s)" % str(surface_counts)
		).is_equal(0)
	assert_int(int(surface_counts.get("LivingWood", 0))).is_greater(80)

	# 2. Hollow trunk shaft with platforms and passage down into the buried dungeon roof.
	var shaft_bottom: int = dtop
	var shaft_top: int = surf + 5
	var shaft_origin := Vector3i(cx - 4, shaft_bottom, cz - 4)
	var shaft := _gen(world, shaft_origin, Vector3i(9, shaft_top - shaft_bottom + 1, 9))
	var shaft_counts := _count_ids(progress, shaft)
	assert_int(int(shaft_counts.get("LivingWood", 0))).override_failure_message(
		"Dungeon tree shaft must be built from LivingWood blocks (%s)" % str(shaft_counts)
		).is_greater(180)
	var platform_count := int(shaft_counts.get("LivingWoodPlatform", 0)) + int(shaft_counts.get("WoodPlatform", 0))
	assert_int(platform_count).override_failure_message(
		"Dungeon tree passage must contain platform ledges").is_greater_equal(4)

	# Sample hollow center path from surface down through dungeon roof into hall.
	for y in [surf, surf - 1, surf - 5, surf - 10, surf - 16, dtop + 8, dtop + 7, dtop + 4, dtop + 1]:
		assert_str(_id_at(progress, shaft, shaft_origin, Vector3i(cx, int(y), cz))).override_failure_message(
			"Tree/dungeon center passage must be air at y=%d" % int(y)).is_equal("Air")
	# Side walls are living wood; east/west surface doorways are open.
	assert_str(_id_at(progress, shaft, shaft_origin, Vector3i(cx - 2, surf, cz))).is_equal("LivingWood")
	assert_str(_id_at(progress, shaft, shaft_origin, Vector3i(cx + 2, surf, cz))).is_equal("LivingWood")
	for dz in [-1, 0, 1]:
		assert_str(_gen_id(world, progress, Vector3i(cx + 2, surf + 2, cz + dz))).is_equal("Air")
		assert_str(_gen_id(world, progress, Vector3i(cx + 3, surf + 2, cz + dz))).is_equal("Air")
		assert_str(_gen_id(world, progress, Vector3i(cx - 2, surf + 2, cz + dz))).is_equal("Air")
		assert_str(_gen_id(world, progress, Vector3i(cx - 3, surf + 2, cz + dz))).is_equal("Air")

	# 3. Buried dungeon hall/catacombs below its new top and shifted grounded chests.
	var hall_origin := Vector3i(cx - 6, dtop - 4, cz - 6)
	var hall := _gen(world, hall_origin, Vector3i(13, 14, 13))
	var hall_counts := _count_ids(progress, hall)
	assert_int(int(hall_counts.get("BlueDungeonBrick", 0))).override_failure_message(
		"Buried dungeon entrance hall must retain Blue Dungeon Brick (%s)" % str(hall_counts)
		).is_greater(150)
	assert_int(int(hall_counts.get("PinkDungeonBrick", 0)) + int(hall_counts.get("GreenDungeonBrick", 0))
		+ int(hall_counts.get("BlueDungeonBrick", 0))).is_greater(150)

	var chests := _find_chests()
	for key in ["Dungeon", "DungeonPink", "DungeonGreen"]:
		assert_bool(chests.has(key)).override_failure_message("Missing Dungeon chest " + key).is_true()
	if chests.has("Dungeon"):
		assert_int(int(chests["Dungeon"].VoxelPos.y)).override_failure_message(
			"Dungeon chest must shift with DungeonTopY").is_equal(dtop - 17)
		_assert_chest_grounded(world, progress, chests["Dungeon"], "Dungeon")
	if chests.has("DungeonPink"):
		assert_int(int(chests["DungeonPink"].VoxelPos.y)).is_equal(dtop - 37)
		_assert_chest_grounded(world, progress, chests["DungeonPink"], "DungeonPink")
	if chests.has("DungeonGreen"):
		assert_int(int(chests["DungeonGreen"].VoxelPos.y)).is_equal(dtop - 59)
		_assert_chest_grounded(world, progress, chests["DungeonGreen"], "DungeonGreen")
	assert_bool(world.DetonatorSiteForTest == Vector3i(cx + 6, dtop - 17, cz - 1)).override_failure_message(
		"Detonator site must shift into buried dungeon, got %s" % str(world.DetonatorSiteForTest)).is_true()
	assert_str(str(world.Wiring.GetDeviceTypeAt(world.DetonatorSiteForTest))).is_equal("Detonator")

	# 4. Old Man spawns inside the buried entrance hall instead of on the surface.
	var old_man: Node = null
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == "OldMan":
			old_man = npc
			break
	assert_object(old_man).override_failure_message("Missing Old Man in Drunk dungeon").is_not_null()
	if old_man != null:
		var cell := Vector3i(world.Terrain.to_local(old_man.global_position).floor())
		assert_int(abs(cell.x - cx)).override_failure_message("Old Man should spawn in buried hall x, got %s (center %d,%d)" % [str(cell), cx, cz]).is_equal(3)
		assert_int(abs(cell.z - cz)).override_failure_message("Old Man should spawn in buried hall z, got %s (center %d,%d)" % [str(cell), cx, cz]).is_equal(3)
		assert_int(cell.y).override_failure_message(
			"Old Man should spawn at DungeonTopY floor (got cell %s)" % str(cell)).is_between(dtop + 1, dtop + 4)

	await Helper.dispose_world(self, world)
