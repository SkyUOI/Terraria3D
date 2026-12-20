extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"FishBowl": 250,
	"LampPost": 341,
	"Barrel": 343,
	"TrashCan": 348,
	"PinkVase": 350,
	"Mug": 351,
	"Keg": 352,
	"Throne": 355,
	"Bowl": 356,
	"WoodenBeam": 480,
	"Mannequin": 498,
	"Boulder": 540,
	"PlatinumCandelabra": 714,
	"LeadAnvil": 716,
	"StarinaBottle": 1431,
	"WoodenFence": 1447,
	"LeadFence": 1448,
	"BarStool": 1706,
	"Bar": 1715,
	"Jackelier": 1812,
	"Womannquin": 1989,
	"FireflyinaBottle": 1993,
	"LightningBuginaBottle": 2005,
	"GlassKiln": 2194,
	"Terrarium": 2208,
	"EbonwoodFence": 2210,
	"RichMahoganyFence": 2211,
	"PearlwoodFence": 2212,
	"ShadewoodFence": 2213,
	"GlassBowl": 2243,
	"WineGlass": 2244,
	"HoneyCup": 2257,
	"IronFence": 2333,
	"BlueJellyfishJar": 2439,
	"GreenJellyfishJar": 2440,
	"PinkJellyfishJar": 2441,
	"BorealWoodFence": 2507,
	"PalmWoodFence": 2508,
	"PalmWoodBench": 2521,
	"PalmWoodCandelabra": 2522,
	"MushroomBench": 2539,
	"MushroomCandelabra": 2541,
	"BorealWoodCandelabra": 2555,
	"SlimeCandelabra": 2570,
	"WeaponRack": 2699,
	"MartianLamppost": 2819,
	"MeteoriteClock": 3126,
	"MarbleClock": 3127,
	"MeteoriteSink": 3147,
	"MarbleSink": 3148,
	"MeteoriteCandelabra": 3168,
	"MarbleCandelabra": 3169,
	"GraniteCandelabra": 3170,
	"ItemFrame": 3270,
	"Fireplace": 3364,
	"Chimney": 3365,
	"LogicSensor_Sun": 3613,
	"LogicSensor_Moon": 3614,
	"LogicSensor_Above": 3615,
	"AnnouncementBox": 3617,
	"WeightedPressurePlatePink": 3626,
	"WeightedPressurePlateOrange": 3630,
	"WeightedPressurePlatePurple": 3631,
	"WeightedPressurePlateCyan": 3632,
	"UltraBrightCampfire": 3723,
	"BoneCampfire": 3724,
	"CrystalCandelabra": 3893,
	"CrystalSink": 3896,
	"CrystalClock": 3898,
	"SkywareClock2": 3899,
	"CrystalSofaHowDoesThatEvenWork": 3918,
	"SpiderCandelabra": 3935,
	"SpiderClock": 3940,
	"SpiderSinkSpiderSinkDoesWhateverASpiderSinkDoes": 3946,
	"HatRack": 3977,
	"PicnicTableWithCloth": 4065,
	"WeatherVane": 4075,
	"VoidVault": 4076,
	"CrackedBlueBrick": 4238,
	"CrackedGreenBrick": 4239,
	"CrackedPinkBrick": 4240,
	"FoodPlatter": 4326,
	"GoldDragonflyJar": 4333,
	"RollingCactus": 4390,
	"ThinIce": 4391,
	"Grate": 4422,
	"WroughtIronFence": 4424,
	"MarbleColumn": 4554,
	"DesertCampfire": 4689,
	"CoralCampfire": 4690,
	"CorruptCampfire": 4691,
	"CrimsonCampfire": 4692,
	"HallowedCampfire": 4693,
	"JungleCampfire": 4694,
	"SoulBottleLight": 4695,
	"SoulBottleNight": 4696,
	"SoulBottleFlight": 4697,
	"SoulBottleSight": 4698,
	"SoulBottleMight": 4699,
	"SoulBottleFright": 4700,
	"TatteredWoodSign": 4710,
	"BorealBeam": 4717,
	"RichMahoganyBeam": 4718,
	"GraniteColumn": 4719,
	"MushroomBeam": 4721,
	"AccentSlab": 4962,
	"EmpressButterflyJar": 4964,
	"TeaKettle": 5008,
	"BeeHive": 5066,
	"AntlionEggs": 5067,
	"AshWoodCandelabra": 5194,
	"AshWoodClock": 5199,
	"AshWoodSink": 5205,
	"AshWoodFence": 5217,
	"RepairedLifeCrystal": 5286,
	"RepairedManaCrystal": 5287,
	"ChlorophyteExtractinator": 5296,
	"MushroomCampfire": 5299,
	"PlaceableHealingPotion": 5320,
	"PlaceableManaPotion": 5321,
	"ShimmerCampfire": 5357,
	"DemonAltarReplica": 5467,
	"CrimsonAltarReplica": 5468,
	"ShadowOrbReplica": 5469,
	"CrimsonHeartReplica": 5470,
	"CobwebReplica": 5471,
	"DeadCellsDisplayJar": 5472,
	"PinkBanner": 5497,
	"WhiteBanner": 5498,
	"Feywood": 5710,
}

