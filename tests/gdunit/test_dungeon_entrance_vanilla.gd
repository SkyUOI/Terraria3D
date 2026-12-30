extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"

# Regression for WORLDGEN-VANILLA-DUNGEON-ENTRANCES-3D:
# Verifies all three vanilla Terraria 1.4.5.8 Dungeon entrance architectures in 3D:
# 1. Legacy fortified Keep + corner turrets + open Colonnade Porch + descending stairs + stained glass + door
# 2. 3-tier Gothic Tower + 6 corbelled Campfire brazier turrets + Wrought Iron Fences + Skeletron Mosaic + under-lobby
# 3. Overgrown Pantheon Dome + hillside berm + 6 stepped pillars & trees + Moon Lord Mosaic apse + under-lobby

func _write_world(seed_value: int) -> void:
	var wld_path := ProjectSettings.globalize_path(WLD_PATH)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": seed_value,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"CreatedAt": "2026-12-30",
	}))
	f.close()

func _spawn_world(seed_value: int, style_idx: int, color_idx: int, window_idx: int, clear_state: bool = true, dome_trees: int = -1) -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	if clear_state:
		_write_world(seed_value)
	var world: Node = load("res://src/main.tscn").instantiate()
	world.WorldName = "Test"
	world.SetDungeonEntranceOverridesForTest(style_idx, color_idx, window_idx, dome_trees)
	var viewer = world.get_node("Player/VoxelViewer")
	if DisplayServer.get_name() == "headless":
		viewer.requires_visuals = false
	get_tree().root.add_child(world)
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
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
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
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
				if m == 0:
					continue
				var id := str(progress.GetBlockIdForModel(m))
				counts[id] = int(counts.get(id, 0)) + 1
	return counts

func _assert_deterministic_overlap(world: Node, origin: Vector3i, size: Vector3i, label: String) -> VoxelBuffer:
	var full := _gen(world, origin, size)
	var sub_off := Vector3i(4, 3, 4)
	var sub_sz := Vector3i(mini(12, size.x - 6), mini(12, size.y - 6), mini(12, size.z - 6))
	var sub := _gen(world, origin + sub_off, sub_sz)
	for z in sub_sz.z:
		for x in sub_sz.x:
			for y in sub_sz.y:
				if sub.get_voxel(x, y, z, 0) != full.get_voxel(x + sub_off.x, y + sub_off.y, z + sub_off.z, 0):
					assert_bool(false).override_failure_message(
						"%s chunk overlap mismatch at local (%d,%d,%d)" % [label, x, y, z]).is_true()
					return full
	return full

func _find_oldman() -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == "OldMan":
			return npc
	return null

func _count_furniture(item_id: String) -> int:
	var n := 0
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.FurnitureId) == item_id:
			n += 1
	return n

func _has_door(door_id: String) -> bool:
	for node in get_tree().get_nodes_in_group("placed_doors"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.FurnitureId) == door_id:
			return true
	return false

func _count_wall_id(world: Node, target_wall_id: String) -> int:
	var n := 0
	for entry in world.Walls.ExportWalls():
		if str(entry.WallId) == target_wall_id:
			n += 1
	return n

func _assert_oldman_grounded(world: Node, expected_y: int) -> void:
	var oldman := _find_oldman()
	assert_object(oldman).override_failure_message("Missing Dungeon OldMan").is_not_null()
	if oldman == null:
		return
	var cell := Vector3i(world.Terrain.to_local(oldman.global_position).floor())
	assert_int(cell.y).override_failure_message("OldMan Y should match entrance floor+1, got %s" % str(cell)).is_between(expected_y, expected_y + 2)
	var probe := _gen(world, Vector3i(cell.x, expected_y - 1, cell.z), Vector3i(1, 4, 1))
	assert_int(int(probe.get_voxel(0, 0, 0, 0))).override_failure_message("OldMan must stand on solid masonry floor").is_greater(0)
	assert_int(int(probe.get_voxel(0, 1, 0, 0))).override_failure_message("OldMan body cell must be air").is_equal(0)
	assert_int(int(probe.get_voxel(0, 2, 0, 0))).override_failure_message("OldMan head cell must be air").is_equal(0)

func _cleanup(world: Node) -> void:
	world.ResetDungeonEntranceOverridesForTest()
	await Helper.dispose_world(self, world)
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)

