extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"

# Regression for NOT-THE-BEES-BEE-LARVA-SUMMON:
# Vanilla HiveBiome.CreateStandForLarva/BeeLarvaInBeehives places Larva (Tile 231)
# on the beehive floor; breaking it with a pickaxe summons Queen Bee (NPC 222).
# Project compressed mapping: one Larva cutout block on the HiveBiome platform
# (cx+4, cy+2, cz), Tiles_231.png frame art, pickaxe break spawns QueenBee.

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

func _find_larva(world: Node, cx: int, cy: int, cz: int) -> Dictionary:
	var buf := VoxelBuffer.new()
	var origin := Vector3i(cx - 11, cy - 9, cz - 11)
	var size := Vector3i(23, 19, 23)
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	var progress = world.get_node("WorldProgress")
	var count := 0
	var pos := Vector3i.ZERO
	var below := ""
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				if str(progress.GetBlockIdForModel(m)) == "Larva":
					count += 1
					if pos == Vector3i.ZERO:
						pos = origin + Vector3i(x, y, z)
						if y > 0:
							below = str(progress.GetBlockIdForModel(int(buf.get_voxel(x, y - 1, z, 0))))
	return {"count": count, "pos": pos, "below": below}

func _queen_bee_count() -> int:
	var n := 0
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "QueenBee" and not bool(node.IsDead):
			n += 1
	return n

func _cleanup_world_files() -> void:
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)

func test_hive_has_larva_and_pickaxe_break_summons_queen_bee() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_int(int(world.GetBlockModel("Larva"))).override_failure_message(
		"Larva block model must be registered").is_greater(0)
	var hive_site: Vector2i = world.get_node("WorldProgress").HiveSite
	var cy := int(world.HiveCenterY)
	var larva_scan := _find_larva(world, hive_site.x, cy, hive_site.y)
	assert_int(int(larva_scan["count"])).override_failure_message(
		"HiveBiome must contain one Larva stand block").is_equal(1)
	assert_str(str(larva_scan["below"])).override_failure_message(
		"Larva must rest on the HiveBiome HoneyPlatform").is_equal("HoneyPlatform")

	# Place a Larva at a loaded cell beside the player to exercise break behavior
	# directly (the distant HiveBiome chunk is not streamed at spawn).
	var lp: Vector3 = world.Terrain.to_local(player.global_position)
	var test_pos := Vector3i(int(floor(lp.x)) + 2, int(floor(lp.y)), int(floor(lp.z)))
	world.SetVoxelForTest(test_pos, "Larva")
	await get_tree().process_frame
	assert_str(str(world.GetVoxelBlockId(test_pos))).is_equal("Larva")

	# Non-pickaxe tools cannot break Larva.
	assert_bool(player.HitVoxelWithTool(test_pos, "CopperAxe")).is_false()
	assert_str(str(world.GetVoxelBlockId(test_pos))).is_equal("Larva")
	assert_int(_queen_bee_count()).is_equal(0)

	# Pickaxe break removes Larva and spawns Queen Bee.
	assert_bool(player.HitVoxelWithTool(test_pos, "CopperPickaxe")).is_true()
	assert_str(str(world.GetVoxelBlockId(test_pos))).override_failure_message(
		"Larva must be removed after break").is_equal("Air")
	await get_tree().process_frame
	assert_int(_queen_bee_count()).override_failure_message(
		"Breaking Larva near player must summon Queen Bee").is_equal(1)
	await Helper.dispose_world(self, world)
	_cleanup_world_files()
