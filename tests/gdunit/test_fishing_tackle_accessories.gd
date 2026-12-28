extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for FISHING-TACKLE-ACCESSORIES-AND-PULL-BOBBER:
# Vanilla Player.UpdateEquips grants AnglerEarring/AnglerTackleBag/LavaproofTackleBag
# +10 fishing skill each, TackleBox/AnglerTackleBag/LavaproofTackleBag +1 bait
# retention multiplier, HighTestFishingLine/AnglerTackleBag/LavaproofTackleBag stop
# the ItemCheck_CheckFishingBobber_PullBobber Next(7) line snap, and
# LavaproofTackleBag enables lava fishing. GoldWorm/LadyBug/GoldLadyBug bait powers
# are 50/17/50 and GoldWorm consumption uses Next(20)==0 after the bait float roll.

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
	var fishing = world.Fishing
	player.LuckOverrideForTest = 0.0
	fishing.WaterTilesCountOverrideForTest = 300
	fishing.BiomeOverrideForTest = "Forest"
	fishing.HeightLevelOverrideForTest = 1
	fishing.Water1000OverrideForTest = 0
	fishing.DownedBoss3ForTest = 0
	fishing.DidNotUseCombatBookForTest = 1
	return [world, player, fishing]

func _give_rod_and_bait(player: CharacterBody3D, bait := "MasterBait", amount := 1) -> void:
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem(bait, amount)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()

func _equip_accessories(player: CharacterBody3D, accessories: Array) -> void:
	player.ClearEquippedGear()
	for acc in accessories:
		player.ClearMainInventory()
		player.GiveItem(str(acc), 1)
		assert_bool(player.EquipAccessory(str(acc))).override_failure_message(
			"EquipAccessory failed for " + str(acc)).is_true()
	# EquipAccessory consumes the item from the main inventory; give the rod/bait after.
	_give_rod_and_bait(player)

func _bite_with_bass(fishing, player: CharacterBody3D, base: Vector3, floats: Array, line_roll: int) -> void:
	fishing.SetFloatRollQueueForTest(floats)
	fishing.SetRollQueueForTest([0, 1, 2, 3, 4, 5, 99, 0])
	fishing.ArmCastForTest(base)
	fishing.ForceBiteForTest(player)
	assert_str(str(fishing.PendingRewardForTest)).is_equal("Bass")
	# Line snap roll happens on ReelIn after bait consumption.
	fishing.SetRollQueueForTest([line_roll])

func test_tackle_accessory_skills_bait_powers_and_lava_fishing() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fishing = holder[2]

	# Vanilla Item.cs bait powers and ConsumeBait TackleBox +1 multiplier.
	assert_int(int(fishing.BaitPowerForTest("GoldWorm"))).is_equal(50)
	assert_int(int(fishing.BaitPowerForTest("LadyBug"))).is_equal(17)
	assert_int(int(fishing.BaitPowerForTest("GoldLadyBug"))).is_equal(50)
	assert_bool(bool(fishing.RollBaitConsumptionWithTackleBoxForTest(15, 0.26, false))).is_true()
	assert_bool(bool(fishing.RollBaitConsumptionWithTackleBoxForTest(15, 0.26, true))).override_failure_message(
		"TackleBox +1 multiplier must prevent 0.26 consumption at bait power 15").is_false()
	assert_bool(bool(fishing.RollBaitConsumptionWithTackleBoxForTest(15, 0.21, true))).is_true()
	assert_bool(bool(fishing.CanFishInLavaForTest("GoldenFishingRod", false))).is_false()
	assert_bool(bool(fishing.CanFishInLavaForTest("GoldenFishingRod", true))).is_true()
	assert_bool(bool(fishing.CanFishInLavaForTest("HotlineFishingHook", false))).is_true()

	# Player.UpdateEquips +10 fishing skill per AnglerEarring/AnglerTackleBag/LavaproofTackleBag.
	# Midday GoldenFishingRod 50 + MasterBait 50 = 100 * 0.8 = 80 baseline.
	_equip_accessories(player, [])
	assert_int(int(fishing.CurrentFishingLevel(player))).is_equal(80)
	for acc in ["AnglerEarring", "AnglerTackleBag", "LavaproofTackleBag"]:
		_equip_accessories(player, [acc])
		assert_int(int(fishing.CurrentFishingLevel(player))).override_failure_message(
			acc + " must grant +10 fishing skill: (110)*0.8=88").is_equal(88)
	_equip_accessories(player, ["AnglerEarring", "AnglerTackleBag"])
	assert_int(int(fishing.CurrentFishingLevel(player))).override_failure_message(
		"Stacking AnglerEarring + AnglerTackleBag must grant +20: (120)*0.8=96").is_equal(96)

	fishing.SetRollQueueForTest([])
	fishing.SetFloatRollQueueForTest([])
	await Helper.dispose_world(self, world)

