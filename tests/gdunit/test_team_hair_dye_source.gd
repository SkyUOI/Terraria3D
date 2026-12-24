extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-TEAMHAIRDYE-MULTIPLAYER-TEAM-SOURCE:
# Vanilla Chest.SetupShop case 18 (Stylist) adds TeamHairDye 1982 at price 50000
# after TimeHairDye only when player.team != 0 and Main.netMode == 1 (client).
# Project equivalent: Player.Team persisted in PlrData + MultiplayerManager.IsClient.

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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _stock(world: Node) -> Array:
	return Array(world.StylistStockForTest())

func test_stylist_team_hair_dye_requires_team_and_multiplayer_client() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var network: Node = world.Network
	network.SetForceClientModeForTest(false)
	player.SetTeamForTest(0)
	await get_tree().process_frame

	assert_bool("TeamHairDye" in _stock(world)).override_failure_message(
		"Default singleplayer stock must not include TeamHairDye").is_false()

	# Team selected but still no multiplayer client session: not sold.
	player.SetTeamForTest(2)
	network.SetForceClientModeForTest(false)
	assert_int(int(player.GetTeamForTest())).is_equal(2)
	assert_bool("TeamHairDye" in _stock(world)).override_failure_message(
		"TeamHairDye requires a multiplayer client").is_false()

	# Client mode without a team: still not sold.
	player.SetTeamForTest(0)
	network.SetForceClientModeForTest(true)
	assert_bool("TeamHairDye" in _stock(world)).override_failure_message(
		"TeamHairDye requires a non-zero team").is_false()

	# Non-zero team + client: sold exactly once at vanilla stock position
	# right after TimeHairDye and before BiomeHairDye.
	player.SetTeamForTest(3)
	var stock := _stock(world)
	var count := 0
	for id in stock:
		if str(id) == "TeamHairDye":
			count += 1
	assert_int(count).override_failure_message("TeamHairDye should appear once").is_equal(1)
	var team_idx := stock.find("TeamHairDye")
	var time_idx := stock.find("TimeHairDye")
	assert_int(time_idx).override_failure_message("Expected TimeHairDye in default stock").is_greater(0)
	assert_int(team_idx).override_failure_message(
		"TeamHairDye must follow TimeHairDye").is_equal(time_idx + 1)
	assert_bool(stock.find("BiomeHairDye") == -1 or team_idx < stock.find("BiomeHairDye")).is_true()

	# Every valid team 1..5 enables the source.
	for team in range(1, 6):
		player.SetTeamForTest(team)
		assert_bool("TeamHairDye" in _stock(world)).override_failure_message(
			"Team %d should enable TeamHairDye" % team).is_true()
	assert_int(int(player.GetTeamForTest())).is_equal(5)
	player.SetTeamForTest(99)
	assert_int(int(player.GetTeamForTest())).override_failure_message(
		"Player.Team must clamp to 0..5").is_equal(5)

	# Item itself is registered and grantable in the real inventory.
	player.ClearMainInventory()
	player.GiveItem("TeamHairDye", 1)
	assert_int(int(player.CountInventoryItem("TeamHairDye"))).is_equal(1)

	network.SetForceClientModeForTest(false)
	player.SetTeamForTest(0)
	await Helper.dispose_world(self, world)
