extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"


func _write_world(name: String, not_the_bees: bool, remix: bool = false, evil: String = "Corruption", state: Dictionary = {}) -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/%s.wld" % name)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": name,
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": evil,
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": remix,
		"NotTheBeesWorld": not_the_bees,
		"IsFavorite": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()
	if not state.is_empty():
		var state_path := ProjectSettings.globalize_path("user://Worlds/%s/world_state.json" % name)
		DirAccess.make_dir_recursive_absolute(state_path.get_base_dir())
		var sf := FileAccess.open(state_path, FileAccess.WRITE)
		sf.store_string(JSON.stringify(state))
		sf.close()


func _cleanup_world(name: String) -> void:
	for path in [
		ProjectSettings.globalize_path("user://Worlds/%s.wld" % name),
		ProjectSettings.globalize_path("user://Worlds/%s/world_state.json" % name),
	]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)


func _spawn_world(remix: bool = false, not_the_bees: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_world("Test", not_the_bees, remix)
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


func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))


func test_not_the_bees_seed_flags_ui_and_icons() -> void:
	# World list card icons + world creation seed description.
	_write_world("Test", true, false, "Corruption")
	_write_world("NotTheBeesCrimson", true, false, "Crimson", {"IsHardmode": true})
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	get_tree().root.add_child(menu)
	get_tree().current_scene = menu
	await get_tree().process_frame
	await get_tree().process_frame
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	var worlds: Control = menu.get_node("WorldChoose")
	worlds.LoadAndShow()
	await get_tree().process_frame
	await get_tree().process_frame

	var nt_card := worlds.find_child("WorldCard_Test", true, false)
	assert_object(nt_card).override_failure_message("Not the Bees world card missing").is_not_null()
	if nt_card != null:
		var view = nt_card.find_child("WorldIcon", true, false)
		assert_object(view).is_not_null()
		if view != null:
			assert_str(str(view.FrameResourcesForTest())).override_failure_message(
				"Not the Bees world card must use baked vanilla NotTheBees icon").is_equal(
					"UI/IconCorruptionNotTheBees")
	var hm_card := worlds.find_child("WorldCard_NotTheBeesCrimson", true, false)
	assert_object(hm_card).override_failure_message("Hardmode Crimson Not the Bees card missing").is_not_null()
	if hm_card != null:
		var view = hm_card.find_child("WorldIcon", true, false)
		assert_object(view).is_not_null()
		if view != null:
			assert_str(str(view.FrameResourcesForTest())).is_equal("UI/IconHallowCrimsonNotTheBees")

	worlds.OnNewWorldPressed()
	await get_tree().process_frame
	await get_tree().process_frame
	var seed_input := worlds.find_child("SeedInput", true, false) as LineEdit
	var desc := worlds.find_child("DescriptionLabel", true, false) as Label
	assert_object(seed_input).is_not_null()
	assert_object(desc).is_not_null()
	if seed_input != null and desc != null:
		seed_input.text = "not the bees"
		seed_input.emit_signal("text_changed", seed_input.text)
		await get_tree().process_frame
		var expected := _tr("Main.UI.Seed_NotTheBees_Title") + "\n" + _tr("Main.UI.Seed_NotTheBees")
		assert_str(desc.text).override_failure_message(
			"World creation must show vanilla Not the Bees description").is_equal(expected)
		assert_bool(desc.text.contains("Main.UI.")).is_false()
		seed_input.text = "get fixed boi"
		seed_input.emit_signal("text_changed", seed_input.text)
		await get_tree().process_frame
		assert_bool(desc.text.begins_with(_tr("Main.UI.Seed_Everything_Title"))).is_true()
	worlds.OnCreateCancel()
	menu.queue_free()
	await get_tree().process_frame

	# Persisted flag drives WorldPlan.NotTheBeesWorld and seed text detection helpers.
	var holder: Array = await _spawn_world(false, true)
	var world: Node = holder[0]
	assert_bool(bool(world.NotTheBeesWorldActiveForTest)).override_failure_message(
		"NotTheBeesWorld in .wld must activate WorldPlan.NotTheBeesWorld").is_true()
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_false()
	assert_str(str(world.DetectSecretSeedFlagsForTest("not the bees"))).is_equal("0001")
	assert_str(str(world.DetectSecretSeedFlagsForTest("NotTheBees"))).is_equal("0001")
	assert_str(str(world.DetectSecretSeedFlagsForTest("not-the-bees!"))).is_equal("0001")
	assert_str(str(world.DetectSecretSeedFlagsForTest("for the worthy"))).is_equal("0100")
	assert_str(str(world.DetectSecretSeedFlagsForTest("get fixed boi"))).override_failure_message(
		"Zenith depends on Not the Bees in vanilla WorldSeedOption_Everything").is_equal("0111")
	assert_str(str(world.DetectSecretSeedFlagsForTest("12345"))).is_equal("0000")
	assert_str(str(world.DetectSpecialSeedTextForTest("get fixed boi"))).is_equal("011")
	assert_str(str(world.DetectSpecialSeedTextForTest("not the bees"))).is_equal("000")

	var info := str(world.CreateAndReadSecretSeedFlagsForTest("NotTheBeesProbe", "not the bees"))
	assert_bool(info.begins_with("0001:")).override_failure_message(
		"Created Not the Bees world must persist NotTheBeesWorld flag, got " + info).is_true()
	var mech_info := str(world.CreateAndReadSecretSeedFlagsForTest("NotTheBeesProbeMechdusa", "get fixed boi"))
	assert_bool(mech_info.begins_with("0111:")).override_failure_message(
		"Zenith world flags must include Not the Bees, got " + mech_info).is_true()

	world.SetSpecialSeedFlagsForTest(false, false, false)
	assert_bool(bool(world.NotTheBeesWorldActiveForTest)).is_false()
	world.SetSpecialSeedFlagsWithNotTheBeesForTest(false, false, false, true)
	assert_bool(bool(world.NotTheBeesWorldActiveForTest)).is_true()
	world.SetSpecialSeedFlagsForTest(false, false, false)
	assert_bool(bool(world.NotTheBeesWorldActiveForTest)).is_false()

	_cleanup_world("NotTheBeesProbe")
	_cleanup_world("NotTheBeesProbeMechdusa")
	_cleanup_world("NotTheBeesCrimson")
	await Helper.dispose_world(self, world)