func test_pull_bobber_line_snap_and_accessory_prevention() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fishing = holder[2]
	var base: Vector3 = player.global_position + Vector3(0.0, 0.2, -3.0)

	# No fishing line: Next(7)==0 snaps the line after bait consumption and awards no fish.
	_equip_accessories(player, [])
	_bite_with_bass(fishing, player, base, [0.0, 0.0], 0)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_bool(bool(fishing.LastReelSnapped)).override_failure_message(
		"Next(7)==0 without a fishing line must snap").is_true()
	assert_int(int(player.CountInventoryItem("Bass"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("MasterBait"))).override_failure_message(
		"Bait is consumed before the PullBobber line snap roll").is_equal(0)

	# Non-zero Next(7) lands the catch normally.
	_give_rod_and_bait(player)
	_bite_with_bass(fishing, player, base, [0.0, 1.0], 1)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_bool(bool(fishing.LastReelSnapped)).is_false()
	assert_int(int(player.CountInventoryItem("Bass"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("MasterBait"))).is_equal(1)

	# HighTestFishingLine / AnglerTackleBag / LavaproofTackleBag suppress snap even on 0.
	for acc in ["HighTestFishingLine", "AnglerTackleBag", "LavaproofTackleBag"]:
		_give_rod_and_bait(player)
		_equip_accessories(player, [acc])
		_bite_with_bass(fishing, player, base, [0.0, 1.0], 0)
		assert_bool(bool(fishing.ReelIn(player))).is_true()
		assert_bool(bool(fishing.LastReelSnapped)).override_failure_message(
			acc + " must prevent the PullBobber line snap").is_false()
		assert_int(int(player.CountInventoryItem("Bass"))).override_failure_message(
			acc + " must still land the Bass on snap roll 0").is_equal(1)
		assert_int(int(player.CountInventoryItem("MasterBait"))).is_equal(1)

	# TackleBox / AnglerTackleBag / LavaproofTackleBag: float 0.10 consumes with
	# multiplier 1+50/6=9.333 (0.933<1) but is retained with +1 (1.033>=1).
	for acc in ["TackleBox", "AnglerTackleBag", "LavaproofTackleBag"]:
		_give_rod_and_bait(player)
		_equip_accessories(player, [acc])
		_bite_with_bass(fishing, player, base, [0.0, 0.10], 1)
		assert_bool(bool(fishing.ReelIn(player))).is_true()
		assert_int(int(player.CountInventoryItem("MasterBait"))).override_failure_message(
			acc + " +1 bait multiplier must retain MasterBait on float 0.10").is_equal(1)
		assert_int(int(player.CountInventoryItem("Bass"))).is_equal(1)

	# GoldWorm 50 power: Next(20)==0 consumes after the bait float roll; Next(20)!=0 keeps it.
	_give_rod_and_bait(player, "GoldWorm", 1)
	fishing.SetFloatRollQueueForTest([0.0, 0.5])
	fishing.SetRollQueueForTest([0, 1, 2, 3, 4, 5, 99, 0])
	fishing.ArmCastForTest(base)
	fishing.ForceBiteForTest(player)
	assert_str(str(fishing.PendingRewardForTest)).is_equal("Bass")
	fishing.SetRollQueueForTest([0, 1])
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("GoldWorm"))).override_failure_message(
		"GoldWorm Next(20)==0 must consume bait even when normal float 0.5 would retain").is_equal(0)
	assert_int(int(player.CountInventoryItem("Bass"))).is_equal(1)
	assert_bool(bool(fishing.LastReelSnapped)).is_false()

	_give_rod_and_bait(player, "GoldWorm", 1)
	fishing.SetFloatRollQueueForTest([0.0, 0.0])
	fishing.SetRollQueueForTest([0, 1, 2, 3, 4, 5, 99, 0])
	fishing.ArmCastForTest(base)
	fishing.ForceBiteForTest(player)
	fishing.SetRollQueueForTest([5, 1])
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("GoldWorm"))).override_failure_message(
		"GoldWorm normal float 0.0 would consume, but vanilla overrides with Next(20)!=0").is_equal(1)
	assert_int(int(player.CountInventoryItem("Bass"))).is_equal(1)

	fishing.SetRollQueueForTest([])
	fishing.SetFloatRollQueueForTest([])
	fishing.BiomeOverrideForTest = ""
	fishing.HeightLevelOverrideForTest = -1
	fishing.Water1000OverrideForTest = -1
	fishing.DownedBoss3ForTest = -1
	fishing.DidNotUseCombatBookForTest = -1
	fishing.WaterTilesCountOverrideForTest = -1
	await Helper.dispose_world(self, world)
