extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"DirtWall": 30,
	"GrayBrickWall": 130,
	"RedBrickWall": 132,
	"BlueBrickWall": 135,
	"GreenBrickWall": 138,
	"PinkBrickWall": 140,
	"GoldBrickWall": 142,
	"SilverBrickWall": 144,
	"CopperBrickWall": 146,
	"ObsidianBrickWall": 330,
	"GlassWall": 392,
	"PearlstoneBrickWall": 417,
	"IridescentBrickWall": 418,
	"MudstoneBrickWall": 419,
	"CobaltBrickWall": 420,
	"MythrilBrickWall": 421,
	"PlankedWall": 479,
	"CandyCaneWall": 587,
	"GreenCandyCaneWall": 592,
	"SnowBrickWall": 595,
	"AdamantiteBeamWall": 605,
	"DemoniteBrickWall": 606,
	"SandstoneBrickWall": 608,
	"EbonstoneBrickWall": 610,
	"RedStuccoWall": 615,
	"YellowStuccoWall": 616,
	"GreenStuccoWall": 617,
	"GrayStuccoWall": 618,
	"EbonwoodWall": 622,
	"RichMahoganyWall": 623,
	"PearlwoodWall": 624,
	"RainbowBrickWall": 663,
	"TinBrickWall": 720,
	"TungstenBrickWall": 721,
	"PlatinumBrickWall": 722,
	"CactusWall": 750,
	"CloudWall": 752,
	"MushroomWall": 764,
	"BoneBlockWall": 768,
	"SlimeBlockWall": 769,
	"FleshBlockWall": 770,
	"DiscWall": 825,
	"IceBrickWall": 884,
	"ShadewoodWall": 927,
	"LihzahrdBrickWall": 1102,
	"HiveWall": 1126,
	"BlueSlabWall": 1378,
	"BlueTiledWall": 1379,
	"PinkSlabWall": 1380,
	"PinkTiledWall": 1381,
	"GreenSlabWall": 1382,
	"GreenTiledWall": 1383,
	"PalladiumColumnWall": 1590,
	"BubblegumBlockWall": 1592,
	"TitanstoneBlockWall": 1594,
	"LivingWoodWall": 1723,
	"PumpkinWall": 1726,
	"SpookyWoodWall": 1730,
	"WaterfallWall": 2169,
	"LavafallWall": 2170,
	"CopperPlatingWall": 2432,
	"StoneSlabWall": 2433,
	"BorealWoodWall": 2505,
	"PalmWoodWall": 2506,
	"TinPlatingWall": 2691,
	"ConfettiWall": 2696,
	"HoneyfallWall": 2788,
	"MartianConduitWall": 2861,
	"HellstoneBrickWall": 3067,
	"MarbleWall": 3082,
	"MarbleBlockWall": 3083,
	"GraniteWall": 3088,
	"GraniteBlockWall": 3089,
	"MeteoriteBrickWall": 3101,
	"CrystalBlockWall": 3238,
	"SandstoneWall": 3273,
	"HardenedSandWall": 3340,
	"CorruptHardenedSandWall": 3341,
	"CrimsonHardenedSandWall": 3342,
	"HallowHardenedSandWall": 3343,
	"CorruptSandstoneWall": 3344,
	"CrimsonSandstoneWall": 3345,
	"HallowSandstoneWall": 3346,
	"LunarBrickWall": 3472,
	"LivingLeafWall": 3584,
	"CogWall": 3751,
	"SandFallWall": 3752,
	"SnowFallWall": 3753,
	"IronBrickWall": 3952,
	"LeadBrickWall": 3954,
	"LesionBlockWall": 3956,
	"SpiderWall": 4140,
	"AshWoodWall": 5216,
	"ShimmerWall": 5397,
	"PineTreeBlockWall": 5919,
}

