extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-FISHING-JUNK-JOJACOLA-DRYAD-CHAT-BATCH:
# - Vanilla FishDropPopulator JunkDrops: 1/8 Joja Cola then 1/1 OldShoe/FishingSeaweed/TinCan
#   group, evaluated after HoneyDrops and before CrateDrops; AddStopper(Junk).
# - Vanilla waterQuality scaling (waterTiles / 300) and short-circuited junk rolls
#   (Next(50) > fishingLevel twice && waterTiles < waterNeededToFish).
# - ReelIn integration catches Joja Cola in a small pond via WaterTilesCountOverrideForTest.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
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

func _junk_select(fishing, rolls: Array) -> String:
	return str(fishing.SelectCatchWithJunkForTest(
		false, "Forest", 1, 1, false,
		false, false, false, false, false, false,
		false, false, false, true, rolls, true))

func _normal_select(fishing, rolls: Array) -> String:
	return str(fishing.SelectCatchWithJunkForTest(
		false, "Forest", 1, 1, false,
		false, false, false, false, false, false,
		false, false, false, true, rolls, false))

func test_vanilla_junk_drop_rules_and_small_pond_reel_joja_cola() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fishing = world.Fishing

	# JunkDrops rule order: 1/8 JojaCola first (roll 0 succeeds; roll 1 falls through).
	assert_str(_junk_select(fishing, [0])).override_failure_message(
		"Junk roll 0 should succeed 1/8 JojaCola rule").is_equal("JojaCola")
	# Group rule consumes denominator-1 roll then group index: 2337 OldShoe, 2338 FishingSeaweed, 2339 TinCan.
	assert_str(_junk_select(fishing, [1, 0, 0])).is_equal("OldShoe")
	assert_str(_junk_select(fishing, [1, 0, 1])).is_equal("FishingSeaweed")
	assert_str(_junk_select(fishing, [1, 0, 2])).is_equal("TinCan")
	# Without Junk flag, no JunkDrops rules run (empty rolls fall to Bass fallback).
	assert_str(_normal_select(fishing, [])).is_equal("Bass")

	# ReelIn integration: Golden Rod 50 at 10:00 -> base level 40; 100 water tiles:
	# waterQuality 100/300 scales level to 13; junk rolls 49>13 twice -> true;
	# drop-level rolls fail all flags/crate; JunkDrops roll 0 -> Joja Cola.
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	fishing.BiomeOverrideForTest = "Forest"
	fishing.HeightLevelOverrideForTest = 1
	fishing.Water1000OverrideForTest = 0
	fishing.WaterTilesCountOverrideForTest = 100
	fishing.DownedBoss3ForTest = 0
	fishing.DidNotUseCombatBookForTest = 1
	fishing.SetFloatRollQueueForTest([])
	fishing.SetRollQueueForTest([49, 49, 99, 99, 99, 99, 99, 99, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	var base: Vector3 = player.global_position + Vector3(0.0, 0.2, -3.0)
	fishing.ArmCastForTest(base)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("JojaCola"))).override_failure_message(
		"Small-pond JunkDrops should catch Joja Cola on 1/8 roll 0").is_equal(1)

	# Large pond (300 water tiles) has no waterQuality penalty and waterTiles < needed is false:
	# the same two passing junk rolls still do not produce junk; queued rolls fall into normal drops.
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	fishing.WaterTilesCountOverrideForTest = 300
	# 49>40 twice consumes both, then drop levels rolls (common 0 true etc) lead to normal fallback.
	fishing.SetRollQueueForTest([49, 49, 99, 99, 99, 99, 99, 99, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.ArmCastForTest(base)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("JojaCola"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("OldShoe")) +
		int(player.CountInventoryItem("FishingSeaweed")) + int(player.CountInventoryItem("TinCan"))).is_equal(0)

	player.ClearMainInventory()
	fishing.BiomeOverrideForTest = ""
	fishing.HeightLevelOverrideForTest = -1
	fishing.Water1000OverrideForTest = -1
	fishing.WaterTilesCountOverrideForTest = -1
	fishing.DownedBoss3ForTest = -1
	fishing.DidNotUseCombatBookForTest = -1
	fishing.SetRollQueueForTest([])
	await Helper.dispose_world(self, world)
