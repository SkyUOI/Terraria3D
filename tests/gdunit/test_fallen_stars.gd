extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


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
			npc.set_physics_process(false)
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.FallenStarBoostOverrideForTest = -1.0
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func test_night_starfall_boost_falling_star_pickup_and_mana_crystal() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode

	# Dusk runs vanilla Star.NightSetup: 1/10 3.00..5.00, else 1/3 1.00..1.50.
	events.FallenStarBoostOverrideForTest = 4.0
	events.AdvanceWeatherClock(0.1)
	events.EndBloodMoon()
	cycle.SetMinutes(1430.0)
	events.AdvanceWeatherClock(0.1)
	events.EndBloodMoon()
	assert_bool(is_equal_approx(float(events.StarfallBoost), 4.0)).override_failure_message(
		"StarfallBoost override 4.0 should apply at nightfall").is_true()
	assert_bool(is_equal_approx(float(events.FallenStarSpawnChancePerTick), 10.0 * 4.0 / 8000.0)).override_failure_message(
		"Night starfall chance should be 10*worldFactor*boost/8000").is_true()

	events.FallenStarBoostOverrideForTest = -1.0
	for _i in range(40):
		events.SetupFallenStarNight()
		var boost := float(events.StarfallBoost)
		var valid := is_equal_approx(boost, 1.0) or (boost >= 1.0 and boost <= 1.5 + 0.0001) \
			or (boost >= 3.0 - 0.0001 and boost <= 5.0 + 0.0001)
		assert_bool(valid).override_failure_message(
			"StarfallBoost should be 1, 1.00..1.50 or 3.00..5.00, got %.2f" % boost).is_true()

	# Suppress ambient rolls so the staged falling star is deterministic in this test.
	events.FallenStarBoostOverrideForTest = 0.0
	events.SetupFallenStarNight()
	assert_bool(is_equal_approx(float(events.FallenStarSpawnChancePerTick), 0.0)).is_true()

	player.ClearMainInventory()
	assert_bool(events.SpawnFallenStar()).override_failure_message(
		"SpawnFallenStar should create a falling star").is_true()
	assert_int(int(events.FallenStarsSpawned)).is_equal(1)
	assert_int(int(events.ActiveFallenStars)).is_equal(1)

	var deadline := Time.get_ticks_msec() + 8000
	while Time.get_ticks_msec() < deadline and int(events.FallenStarsLanded) == 0:
		await get_tree().process_frame
	assert_bool(int(events.FallenStarsLanded) > 0).override_failure_message(
		"Falling star should land on the surface").is_true()
	assert_int(int(events.ActiveFallenStars)).is_equal(0)
	var pickups := get_tree().get_nodes_in_group("fallen_star_pickup")
	assert_bool(pickups.size() > 0).override_failure_message(
		"Landing should spawn a FallenStarPickup").is_true()
	var pickup = pickups[0]
	await get_tree().create_timer(0.6).timeout
	assert_bool(bool(pickup.CanBePickedUp)).override_failure_message(
		"Pickup delay should elapse").is_true()
	player.global_position = pickup.global_position
	var pickup_deadline := Time.get_ticks_msec() + 2000
	while Time.get_ticks_msec() < pickup_deadline and not is_instance_valid(pickup):
		await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(is_instance_valid(pickup)).override_failure_message(
		"FallenStarPickup should be consumed on pickup").is_false()
	assert_int(player.CountInventoryItem("FallenStar")).override_failure_message(
		"Picked up star should enter inventory").is_equal(1)
	assert_int(int(events.FallenStarsCollected)).is_equal(1)

	# Vanilla Recipe 109: 5 Fallen Stars -> 1 Mana Crystal with no station.
	player.ClearMainInventory()
	player.GiveItem("FallenStar", 5)
	assert_bool(player.CraftItem("ManaCrystal")).override_failure_message(
		"5 FallenStar should craft ManaCrystal").is_true()
	assert_int(player.CountInventoryItem("ManaCrystal")).is_equal(1)
	assert_int(player.CountInventoryItem("FallenStar")).is_equal(0)

	# Mana Crystal use raises max mana by 20 and consumes one.
	var mana_before := int(player.ManaMax)
	assert_bool(player.SelectItemById("ManaCrystal")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var expected_mana: int = min(mana_before + 20, 200)
	assert_int(int(player.ManaMax)).override_failure_message(
		"Mana Crystal should raise ManaMax by 20").is_equal(expected_mana)
	assert_int(player.CountInventoryItem("ManaCrystal")).is_equal(0)

	await Helper.dispose_world(self, world)
