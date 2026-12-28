extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const POLES := {
	"ReinforcedFishingPole": {"id": 2291, "power": 15},
	"FiberglassFishingPole": {"id": 2292, "power": 30},
	"FisherofSouls": {"id": 2293, "power": 20},
	"GoldenFishingRod": {"id": 2294, "power": 50},
	"MechanicsRod": {"id": 2295, "power": 35},
	"SittingDucksFishingRod": {"id": 2296, "power": 40},
	"Fleshcatcher": {"id": 2421, "power": 22},
	"HotlineFishingHook": {"id": 2422, "power": 45},
	"ScarabFishingRod": {"id": 4442, "power": 30},
}
const CRATES := {
	"IronCrate": 2335, "CorruptFishingCrate": 3203, "CrimsonFishingCrate": 3204,
	"DungeonFishingCrate": 3205, "FloatingIslandFishingCrate": 3206,
	"HallowedFishingCrate": 3207, "JungleFishingCrate": 3208,
	"WoodenCrateHard": 3979, "IronCrateHard": 3980, "GoldenCrateHard": 3981,
	"CorruptFishingCrateHard": 3982, "CrimsonFishingCrateHard": 3983,
	"DungeonFishingCrateHard": 3984, "FloatingIslandFishingCrateHard": 3985,
	"HallowedFishingCrateHard": 3986, "JungleFishingCrateHard": 3987,
	"FrozenCrate": 4405, "FrozenCrateHard": 4406, "OasisCrate": 4407,
	"OasisCrateHard": 4408, "LavaCrate": 4877, "LavaCrateHard": 4878,
	"OceanCrate": 5002, "OceanCrateHard": 5003,
}
const BAITS := {
	"ApprenticeBait": {"id": 2674, "power": 15},
	"JourneymanBait": {"id": 2675, "power": 30},
	"MasterBait": {"id": 2676, "power": 50},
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


func test_fishing_items_icons_names_recipes_and_powers() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fishing = world.Fishing

	# All 36 new items: vanilla localized names, original icons, inventory registration.
	for item_id in POLES:
		var expected: Dictionary = POLES[item_id]
		_assert_item(player, str(item_id), int(expected["id"]))
	for item_id in CRATES:
		_assert_item(player, str(item_id), int(CRATES[item_id]))
	for item_id in BAITS:
		var expected: Dictionary = BAITS[item_id]
		_assert_item(player, str(item_id), int(expected["id"]))

	# Crate stacks follow the project's existing 99 convention; bait stacks 999.
	player.ClearMainInventory()
	player.GiveItem("IronCrate", 150)
	assert_int(int(player.CountInventoryItem("IronCrate"))).is_equal(150)
	player.ClearMainInventory()
	player.GiveItem("MasterBait", 1200)
	assert_int(int(player.CountInventoryItem("MasterBait"))).is_equal(1200)

	# Three Recipe.cs pole recipes (@ IronAnvil, LeadBar group variant omitted by dedupe).
	for recipe in [
		{"result": "ReinforcedFishingPole", "ingredient": "IronBar"},
		{"result": "FisherofSouls", "ingredient": "DemoniteBar"},
		{"result": "Fleshcatcher", "ingredient": "CrimtaneBar"},
	]:
		var res := str(recipe["result"])
		var ing := str(recipe["ingredient"])
		player.ClearMainInventory()
		player.GiveItem(ing, 8)
		assert_bool(player.CraftItem(res)).override_failure_message(res + " should craft from 8 " + ing).is_true()
		assert_int(int(player.CountInventoryItem(res))).is_equal(1)
		assert_int(int(player.CountInventoryItem(ing))).is_equal(0)
		player.ClearMainInventory()
		player.GiveItem(ing, 7)
		assert_bool(player.CraftItem(res)).override_failure_message(res + " should fail short").is_false()

	# Exact Item.cs pole/bait powers.
	for item_id in POLES:
		assert_int(int(fishing.PolePowerForTest(str(item_id)))).override_failure_message(
			"Pole power " + str(item_id)).is_equal(int(POLES[item_id]["power"]))
	assert_int(int(fishing.PolePowerForTest("WoodFishingPole"))).is_equal(5)
	assert_int(int(fishing.PolePowerForTest("BloodFishingRod"))).is_equal(25)
	assert_int(int(fishing.PolePowerForTest("Bass"))).is_equal(0)
	for item_id in BAITS:
		assert_int(int(fishing.BaitPowerForTest(str(item_id)))).override_failure_message(
			"Bait power " + str(item_id)).is_equal(int(BAITS[item_id]["power"]))
	assert_int(int(fishing.BaitPowerForTest("WoodFishingPole"))).is_equal(0)

	# Player.GetFishingConditions multiplier mapping (rain / dawn / midday / night / Blood Moon).
	assert_int(int(fishing.FishingLevelForTest(50, 50, false, 600.0, false))).is_equal(80)   # 10:00 midday 0.8
	assert_int(int(fishing.FishingLevelForTest(50, 50, false, 300.0, false))).is_equal(130)  # 05:00 dawn 1.3
	assert_int(int(fishing.FishingLevelForTest(50, 50, false, 1200.0, false))).is_equal(100) # 20:00 night neutral
	assert_int(int(fishing.FishingLevelForTest(50, 50, false, 1380.0, false))).is_equal(80)  # 23:00 night 0.8
	assert_int(int(fishing.FishingLevelForTest(50, 50, true, 600.0, false))).is_equal(96)    # rain 1.2 * 0.8
	assert_int(int(fishing.FishingLevelForTest(50, 50, false, 1200.0, true))).is_equal(110) # Blood Moon 1.1
	assert_int(int(fishing.FishingLevelForTest(15, 15, false, 600.0, false))).is_equal(24)

	# Bait consumption chance: NextFloat() * (1 + baitPower / 6) < 1.
	assert_bool(bool(fishing.RollBaitConsumptionForTest(15, 0.0))).is_true()
	assert_bool(bool(fishing.RollBaitConsumptionForTest(15, 0.28))).is_true()
	assert_bool(bool(fishing.RollBaitConsumptionForTest(15, 0.30))).is_false()
	assert_bool(bool(fishing.RollBaitConsumptionForTest(50, 0.1))).is_true()
	assert_bool(bool(fishing.RollBaitConsumptionForTest(50, 0.11))).is_false()

	# Exact CrateDrops order: biome rare crates classic and hardmode.
	for row in [
		["Dungeon", "DungeonFishingCrate", "DungeonFishingCrateHard"],
		["Ocean", "OceanCrate", "OceanCrateHard"],
		["Corruption", "CorruptFishingCrate", "CorruptFishingCrateHard"],
		["Crimson", "CrimsonFishingCrate", "CrimsonFishingCrateHard"],
		["Hallow", "HallowedFishingCrate", "HallowedFishingCrateHard"],
		["Jungle", "JungleFishingCrate", "JungleFishingCrateHard"],
		["Snow", "FrozenCrate", "FrozenCrateHard"],
		["Desert", "OasisCrate", "OasisCrateHard"],
	]:
		assert_str(str(fishing.SelectCrateForTest(false, str(row[0]), 1, true, false, false, true, false, false, [0]))).override_failure_message(
			"Classic biome crate " + str(row[0])).is_equal(str(row[1]))
		assert_str(str(fishing.SelectCrateForTest(true, str(row[0]), 1, true, false, false, true, false, false, [0]))).override_failure_message(
			"Hardmode biome crate " + str(row[0])).is_equal(str(row[2]))
	# Missing biome Rare flag -> roll consumed, falls through to wooden.
	assert_str(str(fishing.SelectCrateForTest(false, "Corruption", 1, true, false, false, false, false, false, [0, 9, 9, 9, 9, 0]))).is_equal("WoodenCrate")
	# HeightLevel 0 -> FloatingIslandFishingCrate (Sky Crate).
	assert_str(str(fishing.SelectCrateForTest(false, "Forest", 0, true, false, false, true, false, false, [0]))).is_equal("FloatingIslandFishingCrate")
	assert_str(str(fishing.SelectCrateForTest(true, "Forest", 0, true, false, false, true, false, false, [0]))).is_equal("FloatingIslandFishingCrateHard")
	# Fallback crate tiers: Legendary/VeryRare -> Golden, Rare/Uncommon -> Iron, Any -> Wooden.
	assert_str(str(fishing.SelectCrateForTest(false, "Forest", 1, true, false, false, false, false, true, [0]))).is_equal("GoldenCrate")
	assert_str(str(fishing.SelectCrateForTest(true, "Forest", 1, true, false, false, false, false, true, [0]))).is_equal("GoldenCrateHard")
	assert_str(str(fishing.SelectCrateForTest(false, "Forest", 1, true, false, false, false, true, false, [9, 0]))).is_equal("GoldenCrate")
	assert_str(str(fishing.SelectCrateForTest(true, "Forest", 1, true, false, false, false, true, false, [9, 0]))).is_equal("GoldenCrateHard")
	assert_str(str(fishing.SelectCrateForTest(false, "Forest", 1, true, false, false, true, false, false, [9, 9, 0]))).is_equal("IronCrate")
	assert_str(str(fishing.SelectCrateForTest(true, "Forest", 1, true, false, false, true, false, false, [9, 9, 0]))).is_equal("IronCrateHard")
	assert_str(str(fishing.SelectCrateForTest(false, "Forest", 1, true, false, true, false, false, false, [9, 9, 9, 0]))).is_equal("IronCrate")
	assert_str(str(fishing.SelectCrateForTest(true, "Forest", 1, true, false, true, false, false, false, [9, 9, 9, 0]))).is_equal("IronCrateHard")
	assert_str(str(fishing.SelectCrateForTest(false, "Forest", 1, true, true, false, false, false, false, [9, 9, 9, 9, 0]))).is_equal("WoodenCrate")
	assert_str(str(fishing.SelectCrateForTest(true, "Forest", 1, true, false, false, false, false, false, [9, 9, 9, 9, 0]))).is_equal("WoodenCrateHard")
	# No crate flag -> no crate (and no rolls needed).
	assert_str(str(fishing.SelectCrateForTest(false, "Corruption", 1, false, false, false, true, false, false, []))).is_equal("")
	# LavaDrops crate: 1/6 only with Hotline Fishing Hook and crate roll.
	assert_str(str(fishing.SelectLavaCrateForTest(false, true, true, 0))).is_equal("LavaCrate")
	assert_str(str(fishing.SelectLavaCrateForTest(true, true, true, 0))).is_equal("LavaCrateHard")
	assert_str(str(fishing.SelectLavaCrateForTest(false, true, true, 1))).is_equal("")
	assert_str(str(fishing.SelectLavaCrateForTest(false, false, true, 0))).is_equal("")
	assert_str(str(fishing.SelectLavaCrateForTest(false, true, false, 0))).is_equal("")
	await Helper.dispose_world(self, world)


func _assert_item(player: CharacterBody3D, item_id: String, icon_id: int) -> void:
	assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % icon_id)).override_failure_message(
		"Missing icon for " + item_id).is_true()
	var name_key := "Items.ItemName." + item_id
	var translated := str(TranslationServer.translate(name_key))
	assert_bool(translated != name_key and not translated.is_empty() and not translated.contains("{$")).override_failure_message(
		"Missing vanilla item name for " + item_id).is_true()
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
		"Registered item missing from inventory: " + item_id).is_equal(1)


