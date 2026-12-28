extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"Trout": 2297,
	"Salmon": 2298,
	"AtlanticCod": 2299,
	"Tuna": 2300,
	"RedSnapper": 2301,
	"NeonTetra": 2302,
	"ArmoredCavefish": 2303,
	"Damselfish": 2304,
	"CrimsonTigerfish": 2305,
	"FrostMinnow": 2306,
	"PrincessFish": 2307,
	"GoldenCarp": 2308,
	"SpecularFish": 2309,
	"Prismite": 2310,
	"VariegatedLardfish": 2311,
	"FlarefinKoi": 2312,
	"DoubleCod": 2313,
	"Honeyfin": 2314,
	"Obsidifish": 2315,
	"Shrimp": 2316,
	"ChaosFish": 2317,
	"Ebonkoi": 2318,
	"Hemopiranha": 2319,
	"Rockfish": 2320,
	"Stinkfish": 2321,
	"PurpleClubberfish": 2330,
	"ObsidianSwordfish": 2331,
	"Swordfish": 2332,
	"OldShoe": 2337,
	"FishingSeaweed": 2338,
	"TinCan": 2339,
	"ZephyrFish": 2420,
	"FrogLeg": 2423,
	"ScalyTruffle": 2429,
	"BlueJellyfish": 2436,
	"GreenJellyfish": 2437,
	"PinkJellyfish": 2438,
	"Batfish": 2450,
	"BumblebeeTuna": 2451,
	"Catfish": 2452,
	"Cloudfish": 2453,
	"Cursedfish": 2454,
	"Dirtfish": 2455,
	"DynamiteFish": 2456,
	"EaterofPlankton": 2457,
	"FallenStarfish": 2458,
	"TheFishofCthulu": 2459,
	"Fishotron": 2460,
	"Harpyfish": 2461,
	"Hungerfish": 2462,
	"Ichorfish": 2463,
	"Jewelfish": 2464,
	"MirageFish": 2465,
	"MutantFlinxfin": 2466,
	"Pengfish": 2467,
	"Pixiefish": 2468,
	"Spiderfish": 2469,
	"TundraTrout": 2470,
	"UnicornFish": 2471,
	"GuideVoodooFish": 2472,
	"Wyverntail": 2473,
	"ZombieFish": 2474,
	"AmanitaFungifin": 2475,
	"Angelfish": 2476,
	"BloodyManowar": 2477,
	"Bonefish": 2478,
	"Bunnyfish": 2479,
	"CapnTunabeard": 2480,
	"Clownfish": 2481,
	"DemonicHellfish": 2482,
	"Derpfish": 2483,
	"Fishron": 2484,
	"InfectedScabbardfish": 2485,
	"Mudfish": 2486,
	"Slimefish": 2487,
	"TropicalBarracuda": 2488,
	"BewitchingTable": 2999,
	"AlchemyTable": 3000,
	"BombFish": 3196,
	"FrostDaggerfish": 3197,
	"CrystalSerpent": 3209,
	"Toxikarp": 3210,
	"Bladetongue": 3211,
	"BalloonPufferfish": 3225,
	"CombatBook": 4382,
	"ScarabFish": 4393,
	"ScorpioFish": 4394,
	"Flounder": 4401,
	"RockLobster": 4402,
	"Oyster": 4410,
	"DemonConch": 4819,
	"BottomlessLavaBucket": 4820,
	"LavaAbsorbantSponge": 4872,
	"DreadoftheRedSea": 5240,
	"LadyOfTheLake": 5274,
	"JojaCola": 5275,
	"DeadCellsBarnacleSummonItem": 5463,
	"PaintingItsScragglinTime": 5634,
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
	world.DayCycleNode.SetMoonPhaseForTest(2)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	if bool(world.WorldEvents.IsBloodMoon):
		world.WorldEvents.EndBloodMoon()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _select(fishing, opts: Dictionary) -> String:
	return str(fishing.SelectCatchForTest(
		bool(opts.get("hard", false)), str(opts.get("biome", "Forest")), int(opts.get("height", 1)),
		int(opts.get("fluid", 1)), bool(opts.get("lava_ok", false)),
		bool(opts.get("crate", false)), bool(opts.get("common", false)), bool(opts.get("uncommon", false)),
		bool(opts.get("rare", false)), bool(opts.get("veryrare", false)), bool(opts.get("legendary", false)),
		bool(opts.get("bloodmoon", false)), bool(opts.get("downed3", false)), bool(opts.get("water1000", false)),
		bool(opts.get("combatbook", true)), opts.get("rolls", [])))


