extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for FISHING-BITE-TIME-CATCH-AND-REEL-BAIT-ORDER:
# Vanilla Projectile.FishingCheck rolls the catch at bite time (no Sonar required) and
# Player.ItemCheck_CheckFishingBobber_ConsumeBait rolls/consumes bait when reeling.
# The deterministic float queue order is therefore luck-at-bite then bait-at-reel.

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
	world.WorldEvents.SetCloudBackgroundForTest(0.0, 0.0)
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

func _give_rod_and_bait(player: CharacterBody3D) -> void:
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()

func test_catch_is_rolled_at_bite_and_bait_rolls_on_reel() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fishing = holder[2]
	var base: Vector3 = player.global_position + Vector3(0.0, 0.2, -3.0)

	# Bite-time catch roll without Sonar: float queue [luck 0.0 at bite, bait 1.0 at reel],
	# level 80 -> junk roll 0 short-circuits, drop-level rolls all fail -> Bass.
	_give_rod_and_bait(player)
	fishing.SetFloatRollQueueForTest([0.0, 1.0])
	fishing.SetRollQueueForTest([0, 1, 2, 3, 4, 5, 99])
	fishing.ArmCastForTest(base)
	assert_str(str(fishing.PendingRewardForTest)).is_empty()
	fishing.ForceBiteForTest(player)
	assert_str(str(fishing.PendingRewardForTest)).override_failure_message(
		"Catch must be resolved and cached at bite time even without Sonar").is_equal("Bass")
	assert_int(int(fishing.LastFishingLevel)).override_failure_message(
		"Bite roll must already compute fishing level").is_equal(80)
	assert_int(int(player.CountInventoryItem("MasterBait"))).override_failure_message(
		"MasterBait must not be consumed during the bite roll").is_equal(1)

	# Changing context after the bite must not affect the cached catch, and reel uses the
	# queued 1.0 bait roll (no consumption for MasterBait 50).
	fishing.BiomeOverrideForTest = "Snow"
	fishing.SetRollQueueForTest([])
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("Bass"))).override_failure_message(
		"Reel must keep the bite-time Forest Bass instead of rolling Snow at reel").is_equal(1)
	assert_int(int(player.CountInventoryItem("FrostDaggerfish"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("MasterBait"))).override_failure_message(
		"MasterBait 50 with reel float 1.0 must remain unconsumed").is_equal(1)
	assert_str(str(fishing.PendingRewardForTest)).is_empty()

	# Bait consumption roll 0.0 at reel consumes MasterBait after the catch was fixed.
	_give_rod_and_bait(player)
	fishing.BiomeOverrideForTest = "Forest"
	fishing.SetFloatRollQueueForTest([0.0, 0.0])
	fishing.SetRollQueueForTest([0, 1, 2, 3, 4, 5, 99])
	fishing.ArmCastForTest(base)
	fishing.ForceBiteForTest(player)
	assert_str(str(fishing.PendingRewardForTest)).is_equal("Bass")
	assert_int(int(player.CountInventoryItem("MasterBait"))).is_equal(1)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("Bass"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("MasterBait"))).override_failure_message(
		"Reel bait float 0.0 consumes MasterBait after the bite reward was rolled").is_equal(0)

	# Legacy direct-arm test path (ArmCastForTest + ReelIn without ForceBite) still rolls
	# at reel with luck-before-bait order: floats [0.0 luck, 0.0 bait] consumes bait.
	_give_rod_and_bait(player)
	fishing.SetFloatRollQueueForTest([0.0, 0.0])
	fishing.SetRollQueueForTest([0, 1, 2, 3, 4, 5, 99])
	fishing.ArmCastForTest(base)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("Bass"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("MasterBait"))).is_equal(0)

	fishing.SetRollQueueForTest([])
	fishing.SetFloatRollQueueForTest([])
	fishing.BiomeOverrideForTest = ""
	fishing.HeightLevelOverrideForTest = -1
	fishing.Water1000OverrideForTest = -1
	fishing.DownedBoss3ForTest = -1
	fishing.DidNotUseCombatBookForTest = -1
	fishing.WaterTilesCountOverrideForTest = -1
	await Helper.dispose_world(self, world)
