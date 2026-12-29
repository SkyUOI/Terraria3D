extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-SLUSH-SILT-DROP:
# Vanilla tile 224 SlushBlock drops item 1103 SlushBlock and tile 123 SiltBlock drops item 424
# SiltBlock when mined; both are generated in worldgen (Snow underground Slush, Cavern Silt)
# and SlushBlock item places the SlushBlock voxel.

var world: Node
var player: CharacterBody3D

func _spawn_world() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = Helper.spawn_world(self)
	get_tree().current_scene = world
	player = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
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

func _voxel(cell: Vector3i) -> int:
	var tool = world.Terrain.get_voxel_tool()
	var value := int(tool.get_voxel(cell))
	tool = null
	return value

func _mine(cell: Vector3i, expected_model: int) -> bool:
	for _i in range(10):
		if _voxel(cell) == 0:
			return true
		if _voxel(cell) != expected_model:
			return false
		if bool(player.HitVoxelWithTool(cell, "CopperPickaxe")) and _voxel(cell) == 0:
			return true
		await get_tree().physics_frame
	return false

func test_slush_and_silt_mining_drops_match_vanilla() -> void:
	await _spawn_world()
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	assert_bool(player.SelectItemById("CopperPickaxe")).is_true()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var edits = [["SlushBlock", base + Vector3i(-1, 1, -2)], ["SiltBlock", base + Vector3i(1, 1, -2)]]
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(base.x - 2, base.y, base.z - 3), Vector3(5, 4, 4))):
			break
		await get_tree().physics_frame
	for entry in edits:
		tool.set_voxel(entry[1], int(world.GetBlockModel(str(entry[0]))))
	tool = null
	await get_tree().physics_frame

	for entry in edits:
		var block_model := int(world.GetBlockModel(str(entry[0])))
		var mined := await _mine(entry[1], block_model)
		assert_bool(mined).override_failure_message("CopperPickaxe failed to mine " + str(entry[0])).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("SlushBlock"))).override_failure_message(
		"SlushBlock tile must drop SlushBlock item 1103 (not SnowBlock)").is_equal(1)
	assert_int(int(player.CountInventoryItem("SiltBlock"))).override_failure_message(
		"SiltBlock tile must drop SiltBlock item 424").is_equal(1)
	assert_int(int(player.CountInventoryItem("SnowBlock"))).override_failure_message(
		"SlushBlock must not drop SnowBlock").is_equal(0)

	# SlushBlock item is a placeable Block (BlockIdFromItem maps to SlushBlock voxel).
	player.GiveItem("SlushBlock", 1)
	assert_int(int(player.CountInventoryItem("SlushBlock"))).is_equal(2)
	assert_int(int(world.GetBlockModel("SlushBlock"))).is_greater(0)

	await Helper.dispose_world(self, world)
