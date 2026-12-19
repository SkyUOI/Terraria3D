extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"Sunflower": 63,
	"Spike": 147,
	"CrystalBall": 487,
	"DiscoBall": 488,
	"BlueLight": 596,
	"RedLight": 597,
	"GreenLight": 598,
	"BluePresent": 599,
	"GreenPresent": 600,
	"YellowPresent": 601,
	"SnowGlobe": 602,
	"RedRocket": 970,
	"GreenRocket": 971,
	"BlueRocket": 972,
	"YellowRocket": 973,
	"BlendOMatic": 995,
	"MeatGrinder": 996,
	"DyeVat": 1120,
	"WoodenSpike": 1150,
	"TikiTotem": 1171,
	"GraveMarker": 1173,
	"CrossGraveMarker": 1174,
	"Headstone": 1175,
	"Gravestone": 1176,
	"Obelisk": 1177,
	"LihzahrdAltar": 1292,
	"OilRagSconse": 1395,
	"ImbuingStation": 1430,
	"BubbleMachine": 1449,
	"Cauldron": 1791,
	"ChristmasTree": 1873,
	"StarTopper1": 1874,
	"StarTopper2": 1875,
	"StarTopper3": 1876,
	"BowTopper": 1877,
	"WhiteGarland": 1878,
	"WhiteAndRedGarland": 1879,
	"RedGardland": 1880,
	"RedAndGreenGardland": 1881,
	"GreenGardland": 1882,
	"GreenAndWhiteGarland": 1883,
	"MulticoloredBulb": 1884,
	"RedBulb": 1885,
	"YellowBulb": 1886,
	"GreenBulb": 1887,
	"RedAndGreenBulb": 1888,
	"YellowAndGreenBulb": 1889,
	"RedAndYellowBulb": 1890,
	"WhiteBulb": 1891,
	"WhiteAndRedBulb": 1892,
	"WhiteAndYellowBulb": 1893,
	"WhiteAndGreenBulb": 1894,
	"MulticoloredLights": 1895,
	"RedLights": 1896,
	"GreenLights": 1897,
	"BlueLights": 1898,
	"YellowLights": 1899,
	"RedAndYellowLights": 1900,
	"RedAndGreenLights": 1901,
	"YellowAndGreenLights": 1902,
	"BlueAndGreenLights": 1903,
	"RedAndBlueLights": 1904,
	"BlueAndYellowLights": 1905,
	"AmmoBox": 2177,
	"BoneWelder": 2192,
	"LihzahrdFurnace": 2195,
	"LivingLoom": 2196,
	"SkyMill": 2197,
	"IceMachine": 2198,
	"SteampunkBoiler": 2203,
	"HoneyDispenser": 2204,
	"FancyDishes": 2242,
	"RedDynastyShingles": 2261,
	"BlueDynastyShingles": 2262,
	"Sail": 2434,
	"SeaweedPlanter": 2496,
	"FireworksBox": 2700,
	"SmokeBlock": 2868,
	"PhasicWarpEjector": 2881,
	"CrimsonHeart": 3062,
	"Sundial": 3064,
	"SharpeningStation": 3198,
	"DayBloomPlanterBox": 3215,
	"MoonglowPlanterBox": 3216,
	"CorruptPlanterBox": 3217,
	"CrimsonPlanterBox": 3218,
	"BlinkrootPlanterBox": 3219,
	"WaterleafPlanterBox": 3220,
	"ShiverthornPlanterBox": 3221,
	"FireBlossomPlanterBox": 3222,
	"RichGravestone1": 3229,
	"RichGravestone2": 3230,
	"RichGravestone3": 3231,
	"RichGravestone4": 3232,
	"RichGravestone5": 3233,
	"LogicGateLamp_Off": 3602,
	"LogicGate_AND": 3603,
	"LogicGate_OR": 3604,
	"LogicGate_NAND": 3605,
	"LogicGate_NOR": 3606,
	"LogicGate_XOR": 3607,
	"LogicGate_NXOR": 3608,
	"LogicGateLamp_On": 3618,
	"TeamBlockGreen": 3633,
	"TeamBlockBlue": 3634,
	"TeamBlockYellow": 3635,
	"LogicGateLamp_Faulty": 3663,
	"PortalGunStation": 3664,
	"GeyserTrap": 3722,
	"PixelBox": 3725,
	"SillyStreamerBlue": 3739,
	"SillyStreamerGreen": 3740,
	"SillyStreamerPink": 3741,
	"SillyBalloonMachine": 3742,
	"Pigronata": 3746,
	"PartyPresent": 3749,
	"DungeonClockBlue": 3900,
	"DungeonClockGreen": 3901,
	"DungeonClockPink": 3902,
	"GolfCup": 4040,
	"GolfCupFlagWhite": 4083,
	"GolfCupFlagRed": 4084,
	"GolfCupFlagGreen": 4085,
	"GolfCupFlagBlue": 4086,
	"GolfCupFlagYellow": 4087,
	"GolfCupFlagPurple": 4088,
	"GolfTee": 4089,
	"AntiPortalBlock": 4091,
	"OrangePressurePlate": 4261,
	"CatBast": 4276,
	"LawnFlamingo": 4420,
	"PottedForestCedar": 4430,
	"PottedJungleCedar": 4431,
	"PottedHallowCedar": 4432,
	"PottedForestTree": 4433,
	"PottedJungleTree": 4434,
	"PottedHallowTree": 4435,
	"PottedForestPalm": 4436,
	"PottedJunglePalm": 4437,
	"PottedHallowPalm": 4438,
	"PottedForestBamboo": 4439,
	"PottedJungleBamboo": 4440,
	"PottedHallowBamboo": 4441,
	"SandcastleBucket": 4460,
	"TimerOneHalfSecond": 4484,
	"TimerOneFourthSecond": 4485,
	"FogMachine": 4552,
	"GolfTrophyBronze": 4599,
	"GolfTrophySilver": 4600,
	"GolfTrophyGold": 4601,
	"GardenGnome": 4609,
	"LavaFishbowl": 4880,
	"PottedLavaPlantPalm": 4902,
	"PottedLavaPlantBush": 4903,
	"PottedLavaPlantBramble": 4904,
	"PottedLavaPlantBulb": 4905,
	"PottedLavaPlantTendrils": 4906,
	"ChippysCouch": 4993,
	"PottedCrystalPlantFern": 5081,
	"PottedCrystalPlantSpiral": 5082,
	"PottedCrystalPlantTeardrop": 5083,
	"PottedCrystalPlantTree": 5084,
	"GasTrap": 5346,
	"UsedGasTrap": 5356,
	"Moondial": 5381,
	"MiteyTitey": 5464,
	"PortableKiln": 5481,
	"DeadCellsPotionStation": 5482,
	"MagicShimmerDropper": 5492,
	"CrimsonAltar": 5533,
	"TeamBlockRedVariant": 5674,
	"TeamBlockGreenVariant": 5675,
	"TeamBlockBlueVariant": 5676,
	"TeamBlockYellowVariant": 5677,
	"TeamBlockPinkVariant": 5678,
	"TeamBlockWhiteVariant": 5679,
	"ToyBreakerBlock": 5928,
	"GiantTiki": 6147,
}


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


func test_placeable_mechanism_items_registered() -> void:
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
	await Helper.dispose_world(self, world)
