extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"ChainLantern": 136,
	"MushroomStatue": 470,
	"GrassWall": 745,
	"JungleWall": 746,
	"FlowerWall": 747,
	"PureWaterFountain": 909,
	"DesertWaterFountain": 910,
	"JungleWaterFountain": 940,
	"IcyWaterFountain": 941,
	"CorruptWaterFountain": 942,
	"CrimsonWaterFountain": 943,
	"HallowedWaterFountain": 944,
	"BloodWaterFountain": 945,
	"DungeonDoor": 1138,
	"BrassLantern": 1390,
	"CagedLantern": 1391,
	"CarriageLantern": 1392,
	"AlchemyLantern": 1393,
	"DiablostLamp": 1394,
	"BlueDungeonCandle": 1405,
	"GreenDungeonCandle": 1406,
	"PinkDungeonCandle": 1407,
	"BlueDungeonDoor": 1411,
	"GreenDungeonDoor": 1412,
	"PinkDungeonDoor": 1413,
	"GreenDungeonBookcase": 1415,
	"ObsidianDoor": 1458,
	"ObsidianBookcase": 1463,
	"ChristmasTreeWallpaper": 1948,
	"OrnamentWallpaper": 1949,
	"CandyCaneWallpaper": 1950,
	"FestiveWallpaper": 1951,
	"StarsWallpaper": 1952,
	"SquigglesWallpaper": 1953,
	"SnowflakeWallpaper": 1954,
	"KrampusHornWallpaper": 1955,
	"BluegreenWallpaper": 1956,
	"GrinchFingerWallpaper": 1957,
	"FancyGreyWallpaper": 2008,
	"IceFloeWallpaper": 2009,
	"MusicWallpaper": 2010,
	"PurpleRainWallpaper": 2011,
	"RainbowWallpaper": 2012,
	"SparkleStoneWallpaper": 2013,
	"StarlitHeavenWallpaper": 2014,
	"BubbleWallpaper": 2158,
	"CopperPipeWallpaper": 2159,
	"DuckyWallpaper": 2160,
	"ArcaneRuneWall": 2271,
	"ShipInABottle": 2490,
	"ObsidianLantern": 2642,
	"ObsidianLamp": 2644,
	"GreenDungeonLamp": 2646,
	"PinkDungeonLamp": 2647,
	"ObsidianCandle": 2651,
	"BlueDungeonChandelier": 2652,
	"BlueDungeonBathtub": 2658,
	"GreenDungeonBathtub": 2659,
	"PinkDungeonBathtub": 2660,
	"ObsidianBathtub": 2662,
	"BlueDungeonCandelabra": 2664,
	"ObsidianCandelabra": 2667,
	"FireworkFountain": 2738,
	"MagicLantern": 3043,
	"LavaLamp": 3253,
	"TeamBlockRedPlatform": 3622,
	"TeamBlockGreenPlatform": 3638,
	"TeamBlockBluePlatform": 3639,
	"TeamBlockYellowPlatform": 3640,
	"TeamBlockPinkPlatform": 3641,
	"TeamBlockWhitePlatform": 3642,
	"PartyMonolith": 3747,
	"DeadMansChest": 3988,
	"ArrowSign": 4319,
	"PaintedArrowSign": 4320,
	"OasisFountain": 4417,
	"CorruptGrassEcho": 4504,
	"HallowedGrassEcho": 4505,
	"CrimsonGrassEcho": 4508,
	"PlasmaLamp": 4553,
	"ReleaseLantern": 4702,
	"CavernFountain": 4922,
	"ShimmerMonolith": 5347,
	"SpiderWallUnsafe": 5363,
	"BlueBrickWallUnsafe": 5365,
	"BlueSlabWallUnsafe": 5366,
	"BlueTiledWallUnsafe": 5367,
	"PinkBrickWallUnsafe": 5368,
	"PinkSlabWallUnsafe": 5369,
	"PinkTiledWallUnsafe": 5370,
	"GreenBrickWallUnsafe": 5371,
	"GreenSlabWallUnsafe": 5372,
	"GreenTiledWallUnsafe": 5373,
	"SandstoneWallUnsafe": 5374,
	"HardenedSandWallUnsafe": 5375,
	"LihzahrdWallUnsafe": 5376,
	"LivingWoodWallUnsafe": 5545,
	"DirtWallUnsafe": 5546,
	"CRTMonolith": 5598,
	"RetroMonolith": 5599,
	"NoirMonolith": 5655,
	"RemoteControlCar": 5738,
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


func test_decor_extras_registered() -> void:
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
