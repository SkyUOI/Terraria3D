extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 wing flight dust/trail VFX:
# - WingAirVisuals: Frozen 76, Jims 261, Lunas 261 orange (230,130,55), Flame 6,
#   Fairy 55, Butterfly 58, Fishron 217, Betsy 31, Solar 6, Nebula 86/240.
# - WingFrame: Jetpack 6 + Item_13, Vortex 229, Yoraiz0r 182 eye color,
#   Arkhalis 267 undershirt color, Leinfors 31 black, LongRainbow 43 + Item_24,
#   ChickenBones 264 blue, Heroicis 264 white, Kazzymodus 6 blue.
# Deterministic 60 Hz tick cadence represents the vanilla random probabilities.

const WING_SLOTS := {
	"DemonWings": 1, "AngelWings": 2, "RedsWings": 3, "Jetpack": 4,
	"ButterflyWings": 5, "FairyWings": 6, "HarpyWings": 7, "BoneWings": 8,
	"FlameWings": 9, "FrozenWings": 10, "GhostWings": 11, "SteampunkWings": 12,
	"LeafWings": 13, "BatWings": 14, "BeeWings": 15, "DTownsWings": 16,
	"WillsWings": 17, "CrownosWings": 18, "CenxsWings": 19,
	"TatteredFairyWings": 20, "SpookyWings": 21, "Hoverboard": 22,
	"FestiveWings": 23, "BeetleWings": 24, "FinWings": 25, "FishronWings": 26,
	"MothronWings": 27, "BejeweledValkyrieWing": 28, "WingsSolar": 29,
	"WingsVortex": 30, "WingsNebula": 31, "WingsStardust": 32,
	"Yoraiz0rWings": 33, "JimsWings": 34, "SkiphsWings": 35, "LokisWings": 36,
	"BetsyWings": 37, "ArkhalisWings": 38, "LeinforsWings": 39,
	"GhostarsWings": 40, "SafemanWings": 41, "FoodBarbarianWings": 42,
	"GroxTheGreatWings": 43, "RainbowWings": 44, "LongRainbowTrailWings": 45,
	"CreativeWings": 46, "ChickenBonesWings": 47, "ChippysWings": 48,
	"HeroicisWings": 49, "KazzymodusWings": 50, "LunasWings": 51,
}

# Expected dust puffs emitted over exactly 24 deterministic active ticks.
const EXPECTED_24_TICK_COUNTS := {
	"Jetpack": 48,
	"ButterflyWings": 8,
	"FairyWings": 6,
	"FlameWings": 12,
	"FrozenWings": 12,
	"FishronWings": 36,
	"WingsSolar": 8,
	"WingsVortex": 36,
	"WingsNebula": 18,
	"Yoraiz0rWings": 48,
	"JimsWings": 12,
	"BetsyWings": 32,
	"ArkhalisWings": 72,
	"LeinforsWings": 48,
	"LongRainbowTrailWings": 3,
	"ChickenBonesWings": 12,
	"HeroicisWings": 12,
	"KazzymodusWings": 22,
	"LunasWings": 12,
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
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.velocity = Vector3(0.5, 0.5, 0.0)
	player.ResetWingStateForTest()
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.StopTrackedSounds()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, sm]

func _equip(player: CharacterBody3D, item_id: String) -> void:
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.EquipAccessory(item_id)).override_failure_message(
		"EquipAccessory failed for " + item_id).is_true()
	player.ClearMainInventory()

func _emitted_24_ticks(player: CharacterBody3D) -> int:
	player.ResetWingVisualsForTest()
	player.SetWingVisualFlightForTest(true, false, false, true)
	var before := int(player.WingDustSpawnCount)
	player.AdvanceWingVisualsForTest(24)
	return int(player.WingDustSpawnCount) - before

