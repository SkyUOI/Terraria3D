extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for CHEST-SHRINE-SWORD-IN-STONE:
# - Vanilla EnchantedSwordBiome places tile 187 style 17 (Enchanted Sword in Stone)
#   with no chest in the shrine. WorldGen.KillTile_GetItemDrops case 187 drops
#   EnchantedSword (989) unless Main.rand.Next(30) == 0 -> Terragrim (4144).
# - Terraria3D's compressed SwordShrine grotto replaces the former GoldChest stand-in
#   with a breakable SwordShrinePedestal using the real tile 187 pickaxe break path.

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

func _find_pedestal() -> Node:
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "SwordShrinePedestal":
			return node
	return null

func _drop_count(item_id: String) -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == item_id:
			count += 1
	return count

func _assert_shrine_pedestal_drop(roll_override: int, expected_item: String) -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_bool(player.HasPlacedFurnitureModel("SwordShrinePedestal")).override_failure_message(
		"SwordShrinePedestal should be a registered placed model").is_true()
	var chests := []
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and str(node.ChestKey) == "SwordShrine":
			chests.append(node)
	assert_int(chests.size()).override_failure_message(
		"SwordShrine must not place a stand-in Gold Chest").is_equal(0)
	var pedestal = _find_pedestal()
	assert_object(pedestal).override_failure_message(
		"Enchanted Sword Shrine grotto must contain one SwordShrinePedestal").is_not_null()
	if pedestal == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(pedestal.is_in_group("floor_models")).override_failure_message(
		"SwordShrinePedestal is a 1x1 small-decor tile, not floor model").is_false()
	var sword_visual = pedestal.get_node_or_null("PedestalSword")
	assert_object(sword_visual).override_failure_message(
		"SwordShrinePedestal should render the EnchantedSword item mesh").is_not_null()
	if sword_visual != null:
		assert_bool(sword_visual.mesh is ArrayMesh).is_true()
	player.SwordShrineDropRollOverrideForTest = roll_override
	var before := _drop_count(expected_item)
	assert_bool(player.HitVoxelWithTool(pedestal.VoxelPos, "CopperPickaxe")).override_failure_message(
		"CopperPickaxe should mine tileNoFail Sword pedestal tile 187 in one hit").is_true()
	assert_bool(pedestal.is_queued_for_deletion()).override_failure_message(
		"Breaking SwordShrinePedestal should remove its node").is_true()
	assert_int(_drop_count(expected_item)).override_failure_message(
		"Tile 187 pedestal must drop %s" % expected_item).is_equal(before + 1)
	await Helper.dispose_world(self, world)

func test_shrine_pedestal_default_roll_drops_enchanted_sword() -> void:
	await _assert_shrine_pedestal_drop(1, "EnchantedSword")

func test_shrine_pedestal_one_in_thirty_roll_drops_terragrim() -> void:
	await _assert_shrine_pedestal_drop(0, "Terragrim")