func _setup_fishing(world: Node, player: CharacterBody3D) -> Variant:
	var fishing = world.Fishing
	player.LuckOverrideForTest = 0.0
	world.WorldEvents.SetRain(false)
	world.WorldEvents.SetCloudBackgroundForTest(0.0, 0.0)
	fishing.WaterTilesCountOverrideForTest = 300
	fishing.DownedBoss3ForTest = 0
	fishing.DidNotUseCombatBookForTest = 1
	fishing.Water1000OverrideForTest = 0
	fishing.HeightLevelOverrideForTest = 1
	fishing.BiomeOverrideForTest = "Forest"
	return fishing


func _cast_reel(player: CharacterBody3D, fishing, fluid_type: int, floats: Array, ints: Array) -> void:
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	fishing.SetFloatRollQueueForTest(floats)
	var queue := ints.duplicate()
	queue.append_array([1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.SetRollQueueForTest(queue)
	fishing.ArmCastWithFluidForTest(player.global_position + Vector3(0.0, 0.2, -3.0), fluid_type)
	assert_bool(bool(fishing.ReelIn(player))).is_true()


func _test_not_the_bees_fishing_rolls() -> void:
	var holder: Array = await _spawn_world(false, true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fishing = await _setup_fishing(world, player)
	assert_bool(bool(world.NotTheBeesWorldActiveForTest)).is_true()

	# Level 80 drop-levels: common=false, uncommon=false, rare=true, veryrare=false,
	# legendary=false, crate=false => rolls [1, 2, 0, 4, 5, 99].
	# Not the Bees honey roll 0 clears inHoney -> non-honey rare rules fail -> Bass.
	_cast_reel(player, fishing, 3, [0.0, 1.0], [0, 0, 1, 2, 0, 4, 5, 99, 1])
	assert_int(int(player.CountInventoryItem("Bass"))).override_failure_message(
		"Not the Bees honey roll 0 must clear Honeyfin and fall back to Bass").is_equal(1)
	assert_int(int(player.CountInventoryItem("Honeyfin"))).is_equal(0)

	# Honey roll 1 keeps inHoney -> rare Honeyfin.
	_cast_reel(player, fishing, 3, [0.0, 1.0], [1, 0, 1, 2, 0, 4, 5, 99, 1])
	assert_int(int(player.CountInventoryItem("Honeyfin"))).override_failure_message(
		"Not the Bees honey roll 1 must keep vanilla Honeyfin").is_equal(1)

	# Cleared honey can still enter vanilla CrateDrops (crate roll 0, all rarities false).
	_cast_reel(player, fishing, 3, [0.0, 1.0], [0, 0, 1, 2, 3, 4, 5, 0, 1])
	assert_int(int(player.CountInventoryItem("WoodenCrate"))).override_failure_message(
		"Cleared honey must reach vanilla CrateDrops -> WoodenCrate").is_equal(1)

	# Normal world honey (no Not the Bees roll) still yields Honeyfin.
	world.SetSpecialSeedFlagsForTest(false, false, false)
	_cast_reel(player, fishing, 3, [0.0, 1.0], [0, 1, 2, 0, 4, 5, 99])
	assert_int(int(player.CountInventoryItem("Honeyfin"))).override_failure_message(
		"Normal world honey stays Honeyfin").is_equal(1)
	world.SetSpecialSeedFlagsWithNotTheBeesForTest(false, false, false, true)

	# Jungle: common=true only => rolls [0, 2, 3, 4, 5, 99].
	# Not the Bees jungle roll 0 clears RolledJungle -> Bass (instead of NeonTetra).
	fishing.BiomeOverrideForTest = "Jungle"
	_cast_reel(player, fishing, 1, [0.0, 1.0], [1, 0, 0, 2, 3, 4, 5, 99, 0])
	assert_int(int(player.CountInventoryItem("Bass"))).override_failure_message(
		"Not the Bees jungle roll 0 must clear jungle drops -> Bass").is_equal(1)
	# Jungle roll 1 keeps RolledJungle -> NeonTetra.
	_cast_reel(player, fishing, 1, [0.0, 1.0], [1, 0, 0, 2, 3, 4, 5, 99, 1])
	assert_int(int(player.CountInventoryItem("NeonTetra"))).override_failure_message(
		"Not the Bees jungle roll 1 must keep JungleDrops -> NeonTetra").is_equal(1)

	# Normal world jungle (no rolls) still yields NeonTetra.
	world.SetSpecialSeedFlagsForTest(false, false, false)
	_cast_reel(player, fishing, 1, [0.0, 1.0], [0, 0, 2, 3, 4, 5, 99])
	assert_int(int(player.CountInventoryItem("NeonTetra"))).override_failure_message(
		"Normal world jungle stays NeonTetra").is_equal(1)

	await Helper.dispose_world(self, world)


func _test_not_the_bees_remix_rolls() -> void:
	var holder: Array = await _spawn_world(true, true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var fishing = await _setup_fishing(world, player)
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_true()
	assert_bool(bool(world.NotTheBeesWorldActiveForTest)).is_true()

	# Remix skips the Not the Bees jungle clear roll: the trailing 0 would clear
	# RolledJungle if consumed, but must remain unused -> NeonTetra.
	fishing.BiomeOverrideForTest = "Jungle"
	_cast_reel(player, fishing, 1, [0.0, 1.0], [1, 0, 0, 2, 3, 4, 5, 99, 0])
	assert_int(int(player.CountInventoryItem("NeonTetra"))).override_failure_message(
		"Remix must skip Not the Bees jungle clearing roll").is_equal(1)
	assert_int(int(player.CountInventoryItem("Bass"))).is_equal(0)

	# Honey clear still applies in Remix (vanilla TryBuildFishingContext has no !remix guard).
	fishing.BiomeOverrideForTest = "Forest"
	_cast_reel(player, fishing, 3, [0.0, 1.0], [0, 0, 1, 2, 0, 4, 5, 99, 1])
	assert_int(int(player.CountInventoryItem("Bass"))).override_failure_message(
		"Remix Not the Bees honey roll 0 still clears inHoney -> Bass").is_equal(1)
	assert_int(int(player.CountInventoryItem("Honeyfin"))).is_equal(0)

	await Helper.dispose_world(self, world)


func test_not_the_bees_fishing_honey_and_jungle_rolls() -> void:
	await _test_not_the_bees_fishing_rolls()
	await _test_not_the_bees_remix_rolls()
	_cleanup_world("Test")
