extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-CHEST-SHIMMER-EXTRA:
# LivingTree structure chest guarantees LeafWand, MushroomCave guarantees GlowingMushroom x25.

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

func test_living_tree_and_mushroom_cave_guaranteed_sources() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var chests := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node):
			chests[str(node.ChestKey)] = node
	assert_bool(chests.has("LivingTree")).override_failure_message("Missing LivingTree structure chest").is_true()
	assert_bool(chests.has("MushroomCave")).override_failure_message("Missing MushroomCave structure chest").is_true()
	if chests.has("LivingTree"):
		var tree_chest = chests["LivingTree"]
		assert_int(int(tree_chest.CountItem("LeafWand"))).override_failure_message(
			"LivingTree chest should contain guaranteed LeafWand").is_equal(1)
		assert_int(int(tree_chest.CountItem("LivingWoodWand"))).override_failure_message(
			"LivingTree chest should contain LivingWoodWand").is_equal(1)
	if chests.has("MushroomCave"):
		var mushroom_chest = chests["MushroomCave"]
		assert_int(int(mushroom_chest.CountItem("GlowingMushroom"))).override_failure_message(
			"MushroomCave chest should contain 25 GlowingMushroom").is_equal(25)
	await Helper.dispose_world(self, world)
