extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-GEM-TREE-DROP-RUNTIME:
# Vanilla KillTile_GetItemDrops cases 583..589 SetGemTreeDrops wired into
# Player.ChopTreeFrom: each gem trunk cell drops 1/10 gem (stack 1) else 1-2
# StoneBlock, with a 1/2 gem seed secondary drop on the bottom root cell only.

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

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _place_gem_tree(world: Node, tool, base: Vector3i, trunk_id: String,
		leaf_id: String, trunk_height: int) -> Vector3i:
	_clear_box(tool, base, 4, -2, 10, 4)
	var stone := int(world.GetBlockModel("Stone"))
	var trunk_model := int(world.GetBlockModel(trunk_id))
	var leaf_model := int(world.GetBlockModel(leaf_id))
	assert_int(trunk_model).override_failure_message("Missing trunk model " + trunk_id).is_greater(0)
	assert_int(leaf_model).override_failure_message("Missing leaf model " + leaf_id).is_greater(0)
	tool.set_voxel(base, stone)
	var start := base + Vector3i.UP
	for dy in range(0, trunk_height):
		tool.set_voxel(start + Vector3i.UP * dy, trunk_model)
	tool.set_voxel(start + Vector3i.UP * trunk_height, leaf_model)
	return start

func _chop_and_collect(player: CharacterBody3D, start: Vector3i) -> void:
	player.ClearMainInventory()
	player.GiveItem("CopperAxe", 1)
	assert_bool(player.SelectItemById("CopperAxe")).is_true()
	assert_bool(player.MineVoxelAt(start, true)).override_failure_message(
		"Gem tree trunk should chop").is_true()
	player.CollectAllWorldDropsForTest()

func test_gem_tree_cells_drop_gems_or_stone_stack_and_root_seed() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-16, 14, 6)
	var height := 3

	var kinds := [
		["TopazGemTreeTrunk", "TopazGemTreeLeaves", "Topaz", "GemTreeTopazSeed"],
		["AmethystGemTreeTrunk", "AmethystGemTreeLeaves", "Amethyst", "GemTreeAmethystSeed"],
		["SapphireGemTreeTrunk", "SapphireGemTreeLeaves", "Sapphire", "GemTreeSapphireSeed"],
		["EmeraldGemTreeTrunk", "EmeraldGemTreeLeaves", "Emerald", "GemTreeEmeraldSeed"],
		["RubyGemTreeTrunk", "RubyGemTreeLeaves", "Ruby", "GemTreeRubySeed"],
		["DiamondGemTreeTrunk", "DiamondGemTreeLeaves", "Diamond", "GemTreeDiamondSeed"],
		["AmberGemTreeTrunk", "AmberGemTreeLeaves", "Amber", "GemTreeAmberSeed"],
	]
	# Deterministic gem outcome (Next(10)==0) and root seed success (Next(2)==0).
	player.TreeGemRoll10ForTest = 0
	player.TreeGemSeedRollForTest = 0
	for index in range(kinds.size()):
		var entry: Array = kinds[index]
		var cell_base := base + Vector3i(index * 6, 0, 0)
		var start := _place_gem_tree(world, tool, cell_base, str(entry[0]), str(entry[1]), height)
		player.TreeGemRoll10ForTest = 0
		player.TreeGemSeedRollForTest = 0
		_chop_and_collect(player, start)
		var gem_id := str(entry[2])
		var seed_id := str(entry[3])
		assert_int(int(player.CountInventoryItem(gem_id))).override_failure_message(
			"%s gem drop count" % gem_id).is_equal(height)
		assert_int(int(player.CountInventoryItem(seed_id))).override_failure_message(
			"%s root seed drop count" % seed_id).is_equal(1)
		assert_int(int(player.CountInventoryItem("StoneBlock"))).is_equal(0)
		assert_int(int(player.CountInventoryItem("Wood"))).is_equal(0)

	# Non-gem roll: each trunk cell drops StoneBlock with Next(1,3) stack 1 or 2,
	# no axe bonus or special-seed extra multiplier, and failed root seed roll drops none.
	var stone_start := _place_gem_tree(world, tool, base + Vector3i(0, 0, 6),
		"TopazGemTreeTrunk", "TopazGemTreeLeaves", height)
	player.TreeGemRoll10ForTest = 1
	player.TreeGemStackRollForTest = 1 # Next(2)=1 -> Next(1,3) stack roll 2
	player.TreeGemSeedRollForTest = 1 # seed roll fails
	player.TreeBonusWoodRoll35ForTest = 0
	player.TreeBonusWoodRoll3ForTest = 0
	_chop_and_collect(player, stone_start)
	assert_int(int(player.CountInventoryItem("StoneBlock"))).override_failure_message(
		"Each gem trunk cell should drop StoneBlock stack 2 without axe bonus").is_equal(height * 2)
	assert_int(int(player.CountInventoryItem("Topaz"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("GemTreeTopazSeed"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("Wood"))).is_equal(0)

	await Helper.dispose_world(self, world)