func test_fishing_system_pole_bait_and_crate_rewards() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fishing = world.Fishing
	var base: Vector3 = player.global_position + Vector3(0.0, 0.2, -3.0)
	fishing.WaterTilesCountOverrideForTest = 300

	# Legacy no-pole fallback remains intact for directly armed casts (com22 tests).
	player.ClearMainInventory()
	fishing.SetRollQueueForTest([1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.SetFloatRollQueueForTest([0.1])
	fishing.ArmCastForTest(base)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("GoldenCrate"))).is_equal(1)

	# Golden pole (50) + Master Bait (50) at 10:00 = 80 fishing level, no rarity flags,
	# crate roll true (0 < 10), forest surface -> Wooden Crate; bait consumed on roll 0.
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	fishing.SetFloatRollQueueForTest([0.0, 0.0])
	fishing.SetRollQueueForTest([0, 1, 2, 12, 27, 55, 0, 9, 9, 9, 9, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.ArmCastForTest(base)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("WoodenCrate"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("MasterBait"))).is_equal(0)
	assert_int(int(fishing.TotalCatches)).is_greater_equal(2)

	# Non-crate roll (99 >= 10) falls back to Bass; Master Bait roll 1.0 is not consumed.
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	fishing.SetFloatRollQueueForTest([0.0, 1.0])
	fishing.SetRollQueueForTest([0, 1, 2, 12, 27, 55, 99, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.ArmCastForTest(base)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("Bass"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("MasterBait"))).is_equal(1)

	# Lava with Hotline Fishing Hook: crate roll + 1/6 roll 0 gives Obsidian Crate.
	player.ClearMainInventory()
	player.GiveItem("HotlineFishingHook", 1)
	player.GiveItem("MasterBait", 1)
	assert_bool(player.SelectItemById("HotlineFishingHook")).is_true()
	fishing.SetFloatRollQueueForTest([0.0, 0.0])
	fishing.SetRollQueueForTest([0, 1, 2, 12, 27, 55, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.ArmCastWithFluidForTest(base, 2)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("LavaCrate"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("MasterBait"))).is_equal(0)

	# Lava without Hotline falls back to Bass and does not yield a crate.
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	fishing.SetFloatRollQueueForTest([])
	fishing.SetRollQueueForTest([0, 1, 2, 12, 27, 55, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.ArmCastWithFluidForTest(base, 2)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("Bass"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("LavaCrate"))).is_equal(0)

	fishing.SetRollQueueForTest([])
	fishing.SetFloatRollQueueForTest([])
	fishing.WaterTilesCountOverrideForTest = -1
	await Helper.dispose_world(self, world)
