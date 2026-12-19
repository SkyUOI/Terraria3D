extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"Carrot": 603,
	"Fish": 669,
	"Clentaminator": 779,
	"GreenSolution": 780,
	"BlueSolution": 781,
	"PurpleSolution": 782,
	"DarkBlueSolution": 783,
	"RedSolution": 784,
	"Paintbrush": 1071,
	"PaintRoller": 1072,
	"PaintScraper": 1100,
	"TealMushroom": 1107,
	"GreenMushroom": 1108,
	"BlueBerries": 1111,
	"LimeKelp": 1112,
	"PinkPricklyPear": 1113,
	"OrangeBloodroot": 1114,
	"StrangeGlowingMushroom": 1181,
	"GoodieBag": 1774,
	"Present": 1869,
	"GingerbreadCookie": 1920,
	"BiomeHairDye": 1983,
	"HairDyeRemover": 1990,
	"SteampunkCup": 2258,
	"FuzzyCarrot": 2428,
	"HardySaddle": 2491,
	"Starfish": 2626,
	"LockBox": 3085,
	"HerbBag": 3093,
	"GoldenBugNet": 3183,
	"IceMirror": 3199,
	"BlessedApple": 3260,
	"MinecartMech": 3353,
	"StrangePlant1": 3385,
	"StrangePlant2": 3386,
	"StrangePlant3": 3387,
	"StrangePlant4": 3388,
	"SliceOfCake": 3750,
	"DesertMinecart": 4066,
	"FishMinecart": 4067,
	"JunoniaShell": 4071,
	"LightningWhelkShell": 4072,
	"TulipShell": 4073,
	"GolfCart": 4264,
	"EucaluptusSap": 4366,
	"SharkBait": 4425,
	"BeeMinecart": 4426,
	"LadybugMinecart": 4427,
	"PigronMinecart": 4428,
	"SunflowerMinecart": 4429,
	"HellMinecart": 4443,
	"ShroomMinecart": 4450,
	"PartyMinecart": 4470,
	"SteampunkMinecart": 4472,
	"BambooLeaf": 4550,
	"HellCake": 4551,
	"BirdieRattle": 4603,
	"ExoticEasternChewToy": 4604,
	"BedazzledNectar": 4605,
	"GlowPaint": 4668,
	"MudBud": 4701,
	"MolluskWhistle": 4716,
	"BallOfFuseWire": 4735,
	"FullMoonSqueakyToy": 4736,
	"OrnateShadowKey": 4737,
	"DiggingMoleMinecart": 4763,
	"LightningCarrot": 4777,
	"PaintedHorseSaddle": 4785,
	"MajesticHorseSaddle": 4786,
	"DarkHorseSaddle": 4787,
	"PogoStick": 4791,
	"SuperheatedBlood": 4828,
	"ObsidianLockbox": 4879,
	"BerniePetItem": 5088,
	"GlommerPetItem": 5089,
	"PigPetItem": 5091,
	"WolfMountItem": 5130,
	"Clentaminator2": 5134,
	"JunimoPetItem": 5276,
	"BlueEgg": 5297,
	"BottomlessHoneyBucket": 5302,
	"RubblemakerSmall": 5324,
	"RubblemakerMedium": 5329,
	"RubblemakerLarge": 5330,
	"GlowTulip": 5333,
	"RodOfHarmony": 5335,
	"AegisFruit": 5338,
	"GummyWorm": 5341,
	"EchoCoating": 5344,
	"SandSolution": 5392,
	"SnowSolution": 5393,
	"DirtSolution": 5394,
	"DirtiestBlock": 5400,
	"DeadCellsSwarmGrenade": 5466,
	"AxeFairyPetItem": 5517,
	"BoulderPet": 5523,
	"RatMountItem": 5525,
	"RollerSkatesBlueMountItem": 5600,
	"RollerSkatesGreenMountItem": 5640,
	"RollerSkatesClassicMountItem": 5641,
	"RollerSkatesPartyMountItem": 5642,
	"RainbowBoulderPet": 5654,
	"EnchantedPixieDust": 5662,
	"PalworldChilletEgg": 6142,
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


func test_mount_pet_utility_items_registered() -> void:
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
