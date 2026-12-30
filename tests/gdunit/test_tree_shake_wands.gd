extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-JUNGLE-TREE-SHAKE-WANDS:
# Vanilla WorldGen.ShakeTree Jungle tree branch drops LivingMahoganyWand (3360) on
# Next(200)==0, otherwise LivingMahoganyLeafWand (3361) on a second Next(200)==0.
# The project maps MahoganyTrunk trees to vanilla Jungle trees and rolls once when chopped.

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
	player.TreeShakeRollOverrideForTest = 2147483647
	player.TreeShakeGoldCritterRollOverrideForTest = 1
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _clear_volume(tool, origin: Vector3i, radius: int, height: int) -> void:
	for dx in range(-radius, radius + 1):
		for dz in range(-radius, radius + 1):
			for dy in range(-1, height + 1):
				tool.set_voxel(origin + Vector3i(dx, dy, dz), 0)

func _place_tree(world: Node, base: Vector3i, trunk_id: String) -> void:
	var tool = world.Terrain.get_voxel_tool()
	_clear_volume(tool, base, 2, 4)
	# Vanilla KillTile_GetTreeDrops resolves tree type from the ground tile below.
	var ground_id := "JungleGrass" if trunk_id == "MahoganyTrunk" else "Grass"
	tool.set_voxel(base + Vector3i.DOWN, world.GetBlockModel(ground_id))
	tool.set_voxel(base, world.GetBlockModel(trunk_id))
	tool.set_voxel(base + Vector3i.UP, world.GetBlockModel("Leaves"))
	tool = null

func _chop(player: CharacterBody3D, base: Vector3i) -> bool:
	# Copper Axe (axe 7) needs 13 hits on a trunk under vanilla damage accumulation.
	for _i in range(13):
		if bool(player.HitVoxelWithTool(base, "CopperAxe")):
			player.CollectAllWorldDropsForTest()
			return true
	return false

func test_jungle_tree_shake_drops_mahogany_wands_per_vanilla_rolls() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cell := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var base1 := cell + Vector3i(8, 8, 8)
	var base2 := cell + Vector3i(14, 8, 8)
	var base3 := cell + Vector3i(20, 8, 8)

	# First 1/200 roll succeeds -> LivingMahoganyWand 3360; second roll is not used.
	_place_tree(world, base1, "MahoganyTrunk")
	player.ClearMainInventory()
	player.TreeShakeFirstRollForTest = 0
	player.TreeShakeSecondRollForTest = 0
	# Deterministic KillTile_GetTreeDrops rolls: no bonus wood, no mushroom/acorn noise.
	player.TreeBonusWoodRoll35ForTest = 34
	player.TreeBonusWoodRoll3ForTest = 1
	player.TreeAcornRollForTest = 1
	assert_bool(_chop(player, base1)).override_failure_message(
		"Should chop MahoganyTrunk").is_true()
	assert_int(player.CountInventoryItem("LivingMahoganyWand")).override_failure_message(
		"Next(200)==0 should drop LivingMahoganyWand").is_equal(1)
	assert_int(player.CountInventoryItem("LivingMahoganyLeafWand")).is_equal(0)
	assert_int(player.CountInventoryItem("RichMahogany")).override_failure_message(
		"MahoganyTrunk wood drop should still be RichMahogany").is_equal(1)

	# First roll fails, second 1/200 roll succeeds -> LivingMahoganyLeafWand 3361.
	_place_tree(world, base2, "MahoganyTrunk")
	player.ClearMainInventory()
	player.TreeShakeFirstRollForTest = 1
	player.TreeShakeSecondRollForTest = 0
	assert_bool(_chop(player, base2)).is_true()
	assert_int(player.CountInventoryItem("LivingMahoganyWand")).override_failure_message(
		"Failed first roll must not drop LivingMahoganyWand").is_equal(0)
	assert_int(player.CountInventoryItem("LivingMahoganyLeafWand")).override_failure_message(
		"Second Next(200)==0 should drop LivingMahoganyLeafWand").is_equal(1)
	assert_int(player.CountInventoryItem("RichMahogany")).is_equal(1)

	# Both rolls fail -> no wand drop.
	_place_tree(world, base3, "MahoganyTrunk")
	player.ClearMainInventory()
	player.TreeShakeFirstRollForTest = 1
	player.TreeShakeSecondRollForTest = 1
	assert_bool(_chop(player, base3)).is_true()
	assert_int(player.CountInventoryItem("LivingMahoganyWand")).is_equal(0)
	assert_int(player.CountInventoryItem("LivingMahoganyLeafWand")).is_equal(0)
	assert_int(player.CountInventoryItem("RichMahogany")).is_equal(1)

	# Non-Jungle Forest tree (Trunk) never rolls the Jungle wand table.
	_place_tree(world, base3 + Vector3i(5, 0, 0), "Trunk")
	player.ClearMainInventory()
	player.TreeShakeFirstRollForTest = 0
	player.TreeShakeSecondRollForTest = 0
	assert_bool(_chop(player, base3 + Vector3i(5, 0, 0))).is_true()
	assert_int(player.CountInventoryItem("LivingMahoganyWand")).override_failure_message(
		"Forest tree must not drop Jungle wands").is_equal(0)
	assert_int(player.CountInventoryItem("LivingMahoganyLeafWand")).is_equal(0)
	assert_int(player.CountInventoryItem("Wood")).is_equal(1)

	# A bare trunk without leaves is not a leafy tree shake.
	_place_tree(world, base2, "MahoganyTrunk")
	var tool = world.Terrain.get_voxel_tool()
	tool.set_voxel(base2 + Vector3i.UP, 0)
	tool = null
	player.ClearMainInventory()
	player.TreeShakeFirstRollForTest = 0
	player.TreeShakeSecondRollForTest = 0
	assert_bool(_chop(player, base2)).is_true()
	assert_int(player.CountInventoryItem("LivingMahoganyWand")).override_failure_message(
		"Leafy tree top is required for vanilla ShakeTree").is_equal(0)
	player.TreeShakeFirstRollForTest = -1
	player.TreeShakeSecondRollForTest = -1
	player.TreeBonusWoodRoll35ForTest = -1
	player.TreeBonusWoodRoll3ForTest = -1
	player.TreeAcornRollForTest = -1
	await Helper.dispose_world(self, world)