func test_all_51_wing_slots_emit_expected_vanilla_dust_counts() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_int(WING_SLOTS.size()).is_equal(51)
	for item_id in WING_SLOTS:
		_equip(player, str(item_id))
		player.velocity = Vector3(0.5, 0.5, 0.0)
		var actual := _emitted_24_ticks(player)
		var expected := int(EXPECTED_24_TICK_COUNTS.get(str(item_id), 0))
		assert_int(actual).override_failure_message(
			"%s (slot %d) expected %d dust puffs in 24 ticks, got %d" % [
				str(item_id), int(WING_SLOTS[item_id]), expected, actual]).is_equal(expected)
	await Helper.dispose_world(self, world)

func test_wing_dust_ids_scales_tints_sounds_and_inactive_gate() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]

	# Frozen Wings: Dust 76, scale 0.6, noGravity, fade-in, every 2 ticks.
	_equip(player, "FrozenWings")
	player.ResetWingVisualsForTest()
	player.SetWingVisualFlightForTest(true, false, false, false)
	player.AdvanceWingVisualsForTest(1)
	assert_int(int(player.WingDustSpawnCount)).is_equal(1)
	assert_int(int(player.LastWingDustId)).is_equal(76)
	assert_float(float(player.LastWingDustScale)).is_equal_approx(0.6, 0.001)
	assert_bool(bool(player.LastWingDustNoGravity)).is_true()
	assert_bool(player.LastWingDustPosition.distance_to(player.global_position) > 0.3).is_true()
	player.AdvanceWingVisualsForTest(1)
	assert_int(int(player.WingDustSpawnCount)).is_equal(1)

	# Lunas Wings: Dust 261 tinted vanilla orange (230,130,55), scale 0.6.
	_equip(player, "LunasWings")
	player.ResetWingVisualsForTest()
	player.SetWingVisualFlightForTest(true, false, false, false)
	player.AdvanceWingVisualsForTest(2)
	assert_int(int(player.LastWingDustId)).is_equal(261)
	assert_float(float(player.LastWingDustScale)).is_equal_approx(0.6, 0.001)
	assert_bool(bool(player.LastWingDustNoGravity)).is_true()
	var orange := Color(230.0 / 255.0, 130.0 / 255.0, 55.0 / 255.0, 1.0)
	assert_bool(player.LastWingDustTint.is_equal_approx(orange)).override_failure_message(
		"LunasWings tint was %s" % str(player.LastWingDustTint)).is_true()

	# Yoraiz0r Darkness: Dust 182 tinted with the player's eye color.
	player.SetWingDustProfileColorsForTest("ff0000", "00ff00")
	_equip(player, "Yoraiz0rWings")
	player.ResetWingVisualsForTest()
	player.SetWingVisualFlightForTest(true, false, false, false)
	player.AdvanceWingVisualsForTest(1)
	assert_int(int(player.LastWingDustId)).is_equal(182)
	assert_bool(player.LastWingDustTint.is_equal_approx(Color(1, 0, 0))).override_failure_message(
		"Yoraiz0rWings eye tint was %s" % str(player.LastWingDustTint)).is_true()
	assert_bool(bool(player.LastWingDustNoGravity)).is_true()

	# Arkhalis Wings: Dust 267 with undershirt color, 3 puffs per active tick.
	_equip(player, "ArkhalisWings")
	player.ResetWingVisualsForTest()
	player.SetWingVisualFlightForTest(true, false, false, false)
	player.AdvanceWingVisualsForTest(1)
	assert_int(int(player.WingDustSpawnCount)).is_equal(3)
	assert_int(int(player.LastWingDustId)).is_equal(267)
	assert_float(float(player.LastWingDustScale)).is_equal_approx(0.49, 0.001)
	assert_bool(player.LastWingDustTint.is_equal_approx(Color(0, 1, 0))).override_failure_message(
		"ArkhalisWings undershirt tint was %s" % str(player.LastWingDustTint)).is_true()

	# Inactive gate: no dust while not holding wing flight state.
	_equip(player, "WingsSolar")
	player.ResetWingVisualsForTest()
	player.SetWingVisualFlightForTest(false, false, false, false)
	var inactive_before := int(player.WingDustSpawnCount)
	player.AdvanceWingVisualsForTest(24)
	assert_int(int(player.WingDustSpawnCount)).is_equal(inactive_before)

	# Jetpack: 4 puffs when holding Up, plus Item_13 every 60 active ticks.
	_equip(player, "Jetpack")
	player.ResetWingVisualsForTest()
	player.SetWingVisualFlightForTest(true, true, false, false)
	var jet_before := int(player.WingDustSpawnCount)
	player.AdvanceWingVisualsForTest(1)
	assert_int(int(player.WingDustSpawnCount) - jet_before).is_equal(4)
	assert_int(int(player.LastWingDustId)).is_equal(6)
	assert_float(float(player.LastWingDustScale)).is_equal_approx(1.75, 0.001)
	assert_int(int(player.WingDustSoundCount)).is_equal(1)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_13")
	player.AdvanceWingVisualsForTest(60)
	assert_int(int(player.WingDustSoundCount)).is_equal(2)

	# Long Rainbow Trail: Dust 43 and Item_24 every 30 active ticks.
	_equip(player, "LongRainbowTrailWings")
	player.ResetWingVisualsForTest()
	player.SetWingVisualFlightForTest(true, false, false, false)
	player.AdvanceWingVisualsForTest(1)
	assert_int(int(player.WingDustSpawnCount)).is_equal(1)
	assert_int(int(player.LastWingDustId)).is_equal(43)
	assert_float(float(player.LastWingDustScale)).is_equal_approx(0.2, 0.001)
	assert_int(int(player.WingDustSoundCount)).is_equal(1)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_24")
	player.AdvanceWingVisualsForTest(30)
	assert_int(int(player.WingDustSoundCount)).is_equal(2)

	await get_tree().process_frame
	await Helper.dispose_world(self, world)