const RECIPES := [
	{"result": "DirtWall", "amount": 4, "ingredients": [["DirtBlock", 1]]},
	{"result": "GrayBrickWall", "amount": 4, "ingredients": [["GrayBrick", 1]]},
	{"result": "RedBrickWall", "amount": 4, "ingredients": [["RedBrick", 1]]},
	{"result": "BlueBrickWall", "amount": 4, "ingredients": [["BlueBrick", 1]]},
	{"result": "GreenBrickWall", "amount": 4, "ingredients": [["GreenBrick", 1]]},
	{"result": "PinkBrickWall", "amount": 4, "ingredients": [["PinkBrick", 1]]},
	{"result": "GoldBrickWall", "amount": 4, "ingredients": [["GoldBrick", 1]]},
	{"result": "SilverBrickWall", "amount": 4, "ingredients": [["SilverBrick", 1]]},
	{"result": "CopperBrickWall", "amount": 4, "ingredients": [["CopperBrick", 1]]},
	{"result": "ObsidianBrickWall", "amount": 4, "ingredients": [["ObsidianBrick", 1]]},
	{"result": "GlassWall", "amount": 4, "ingredients": [["Glass", 1]]},
	{"result": "PearlstoneBrickWall", "amount": 4, "ingredients": [["PearlstoneBrick", 1]]},
	{"result": "IridescentBrickWall", "amount": 4, "ingredients": [["IridescentBrick", 1]]},
	{"result": "MudstoneBrickWall", "amount": 4, "ingredients": [["MudstoneBlock", 1]]},
	{"result": "CobaltBrickWall", "amount": 4, "ingredients": [["CobaltBrick", 1]]},
	{"result": "MythrilBrickWall", "amount": 4, "ingredients": [["MythrilBrick", 1]]},
	{"result": "PlankedWall", "amount": 4, "ingredients": [["StoneBlock", 1], ["Wood", 1]]},
	{"result": "CandyCaneWall", "amount": 4, "ingredients": [["CandyCaneBlock", 1]]},
	{"result": "GreenCandyCaneWall", "amount": 4, "ingredients": [["GreenCandyCaneBlock", 1]]},
	{"result": "SnowBrickWall", "amount": 4, "ingredients": [["SnowBrick", 1]]},
	{"result": "AdamantiteBeamWall", "amount": 4, "ingredients": [["AdamantiteBeam", 1]]},
	{"result": "DemoniteBrickWall", "amount": 4, "ingredients": [["DemoniteBrick", 1]]},
	{"result": "SandstoneBrickWall", "amount": 4, "ingredients": [["SandstoneBrick", 1]]},
	{"result": "EbonstoneBrickWall", "amount": 4, "ingredients": [["EbonstoneBrick", 1]]},
	{"result": "RedStuccoWall", "amount": 4, "ingredients": [["RedStucco", 1]]},
	{"result": "YellowStuccoWall", "amount": 4, "ingredients": [["YellowStucco", 1]]},
	{"result": "GreenStuccoWall", "amount": 4, "ingredients": [["GreenStucco", 1]]},
	{"result": "GrayStuccoWall", "amount": 4, "ingredients": [["GrayStucco", 1]]},
	{"result": "EbonwoodWall", "amount": 4, "ingredients": [["Ebonwood", 1]]},
	{"result": "RichMahoganyWall", "amount": 4, "ingredients": [["RichMahogany", 1]]},
	{"result": "PearlwoodWall", "amount": 4, "ingredients": [["Pearlwood", 1]]},
	{"result": "RainbowBrickWall", "amount": 4, "ingredients": [["RainbowBrick", 1]]},
	{"result": "TinBrickWall", "amount": 4, "ingredients": [["TinBrick", 1]]},
	{"result": "TungstenBrickWall", "amount": 4, "ingredients": [["TungstenBrick", 1]]},
	{"result": "PlatinumBrickWall", "amount": 4, "ingredients": [["PlatinumBrick", 1]]},
	{"result": "CactusWall", "amount": 4, "ingredients": [["Cactus", 1]]},
	{"result": "CloudWall", "amount": 4, "ingredients": [["Cloud", 1]]},
	{"result": "MushroomWall", "amount": 4, "ingredients": [["GlowingMushroom", 1]]},
	{"result": "BoneBlockWall", "amount": 4, "ingredients": [["Bone", 1]]},
	{"result": "SlimeBlockWall", "amount": 4, "ingredients": [["SlimeBlock", 1]]},
	{"result": "FleshBlockWall", "amount": 4, "ingredients": [["FleshBlock", 1]]},
	{"result": "DiscWall", "amount": 4, "ingredients": [["SunplateBlock", 1]]},
	{"result": "IceBrickWall", "amount": 4, "ingredients": [["IceBrick", 1]]},
	{"result": "ShadewoodWall", "amount": 4, "ingredients": [["Shadewood", 1]]},
	{"result": "LihzahrdBrickWall", "amount": 4, "ingredients": [["LihzahrdBrick", 1]]},
	{"result": "HiveWall", "amount": 4, "ingredients": [["Hive", 1]]},
	{"result": "BlueSlabWall", "amount": 4, "ingredients": [["BlueBrick", 1]]},
	{"result": "BlueTiledWall", "amount": 4, "ingredients": [["BlueBrick", 1]]},
	{"result": "PinkSlabWall", "amount": 4, "ingredients": [["PinkBrick", 1]]},
	{"result": "PinkTiledWall", "amount": 4, "ingredients": [["PinkBrick", 1]]},
	{"result": "GreenSlabWall", "amount": 4, "ingredients": [["GreenBrick", 1]]},
	{"result": "GreenTiledWall", "amount": 4, "ingredients": [["GreenBrick", 1]]},
	{"result": "PalladiumColumnWall", "amount": 4, "ingredients": [["PalladiumColumn", 1]]},
	{"result": "BubblegumBlockWall", "amount": 4, "ingredients": [["BubblegumBlock", 1]]},
	{"result": "TitanstoneBlockWall", "amount": 4, "ingredients": [["TitanstoneBlock", 1]]},
	{"result": "LivingWoodWall", "amount": 4, "ingredients": [["Wood", 1]]},
	{"result": "PumpkinWall", "amount": 4, "ingredients": [["Pumpkin", 1]]},
	{"result": "SpookyWoodWall", "amount": 4, "ingredients": [["SpookyWood", 1]]},
	{"result": "WaterfallWall", "amount": 4, "ingredients": [["WaterfallBlock", 1]]},
	{"result": "LavafallWall", "amount": 4, "ingredients": [["LavafallBlock", 1]]},
	{"result": "CopperPlatingWall", "amount": 4, "ingredients": [["CopperPlating", 1]]},
	{"result": "StoneSlabWall", "amount": 4, "ingredients": [["StoneSlab", 1]]},
	{"result": "BorealWoodWall", "amount": 4, "ingredients": [["BorealWood", 1]]},
	{"result": "PalmWoodWall", "amount": 4, "ingredients": [["PalmWood", 1]]},
	{"result": "TinPlatingWall", "amount": 4, "ingredients": [["TinPlating", 1]]},
	{"result": "ConfettiWall", "amount": 4, "ingredients": [["ConfettiBlock", 1]]},
	{"result": "HoneyfallWall", "amount": 4, "ingredients": [["HoneyfallBlock", 1]]},
	{"result": "MartianConduitWall", "amount": 4, "ingredients": [["MartianConduitPlating", 1]]},
	{"result": "HellstoneBrickWall", "amount": 4, "ingredients": [["HellstoneBrick", 1]]},
	{"result": "MarbleWall", "amount": 4, "ingredients": [["Marble", 1]]},
	{"result": "MarbleBlockWall", "amount": 4, "ingredients": [["MarbleBlock", 1]]},
	{"result": "GraniteWall", "amount": 4, "ingredients": [["Granite", 1]]},
	{"result": "GraniteBlockWall", "amount": 4, "ingredients": [["GraniteBlock", 1]]},
	{"result": "MeteoriteBrickWall", "amount": 4, "ingredients": [["MeteoriteBrick", 1]]},
	{"result": "CrystalBlockWall", "amount": 4, "ingredients": [["CrystalBlock", 1]]},
	{"result": "SandstoneWall", "amount": 4, "ingredients": [["Sandstone", 1]]},
	{"result": "HardenedSandWall", "amount": 4, "ingredients": [["HardenedSand", 1]]},
	{"result": "CorruptHardenedSandWall", "amount": 4, "ingredients": [["CorruptHardenedSand", 1]]},
	{"result": "CrimsonHardenedSandWall", "amount": 4, "ingredients": [["CrimsonHardenedSand", 1]]},
	{"result": "HallowHardenedSandWall", "amount": 4, "ingredients": [["HallowHardenedSand", 1]]},
	{"result": "CorruptSandstoneWall", "amount": 4, "ingredients": [["CorruptSandstone", 1]]},
	{"result": "CrimsonSandstoneWall", "amount": 4, "ingredients": [["CrimsonSandstone", 1]]},
	{"result": "HallowSandstoneWall", "amount": 4, "ingredients": [["HallowSandstone", 1]]},
	{"result": "LunarBrickWall", "amount": 4, "ingredients": [["LunarBrick", 1]]},
	{"result": "LivingLeafWall", "amount": 4, "ingredients": [["Wood", 1]]},
	{"result": "CogWall", "amount": 4, "ingredients": [["Cog", 1]]},
	{"result": "SandFallWall", "amount": 4, "ingredients": [["SandFallBlock", 1]]},
	{"result": "SnowFallWall", "amount": 4, "ingredients": [["SnowFallBlock", 1]]},
	{"result": "IronBrickWall", "amount": 4, "ingredients": [["IronBrick", 1]]},
	{"result": "LeadBrickWall", "amount": 4, "ingredients": [["LeadBrick", 1]]},
	{"result": "LesionBlockWall", "amount": 4, "ingredients": [["LesionBlock", 1]]},
	{"result": "SpiderWall", "amount": 4, "ingredients": [["SpiderBlock", 1]]},
	{"result": "AshWoodWall", "amount": 4, "ingredients": [["AshWood", 1]]},
	{"result": "ShimmerWall", "amount": 4, "ingredients": [["ShimmerBlock", 1]]},
	{"result": "PineTreeBlockWall", "amount": 4, "ingredients": [["PineTreeBlock", 1]]},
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


func test_craftable_wall_items_and_recipes() -> void:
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
