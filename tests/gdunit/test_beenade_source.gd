extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-BEENADE-TYPO-SOURCE:
# Vanilla Recipe.cs: Beenade (1130) x1 = Grenade x1 + Bee Wax x1 at Iron Anvil;
# Queen Bee drops Beenade x10-30 at 25% (QueenBeeBossBag also grants 10-30).
# Project previously split the item into unavailable typo key "Beeenade".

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

func test_beenade_recipe_crafts_real_item_without_typo_split() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	player.GiveItem("Grenade", 1)
	player.GiveItem("BeeWax", 1)
	assert_bool(player.CraftItemInGraveyardForTest("Beenade")).override_failure_message(
		"Beenade recipe (Grenade + BeeWax) should craft").is_true()
	assert_int(int(player.CountInventoryItem("Beenade"))).override_failure_message(
		"Real Beenade item 1130 should be granted").is_equal(1)
	assert_int(int(player.CountInventoryItem("Beeenade"))).override_failure_message(
		"Legacy Beeenade typo item must not exist").is_equal(0)
	assert_int(int(player.CountInventoryItem("Grenade"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("BeeWax"))).is_equal(0)

	# Missing Bee Wax rejects the recipe.
	player.ClearMainInventory()
	player.GiveItem("Grenade", 1)
	assert_bool(player.CraftItemInGraveyardForTest("Beenade")).override_failure_message(
		"Beenade recipe must reject missing BeeWax").is_false()
	assert_int(int(player.CountInventoryItem("Beenade"))).is_equal(0)

	# 32 craftable Beenades stack to 999 in one inventory slot.
	player.ClearMainInventory()
	player.GiveItem("Grenade", 32)
	player.GiveItem("BeeWax", 32)
	for _i in range(32):
		assert_bool(player.CraftItemInGraveyardForTest("Beenade")).is_true()
	assert_int(int(player.CountInventoryItem("Beenade"))).is_equal(32)
	assert_int(int(player.CountInventoryItem("Grenade"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("BeeWax"))).is_equal(0)

	await Helper.dispose_world(self, world)