func test_fishing_loot_items_icons_names_and_jellyfish_bait() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fishing = world.Fishing
	for item_id in ITEMS:
		var icon_id := int(ITEMS[item_id])
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % icon_id)).override_failure_message(
			"Missing icon for " + str(item_id)).is_true()
		var name_key := "Items.ItemName." + str(item_id)
		var translated := str(TranslationServer.translate(name_key))
		assert_bool(translated != name_key and not translated.is_empty() and not translated.contains("{$")).override_failure_message(
			"Missing vanilla item name for " + str(item_id)).is_true()
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)
	assert_int(int(fishing.BaitPowerForTest("BlueJellyfish"))).is_equal(20)
	assert_int(int(fishing.BaitPowerForTest("GreenJellyfish"))).is_equal(20)
	assert_int(int(fishing.BaitPowerForTest("PinkJellyfish"))).is_equal(20)
	# Treasure and fish stacks can merge in inventory.
	player.ClearMainInventory()
	player.GiveItem("Trout", 1200)
	assert_int(int(player.CountInventoryItem("Trout"))).is_equal(1200)
	await Helper.dispose_world(self, world)


func test_fishing_drop_rules_all_biomes_and_treasure() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fishing = world.Fishing

	var cases := [
		# LavaDrops: early/hard legendary groups, rare fish, crate, non-Hotline stopper.
		[{"fluid": 2, "lava_ok": true, "legendary": true, "rolls": [0, 2]}, "LavaAbsorbantSponge"],
		[{"fluid": 2, "lava_ok": true, "hard": true, "legendary": true, "rolls": [0, 3]}, "ObsidianSwordfish"],
		[{"fluid": 2, "lava_ok": true, "veryrare": true, "rolls": [2, 0]}, "FlarefinKoi"],
		[{"fluid": 2, "lava_ok": true, "rare": true, "rolls": [2, 0, 0]}, "Obsidifish"],
		[{"fluid": 2, "lava_ok": true, "crate": true, "rolls": [0]}, "LavaCrate"],
		[{"fluid": 2, "lava_ok": false, "legendary": true, "rolls": []}, ""],
		# HoneyDrops.
		[{"fluid": 3, "rare": true, "rolls": [0]}, "Honeyfin"],
		[{"fluid": 3, "uncommon": true, "rolls": [0, 0]}, "Honeyfin"],
		[{"fluid": 3, "uncommon": true, "rolls": [0, 1]}, ""],
		# RareDrops.
		[{"bloodmoon": true, "legendary": true, "rolls": [0]}, "CombatBook"],
		[{"bloodmoon": true, "legendary": true, "combatbook": false, "rolls": [0]}, "DreadoftheRedSea"],
		[{"legendary": true, "rolls": [0]}, "FrogLeg"],
		[{"legendary": true, "rolls": [4, 0]}, "BalloonPufferfish"],
		[{"legendary": true, "rolls": [4, 4, 0]}, "ZephyrFish"],
		[{"uncommon": true, "rolls": [4, 4, 9, 0]}, "BombFish"],
		# DungeonDrops (requires Skeletron defeat).
		[{"biome": "Dungeon", "downed3": true, "veryrare": true, "rolls": [4, 4, 9, 4, 0]}, "AlchemyTable"],
		[{"biome": "Dungeon", "downed3": true, "veryrare": true, "rolls": [4, 4, 9, 4, 1, 0]}, "BewitchingTable"],
		[{"biome": "Dungeon", "downed3": false, "veryrare": true, "rolls": [4, 4, 9, 4]}, "Bass"],
		# CorruptionDrops.
		[{"biome": "Corruption", "rare": true, "rolls": [4, 4, 9, 4, 0]}, "PurpleClubberfish"],
		[{"biome": "Corruption", "hard": true, "legendary": true, "rolls": [4, 4, 9, 4, 0]}, "Toxikarp"],
		[{"biome": "Corruption", "uncommon": true, "rolls": [4, 4, 9, 4, 0, 0]}, "Ebonkoi"],
		# CrimsonDrops.
		[{"biome": "Crimson", "common": true, "rolls": [4, 4, 9, 4, 0, 0]}, "CrimsonTigerfish"],
		[{"biome": "Crimson", "hard": true, "legendary": true, "rolls": [4, 4, 9, 4, 0]}, "Bladetongue"],
		# HallowedDrops (rolledHallowDesert rules omitted by single-biome mapping).
		[{"biome": "Hallow", "hard": true, "legendary": true, "rolls": [4, 4, 9, 4, 0]}, "CrystalSerpent"],
		[{"biome": "Hallow", "height": 2, "veryrare": true, "rolls": [4, 4, 9, 4, 0]}, "ChaosFish"],
		[{"biome": "Hallow", "rare": true, "rolls": [4, 4, 9, 4, 0]}, "Prismite"],
		# SnowDrops.
		[{"biome": "Snow", "common": true, "rolls": [4, 4, 9, 4, 0]}, "FrostDaggerfish"],
		[{"biome": "Snow", "uncommon": true, "rolls": [4, 4, 9, 4, 11, 0]}, "FrostDaggerfish"],
		[{"biome": "Snow", "common": true, "rolls": [4, 4, 9, 4, 1, 5, 0, 0]}, "AtlanticCod"],
		# JungleDrops.
		[{"biome": "Jungle", "common": true, "rolls": [4, 4, 9, 4, 2, 0, 0]}, "NeonTetra"],
		[{"biome": "Jungle", "hard": true, "height": 2, "legendary": true, "rolls": [4, 4, 9, 4, 0]}, "DeadCellsBarnacleSummonItem"],
		# OceanDrops (requires beach + height<=1 + water1000).
		[{"biome": "Ocean", "height": 1, "water1000": true, "veryrare": true, "rolls": [4, 4, 9, 4, 0]}, "ReaverShark"],
		[{"biome": "Ocean", "height": 1, "water1000": true, "common": true, "rolls": [4, 4, 9, 4, 1, 0, 4, 2, 0, 1, 0]}, "Tuna"],
		[{"biome": "Ocean", "height": 1, "water1000": false, "common": true, "rolls": [4, 4, 9, 4]}, "Bass"],
		# DesertDrops.
		[{"biome": "Desert", "uncommon": true, "rolls": [4, 4, 9, 4, 2, 0]}, "Oyster"],
		[{"biome": "Desert", "rolls": [4, 4, 9, 4, 2, 0, 2, 0]}, "Flounder"],
		# FloatingIslandDrops.
		[{"height": 0, "uncommon": true, "rolls": [4, 4, 9, 4, 0]}, "Damselfish"],
		# SurfaceDrops and Bass fallback.
		[{"height": 2, "rare": true, "rolls": [4, 4, 9, 4, 0]}, "BlueJellyfish"],
		[{"height": 2, "legendary": true, "rolls": [4, 4, 9, 4, 4, 0]}, "GoldenCarp"],
		[{"height": 2, "veryrare": true, "rolls": [4, 4, 9, 4, 4, 2, 0]}, "Rockfish"],
		[{"height": 2, "rare": true, "rolls": [4, 4, 9, 4, 4, 2, 1, 0]}, "Stinkfish"],
		[{"height": 2, "uncommon": true, "rolls": [4, 4, 9, 4, 4, 2, 1, 0, 0]}, "ArmoredCavefish"],
		[{"height": 2, "uncommon": true, "rolls": [4, 4, 9, 4, 4, 2, 1, 0, 3, 0, 2]}, "SpecularFish"],
		[{"height": 1, "water1000": true, "common": true, "rolls": [4, 4, 9, 4, 0]}, "Salmon"],
		[{"height": 1, "rolls": [4, 4, 9, 4]}, "Bass"],
		# CrateDrops through the full selector (hardmode).
		[{"hard": true, "crate": true, "rolls": [9, 9, 9, 9, 0]}, "WoodenCrateHard"],
	]
	for entry in cases:
		var opts: Dictionary = entry[0]
		var expected := str(entry[1])
		var actual := _select(fishing, opts)
		assert_str(actual).override_failure_message("SelectCatch mismatch for %s: expected '%s', got '%s'" % [
			str(opts), expected, actual]).is_equal(expected)

	# ReelIn integration: Golden Rod (50) + Master Bait (50) at 10:00 => level 80;
	# common roll 0, no crate, Snow surface common -> FrostDaggerfish; bait roll 1.0 preserved.
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	fishing.BiomeOverrideForTest = "Snow"
	fishing.HeightLevelOverrideForTest = 1
	fishing.Water1000OverrideForTest = 0
	fishing.DownedBoss3ForTest = 0
	fishing.DidNotUseCombatBookForTest = 1
	fishing.WaterTilesCountOverrideForTest = 300
	fishing.SetFloatRollQueueForTest([0.0, 1.0])
	fishing.SetRollQueueForTest([0, 0, 2, 12, 27, 55, 99, 4, 4, 9, 4, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	var base: Vector3 = player.global_position + Vector3(0.0, 0.2, -3.0)
	fishing.ArmCastForTest(base)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("FrostDaggerfish"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("MasterBait"))).is_equal(1)

	fishing.BiomeOverrideForTest = ""
	fishing.HeightLevelOverrideForTest = -1
	fishing.Water1000OverrideForTest = -1
	fishing.DownedBoss3ForTest = -1
	fishing.DidNotUseCombatBookForTest = -1
	fishing.WaterTilesCountOverrideForTest = -1
	fishing.SetRollQueueForTest([])
	fishing.SetFloatRollQueueForTest([])
	await Helper.dispose_world(self, world)
