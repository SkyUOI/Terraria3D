extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"BlueJay": 2016,
	"Cardinal": 2017,
	"MallardDuck": 2122,
	"BlackScorpion": 2156,
	"BunnyCage": 2162,
	"SquirrelCage": 2163,
	"MallardDuckCage": 2164,
	"DuckCage": 2165,
	"BirdCage": 2166,
	"BlueJayCage": 2167,
	"CardinalCage": 2168,
	"SnailCage": 2174,
	"GlowingSnailCage": 2175,
	"ScorpionCage": 2186,
	"BlackScorpionCage": 2187,
	"FrogCage": 2190,
	"MouseCage": 2191,
	"PenguinCage": 2206,
	"WormCage": 2207,
	"GrasshopperCage": 2741,
	"GoldBird": 2889,
	"GoldBunny": 2890,
	"GoldButterfly": 2891,
	"GoldFrog": 2892,
	"GoldGrasshopper": 2893,
	"GoldMouse": 2894,
	"GoldWorm": 2895,
	"GoldBirdCage": 3070,
	"GoldBunnyCage": 3071,
	"GoldButterflyCage": 3072,
	"GoldFrogCage": 3073,
	"GoldGrasshopperCage": 3074,
	"GoldMouseCage": 3075,
	"GoldWormCage": 3076,
	"SquirrelGold": 3564,
	"SquirrelOrangeCage": 3565,
	"SquirrelGoldCage": 3566,
	"LadyBug": 4361,
	"GoldLadyBug": 4362,
	"Maggot": 4363,
	"MaggotCage": 4364,
	"Grebe": 4374,
	"Rat": 4375,
	"RatCage": 4376,
	"LadybugCage": 4380,
	"OwlCage": 4396,
	"GoldLadybugCage": 4399,
	"WaterStrider": 4418,
	"GoldWaterStrider": 4419,
	"TurtleCage": 4461,
	"TurtleJungleCage": 4462,
	"GrebeCage": 4473,
	"SeagullCage": 4474,
	"WaterStriderCage": 4475,
	"GoldWaterStriderCage": 4476,
	"Seahorse": 4480,
	"SeahorseCage": 4481,
	"GoldSeahorse": 4482,
	"GoldSeahorseCage": 4483,
	"GemSquirrelAmethyst": 4831,
	"GemSquirrelTopaz": 4832,
	"GemSquirrelSapphire": 4833,
	"GemSquirrelEmerald": 4834,
	"GemSquirrelRuby": 4835,
	"GemSquirrelDiamond": 4836,
	"GemSquirrelAmber": 4837,
	"GemBunnyAmethyst": 4838,
	"GemBunnyTopaz": 4839,
	"GemBunnySapphire": 4840,
	"GemBunnyEmerald": 4841,
	"GemBunnyRuby": 4842,
	"GemBunnyDiamond": 4843,
	"GemBunnyAmber": 4844,
	"MagmaSnail": 4849,
	"MagmaSnailCage": 4850,
	"AmethystBunnyCage": 4882,
	"TopazBunnyCage": 4883,
	"SapphireBunnyCage": 4884,
	"EmeraldBunnyCage": 4885,
	"RubyBunnyCage": 4886,
	"DiamondBunnyCage": 4887,
	"AmberBunnyCage": 4888,
	"AmethystSquirrelCage": 4889,
	"TopazSquirrelCage": 4890,
	"SapphireSquirrelCage": 4891,
	"EmeraldSquirrelCage": 4892,
	"RubySquirrelCage": 4893,
	"DiamondSquirrelCage": 4894,
	"AmberSquirrelCage": 4895,
	"TruffleWormCage": 4963,
	"Stinkbug": 5132,
	"StinkbugCage": 5133,
	"ScarletMacawCage": 5213,
	"BlueMacawCage": 5301,
	"ToucanCage": 5314,
	"YellowCockatielCage": 5315,
	"GrayCockatielCage": 5316,
	"Pufferfish": 5511,
	"PufferfishCage": 5512,
}