func test_legacy_dungeon_entrance_keep_colonnade_stairs_and_persistence() -> void:
	var holder := await _spawn_world(2026, 0, 0, 0, true)
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	var ds: Vector2i = progress.DungeonSite
	var cx: int = ds.x
	var cz: int = ds.y
	var top: int = int(world.DungeonTopY)

	assert_str(str(world.PrimaryDungeonEntranceStyleForTest)).is_equal("Legacy")
	assert_str(str(world.PrimaryDungeonColorForTest)).is_equal("Blue")

	# Verify keep watchtowers (top+23..top+30) & extended 25-long colonnade porch (chunk-seam deterministic).
	var turrets := _assert_deterministic_overlap(world, Vector3i(cx - 15, top + 22, cz - 13), Vector3i(31, 10, 27), "LegacyTurrets")
	assert_int(int(_count_ids(progress, turrets).get("BlueDungeonBrick", 0))).override_failure_message(
		"Legacy keep must feature raised corner watchtowers and battlements").is_greater(400)
	var porch := _assert_deterministic_overlap(world, Vector3i(cx - 39, top - 2, cz - 9), Vector3i(26, 20, 19), "LegacyPorch")
	assert_int(int(_count_ids(progress, porch).get("BlueDungeonBrick", 0))).override_failure_message(
		"Legacy colonnade porch must generate thick floor, pillars, roof & battlements").is_greater(1200)

	# Verify stained glass lancet windows, BlueDungeonDoor, WaterCandles, and grounded Old Man.
	assert_bool(_has_door("BlueDungeonDoor")).override_failure_message("Legacy entrance missing BlueDungeonDoor").is_true()
	assert_int(_count_furniture("WaterCandle")).is_greater_equal(2)
	assert_int(int(world.Walls.WallCount)).is_greater(30)
	_assert_oldman_grounded(world, top + 1)

	# Save/reload must persist NaturalDungeonEntranceSeeded without duplicating props.
	var candles_before := _count_furniture("WaterCandle")
	world.SaveAllState()
	var state_text := FileAccess.get_file_as_string(ProjectSettings.globalize_path(STATE_PATH))
	assert_bool(state_text.contains("NaturalDungeonEntranceSeeded")).is_true()
	world.ResetDungeonEntranceOverridesForTest()
	await Helper.dispose_world(self, world)

	var reloaded := await _spawn_world(2026, 0, 0, 0, false)
	var world2: Node = reloaded[0]
	assert_int(_count_furniture("WaterCandle")).is_equal(candles_before)
	await _cleanup(world2)

func test_tower_dungeon_entrance_tiers_braziers_fences_and_skeletron_mosaic() -> void:
	var holder := await _spawn_world(2026, 2, 1, 1, true)
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	var ds: Vector2i = progress.DungeonSite
	var cx: int = ds.x
	var cz: int = ds.y
	var top: int = int(world.DungeonTopY)

	assert_str(str(world.PrimaryDungeonEntranceStyleForTest)).is_equal("Tower")
	assert_str(str(world.PrimaryDungeonColorForTest)).is_equal("Green")
	assert_str(str(world.PrimaryDungeonWindowStyleForTest)).is_equal("SkeletronMosaic")

	# Verify soaring 3rd story crown (top+33..top+60) & open vaulted atrium.
	var spire := _assert_deterministic_overlap(world, Vector3i(cx - 13, top + 33, cz - 9), Vector3i(27, 28, 19), "TowerSpire")
	var spire_counts := _count_ids(progress, spire)
	assert_int(int(spire_counts.get("GreenDungeonBrick", 0))).override_failure_message(
		"Tower Tier 3 spire must be built from GreenDungeonBrick").is_greater(1200)
	# Center of atrium at top+42 must be open air!
	var atrium := _gen(world, Vector3i(cx, top + 42, cz), Vector3i(1, 1, 1))
	assert_int(int(atrium.get_voxel(0, 0, 0, 0))).override_failure_message("Tower atrium must be hollow air").is_equal(0)

	# Verify 6 corbelled outer turret Campfire braziers, GreenDungeonDoor, and grounded Old Man.
	assert_int(_count_furniture("Campfire")).override_failure_message(
		"Tower Dungeon entrance must place 6 Campfire braziers on outer turrets").is_equal(6)
	assert_bool(_has_door("GreenDungeonDoor")).is_true()
	assert_int(int(world.Walls.WallCount)).override_failure_message(
		"Tower must place WroughtIronFence railings and full-scale Skeletron Mosaic stained glass").is_greater(400)
	_assert_oldman_grounded(world, top + 1)

	await _cleanup(world)

func test_dome_dungeon_entrance_cupola_berm_pillar_trees_and_moonlord_mosaic() -> void:
	var holder := await _spawn_world(2026, 1, 2, 2, true, 1)
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	var ds: Vector2i = progress.DungeonSite
	var cx: int = ds.x
	var cz: int = ds.y
	var top: int = int(world.DungeonTopY)

	assert_str(str(world.PrimaryDungeonEntranceStyleForTest)).is_equal("Dome")
	assert_str(str(world.PrimaryDungeonColorForTest)).is_equal("Pink")
	assert_str(str(world.PrimaryDungeonWindowStyleForTest)).is_equal("MoonLordMosaic")

	# Verify sweeping vaulted Pink cupola dome (39 wide) + overgrown earthen berm + 6 pillars + trees!
	var dome := _assert_deterministic_overlap(world, Vector3i(cx - 22, top + 1, cz - 22), Vector3i(45, 36, 45), "DomeCupola")
	var dome_counts := _count_ids(progress, dome)
	assert_int(int(dome_counts.get("PinkDungeonBrick", 0))).override_failure_message(
		"Dome cupola must be built from PinkDungeonBrick").is_greater(3500)
	var berm := int(dome_counts.get("Dirt", 0)) + int(dome_counts.get("Grass", 0)) + int(dome_counts.get("Snow", 0)) + int(dome_counts.get("Sand", 0))
	assert_int(berm).override_failure_message("Dome must carry an overgrown earth/grass berm skirt").is_greater(400)
	assert_int(int(dome_counts.get("Leaves", 0))).override_failure_message(
		"Dome exterior pillars should sprout overgrown trees").is_greater(100)
	# Center of dome at top+10 must be open vaulted air.
	var dome_air := _gen(world, Vector3i(cx, top + 10, cz), Vector3i(1, 1, 1))
	assert_int(int(dome_air.get_voxel(0, 0, 0, 0))).is_equal(0)

	assert_bool(_has_door("PinkDungeonDoor")).is_true()
	assert_int(int(world.Walls.WallCount)).override_failure_message(
		"Dome North apse must place full-scale Moon Lord Mosaic stained glass").is_greater(180)
	_assert_oldman_grounded(world, top + 1)

	await _cleanup(world)
