extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"ShadowKey": 329,
	"BeachBall": 859,
	"BoneKey": 1169,
	"ParrotCracker": 1180,
	"WispinaBottle": 1183,
	"AmberMosquito": 1242,
	"EyeSpring": 1311,
	"ToySled": 1312,
	"JungleKey": 1533,
	"CorruptionKey": 1534,
	"CrimsonKey": 1535,
	"HallowedKey": 1536,
	"FrozenKey": 1537,
	"MagicalPumpkinSeed": 1799,
	"JungleKeyMold": 1803,
	"CorruptionKeyMold": 1804,
	"CrimsonKeyMold": 1805,
	"HallowedKeyMold": 1806,
	"FrozenKeyMold": 1807,
	"UnluckyYarn": 1810,
	"DogWhistle": 1927,
	"TartarSauce": 2587,
	"NebulaPickup1": 3453,
	"NebulaPickup2": 3454,
	"NebulaPickup3": 3455,
	"CompanionCube": 3628,
	"BBQRibs": 4013,
	"IceCream": 4026,
	"GolfClubIron": 4039,
	"FlowerPacketBlue": 4041,
	"FlowerPacketMagenta": 4042,
	"FlowerPacketPink": 4043,
	"FlowerPacketRed": 4044,
	"FlowerPacketYellow": 4045,
	"FlowerPacketViolet": 4046,
	"FlowerPacketWhite": 4047,
	"FlowerPacketTallGrass": 4048,
	"LawnMower": 4049,
	"DrumSet": 4063,
	"PinWheel": 4074,
	"GolfClubPutter": 4092,
	"GolfClubWedge": 4093,
	"GolfClubDriver": 4094,
	"GolfWhistle": 4095,
	"FlowerPacketWild": 4241,
	"MysticCoilSnake": 4262,
	"PaperAirplaneA": 4343,
	"PaperAirplaneB": 4344,
	"CanOfWorms": 4345,
	"EncumberingStone": 4346,
	"KiteBlue": 4367,
	"KiteBlueAndYellow": 4368,
	"KiteRed": 4369,
	"KiteRedAndYellow": 4370,
	"KiteYellow": 4371,
	"IvyGuitar": 4372,
	"KiteWyvern": 4379,
	"GolfClubStoneIron": 4587,
	"GolfClubRustyPutter": 4588,
	"GolfClubBronzeWedge": 4589,
	"GolfClubWoodDriver": 4590,
	"GolfClubMythrilIron": 4591,
	"GolfClubLeadPutter": 4592,
	"GolfClubGoldWedge": 4593,
	"GolfClubPearlwoodDriver": 4594,
	"GolfClubTitaniumIron": 4595,
	"GolfClubShroomitePutter": 4596,
	"GolfClubDiamondWedge": 4597,
	"GolfClubChlorophyteDriver": 4598,
	"KiteBoneSerpent": 4610,
	"KiteWorldFeeder": 4611,
	"KiteBunny": 4612,
	"KitePigron": 4613,
	"KiteManEater": 4648,
	"KiteJellyfishBlue": 4649,
	"KiteJellyfishPink": 4650,
	"KiteShark": 4651,
	"KiteSandShark": 4669,
	"KiteBunnyCorrupt": 4670,
	"KiteBunnyCrimson": 4671,
	"DrumStick": 4673,
	"KiteGoldfish": 4674,
	"KiteAngryTrapper": 4675,
	"KiteKoi": 4676,
	"KiteCrawltipede": 4677,
	"KiteSpectrum": 4681,
	"ReleaseDoves": 4682,
	"KiteWanderingEye": 4683,
	"KiteUnicorn": 4684,
	"DungeonDesertKey": 4714,
	"Football": 4743,
	"TreeGlobe": 4765,
	"WorldGlobe": 4766,
	"FairyGlowstick": 4776,
	"JoustingLance": 4788,
	"ShadowJoustingLance": 4789,
	"LicenseCat": 4829,
	"LicenseDog": 4830,
	"LicenseBunny": 4910,
	"PrincessWeapon": 5065,
	"MoonGlobe": 5285,
	"ClosedVoidBag": 5325,
	"ArtisanLoaf": 5326,
	"CombatBookVolumeTwo": 5336,
	"AegisCrystal": 5337,
	"ArcaneCrystal": 5339,
	"GalaxyPearl": 5340,
	"Ambrosia": 5342,
	"PeddlersSatchel": 5343,
	"ShellphoneSpawn": 5359,
	"ShellphoneOcean": 5360,
	"ShellphoneHell": 5361,
	"UncumberingStone": 5391,
	"JimsDrone": 5451,
	"DontHurtCrittersBookInactive": 5453,
	"DontHurtNatureBookInactive": 5454,
	"DontHurtComboBookInactive": 5455,
	"PlayerVoiceCowbellItem": 5484,
	"PlayerVoiceChickenFeetItem": 5485,
	"PlayerVoiceFrogItem": 5499,
	"PlayerVoiceGoatItem": 5500,
	"PlayerVoiceRetroItem": 5501,
	"PlayerVoiceCatItem": 5502,
	"PlayerVoiceDogItem": 5503,
	"PlayerVoiceTurkeyItem": 5504,
	"PlayerVoiceGoblinItem": 5505,
	"PlayerVoiceCrowItem": 5506,
	"PlayerVoiceBalloonItem": 5507,
	"PlayerVoiceUndeadItem": 5508,
	"PlayerVoiceVampireItem": 5509,
	"SuperFertilizer": 5518,
	"PlayerVoiceFairyItem": 5534,
	"RainbowGlowstick": 5643,
	"SoundGun": 5668,
	"AmmoCyclerFullInv": 6169,
	"AmmoCyclerRandom": 6193,
	"OldStyleParkourBookInactive": 6195,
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


func test_remaining_misc_items_registered() -> void:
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