func _arena_spawn() -> Array:
	var holder: Array = await _spawn_world()
	# Re-enable player physics for a real flight test on a cleared flat lane.
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.set_physics_process(true)
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var feet_cell_y := int(floor(terrain.to_local(player.global_position).y - float(player.FeetOffsetY) / 0.5))
	var floor_y := feet_cell_y - 1
	for x in range(base.x - 3, base.x + 18):
		for z in range(base.z - 2, base.z + 3):
			for y in range(feet_cell_y, feet_cell_y + 36):
				tool.set_voxel(Vector3i(x, y, z), 0)
			tool.set_voxel(Vector3i(x, floor_y, z), int(world.GetBlockModel("Stone")))
	var stand_local := Vector3(base.x + 0.5, feet_cell_y + float(player.FeetOffsetY) / 0.5 + 0.05, base.z + 0.5)
	player.global_position = terrain.to_global(stand_local)
	player.velocity = Vector3.ZERO
	for _i in range(30):
		await get_tree().physics_frame
		if player.is_on_floor() and absf(float(player.velocity.y)) < 0.05:
			break
	assert_bool(player.is_on_floor()).is_true()
	return holder

func test_live_wing_flight_emits_dust_through_physics_step() -> void:
	var holder: Array = await _arena_spawn()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for action in ["jump", "move_left", "move_right", "move_forward", "move_back"]:
		Input.action_release(action)
	_equip(player, "WingsSolar")
	player.ResetWingStateForTest()
	player.ResetWingVisualsForTest()
	player.RefreshWingGroundForTest()
	var before := int(player.WingDustSpawnCount)
	Input.action_press("jump")
	for _i in range(45):
		await get_tree().physics_frame
	Input.action_release("jump")
	assert_int(int(player.WingDustSpawnCount)).override_failure_message(
		"Live Solar wing flight must emit Dust 6 through _PhysicsProcess").is_greater(before)
	assert_int(int(player.LastWingDustId)).is_equal(6)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