const RECIPES := [
	{"result": "FishBowl", "amount": 1, "ingredients": [["Goldfish", 1], ["BottledWater", 1]]},
	{"result": "LampPost", "amount": 1, "ingredients": [["IronBar", 3], ["Glass", 2], ["Torch", 1]]},
	{"result": "Barrel", "amount": 1, "ingredients": [["Wood", 9], ["IronBar", 1]]},
	{"result": "TrashCan", "amount": 1, "ingredients": [["IronBar", 8]]},
	{"result": "PinkVase", "amount": 1, "ingredients": [["ClayBlock", 4]]},
	{"result": "Mug", "amount": 1, "ingredients": [["Glass", 1]]},
	{"result": "Keg", "amount": 1, "ingredients": [["Wood", 14]]},
	{"result": "Throne", "amount": 1, "ingredients": [["Silk", 20], ["GoldBar", 30]]},
	{"result": "Bowl", "amount": 1, "ingredients": [["ClayBlock", 2]]},
	{"result": "WoodenBeam", "amount": 2, "ingredients": [["Wood", 1]]},
	{"result": "Mannequin", "amount": 1, "ingredients": [["Wood", 20]]},
	{"result": "Boulder", "amount": 1, "ingredients": [["StoneBlock", 6]]},
	{"result": "PlatinumCandelabra", "amount": 1, "ingredients": [["PlatinumBar", 5], ["Torch", 3]]},
	{"result": "LeadAnvil", "amount": 1, "ingredients": [["LeadBar", 5]]},
	{"result": "StarinaBottle", "amount": 1, "ingredients": [["Bottle", 1], ["FallenStar", 1]]},
	{"result": "WoodenFence", "amount": 4, "ingredients": [["Wood", 1]]},
	{"result": "LeadFence", "amount": 4, "ingredients": [["LeadBar", 1]]},
	{"result": "BarStool", "amount": 1, "ingredients": [["Wood", 4]]},
	{"result": "Bar", "amount": 1, "ingredients": [["Wood", 8]]},
	{"result": "Jackelier", "amount": 1, "ingredients": [["Pumpkin", 12], ["Torch", 4]]},
	{"result": "Womannquin", "amount": 1, "ingredients": [["Wood", 20]]},
	{"result": "FireflyinaBottle", "amount": 1, "ingredients": [["Bottle", 1], ["Firefly", 1]]},
	{"result": "LightningBuginaBottle", "amount": 1, "ingredients": [["Bottle", 1], ["LightningBug", 1]]},
	{"result": "GlassKiln", "amount": 1, "ingredients": [["IronBar", 18], ["Torch", 8]]},
	{"result": "Terrarium", "amount": 1, "ingredients": [["Glass", 16]]},
	{"result": "EbonwoodFence", "amount": 4, "ingredients": [["Ebonwood", 1]]},
	{"result": "RichMahoganyFence", "amount": 4, "ingredients": [["RichMahogany", 1]]},
	{"result": "PearlwoodFence", "amount": 4, "ingredients": [["Pearlwood", 1]]},
	{"result": "ShadewoodFence", "amount": 4, "ingredients": [["Shadewood", 1]]},
	{"result": "GlassBowl", "amount": 2, "ingredients": [["Glass", 1]]},
	{"result": "WineGlass", "amount": 1, "ingredients": [["Glass", 1]]},
	{"result": "HoneyCup", "amount": 1, "ingredients": [["HoneyBlock", 1]]},
	{"result": "IronFence", "amount": 4, "ingredients": [["IronBar", 1]]},
	{"result": "BlueJellyfishJar", "amount": 1, "ingredients": [["BlueJellyfish", 1], ["BottledWater", 1]]},
	{"result": "GreenJellyfishJar", "amount": 1, "ingredients": [["GreenJellyfish", 1], ["BottledWater", 1]]},
	{"result": "PinkJellyfishJar", "amount": 1, "ingredients": [["PinkJellyfish", 1], ["BottledWater", 1]]},
	{"result": "BorealWoodFence", "amount": 4, "ingredients": [["BorealWood", 1]]},
	{"result": "PalmWoodFence", "amount": 4, "ingredients": [["PalmWood", 1]]},
	{"result": "PalmWoodBench", "amount": 1, "ingredients": [["PalmWood", 8]]},
	{"result": "PalmWoodCandelabra", "amount": 1, "ingredients": [["PalmWood", 5], ["Torch", 3]]},
	{"result": "MushroomBench", "amount": 1, "ingredients": [["GlowingMushroom", 8]]},
	{"result": "MushroomCandelabra", "amount": 1, "ingredients": [["GlowingMushroom", 5], ["Torch", 3]]},
	{"result": "BorealWoodCandelabra", "amount": 1, "ingredients": [["BorealWood", 5], ["IceTorch", 3]]},
	{"result": "SlimeCandelabra", "amount": 1, "ingredients": [["SlimeBlock", 5], ["Torch", 3]]},
	{"result": "WeaponRack", "amount": 1, "ingredients": [["Wood", 10]]},
	{"result": "MartianLamppost", "amount": 1, "ingredients": [["Torch", 1], ["MartianConduitPlating", 3]]},
	{"result": "MeteoriteClock", "amount": 1, "ingredients": [["IronBar", 3], ["Glass", 6], ["MeteoriteBrick", 10]]},
	{"result": "MarbleClock", "amount": 1, "ingredients": [["IronBar", 3], ["Glass", 6], ["MarbleBlock", 10]]},
	{"result": "MeteoriteSink", "amount": 1, "ingredients": [["MeteoriteBrick", 6], ["WaterBucket", 1]]},
	{"result": "MarbleSink", "amount": 1, "ingredients": [["MarbleBlock", 6], ["WaterBucket", 1]]},
	{"result": "MeteoriteCandelabra", "amount": 1, "ingredients": [["MeteoriteBrick", 5], ["Torch", 3]]},
	{"result": "MarbleCandelabra", "amount": 1, "ingredients": [["MarbleBlock", 5], ["Torch", 3]]},
	{"result": "GraniteCandelabra", "amount": 1, "ingredients": [["GraniteBlock", 5], ["Torch", 3]]},
	{"result": "ItemFrame", "amount": 1, "ingredients": [["Wood", 6]]},
	{"result": "Fireplace", "amount": 1, "ingredients": [["GrayBrick", 10], ["Wood", 4], ["Torch", 2]]},
	{"result": "Chimney", "amount": 1, "ingredients": [["GrayBrick", 10]]},
	{"result": "LogicSensor_Sun", "amount": 1, "ingredients": [["SoulofLight", 5], ["IronBar", 1], ["Wire", 1]]},
	{"result": "LogicSensor_Moon", "amount": 1, "ingredients": [["SoulofNight", 5], ["IronBar", 1], ["Wire", 1]]},
	{"result": "LogicSensor_Above", "amount": 1, "ingredients": [["SoulofSight", 1], ["IronBar", 1], ["Wire", 1]]},
	{"result": "AnnouncementBox", "amount": 1, "ingredients": [["Sign", 1], ["IronBar", 4], ["Wire", 4]]},
	{"result": "WeightedPressurePlatePink", "amount": 1, "ingredients": [["GrayPressurePlate", 1], ["IronBar", 2], ["Wire", 1]]},
	{"result": "WeightedPressurePlateOrange", "amount": 1, "ingredients": [["GrayPressurePlate", 1], ["IronBar", 2], ["Wire", 1]]},
	{"result": "WeightedPressurePlatePurple", "amount": 1, "ingredients": [["GrayPressurePlate", 1], ["IronBar", 2], ["Wire", 1]]},
	{"result": "WeightedPressurePlateCyan", "amount": 1, "ingredients": [["GrayPressurePlate", 1], ["IronBar", 2], ["Wire", 1]]},
	{"result": "UltraBrightCampfire", "amount": 1, "ingredients": [["Wood", 10], ["UltrabrightTorch", 5]]},
	{"result": "BoneCampfire", "amount": 1, "ingredients": [["Wood", 10], ["BoneTorch", 5]]},
	{"result": "CrystalCandelabra", "amount": 1, "ingredients": [["CrystalBlock", 10], ["Torch", 3]]},
	{"result": "CrystalSink", "amount": 1, "ingredients": [["CrystalBlock", 15], ["WaterBucket", 1]]},
	{"result": "CrystalClock", "amount": 1, "ingredients": [["IronBar", 3], ["CrystalBlock", 25]]},
	{"result": "SkywareClock2", "amount": 1, "ingredients": [["IronBar", 3], ["Glass", 6], ["SunplateBlock", 15]]},
	{"result": "CrystalSofaHowDoesThatEvenWork", "amount": 1, "ingredients": [["CrystalBlock", 12], ["Silk", 2]]},
	{"result": "SpiderCandelabra", "amount": 1, "ingredients": [["SpiderBlock", 5], ["Torch", 3]]},
	{"result": "SpiderClock", "amount": 1, "ingredients": [["SpiderBlock", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "SpiderSinkSpiderSinkDoesWhateverASpiderSinkDoes", "amount": 1, "ingredients": [["SpiderBlock", 6], ["WaterBucket", 1]]},
	{"result": "HatRack", "amount": 1, "ingredients": [["Wood", 16]]},
	{"result": "PicnicTableWithCloth", "amount": 1, "ingredients": [["Wood", 12], ["Silk", 3]]},
	{"result": "WeatherVane", "amount": 1, "ingredients": [["IronBar", 4]]},
	{"result": "VoidVault", "amount": 1, "ingredients": [["Bone", 15], ["JungleSpores", 8], ["TissueSample", 15]]},
	{"result": "CrackedBlueBrick", "amount": 2, "ingredients": [["BlueBrick", 1]]},
	{"result": "CrackedGreenBrick", "amount": 2, "ingredients": [["GreenBrick", 1]]},
	{"result": "CrackedPinkBrick", "amount": 2, "ingredients": [["PinkBrick", 1]]},
	{"result": "FoodPlatter", "amount": 1, "ingredients": [["ClayBlock", 2]]},
	{"result": "GoldDragonflyJar", "amount": 1, "ingredients": [["GoldDragonfly", 1], ["Bottle", 1]]},
	{"result": "RollingCactus", "amount": 1, "ingredients": [["Cactus", 6]]},
	{"result": "ThinIce", "amount": 1, "ingredients": [["IceBlock", 1]]},
	{"result": "Grate", "amount": 1, "ingredients": [["IronBar", 1]]},
	{"result": "WroughtIronFence", "amount": 4, "ingredients": [["IronBar", 1]]},
	{"result": "MarbleColumn", "amount": 2, "ingredients": [["MarbleBlock", 1]]},
	{"result": "DesertCampfire", "amount": 1, "ingredients": [["Wood", 10], ["DesertTorch", 5]]},
	{"result": "CoralCampfire", "amount": 1, "ingredients": [["Wood", 10], ["CoralTorch", 5]]},
	{"result": "CorruptCampfire", "amount": 1, "ingredients": [["Wood", 10], ["CorruptTorch", 5]]},
	{"result": "CrimsonCampfire", "amount": 1, "ingredients": [["Wood", 10], ["CrimsonTorch", 5]]},
	{"result": "HallowedCampfire", "amount": 1, "ingredients": [["Wood", 10], ["HallowedTorch", 5]]},
	{"result": "JungleCampfire", "amount": 1, "ingredients": [["Wood", 10], ["JungleTorch", 5]]},
	{"result": "SoulBottleLight", "amount": 1, "ingredients": [["Bottle", 1], ["SoulofLight", 1]]},
	{"result": "SoulBottleNight", "amount": 1, "ingredients": [["Bottle", 1], ["SoulofNight", 1]]},
	{"result": "SoulBottleFlight", "amount": 1, "ingredients": [["Bottle", 1], ["SoulofFlight", 1]]},
	{"result": "SoulBottleSight", "amount": 1, "ingredients": [["Bottle", 1], ["SoulofSight", 1]]},
	{"result": "SoulBottleMight", "amount": 1, "ingredients": [["Bottle", 1], ["SoulofMight", 1]]},
	{"result": "SoulBottleFright", "amount": 1, "ingredients": [["Bottle", 1], ["SoulofFright", 1]]},
	{"result": "TatteredWoodSign", "amount": 1, "ingredients": [["Wood", 6]]},
	{"result": "BorealBeam", "amount": 2, "ingredients": [["BorealWood", 1]]},
	{"result": "RichMahoganyBeam", "amount": 2, "ingredients": [["RichMahogany", 1]]},
	{"result": "GraniteColumn", "amount": 2, "ingredients": [["GraniteBlock", 1]]},
	{"result": "MushroomBeam", "amount": 2, "ingredients": [["GlowingMushroom", 1]]},
	{"result": "AccentSlab", "amount": 1, "ingredients": [["StoneBlock", 1]]},
	{"result": "EmpressButterflyJar", "amount": 1, "ingredients": [["Bottle", 1], ["EmpressButterfly", 1]]},
	{"result": "TeaKettle", "amount": 1, "ingredients": [["ClayBlock", 12], ["Bone", 12]]},
	{"result": "BeeHive", "amount": 1, "ingredients": [["Hive", 5]]},
	{"result": "AntlionEggs", "amount": 1, "ingredients": [["Sandstone", 5], ["AntlionMandible", 1]]},
	{"result": "AshWoodCandelabra", "amount": 1, "ingredients": [["AshWood", 5], ["Torch", 3]]},
	{"result": "AshWoodClock", "amount": 1, "ingredients": [["AshWood", 10], ["IronBar", 3], ["Glass", 6]]},
	{"result": "AshWoodSink", "amount": 1, "ingredients": [["AshWood", 6], ["WaterBucket", 1]]},
	{"result": "AshWoodFence", "amount": 4, "ingredients": [["AshWood", 1]]},
	{"result": "RepairedLifeCrystal", "amount": 1, "ingredients": [["LifeCrystal", 1]]},
	{"result": "RepairedManaCrystal", "amount": 1, "ingredients": [["ManaCrystal", 1]]},
	{"result": "ChlorophyteExtractinator", "amount": 1, "ingredients": [["ChlorophyteBar", 18], ["Extractinator", 1]]},
	{"result": "MushroomCampfire", "amount": 1, "ingredients": [["GlowingMushroom", 10], ["MushroomTorch", 5]]},
	{"result": "PlaceableHealingPotion", "amount": 1, "ingredients": [["LesserHealingPotion", 1]]},
	{"result": "PlaceableManaPotion", "amount": 1, "ingredients": [["LesserManaPotion", 1]]},
	{"result": "ShimmerCampfire", "amount": 1, "ingredients": [["Wood", 10], ["ShimmerTorch", 5]]},
	{"result": "DemonAltarReplica", "amount": 1, "ingredients": [["EbonstoneBlock", 15], ["DemoniteBar", 3], ["ShadowScale", 3]]},
	{"result": "CrimsonAltarReplica", "amount": 1, "ingredients": [["CrimstoneBlock", 15], ["CrimtaneBar", 3], ["TissueSample", 3]]},
	{"result": "ShadowOrbReplica", "amount": 1, "ingredients": [["DemoniteBar", 5], ["ShadowScale", 5]]},
	{"result": "CrimsonHeartReplica", "amount": 1, "ingredients": [["CrimtaneBar", 5], ["TissueSample", 5]]},
	{"result": "CobwebReplica", "amount": 1, "ingredients": [["Cobweb", 1]]},
	{"result": "DeadCellsDisplayJar", "amount": 1, "ingredients": [["Glass", 6], ["Chain", 1]]},
	{"result": "PinkBanner", "amount": 1, "ingredients": [["Silk", 3]]},
	{"result": "WhiteBanner", "amount": 1, "ingredients": [["Silk", 3]]},
	{"result": "Feywood", "amount": 20, "ingredients": [["Wood", 20], ["Mushroom", 1]]},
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


func test_remaining_placeable_items_and_recipes() -> void:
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
