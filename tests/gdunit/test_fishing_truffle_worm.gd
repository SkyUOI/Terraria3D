extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for FISHING-TRUFFLEWORM-DUKE-FISHRON-FLOW:
# Vanilla Item.cs TruffleWorm bait power 666; Player.GetFishingConditions returns
# FinalFishingLevel 0 for bait 2673. Projectile.TryBuildFishingContext always shows
# FishingWarning and only arms a bite at the outer 380-tile ocean strip (project
# WorldPlan.IsInOceanBandVoxelX, |voxelX| >= 147), waterTilesCount > 1000, and no
# active Duke Fishron (NPC 370). Reeling consumes TruffleWorm unconditionally and
# summons Duke Fishron with no fish item.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var terrain: VoxelTerrain = world.get_node("Terrarin")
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
	fishing.WaterTilesCountOverrideForTest = 1001
	fishing.Water1000OverrideForTest = 1
	fishing.BiomeOverrideForTest = "Forest"
	fishing.HeightLevelOverrideForTest = 1
	fishing.DownedBoss3ForTest = 0
	fishing.DidNotUseCombatBookForTest = 1
	fishing.TruffleOceanEdgeOverrideForTest = -1
	return [world, player, terrain, fishing]

func _prime_truffle(player: CharacterBody3D, with_tackle_box := false) -> void:
	player.ClearEquippedGear()
	player.ClearMainInventory()
	if with_tackle_box:
		player.GiveItem("TackleBox", 1)
		assert_bool(player.EquipAccessory("TackleBox")).is_true()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("TruffleWorm", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()

func _find_duke() -> Node:
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "DukeFishron" and not bool(node.IsDead):
			return node
	return null

func test_truffle_worm_bait_power_warning_and_ocean_edge_conditions() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var terrain: VoxelTerrain = holder[2]
	var fishing = holder[3]

	assert_int(int(fishing.BaitPowerForTest("TruffleWorm"))).override_failure_message(
		"Vanilla Item.cs TruffleWorm bait = 666").is_equal(666)
	_prime_truffle(player)
	assert_int(int(fishing.CurrentFishingLevel(player))).override_failure_message(
		"GetFishingConditions returns FinalFishingLevel 0 for TruffleWorm").is_equal(0)

	var ocean_start: Vector3 = terrain.to_global(Vector3(147.0, 50.0, 0.5))
	var inland: Vector3 = terrain.to_global(Vector3(146.0, 50.0, 0.5))

	# Inland X=146 (outside vanilla outer 380 tiles -> project |x| >= 147): warning but no bite boss.
	fishing.SetRollQueueForTest([])
	fishing.SetFloatRollQueueForTest([])
	fishing.ArmCastForTest(inland)
	fishing.ForceBiteForTest(player)
	assert_bool(bool(fishing.LastTruffleWormWarning)).override_failure_message(
		"TruffleWorm always sets GameUI.FishingWarning").is_true()
	assert_bool(bool(fishing.PendingTruffleWormBossForTest)).override_failure_message(
		"Inland bobber must not arm Duke Fishron bite").is_false()
	assert_bool(bool(fishing.HasBite)).override_failure_message(
		"Unmet TruffleWorm conditions must not trigger a bite").is_false()
	assert_str(str(fishing.PendingRewardForTest)).is_empty()
	assert_int(int(fishing.LastFishingLevel)).is_equal(0)
	assert_bool(bool(fishing.ReelIn(player))).override_failure_message(
		"Reeling unbitten TruffleWorm bobber is empty").is_false()
	assert_int(int(player.CountInventoryItem("TruffleWorm"))).override_failure_message(
		"Unmet TruffleWorm conditions must not consume bait").is_equal(1)
	assert_int(int(fishing.TruffleWormBossesSpawned)).is_equal(0)
	assert_str(str(fishing.LastFishingBossSpawned)).is_empty()

	# Ocean edge X=147 but water 1000 fails vanilla >1000 strict condition.
	_prime_truffle(player)
	fishing.WaterTilesCountOverrideForTest = 1000
	fishing.ArmCastForTest(ocean_start)
	fishing.ForceBiteForTest(player)
	assert_bool(bool(fishing.LastTruffleWormWarning)).is_true()
	assert_bool(bool(fishing.PendingTruffleWormBossForTest)).override_failure_message(
		"waterTilesCount == 1000 must not satisfy >1000").is_false()
	assert_bool(bool(fishing.HasBite)).is_false()
	assert_bool(bool(fishing.ReelIn(player))).is_false()
	assert_int(int(player.CountInventoryItem("TruffleWorm"))).override_failure_message(
		"waterTilesCount == 1000 must not consume TruffleWorm").is_equal(1)
	assert_int(int(fishing.TruffleWormBossesSpawned)).is_equal(0)

	# Ocean edge X=147, water 1001, no Duke -> boss pending; Sonar stays hidden.
	_prime_truffle(player, true)
	fishing.WaterTilesCountOverrideForTest = 1001
	player.ApplyBuff("Sonar", 600.0)
	fishing.SetFloatRollQueueForTest([0.99])
	fishing.SetRollQueueForTest([])
	fishing.ArmCastForTest(ocean_start)
	fishing.ForceBiteForTest(player)
	assert_bool(bool(fishing.LastTruffleWormWarning)).is_true()
	assert_bool(bool(fishing.PendingTruffleWormBossForTest)).override_failure_message(
		"X=147 / water>1000 / no Duke must arm TruffleWorm boss bite").is_true()
	assert_str(str(fishing.PendingRewardForTest)).is_empty()
	assert_bool(bool(fishing.SonarTextVisible)).override_failure_message(
		"TruffleWorm bite uses FishingWarning, not a Sonar catch name").is_false()
	assert_int(int(player.CountInventoryItem("TruffleWorm"))).override_failure_message(
		"TruffleWorm stays unconsumed until reel").is_equal(1)

	# Reel consumes TruffleWorm unconditionally even with TackleBox and float 0.99,
	# spawns Duke Fishron, and awards no fish/crate item.
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("TruffleWorm"))).override_failure_message(
		"TruffleWorm (2673) forces bait consumption").is_equal(0)
	assert_str(str(fishing.LastFishingBossSpawned)).is_equal("DukeFishron")
	assert_int(int(fishing.TruffleWormBossesSpawned)).is_equal(1)
	assert_bool(bool(fishing.LastReelSnapped)).is_false()
	assert_int(int(player.CountInventoryItem("Bass")) +
		int(player.CountInventoryItem("WoodenCrate")) +
		int(player.CountInventoryItem("GoldenCrate"))).is_equal(0)
	player.RemoveBuff("Sonar")
	await get_tree().process_frame
	var duke := _find_duke()
	assert_object(duke).override_failure_message(
		"TruffleWorm reel must spawn Duke Fishron in boss group").is_not_null()
	if duke != null:
		assert_str(str(duke.TypeId)).is_equal("DukeFishron")

	# Existing active Duke Fishron (NPC 370) suppresses another TruffleWorm bite.
	_prime_truffle(player)
	fishing.SetFloatRollQueueForTest([])
	fishing.ArmCastForTest(ocean_start)
	fishing.ForceBiteForTest(player)
	assert_bool(bool(fishing.LastTruffleWormWarning)).is_true()
	assert_bool(bool(fishing.PendingTruffleWormBossForTest)).override_failure_message(
		"NPC.AnyNPCs(370) active must suppress new TruffleWorm bite").is_false()
	assert_bool(bool(fishing.HasBite)).is_false()
	assert_bool(bool(fishing.ReelIn(player))).is_false()
	assert_int(int(player.CountInventoryItem("TruffleWorm"))).override_failure_message(
		"Active Duke suppression must not consume TruffleWorm").is_equal(1)
	await get_tree().process_frame
	assert_int(int(fishing.TruffleWormBossesSpawned)).override_failure_message(
		"Active Duke suppression must not increment spawn counter").is_equal(1)

	# Cleanup boss then normal MasterBait at same ocean pond catches Bass with no boss.
	if duke != null and is_instance_valid(duke):
		duke.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_object(_find_duke()).override_failure_message("Duke cleanup").is_null()

	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	fishing.SetFloatRollQueueForTest([0.0, 1.0])
	fishing.SetRollQueueForTest([0, 1, 2, 3, 4, 5, 99, 0] +
		[1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.ArmCastForTest(ocean_start)
	fishing.ForceBiteForTest(player)
	assert_bool(bool(fishing.LastTruffleWormWarning)).is_false()
	assert_bool(bool(fishing.PendingTruffleWormBossForTest)).is_false()
	assert_str(str(fishing.PendingRewardForTest)).is_equal("Bass")
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("Bass"))).is_equal(1)
	assert_str(str(fishing.LastFishingBossSpawned)).is_empty()
	assert_int(int(fishing.TruffleWormBossesSpawned)).is_equal(1)

	fishing.SetRollQueueForTest([])
	fishing.SetFloatRollQueueForTest([])
	fishing.BiomeOverrideForTest = ""
	fishing.HeightLevelOverrideForTest = -1
	fishing.Water1000OverrideForTest = -1
	fishing.DownedBoss3ForTest = -1
	fishing.DidNotUseCombatBookForTest = -1
	fishing.WaterTilesCountOverrideForTest = -1
	fishing.TruffleOceanEdgeOverrideForTest = -1
	await Helper.dispose_world(self, world)


