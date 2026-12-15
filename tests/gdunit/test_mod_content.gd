class_name TestModContent
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for the modular built-in mod content pipeline: representative items from
# every item module, block metadata, buffs and mod-registered crafting recipes.


func test_builtin_mod_items_blocks_buffs_and_recipes() -> void:
	var world := Helper.spawn_world(self)
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()

	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.set_physics_process(false)

	var item_ids := [
		"Gel", "MythrilOre", "WorkBench", "GoldBar",
		"VortexBreastplate", "CopperHelmet", "GoldBow", "MoltenPickaxe", "Meowmere",
		"Torch", "SuspiciousLookingEye", "WoodenSword", "LesserHealingPotion", "WoodenArrow",
		"MagicMirror", "Bomb", "RedDye", "TeleportationPylonPurity",
		"BloodySpine", "CelestialSigil", "LunarBar", "LunarCraftingStation",
		"MoonLordBossBag", "MoonLordMasterTrophy", "MoonLordPetItem",
	]
	for item_id in item_ids:
		player.ClearMainInventory()
		player.GiveItem(item_id, 1)
		assert_int(player.CountInventoryItem(item_id)).override_failure_message(
			"Item module did not register %s" % item_id
		).is_equal(1)

	for block_id in ["Stone", "MythrilOre", "TitaniumOre", "WoodPlatform", "ShimmerBlock"]:
		assert_int(world.GetBlockModel(block_id)).override_failure_message(
			"Block metadata missing for %s" % block_id
		).is_greater(0)

	player.ApplyBuff("Regeneration", 60.0)
	assert_bool(player.HasBuff("Regeneration")).is_true()
	player.RemoveBuff("Regeneration")
	player.ApplyBuff("Poisoned", 10.0)
	assert_bool(player.HasBuff("Poisoned")).is_true()
	player.RemoveBuff("Poisoned")

	player.ClearMainInventory()
	player.GiveItem("Wood", 1)
	player.GiveItem("Gel", 1)
	assert_bool(player.CraftItem("Torch")).is_true()
	assert_int(player.CountInventoryItem("Torch")).is_equal(3)

	player.ClearMainInventory()
	player.GiveItem("FragmentVortex", 10)
	player.GiveItem("LunarBar", 8)
	assert_bool(player.CraftItem("VortexHelmet")).is_true()
	assert_int(player.CountInventoryItem("VortexHelmet")).is_equal(1)

	await Helper.dispose_world(self, world)
