extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"GoldChest": 306,
	"ShadowChest": 328,
	"IvyChest": 680,
	"WebCoveredChest": 952,
	"JungleChest": 1528,
	"CorruptionChest": 1529,
	"CrimsonChest": 1530,
	"HallowedChest": 1531,
	"FrozenChest": 1532,
	"MonarchButterfly": 1994,
	"PurpleEmperorButterfly": 1995,
	"RedAdmiralButterfly": 1996,
	"UlyssesButterfly": 1997,
	"SulphurButterfly": 1998,
	"TreeNymphButterfly": 1999,
	"ZebraSwallowtailButterfly": 2000,
	"JuliaButterfly": 2001,
	"MonarchButterflyJar": 2178,
	"PurpleEmperorButterflyJar": 2179,
	"RedAdmiralButterflyJar": 2180,
	"UlyssesButterflyJar": 2181,
	"SulphurButterflyJar": 2182,
	"TreeNymphButterflyJar": 2183,
	"ZebraSwallowtailButterflyJar": 2184,
	"JuliaButterflyJar": 2185,
	"AmberGemsparkWall": 2677,
	"AmberGemsparkWallOff": 2678,
	"AmethystGemsparkWall": 2679,
	"AmethystGemsparkWallOff": 2680,
	"DiamondGemsparkWall": 2681,
	"DiamondGemsparkWallOff": 2682,
	"EmeraldGemsparkWall": 2683,
	"EmeraldGemsparkWallOff": 2684,
	"RubyGemsparkWall": 2685,
	"RubyGemsparkWallOff": 2686,
	"SapphireGemsparkWall": 2687,
	"SapphireGemsparkWallOff": 2688,
	"TopazGemsparkWall": 2689,
	"TopazGemsparkWallOff": 2690,
	"Fake_Chest": 3665,
	"Fake_GoldChest": 3666,
	"Fake_ShadowChest": 3667,
	"Fake_EbonwoodChest": 3668,
	"Fake_RichMahoganyChest": 3669,
	"Fake_PearlwoodChest": 3670,
	"Fake_IvyChest": 3671,
	"Fake_IceChest": 3672,
	"Fake_LivingWoodChest": 3673,
	"Fake_SkywareChest": 3674,
	"Fake_ShadewoodChest": 3675,
	"Fake_WebCoveredChest": 3676,
	"Fake_LihzahrdChest": 3677,
	"Fake_WaterChest": 3678,
	"Fake_JungleChest": 3679,
	"Fake_CorruptionChest": 3680,
	"Fake_CrimsonChest": 3681,
	"Fake_HallowedChest": 3682,
	"Fake_FrozenChest": 3683,
	"Fake_DynastyChest": 3684,
	"Fake_HoneyChest": 3685,
	"Fake_SteampunkChest": 3686,
	"Fake_PalmWoodChest": 3687,
	"Fake_MushroomChest": 3688,
	"Fake_BorealWoodChest": 3689,
	"Fake_SlimeChest": 3690,
	"Fake_GreenDungeonChest": 3691,
	"Fake_PinkDungeonChest": 3692,
	"Fake_BlueDungeonChest": 3693,
	"Fake_BoneChest": 3694,
	"Fake_CactusChest": 3695,
	"Fake_FleshChest": 3696,
	"Fake_ObsidianChest": 3697,
	"Fake_PumpkinChest": 3698,
	"Fake_SpookyChest": 3699,
	"Fake_GlassChest": 3700,
	"Fake_MartianChest": 3701,
	"Fake_MeteoriteChest": 3702,
	"Fake_GraniteChest": 3703,
	"Fake_MarbleChest": 3704,
	"Fake_CrystalChest": 3886,
	"Fake_GoldenChest": 3887,
	"CrystalDoor": 3888,
	"CrystalChair": 3889,
	"CrystalBathtub": 3895,
	"CrystalDresser": 3911,
	"CrystalTable": 3920,
	"SpiderBookcase": 3933,
	"SpiderPiano": 3944,
	"Fake_SpiderChest": 3950,
	"Fake_LesionChest": 3976,
	"Fake_SolarChest": 4164,
	"Fake_VortexChest": 4185,
	"Fake_NebulaChest": 4206,
	"Fake_StardustChest": 4227,
	"GolfChest": 4265,
	"Fake_GolfChest": 4266,
	"Fake_DesertChest": 4268,
	"BlackDragonflyJar": 4327,
	"BlueDragonflyJar": 4328,
	"GreenDragonflyJar": 4329,
	"OrangeDragonflyJar": 4330,
	"RedDragonflyJar": 4331,
	"YellowDragonflyJar": 4332,
	"Fake_BambooChest": 4585,
	"DungeonDesertChest": 4712,
	"Fake_DungeonDesertChest": 4713,
	"Fake_CoralChest": 5167,
	"Fake_BalloonChest": 5188,
	"AshWoodBookcase": 5192,
	"AshWoodPiano": 5203,
	"Fake_AshWoodChest": 5209,
	"Fake_AetheriumChest": 5567,
	"Fake_FallenStarChest": 5620,
	"Fake_FeywoodChest": 5708,
	"Fake_HallowedFurnitureChest": 5731,
	"Fake_GothicChest": 5754,
	"Fake_DemoniteChest": 5776,
	"Fake_CrimtaneChest": 5797,
	"Fake_SnowChest": 5818,
	"Fake_FlinxFurChest": 5839,
	"Fake_PineChest": 5857,
	"Fake_EasterChest": 5878,
	"Fake_StoneChest": 5897,
	"Fake_JellyfishChest": 5918,
	"Fake_HarpyChest": 5952,
	"Fake_CloudChest": 5974,
	"Fake_MoonplateChest": 5995,
	"Fake_LibrarianChest": 6018,
	"Fake_SpikeChest": 6041,
	"Fake_OfficeChest": 6064,
	"Fake_ForbiddenChest": 6087,
	"Fake_BoulderChest": 6131,
}

