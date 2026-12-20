extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"GoblinBattleStandard": 361,
	"FairyBell": 425,
	"FleshCloningVaat": 2193,
	"Seashell": 2625,
	"MartianHolobookcase": 2817,
	"EnchantedNightcrawler": 3191,
	"CageEnchantedNightcrawler": 3254,
	"CageBuggy": 3255,
	"CageGrubby": 3256,
	"CageSluggy": 3257,
	"FairyCritterPink": 4068,
	"FairyCritterGreen": 4069,
	"FairyCritterBlue": 4070,
	"ShellPileBlock": 4090,
	"LesionStation": 4142,
	"GreenMoss": 4349,
	"BrownMoss": 4350,
	"RedMoss": 4351,
	"BlueMoss": 4352,
	"PurpleMoss": 4353,
	"BoulderStatue": 4355,
	"AmethystEcho": 4490,
	"TopazEcho": 4491,
	"SapphireEcho": 4492,
	"EmeraldEcho": 4493,
	"RubyEcho": 4494,
	"DiamondEcho": 4495,
	"Cave1Echo": 4496,
	"Cave2Echo": 4497,
	"Cave3Echo": 4498,
	"Cave4Echo": 4499,
	"Cave5Echo": 4500,
	"AmberStoneWallEcho": 4647,
	"PinkFairyJar": 4655,
	"GreenFairyJar": 4656,
	"BlueFairyJar": 4657,
	"BambooFence": 4667,
	"HellButterfly": 4845,
	"HellButterflyJar": 4846,
	"Lavafly": 4847,
	"LavaflyinaBottle": 4848,
	"PotSuspended": 4858,
	"PotSuspendedDaybloom": 4859,
	"PotSuspendedMoonglow": 4860,
	"PotSuspendedWaterleaf": 4861,
	"PotSuspendedShiverthorn": 4862,
	"PotSuspendedBlinkroot": 4863,
	"PotSuspendedDeathweedCorrupt": 4864,
	"PotSuspendedDeathweedCrimson": 4865,
	"PotSuspendedFireblossom": 4866,
	"BrazierSuspended": 4867,
	"VolcanoSmall": 4868,
	"VolcanoLarge": 4869,
	"EchoPlatform": 5292,
	"TNTBarrel": 5327,
	"EchoMonolith": 5345,
	"Shimmerfly": 5350,
	"ShimmerflyinaBottle": 5351,
	"BouncyBoulder": 5383,
	"LifeCrystalBoulder": 5384,
	"RainbowBoulder": 5514,
	"Poulder": 5516,
	"LavaBoulder": 5520,
	"SpiderBoulder": 5521,
	"Ghoulder": 5522,
}

