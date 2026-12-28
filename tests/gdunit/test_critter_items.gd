extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ITEMS := {
	"Bird": 2015,
	"BlackDragonfly": 4334,
	"BlueDragonfly": 4335,
	"BlueMacaw": 5300,
	"Buggy": 3194,
	"Bunny": 2019,
	"CandyApple": 1734,
	"CandyCane": 1867,
	"Duck": 2123,
	"Firefly": 1992,
	"Frog": 2121,
	"GlowingSnail": 2007,
	"GoldDragonfly": 4340,
	"Goldfish": 261,
	"Grasshopper": 2740,
	"GrayCockatiel": 5313,
	"GreenDragonfly": 4336,
	"Grubby": 3192,
	"LightningBug": 2004,
	"Mouse": 2003,
	"OrangeDragonfly": 4337,
	"Owl": 4395,
	"Penguin": 2205,
	"RedDragonfly": 4338,
	"ScarletMacaw": 5212,
	"Scorpion": 2157,
	"Seagull": 4359,
	"Sluggy": 3193,
	"Snail": 2006,
	"SoulCake": 1735,
	"Squirrel": 2018,
	"SquirrelRed": 3563,
	"SugarPlum": 1868,
	"Toucan": 5311,
	"Turtle": 4464,
	"TurtleJungle": 4465,
	"Worm": 2002,
	"YellowCockatiel": 5312,
	"YellowDragonfly": 4339,
}

const BAIT_POWERS := {
	"Worm": 25, "Firefly": 20, "LightningBug": 35, "Snail": 10, "GlowingSnail": 15,
	"Grasshopper": 10, "Scorpion": 10, "Grubby": 15, "Sluggy": 25, "Buggy": 40,
	"BlackDragonfly": 20, "BlueDragonfly": 20, "GreenDragonfly": 20,
	"OrangeDragonfly": 20, "RedDragonfly": 20, "YellowDragonfly": 20, "GoldDragonfly": 50,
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
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func test_critter_items_icons_names_and_bait_powers() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fishing = world.Fishing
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
	for item_id in ITEMS:
		var expected := int(BAIT_POWERS.get(item_id, 0))
		assert_int(int(fishing.BaitPowerForTest(str(item_id)))).override_failure_message(
			"Bait power %s expected %d got %d" % [str(item_id), expected, int(fishing.BaitPowerForTest(str(item_id)))]).is_equal(expected)
	assert_int(int(fishing.BaitPowerForTest("MasterBait"))).is_equal(50)
	assert_int(int(fishing.BaitPowerForTest("Firefly"))).is_equal(20)

	# Integration: Worm (power 25) is found in main inventory as bait, consumed on roll 0,
	# and an 80%-style daytime fishing level 60 produces a non-crate catch (Bass fallback).
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("Worm", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	fishing.BiomeOverrideForTest = "Forest"
	fishing.HeightLevelOverrideForTest = 1
	fishing.Water1000OverrideForTest = 0
	fishing.DownedBoss3ForTest = 0
	fishing.DidNotUseCombatBookForTest = 1
	fishing.SetFloatRollQueueForTest([0.0, 0.0])
	fishing.WaterTilesCountOverrideForTest = 300
	# Level = (50+25)*0.8 = 60: denoms 2,5,17,37,75 and crate 100; roll max-1 fails all flags/crate.
	fishing.SetRollQueueForTest([0, 1, 4, 16, 36, 74, 99, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	var base: Vector3 = player.global_position + Vector3(0.0, 0.2, -3.0)
	fishing.ArmCastForTest(base)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("Worm"))).override_failure_message("Worm bait should be consumed on roll 0").is_equal(0)
	assert_int(int(player.CountInventoryItem("Bass"))).override_failure_message("Non-crate catch should fall back to Bass").is_equal(1)
	fishing.BiomeOverrideForTest = ""
	fishing.HeightLevelOverrideForTest = -1
	fishing.Water1000OverrideForTest = -1
	fishing.DownedBoss3ForTest = -1
	fishing.DidNotUseCombatBookForTest = -1
	fishing.SetRollQueueForTest([])
	fishing.SetFloatRollQueueForTest([])
	fishing.WaterTilesCountOverrideForTest = -1
	await Helper.dispose_world(self, world)