const RECIPES := [
	{"result": "BunnyCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Bunny", 1]]},
	{"result": "SquirrelCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Squirrel", 1]]},
	{"result": "MallardDuckCage", "amount": 1, "ingredients": [["Terrarium", 1], ["MallardDuck", 1]]},
	{"result": "DuckCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Duck", 1]]},
	{"result": "BirdCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Bird", 1]]},
	{"result": "BlueJayCage", "amount": 1, "ingredients": [["Terrarium", 1], ["BlueJay", 1]]},
	{"result": "CardinalCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Cardinal", 1]]},
	{"result": "SnailCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Snail", 1]]},
	{"result": "GlowingSnailCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GlowingSnail", 1]]},
	{"result": "ScorpionCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Scorpion", 1]]},
	{"result": "BlackScorpionCage", "amount": 1, "ingredients": [["Terrarium", 1], ["BlackScorpion", 1]]},
	{"result": "FrogCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Frog", 1]]},
	{"result": "MouseCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Mouse", 1]]},
	{"result": "PenguinCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Penguin", 1]]},
	{"result": "WormCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Worm", 1]]},
	{"result": "GrasshopperCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Grasshopper", 1]]},
	{"result": "GoldBirdCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GoldBird", 1]]},
	{"result": "GoldBunnyCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GoldBunny", 1]]},
	{"result": "GoldButterflyCage", "amount": 1, "ingredients": [["GoldButterfly", 1], ["Bottle", 1]]},
	{"result": "GoldFrogCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GoldFrog", 1]]},
	{"result": "GoldGrasshopperCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GoldGrasshopper", 1]]},
	{"result": "GoldMouseCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GoldMouse", 1]]},
	{"result": "GoldWormCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GoldWorm", 1]]},
	{"result": "SquirrelOrangeCage", "amount": 1, "ingredients": [["Terrarium", 1], ["SquirrelRed", 1]]},
	{"result": "SquirrelGoldCage", "amount": 1, "ingredients": [["Terrarium", 1], ["SquirrelGold", 1]]},
	{"result": "MaggotCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Maggot", 1]]},
	{"result": "RatCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Rat", 1]]},
	{"result": "LadybugCage", "amount": 1, "ingredients": [["Terrarium", 1], ["LadyBug", 1]]},
	{"result": "OwlCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Owl", 1]]},
	{"result": "GoldLadybugCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GoldLadyBug", 1]]},
	{"result": "TurtleCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Turtle", 1]]},
	{"result": "TurtleJungleCage", "amount": 1, "ingredients": [["Terrarium", 1], ["TurtleJungle", 1]]},
	{"result": "GrebeCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Grebe", 1]]},
	{"result": "SeagullCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Seagull", 1]]},
	{"result": "WaterStriderCage", "amount": 1, "ingredients": [["Terrarium", 1], ["WaterStrider", 1]]},
	{"result": "GoldWaterStriderCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GoldWaterStrider", 1]]},
	{"result": "SeahorseCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Seahorse", 1]]},
	{"result": "GoldSeahorseCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GoldSeahorse", 1]]},
	{"result": "MagmaSnailCage", "amount": 1, "ingredients": [["Terrarium", 1], ["MagmaSnail", 1]]},
	{"result": "AmethystBunnyCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GemBunnyAmethyst", 1]]},
	{"result": "TopazBunnyCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GemBunnyTopaz", 1]]},
	{"result": "SapphireBunnyCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GemBunnySapphire", 1]]},
	{"result": "EmeraldBunnyCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GemBunnyEmerald", 1]]},
	{"result": "RubyBunnyCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GemBunnyRuby", 1]]},
	{"result": "DiamondBunnyCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GemBunnyDiamond", 1]]},
	{"result": "AmberBunnyCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GemBunnyAmber", 1]]},
	{"result": "AmethystSquirrelCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GemSquirrelAmethyst", 1]]},
	{"result": "TopazSquirrelCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GemSquirrelTopaz", 1]]},
	{"result": "SapphireSquirrelCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GemSquirrelSapphire", 1]]},
	{"result": "EmeraldSquirrelCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GemSquirrelEmerald", 1]]},
	{"result": "RubySquirrelCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GemSquirrelRuby", 1]]},
	{"result": "DiamondSquirrelCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GemSquirrelDiamond", 1]]},
	{"result": "AmberSquirrelCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GemSquirrelAmber", 1]]},
	{"result": "TruffleWormCage", "amount": 1, "ingredients": [["Terrarium", 1], ["TruffleWorm", 1]]},
	{"result": "StinkbugCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Stinkbug", 1]]},
	{"result": "ScarletMacawCage", "amount": 1, "ingredients": [["Terrarium", 1], ["ScarletMacaw", 1]]},
	{"result": "BlueMacawCage", "amount": 1, "ingredients": [["Terrarium", 1], ["BlueMacaw", 1]]},
	{"result": "ToucanCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Toucan", 1]]},
	{"result": "YellowCockatielCage", "amount": 1, "ingredients": [["Terrarium", 1], ["YellowCockatiel", 1]]},
	{"result": "GrayCockatielCage", "amount": 1, "ingredients": [["Terrarium", 1], ["GrayCockatiel", 1]]},
	{"result": "PufferfishCage", "amount": 1, "ingredients": [["Terrarium", 1], ["Pufferfish", 1]]},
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


func test_remaining_furniture_batch9_items_and_recipes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for item_id in ITEMS:
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(ITEMS[item_id]))).override_failure_message(
			"Missing icon for " + str(item_id)).is_true()
		var name_key := "Items.ItemName." + str(item_id)
		var translated := str(TranslationServer.translate(name_key))
		assert_bool(translated != name_key and not translated.is_empty() and not translated.contains("{$")).override_failure_message(
			"Missing vanilla item name for " + str(item_id)).is_true()
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)
	for recipe in RECIPES:
		var result_id := str(recipe["result"])
		var expected_amount := int(recipe["amount"])
		var ingredients: Array = recipe["ingredients"]
		player.ClearMainInventory()
		for entry in ingredients:
			player.GiveItem(str(entry[0]), int(entry[1]))
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should craft").is_true()
		assert_int(int(player.CountInventoryItem(result_id))).override_failure_message(
			result_id + " result count").is_equal(expected_amount)
		for entry in ingredients:
			assert_int(int(player.CountInventoryItem(str(entry[0])))).override_failure_message(
				result_id + " should consume " + str(entry[0])).is_equal(0)
		player.ClearMainInventory()
		for idx in range(ingredients.size()):
			var entry = ingredients[idx]
			var qty := int(entry[1]) - (1 if idx == ingredients.size() - 1 else 0)
			if qty > 0: player.GiveItem(str(entry[0]), qty)
		assert_bool(player.CraftItem(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()
	await Helper.dispose_world(self, world)
