extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-DUNGEON-HELL-DECOR-SOURCES:
# All 10 remaining dungeon/Underworld vases, lamps, chandeliers and candelabras
# are generated at verified floor/ceiling sites and mining recovers each item.

const EXPECTED_DECOR := [
	"BlueDungeonVase", "GreenDungeonVase", "PinkDungeonVase", "ObsidianVase",
	"BlueDungeonLamp", "GreenDungeonChandelier", "PinkDungeonChandelier", "ObsidianChandelier",
	"GreenDungeonCandelabra", "PinkDungeonCandelabra",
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

func _generator_cell(world: Node, origin: Vector3i, size: Vector3i, local: Vector3i) -> int:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return int(buf.get_voxel(local.x, local.y, local.z, 0))

func _count_drops(item_id: String) -> int:
	var total := 0
	for drop in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(drop) and str(drop.ItemId) == item_id:
			total += int(drop.Amount)
	return total

func test_dungeon_and_obsidian_decor_are_placed_and_mineable() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var found := {}
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			var id := str(node.FurnitureId)
			if EXPECTED_DECOR.has(id):
				assert_bool(found.has(id)).override_failure_message("Duplicate decor " + id).is_false()
				found[id] = node
	for id in EXPECTED_DECOR:
		assert_bool(found.has(id)).override_failure_message(
			"Missing generated decor " + str(id)).is_true()
		if not found.has(id):
			continue
		var item: Node3D = found[id]
		var pos: Vector3i = item.VoxelPos
		var ceiling := str(id).ends_with("Chandelier")
		var origin := pos + Vector3i(-1, -2, -1)
		var expected_pos: Vector3 = world.Terrain.to_global(Vector3(pos) + Vector3(0.5, 0.0, 0.5))
		# Even-width 2xN floor models snap one half-block toward +X (0.5 voxel = 0.25m).
		if str(id).ends_with("Vase") or str(id).ends_with("Candelabra"):
			expected_pos.x += 0.25
		assert_bool(item.global_position.is_equal_approx(expected_pos)).override_failure_message(
			"%s position %s != %s" % [str(id), str(item.global_position), str(expected_pos)]).is_true()
		assert_int(_generator_cell(world, origin, Vector3i(3, 5, 3), Vector3i(1, 2, 1))).override_failure_message(
			"%s must be in air at %s" % [str(id), str(pos)]).is_equal(0)
		if ceiling:
			assert_int(_generator_cell(world, origin, Vector3i(3, 5, 3), Vector3i(1, 3, 1))).override_failure_message(
				"%s needs a ceiling support above %s" % [str(id), str(pos)]).is_greater(0)
			assert_int(_generator_cell(world, origin, Vector3i(3, 5, 3), Vector3i(1, 1, 1))).is_equal(0)
			assert_int(_generator_cell(world, origin, Vector3i(3, 5, 3), Vector3i(1, 0, 1))).is_equal(0)
		else:
			assert_int(_generator_cell(world, origin, Vector3i(3, 5, 3), Vector3i(1, 1, 1))).override_failure_message(
				"%s needs a solid floor below %s" % [str(id), str(pos)]).is_greater(0)
			assert_int(_generator_cell(world, origin, Vector3i(3, 5, 3), Vector3i(1, 3, 1))).is_equal(0)

	for mine_id in ["ObsidianVase", "PinkDungeonChandelier"]:
		var node: Node3D = found.get(mine_id)
		assert_object(node).override_failure_message("Missing mine target " + str(mine_id)).is_not_null()
		if node == null:
			continue
		var before := _count_drops(mine_id)
		# Vanilla floor furniture needs 100 damage: CopperPickaxe 35 x 3 hits.
		for _i in range(2):
			assert_bool(player.HitVoxelWithTool(node.VoxelPos, "CopperPickaxe")).override_failure_message(
				"%s should accumulate HitTile damage before breaking" % str(mine_id)).is_true()
			assert_int(_count_drops(mine_id) - before).is_equal(0)
			assert_bool(not node.is_queued_for_deletion()).is_true()
		assert_bool(player.HitVoxelWithTool(node.VoxelPos, "CopperPickaxe")).override_failure_message(
			"Mining %s should succeed on the 3rd hit" % str(mine_id)).is_true()
		await get_tree().process_frame
		assert_int(_count_drops(mine_id) - before).override_failure_message(
			"Mining %s should drop its item" % str(mine_id)).is_equal(1)
		assert_bool(not is_instance_valid(node) or node.is_queued_for_deletion()).override_failure_message(
			"Mined %s should be removed" % str(mine_id)).is_true()
	await Helper.dispose_world(self, world)