const RECIPES := [
	{"result": "MonarchButterflyJar", "amount": 1, "ingredients": [["MonarchButterfly", 1], ["Bottle", 1]]},
	{"result": "PurpleEmperorButterflyJar", "amount": 1, "ingredients": [["PurpleEmperorButterfly", 1], ["Bottle", 1]]},
	{"result": "RedAdmiralButterflyJar", "amount": 1, "ingredients": [["RedAdmiralButterfly", 1], ["Bottle", 1]]},
	{"result": "UlyssesButterflyJar", "amount": 1, "ingredients": [["UlyssesButterfly", 1], ["Bottle", 1]]},
	{"result": "SulphurButterflyJar", "amount": 1, "ingredients": [["SulphurButterfly", 1], ["Bottle", 1]]},
	{"result": "TreeNymphButterflyJar", "amount": 1, "ingredients": [["TreeNymphButterfly", 1], ["Bottle", 1]]},
	{"result": "ZebraSwallowtailButterflyJar", "amount": 1, "ingredients": [["ZebraSwallowtailButterfly", 1], ["Bottle", 1]]},
	{"result": "JuliaButterflyJar", "amount": 1, "ingredients": [["JuliaButterfly", 1], ["Bottle", 1]]},
	{"result": "AmberGemsparkWall", "amount": 4, "ingredients": [["AmberGemsparkBlock", 1]]},
	{"result": "AmberGemsparkWallOff", "amount": 4, "ingredients": [["AmberGemsparkBlock", 1]]},
	{"result": "AmethystGemsparkWall", "amount": 4, "ingredients": [["AmethystGemsparkBlock", 1]]},
	{"result": "AmethystGemsparkWallOff", "amount": 4, "ingredients": [["AmethystGemsparkBlock", 1]]},
	{"result": "DiamondGemsparkWall", "amount": 4, "ingredients": [["DiamondGemsparkBlock", 1]]},
	{"result": "DiamondGemsparkWallOff", "amount": 4, "ingredients": [["DiamondGemsparkBlock", 1]]},
	{"result": "EmeraldGemsparkWall", "amount": 4, "ingredients": [["EmeraldGemsparkBlock", 1]]},
	{"result": "EmeraldGemsparkWallOff", "amount": 4, "ingredients": [["EmeraldGemsparkBlock", 1]]},
	{"result": "RubyGemsparkWall", "amount": 4, "ingredients": [["RubyGemsparkBlock", 1]]},
	{"result": "RubyGemsparkWallOff", "amount": 4, "ingredients": [["RubyGemsparkBlock", 1]]},
	{"result": "SapphireGemsparkWall", "amount": 4, "ingredients": [["SapphireGemsparkBlock", 1]]},
	{"result": "SapphireGemsparkWallOff", "amount": 4, "ingredients": [["SapphireGemsparkBlock", 1]]},
	{"result": "TopazGemsparkWall", "amount": 4, "ingredients": [["TopazGemsparkBlock", 1]]},
	{"result": "TopazGemsparkWallOff", "amount": 4, "ingredients": [["TopazGemsparkBlock", 1]]},
	{"result": "Fake_Chest", "amount": 1, "ingredients": [["Chest", 1], ["Wire", 10]]},
	{"result": "Fake_GoldChest", "amount": 1, "ingredients": [["GoldChest", 1], ["Wire", 10]]},
	{"result": "Fake_ShadowChest", "amount": 1, "ingredients": [["ShadowChest", 1], ["Wire", 10]]},
	{"result": "Fake_EbonwoodChest", "amount": 1, "ingredients": [["EbonwoodChest", 1], ["Wire", 10]]},
	{"result": "Fake_RichMahoganyChest", "amount": 1, "ingredients": [["RichMahoganyChest", 1], ["Wire", 10]]},
	{"result": "Fake_PearlwoodChest", "amount": 1, "ingredients": [["PearlwoodChest", 1], ["Wire", 10]]},
	{"result": "Fake_IvyChest", "amount": 1, "ingredients": [["IvyChest", 1], ["Wire", 10]]},
	{"result": "Fake_IceChest", "amount": 1, "ingredients": [["IceChest", 1], ["Wire", 10]]},
	{"result": "Fake_LivingWoodChest", "amount": 1, "ingredients": [["LivingWoodChest", 1], ["Wire", 10]]},
	{"result": "Fake_SkywareChest", "amount": 1, "ingredients": [["SkywareChest", 1], ["Wire", 10]]},
	{"result": "Fake_ShadewoodChest", "amount": 1, "ingredients": [["ShadewoodChest", 1], ["Wire", 10]]},
	{"result": "Fake_WebCoveredChest", "amount": 1, "ingredients": [["WebCoveredChest", 1], ["Wire", 10]]},
	{"result": "Fake_LihzahrdChest", "amount": 1, "ingredients": [["LihzahrdChest", 1], ["Wire", 10]]},
	{"result": "Fake_WaterChest", "amount": 1, "ingredients": [["WaterChest", 1], ["Wire", 10]]},
	{"result": "Fake_JungleChest", "amount": 1, "ingredients": [["JungleChest", 1], ["Wire", 10]]},
	{"result": "Fake_CorruptionChest", "amount": 1, "ingredients": [["CorruptionChest", 1], ["Wire", 10]]},
	{"result": "Fake_CrimsonChest", "amount": 1, "ingredients": [["CrimsonChest", 1], ["Wire", 10]]},
	{"result": "Fake_HallowedChest", "amount": 1, "ingredients": [["HallowedChest", 1], ["Wire", 10]]},
	{"result": "Fake_FrozenChest", "amount": 1, "ingredients": [["FrozenChest", 1], ["Wire", 10]]},
	{"result": "Fake_DynastyChest", "amount": 1, "ingredients": [["DynastyChest", 1], ["Wire", 10]]},
	{"result": "Fake_HoneyChest", "amount": 1, "ingredients": [["HoneyChest", 1], ["Wire", 10]]},
	{"result": "Fake_SteampunkChest", "amount": 1, "ingredients": [["SteampunkChest", 1], ["Wire", 10]]},
	{"result": "Fake_PalmWoodChest", "amount": 1, "ingredients": [["PalmWoodChest", 1], ["Wire", 10]]},
	{"result": "Fake_MushroomChest", "amount": 1, "ingredients": [["MushroomChest", 1], ["Wire", 10]]},
	{"result": "Fake_BorealWoodChest", "amount": 1, "ingredients": [["BorealWoodChest", 1], ["Wire", 10]]},
	{"result": "Fake_SlimeChest", "amount": 1, "ingredients": [["SlimeChest", 1], ["Wire", 10]]},
	{"result": "Fake_GreenDungeonChest", "amount": 1, "ingredients": [["GreenDungeonChest", 1], ["Wire", 10]]},
	{"result": "Fake_PinkDungeonChest", "amount": 1, "ingredients": [["PinkDungeonChest", 1], ["Wire", 10]]},
	{"result": "Fake_BlueDungeonChest", "amount": 1, "ingredients": [["BlueDungeonChest", 1], ["Wire", 10]]},
	{"result": "Fake_BoneChest", "amount": 1, "ingredients": [["BoneChest", 1], ["Wire", 10]]},
	{"result": "Fake_CactusChest", "amount": 1, "ingredients": [["CactusChest", 1], ["Wire", 10]]},
	{"result": "Fake_FleshChest", "amount": 1, "ingredients": [["FleshChest", 1], ["Wire", 10]]},
	{"result": "Fake_ObsidianChest", "amount": 1, "ingredients": [["ObsidianChest", 1], ["Wire", 10]]},
	{"result": "Fake_PumpkinChest", "amount": 1, "ingredients": [["PumpkinChest", 1], ["Wire", 10]]},
	{"result": "Fake_SpookyChest", "amount": 1, "ingredients": [["SpookyChest", 1], ["Wire", 10]]},
	{"result": "Fake_GlassChest", "amount": 1, "ingredients": [["GlassChest", 1], ["Wire", 10]]},
	{"result": "Fake_MartianChest", "amount": 1, "ingredients": [["MartianChest", 1], ["Wire", 10]]},
	{"result": "Fake_MeteoriteChest", "amount": 1, "ingredients": [["MeteoriteChest", 1], ["Wire", 10]]},
	{"result": "Fake_GraniteChest", "amount": 1, "ingredients": [["GraniteChest", 1], ["Wire", 10]]},
	{"result": "Fake_MarbleChest", "amount": 1, "ingredients": [["MarbleChest", 1], ["Wire", 10]]},
	{"result": "Fake_CrystalChest", "amount": 1, "ingredients": [["CrystalChest", 1], ["Wire", 10]]},
	{"result": "Fake_GoldenChest", "amount": 1, "ingredients": [["GoldenChest", 1], ["Wire", 10]]},
	{"result": "CrystalDoor", "amount": 1, "ingredients": [["CrystalBlock", 15]]},
	{"result": "CrystalChair", "amount": 1, "ingredients": [["CrystalBlock", 10]]},
	{"result": "CrystalBathtub", "amount": 1, "ingredients": [["CrystalBlock", 35]]},
	{"result": "CrystalDresser", "amount": 1, "ingredients": [["CrystalBlock", 40]]},
	{"result": "CrystalTable", "amount": 1, "ingredients": [["CrystalBlock", 20]]},
	{"result": "SpiderBookcase", "amount": 1, "ingredients": [["SpiderBlock", 20], ["Book", 10]]},
	{"result": "SpiderPiano", "amount": 1, "ingredients": [["SpiderBlock", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "Fake_SpiderChest", "amount": 1, "ingredients": [["SpiderChest", 1], ["Wire", 10]]},
	{"result": "Fake_LesionChest", "amount": 1, "ingredients": [["LesionChest", 1], ["Wire", 10]]},
	{"result": "Fake_SolarChest", "amount": 1, "ingredients": [["SolarChest", 1], ["Wire", 10]]},
	{"result": "Fake_VortexChest", "amount": 1, "ingredients": [["VortexChest", 1], ["Wire", 10]]},
	{"result": "Fake_NebulaChest", "amount": 1, "ingredients": [["NebulaChest", 1], ["Wire", 10]]},
	{"result": "Fake_StardustChest", "amount": 1, "ingredients": [["StardustChest", 1], ["Wire", 10]]},
	{"result": "Fake_GolfChest", "amount": 1, "ingredients": [["GolfChest", 1], ["Wire", 10]]},
	{"result": "Fake_DesertChest", "amount": 1, "ingredients": [["DesertChest", 1], ["Wire", 10]]},
	{"result": "BlackDragonflyJar", "amount": 1, "ingredients": [["BlackDragonfly", 1], ["Bottle", 1]]},
	{"result": "BlueDragonflyJar", "amount": 1, "ingredients": [["BlueDragonfly", 1], ["Bottle", 1]]},
	{"result": "GreenDragonflyJar", "amount": 1, "ingredients": [["GreenDragonfly", 1], ["Bottle", 1]]},
	{"result": "OrangeDragonflyJar", "amount": 1, "ingredients": [["OrangeDragonfly", 1], ["Bottle", 1]]},
	{"result": "RedDragonflyJar", "amount": 1, "ingredients": [["RedDragonfly", 1], ["Bottle", 1]]},
	{"result": "YellowDragonflyJar", "amount": 1, "ingredients": [["YellowDragonfly", 1], ["Bottle", 1]]},
	{"result": "Fake_BambooChest", "amount": 1, "ingredients": [["BambooChest", 1], ["Wire", 10]]},
	{"result": "Fake_DungeonDesertChest", "amount": 1, "ingredients": [["DungeonDesertChest", 1], ["Wire", 10]]},
	{"result": "Fake_CoralChest", "amount": 1, "ingredients": [["CoralChest", 1], ["Wire", 10]]},
	{"result": "Fake_BalloonChest", "amount": 1, "ingredients": [["BalloonChest", 1], ["Wire", 10]]},
	{"result": "AshWoodBookcase", "amount": 1, "ingredients": [["AshWood", 20], ["Book", 10]]},
	{"result": "AshWoodPiano", "amount": 1, "ingredients": [["AshWood", 15], ["Bone", 4], ["Book", 1]]},
	{"result": "Fake_AshWoodChest", "amount": 1, "ingredients": [["AshWoodChest", 1], ["Wire", 10]]},
	{"result": "Fake_AetheriumChest", "amount": 1, "ingredients": [["AetheriumChest", 1], ["Wire", 10]]},
	{"result": "Fake_FallenStarChest", "amount": 1, "ingredients": [["FallenStarChest", 1], ["Wire", 10]]},
	{"result": "Fake_FeywoodChest", "amount": 1, "ingredients": [["FeywoodChest", 1], ["Wire", 10]]},
	{"result": "Fake_HallowedFurnitureChest", "amount": 1, "ingredients": [["HallowedFurnitureChest", 1], ["Wire", 10]]},
	{"result": "Fake_GothicChest", "amount": 1, "ingredients": [["GothicChest", 1], ["Wire", 10]]},
	{"result": "Fake_DemoniteChest", "amount": 1, "ingredients": [["DemoniteChest", 1], ["Wire", 10]]},
	{"result": "Fake_CrimtaneChest", "amount": 1, "ingredients": [["CrimtaneChest", 1], ["Wire", 10]]},
	{"result": "Fake_SnowChest", "amount": 1, "ingredients": [["SnowChest", 1], ["Wire", 10]]},
	{"result": "Fake_FlinxFurChest", "amount": 1, "ingredients": [["FlinxFurChest", 1], ["Wire", 10]]},
	{"result": "Fake_PineChest", "amount": 1, "ingredients": [["PineChest", 1], ["Wire", 10]]},
	{"result": "Fake_EasterChest", "amount": 1, "ingredients": [["EasterChest", 1], ["Wire", 10]]},
	{"result": "Fake_StoneChest", "amount": 1, "ingredients": [["StoneChest", 1], ["Wire", 10]]},
	{"result": "Fake_JellyfishChest", "amount": 1, "ingredients": [["JellyfishChest", 1], ["Wire", 10]]},
	{"result": "Fake_HarpyChest", "amount": 1, "ingredients": [["HarpyChest", 1], ["Wire", 10]]},
	{"result": "Fake_CloudChest", "amount": 1, "ingredients": [["CloudChest", 1], ["Wire", 10]]},
	{"result": "Fake_MoonplateChest", "amount": 1, "ingredients": [["MoonplateChest", 1], ["Wire", 10]]},
	{"result": "Fake_LibrarianChest", "amount": 1, "ingredients": [["LibrarianChest", 1], ["Wire", 10]]},
	{"result": "Fake_SpikeChest", "amount": 1, "ingredients": [["SpikeChest", 1], ["Wire", 10]]},
	{"result": "Fake_OfficeChest", "amount": 1, "ingredients": [["OfficeChest", 1], ["Wire", 10]]},
	{"result": "Fake_ForbiddenChest", "amount": 1, "ingredients": [["ForbiddenChest", 1], ["Wire", 10]]},
	{"result": "Fake_BoulderChest", "amount": 1, "ingredients": [["BoulderChest", 1], ["Wire", 10]]},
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


func test_fake_chest_decor_items_and_recipes() -> void:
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