func test_fishfinder_shows_fishing_warning_for_truffle_worm_bait() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fishing = holder[3]
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("TruffleWorm", 1)
	player.GiveItem("FishFinder", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	assert_bool(bool(fishing.IsTruffleWormBait(player))).is_true()
	var ui = world.get_node("MainGameUI")
	var warning := str(TranslationServer.translate("Main.GameUI.FishingWarning"))
	ui.RefreshInfoHudForTest()
	var found_warning := false
	for i in range(int(ui.VisibleInfoDisplayCount)):
		if int(ui.InfoRowHideIndex(i)) == 2:
			assert_str(str(ui.InfoRowText(i))).override_failure_message(
				"Fish Finder must show vanilla GameUI.FishingWarning for TruffleWorm, not FishingPower").is_equal(warning)
			found_warning = true
	assert_bool(found_warning).override_failure_message("Fish Finder info row missing").is_true()

	# Normal MasterBait returns to the vanilla FishingPower text.
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	player.GiveItem("FishFinder", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	assert_bool(bool(fishing.IsTruffleWormBait(player))).is_false()
	var expected_power: int = int(fishing.CurrentFishingLevel(player))
	var expected_text := str(TranslationServer.translate("Main.GameUI.FishingPower")).replace("{0}", str(expected_power))
	ui.RefreshInfoHudForTest()
	var found_power := false
	for i in range(int(ui.VisibleInfoDisplayCount)):
		if int(ui.InfoRowHideIndex(i)) == 2:
			assert_str(str(ui.InfoRowText(i))).is_equal(expected_text)
			found_power = true
	assert_bool(found_power).is_true()

	fishing.SetRollQueueForTest([])
	fishing.SetFloatRollQueueForTest([])
	fishing.BiomeOverrideForTest = ""
	fishing.HeightLevelOverrideForTest = -1
	fishing.Water1000OverrideForTest = -1
	fishing.DownedBoss3ForTest = -1
	fishing.DidNotUseCombatBookForTest = -1
	fishing.WaterTilesCountOverrideForTest = -1
	fishing.TruffleOceanEdgeOverrideForTest = -1
	await Helper.dispose_world(self, world)
