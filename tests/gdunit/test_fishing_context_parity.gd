extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for FISHING-MOON-LUCK-HALLOWDESERT-REMIX-CONTEXT:
# - Player.GetFishingConditions moon phase multipliers (1.1/1.05/1/0.95/0.9) apply to
#   CurrentFishingLevel and ReelIn LastFishingLevel while default test helpers stay neutral.
# - Projectile.TryBuildFishingContext luck scaling applies after water quality in ReelIn.
# - Projectile.PrepareFishingContext clears Corruption/Crimson at Remix heightLevel 0.

const STATE_PATH := "user://Worlds/Test/world_state.json"
const WLD_PATH := "user://Worlds/Test.wld"


func _write_world_file(remix: bool) -> void:
	var wld_path := ProjectSettings.globalize_path(WLD_PATH)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": remix,
		"CreatedAt": "2026-01-01",
	}))
	f.close()


func _spawn_world(remix: bool) -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_world_file(remix)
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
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


func _test_moon_phase_and_luck() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fishing = world.Fishing
	fishing.WaterTilesCountOverrideForTest = 300
	var base: Vector3 = player.global_position + Vector3(0.0, 0.2, -3.0)

	# Moon phase multipliers: 100 base * 0.8 midday = 80 neutral.
	var phases := {0: 88, 1: 84, 2: 80, 3: 76, 4: 72, 5: 76, 6: 80, 7: 84}
	for phase in phases:
		assert_int(int(fishing.FishingLevelWithMoonPhaseForTest(50, 50, false, 600.0, false, int(phase)))).override_failure_message(
			"Moon phase %d pure fishing level" % int(phase)).is_equal(int(phases[phase]))

	player.LuckOverrideForTest = 0.0
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	world.DayCycleNode.SetMoonPhaseForTest(4)
	assert_int(int(fishing.CurrentFishingLevel(player))).override_failure_message(
		"CurrentFishingLevel must include full moon 0.9 factor").is_equal(72)
	world.DayCycleNode.SetMoonPhaseForTest(0)
	assert_int(int(fishing.CurrentFishingLevel(player))).override_failure_message(
		"CurrentFishingLevel must include new moon 1.1 factor").is_equal(88)

	# ReelIn integration: full moon level 72; luck 0 still consumes one trigger float.
	world.DayCycleNode.SetMoonPhaseForTest(4)
	fishing.SetFloatRollQueueForTest([0.0, 1.0])
	fishing.SetRollQueueForTest([1, 1, 1, 1, 0, 50, 9, 9, 9, 9, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.ArmCastForTest(base)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(fishing.LastFishingLevel)).override_failure_message(
		"ReelIn LastFishingLevel should apply moon phase 4").is_equal(72)
	assert_int(int(fishing.LastRollFishingLevel)).override_failure_message(
		"Luck 0 must leave effective fishing level unchanged").is_equal(72)

	# Positive luck: 100 * 0.8 * (1.1 + 0.0*0.3) = 88.
	world.DayCycleNode.SetMoonPhaseForTest(2)
	player.LuckOverrideForTest = 1.0
	fishing.SetFloatRollQueueForTest([0.0, 0.0, 1.0])
	fishing.SetRollQueueForTest([1, 1, 1, 1, 0, 50, 9, 9, 9, 9, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.ArmCastForTest(base)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(fishing.LastFishingLevel)).is_equal(80)
	assert_int(int(fishing.LastRollFishingLevel)).override_failure_message(
		"Positive luck should raise effective level to 110%").is_equal(88)

	# Negative luck clamped to -0.7: 80 * 0.9 = 72.
	player.LuckOverrideForTest = -2.0
	fishing.SetFloatRollQueueForTest([0.0, 0.0, 1.0])
	fishing.SetRollQueueForTest([1, 1, 1, 1, 0, 50, 9, 9, 9, 9, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.ArmCastForTest(base)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(fishing.LastFishingLevel)).is_equal(80)
	assert_int(int(fishing.LastRollFishingLevel)).override_failure_message(
		"Negative luck should lower effective level to 90%").is_equal(72)

	# Vanilla GetFishingConditions Tipsy buff 25 adds +5 fishing skill before weather:
	# (50 + 50 + 5) * 0.8 midday = 84.
	player.LuckOverrideForTest = 0.0
	world.DayCycleNode.SetMoonPhaseForTest(2)
	player.ApplyBuff("Tipsy", 60.0)
	assert_int(int(fishing.CurrentFishingLevel(player))).override_failure_message(
		"Tipsy +5 should raise fishing level 80 -> 84").is_equal(84)
	fishing.SetFloatRollQueueForTest([0.0, 1.0])
	fishing.SetRollQueueForTest([1, 1, 1, 1, 0, 50, 9, 9, 9, 9, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.ArmCastForTest(base)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(fishing.LastFishingLevel)).override_failure_message(
		"ReelIn should include Tipsy +5").is_equal(84)
	player.RemoveBuff("Tipsy")

	# Exact CrateDrops priority and Remix + Height1 + UnderRockLayer Ocean crate.
	assert_str(str(fishing.SelectCrateWithRemixOceanForTest(
		false, true, true, 1, true, false, false, true, false, false, []))).override_failure_message(
		"Remix height 1 under rock layer rare crate must be OceanCrate").is_equal("OceanCrate")
	assert_str(str(fishing.SelectCrateWithRemixOceanForTest(
		true, true, true, 1, true, false, false, true, false, false, []))).is_equal("OceanCrateHard")
	assert_str(str(fishing.SelectCrateWithRemixOceanForTest(
		false, true, false, 1, true, false, false, true, false, false, []))).override_failure_message(
		"Without UnderRockLayer rare crate falls to IronCrate").is_equal("IronCrate")
	assert_str(str(fishing.SelectCrateWithRemixOceanForTest(
		false, false, true, 1, true, false, false, true, false, false, []))).is_equal("IronCrate")
	assert_str(str(fishing.SelectCrateWithRemixOceanForTest(
		false, true, true, 1, true, false, false, false, false, true, []))).is_equal("GoldenCrate")

	# Vanilla FloatingTube (Item 4404) canFloatInWater && wet +5 fishing skill:
	# dry = 80; wet + Inner Tube = (50+50+5)*0.8 = 84; wet without Inner Tube = 80.
	player.ClearEquippedGear()
	assert_int(int(fishing.CurrentFishingLevel(player))).override_failure_message(
		"Dry fishing level should be 80").is_equal(80)
	world.FluidSystem.AddFluidBox("WetFishingTest", 1, player.global_position, Vector3(1.2, 1.2, 1.2))
	assert_int(int(fishing.CurrentFishingLevel(player))).override_failure_message(
		"Wet without FloatingTube should stay 80").is_equal(80)
	player.GiveItem("FloatingTube", 1)
	assert_bool(player.EquipAccessory("FloatingTube")).override_failure_message(
		"Could not equip FloatingTube").is_true()
	assert_bool(bool(player.CanFloatInWater)).is_true()
	assert_int(int(fishing.CurrentFishingLevel(player))).override_failure_message(
		"Wet with FloatingTube +5 should raise 80 -> 84").is_equal(84)
	fishing.SetFloatRollQueueForTest([0.0, 1.0])
	fishing.SetRollQueueForTest([1, 1, 1, 1, 0, 50, 9, 9, 9, 9, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.ArmCastForTest(base)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(fishing.LastFishingLevel)).override_failure_message(
		"ReelIn should include wet FloatingTube +5").is_equal(84)
	player.ClearEquippedGear()
	assert_bool(bool(player.CanFloatInWater)).is_false()
	assert_int(int(fishing.CurrentFishingLevel(player))).override_failure_message(
		"Wet without FloatingTube after unequip should return 80").is_equal(80)

	# Vanilla cloudBGActive/cloudBGAlpha overcast: +1.1 fishing multiplier when > 0.
	player.ClearEquippedGear()
	world.DayCycleNode.SetMoonPhaseForTest(2)
	player.LuckOverrideForTest = 0.0
	world.WorldEvents.SetCloudBackgroundForTest(100.0, 0.0)
	world.WorldEvents.AdvanceWeatherAtmosphere(1.0)
	assert_float(float(world.WorldEvents.CloudBackgroundAlpha)).override_failure_message(
		"cloudBGAlpha should ease up by 0.0005/tick while active").is_greater(0.0)
	assert_bool(bool(world.WorldEvents.CloudBackgroundActive)).is_true()
	assert_int(int(fishing.CurrentFishingLevel(player))).override_failure_message(
		"Overcast 1.1 should raise fishing level 80 -> 88").is_equal(88)
	fishing.SetFloatRollQueueForTest([0.0, 1.0])
	fishing.SetRollQueueForTest([1, 1, 1, 1, 0, 50, 9, 9, 9, 9, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.ArmCastForTest(base)
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(fishing.LastFishingLevel)).override_failure_message(
		"ReelIn should include cloudBGAlpha 1.1").is_equal(88)
	world.WorldEvents.SetCloudBackgroundForTest(-10.0, 0.5)
	world.WorldEvents.AdvanceWeatherAtmosphere(0.05)
	assert_float(float(world.WorldEvents.CloudBackgroundAlpha)).override_failure_message(
		"cloudBGAlpha should ease down while inactive").is_less(0.5)
	world.WorldEvents.SetCloudBackgroundForTest(0.0, 0.0)
	assert_int(int(fishing.CurrentFishingLevel(player))).is_equal(80)

	# Normal world Corruption is still rolled at height 0.
	assert_str(str(fishing.SelectCatchForTest(false, "Corruption", 0, 1, false, false,
		false, true, false, false, false, false, false, false, true, [4, 4, 9, 4]))).override_failure_message(
		"Normal world height 0 corruption should still roll Ebonkoi").is_equal("Ebonkoi")
	await Helper.dispose_world(self, world)


func _test_remix_height0_clears_evil() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	var fishing = world.Fishing
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_true()
	fishing.BiomeOverrideForTest = "Corruption"
	fishing.HeightLevelOverrideForTest = 0
	fishing.Water1000OverrideForTest = 0
	fishing.DownedBoss3ForTest = 0
	fishing.DidNotUseCombatBookForTest = 1
	fishing.WaterTilesCountOverrideForTest = 300
	# Height 0 in Remix clears Corruption/Crimson, so the uncommon Corruption
	# Ebonkoi rule is skipped and the height 0 uncommon Damselfish rule catches.
	assert_str(str(fishing.SelectCatchForTest(false, "Corruption", 0, 1, false, false,
		false, true, false, false, false, false, false, false, true, [4, 4, 9, 4]))).override_failure_message(
		"Remix height 0 must clear Corruption before rule selection").is_equal("Damselfish")
	# Height 1 keeps rolled Corruption: Ebonkoi is caught.
	assert_str(str(fishing.SelectCatchForTest(false, "Corruption", 1, 1, false, false,
		false, true, false, false, false, false, false, false, true, [4, 4, 9, 4]))).override_failure_message(
		"Remix height 1 should keep Corruption").is_equal("Ebonkoi")
	await Helper.dispose_world(self, world)


func test_fishing_context_parity() -> void:
	await _test_moon_phase_and_luck()
	await _test_remix_height0_clears_evil()
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