const RECIPES := [
	{"result": "GoblinBattleStandard", "amount": 1, "ingredients": [["TatteredCloth", 10], ["Wood", 5]]},
	{"result": "FairyBell", "amount": 1, "ingredients": [["Bell", 1], ["PixieDust", 25], ["SoulofLight", 8], ["SoulofSight", 10]]},
	{"result": "FleshCloningVaat", "amount": 1, "ingredients": [["LesionStation", 1], ["SoulofNight", 10]]},
	{"result": "MartianHolobookcase", "amount": 1, "ingredients": [["MartianConduitPlating", 20], ["Book", 10]]},
	{"result": "CageEnchantedNightcrawler", "amount": 1, "ingredients": [["Terrarium", 1], ["EnchantedNightcrawler", 1]]},
	{"result": "CageBuggy", "amount": 1, "ingredients": [["Terrarium", 1], ["Buggy", 1]]},
	{"result": "CageGrubby", "amount": 1, "ingredients": [["Terrarium", 1], ["Grubby", 1]]},
	{"result": "CageSluggy", "amount": 1, "ingredients": [["Terrarium", 1], ["Sluggy", 1]]},
	{"result": "ShellPileBlock", "amount": 4, "ingredients": [["Seashell", 1]]},
	{"result": "LesionStation", "amount": 1, "ingredients": [["FleshCloningVaat", 1], ["SoulofNight", 10]]},
	{"result": "BoulderStatue", "amount": 1, "ingredients": [["StoneBlock", 50], ["Boulder", 5]]},
	{"result": "AmethystEcho", "amount": 4, "ingredients": [["AmethystStoneBlock", 1]]},
	{"result": "TopazEcho", "amount": 4, "ingredients": [["TopazStoneBlock", 1]]},
	{"result": "SapphireEcho", "amount": 4, "ingredients": [["SapphireStoneBlock", 1]]},
	{"result": "EmeraldEcho", "amount": 4, "ingredients": [["EmeraldStoneBlock", 1]]},
	{"result": "RubyEcho", "amount": 4, "ingredients": [["RubyStoneBlock", 1]]},
	{"result": "DiamondEcho", "amount": 4, "ingredients": [["DiamondStoneBlock", 1]]},
	{"result": "Cave1Echo", "amount": 4, "ingredients": [["GreenMoss", 1]]},
	{"result": "Cave2Echo", "amount": 4, "ingredients": [["BrownMoss", 1]]},
	{"result": "Cave3Echo", "amount": 4, "ingredients": [["RedMoss", 1]]},
	{"result": "Cave4Echo", "amount": 4, "ingredients": [["BlueMoss", 1]]},
	{"result": "Cave5Echo", "amount": 4, "ingredients": [["PurpleMoss", 1]]},
	{"result": "AmberStoneWallEcho", "amount": 4, "ingredients": [["AmberStoneBlock", 1]]},
	{"result": "PinkFairyJar", "amount": 1, "ingredients": [["Bottle", 1], ["FairyCritterPink", 1]]},
	{"result": "GreenFairyJar", "amount": 1, "ingredients": [["Bottle", 1], ["FairyCritterGreen", 1]]},
	{"result": "BlueFairyJar", "amount": 1, "ingredients": [["Bottle", 1], ["FairyCritterBlue", 1]]},
	{"result": "BambooFence", "amount": 4, "ingredients": [["BambooBlock", 1]]},
	{"result": "HellButterflyJar", "amount": 1, "ingredients": [["Bottle", 1], ["HellButterfly", 1]]},
	{"result": "LavaflyinaBottle", "amount": 1, "ingredients": [["Bottle", 1], ["Lavafly", 1]]},
	{"result": "PotSuspendedDaybloom", "amount": 1, "ingredients": [["PotSuspended", 1], ["Daybloom", 1]]},
	{"result": "PotSuspendedMoonglow", "amount": 1, "ingredients": [["PotSuspended", 1], ["Moonglow", 1]]},
	{"result": "PotSuspendedWaterleaf", "amount": 1, "ingredients": [["PotSuspended", 1], ["Waterleaf", 1]]},
	{"result": "PotSuspendedShiverthorn", "amount": 1, "ingredients": [["PotSuspended", 1], ["Shiverthorn", 1]]},
	{"result": "PotSuspendedBlinkroot", "amount": 1, "ingredients": [["PotSuspended", 1], ["Blinkroot", 1]]},
	{"result": "PotSuspendedDeathweedCorrupt", "amount": 1, "ingredients": [["PotSuspended", 1], ["Deathweed", 1]]},
	{"result": "PotSuspendedDeathweedCrimson", "amount": 1, "ingredients": [["PotSuspended", 1], ["Deathweed", 1]]},
	{"result": "PotSuspendedFireblossom", "amount": 1, "ingredients": [["PotSuspended", 1], ["Fireblossom", 1]]},
	{"result": "BrazierSuspended", "amount": 1, "ingredients": [["PotSuspended", 1], ["Torch", 3]]},
	{"result": "VolcanoLarge", "amount": 1, "ingredients": [["VolcanoSmall", 3]]},
	{"result": "EchoPlatform", "amount": 2, "ingredients": [["EchoBlock", 1]]},
	{"result": "TNTBarrel", "amount": 1, "ingredients": [["Dynamite", 3], ["Barrel", 1]]},
	{"result": "EchoMonolith", "amount": 1, "ingredients": [["EchoBlock", 20], ["Wire", 6], ["GrayBrick", 10]]},
	{"result": "ShimmerflyinaBottle", "amount": 1, "ingredients": [["Bottle", 1], ["Shimmerfly", 1]]},
	{"result": "BouncyBoulder", "amount": 1, "ingredients": [["Boulder", 1], ["PinkGel", 5]]},
	{"result": "LifeCrystalBoulder", "amount": 1, "ingredients": [["Boulder", 1], ["LifeCrystal", 1]]},
	{"result": "RainbowBoulder", "amount": 1, "ingredients": [["Boulder", 1], ["FallenStar", 50]]},
	{"result": "Poulder", "amount": 1, "ingredients": [["PoopBlock", 20]]},
	{"result": "LavaBoulder", "amount": 1, "ingredients": [["Boulder", 1], ["LavaBomb", 1]]},
	{"result": "SpiderBoulder", "amount": 1, "ingredients": [["Boulder", 1], ["Cobweb", 200]]},
	{"result": "Ghoulder", "amount": 1, "ingredients": [["Boulder", 1]]},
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


func test_remaining_placeable_extras_items_and_recipes() -> void:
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
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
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
		assert_bool(player.CraftItemInGraveyardForTest(result_id)).override_failure_message(
			result_id + " recipe should fail when short").is_false()
	await Helper.dispose_world(self, world)
