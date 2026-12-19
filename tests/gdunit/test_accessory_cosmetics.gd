extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"Jetpack": 748,
	"MushroomCap": 868,
	"TamOShanter": 869,
	"SteampunkWings": 948,
	"LeafWings": 1162,
	"Beanie": 1429,
	"SteampunkGoggles": 1742,
	"CatEars": 1824,
	"DryadCoverings": 1853,
	"DryadLoincloth": 1854,
	"ReindeerAntlers": 1907,
	"Toolbox": 1923,
	"MrsClauseHeels": 1934,
	"ParkaCoat": 1936,
	"UglySweater": 1939,
	"TreeTrunks": 1942,
	"AngelHalo": 1987,
	"Fez": 1988,
	"Kimono": 2278,
	"CrimsonCloak": 2284,
	"SeashellHairpin": 2417,
	"MermaidAdornment": 2418,
	"MermaidTail": 2419,
	"FinWings": 2494,
	"FishCostumeFinskirt": 2500,
	"GingerBeard": 2501,
	"MothronWings": 2770,
	"HiTekSunglasses": 2862,
	"CordageGuide": 3068,
	"RoyalGel": 3090,
	"TaxCollectorSuit": 3243,
	"ClothierJacket": 3246,
	"DyeTraderTurban": 3248,
	"BlackCounterweight": 3309,
	"BlueCounterweight": 3310,
	"GreenCounterweight": 3311,
	"PurpleCounterweight": 3312,
	"RedCounterweight": 3313,
	"YellowCounterweight": 3314,
	"PartyBalloonAnimal": 3731,
	"AviatorSunglasses": 3763,
	"GolfVisor": 4138,
	"StarPrincessCrown": 4323,
	"FloatingTube": 4404,
	"SpectreGoggles": 4409,
	"DemonHorns": 4549,
	"StarHairpin": 4558,
	"HeartHairpin": 4559,
	"BunnyEars": 4560,
	"DevilHorns": 4561,
	"Fedora": 4562,
	"PrettyPinkRibbon": 4666,
	"UndertakerCoat": 4686,
	"FuneralCoat": 4705,
	"DrManFlyLabCoat": 4739,
	"ButcherApron": 4741,
	"HunterCloak": 4744,
	"CritterShampoo": 4762,
	"DogEars": 4768,
	"DogTail": 4769,
	"FoxEars": 4770,
	"FoxTail": 4771,
	"LizardEars": 4772,
	"LizardTail": 4773,
	"PandaEars": 4774,
	"BunnyTail": 4775,
	"MushroomVest": 4780,
	"RabbitOrder": 4955,
	"CreativeWings": 4978,
	"GraduationCapBlue": 4994,
	"GraduationCapMaroon": 4995,
	"GraduationCapBlack": 4996,
	"GraduationGownBlue": 4997,
	"GraduationGownMaroon": 4998,
	"GraduationGownBlack": 4999,
	"CapricornLegs": 5059,
	"RoyalTiara": 5071,
	"RoyalDressTop": 5072,
	"RoyalScepter": 5076,
	"GlassSlipper": 5077,
	"PrinceUniform": 5078,
	"VulkelfEar": 5136,
	"JimsCap": 5290,
	"GoblorcEar": 5305,
	"ShimmerCloak": 5355,
	"LincolnsHoodie": 5386,
	"JimsDroneVisor": 5452,
	"DeadCellsRamRune": 5465,
	"MoonLordBody": 5515,
	"StressBall": 5543,
	"ChippysBody": 5625,
	"ChippysHeadband": 5628,
	"HeroicisBody": 5657,
	"LilacDuskLegs": 5682,
	"PalworldPalMetalArmorBody": 5735,
	"AmmoCyclerNoCycle": 6194,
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


func test_accessory_cosmetic_items_registered() -> void:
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
