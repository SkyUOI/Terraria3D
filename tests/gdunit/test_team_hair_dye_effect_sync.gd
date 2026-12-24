extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-TEAMHAIRDYE-EFFECT-AND-NETWORK-SYNC:
# Using TeamHairDye consumes one item, stores HairDyeId, and tints hair to
# Main.teamColor[team]; HairDyeRemover restores the profile hair color.
# Appearance payload carries hairDyeId/team so remote avatars render team hair
# and team-colored nameplates.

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

func _use_hair_item(player: CharacterBody3D, item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 2)
	if not player.SelectItemById(item_id):
		return false
	player.UseSelectedItem()
	await get_tree().process_frame
	return true

func test_team_hair_dye_effect_consumes_tints_hair_and_syncs_remote_avatar() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.SetTeamForTest(3)
	var default_hair := str(player.GetHairColorHexForTest())
	assert_str(str(player.GetHairDyeIdForTest())).is_equal("")

	assert_bool(await _use_hair_item(player, "TeamHairDye")).override_failure_message(
		"Could not use TeamHairDye").is_true()
	assert_str(str(player.GetHairDyeIdForTest())).override_failure_message(
		"TeamHairDye should set HairDyeId").is_equal("TeamHairDye")
	assert_int(int(player.CountInventoryItem("TeamHairDye"))).override_failure_message(
		"TeamHairDye should consume one item").is_equal(1)
	assert_str(player.GetEffectiveHairColorForTest().to_html(false)).override_failure_message(
		"Team 3 hair color mismatch").is_equal(str(player.TeamColorHexForTest(3)))

	var payload: String = world.Network.BuildAppearancePayloadForTest(player)
	var avatar = load("res://src/net/RemotePlayerAvatar.cs").new()
	avatar.PeerId = 42
	world.add_child(avatar)
	await get_tree().process_frame
	avatar.ApplyAppearancePayload(payload)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(avatar.GetTeamForTest())).override_failure_message(
		"Remote avatar should receive team from appearance payload").is_equal(3)
	assert_str(str(avatar.GetHairDyeIdForTest())).is_equal("TeamHairDye")
	assert_bool(avatar.GetNameplateColorForTest().is_equal_approx(Color.html(str(player.TeamColorHexForTest(3))))).override_failure_message(
		"Remote nameplate color %s" % str(avatar.GetNameplateColorForTest())).is_true()

	# Changing team updates effective hair color and next synced payload.
	player.SetTeamForTest(2)
	assert_str(player.GetEffectiveHairColorForTest().to_html(false)).is_equal(str(player.TeamColorHexForTest(2)))
	var payload2: String = world.Network.BuildAppearancePayloadForTest(player)
	assert_bool(payload2 != payload).is_true()
	avatar.ApplyAppearancePayload(payload2)
	await get_tree().process_frame
	assert_int(int(avatar.GetTeamForTest())).is_equal(2)
	assert_bool(avatar.GetNameplateColorForTest().is_equal_approx(Color.html(str(player.TeamColorHexForTest(2))))).is_true()

	# HairDyeRemover clears the dye and restores the profile hair color.
	assert_bool(await _use_hair_item(player, "HairDyeRemover")).is_true()
	assert_str(str(player.GetHairDyeIdForTest())).is_equal("")
	assert_str(player.GetEffectiveHairColorForTest().to_html(false)).override_failure_message(
		"Remover should restore profile hair color").is_equal(default_hair)
	var payload3: String = world.Network.BuildAppearancePayloadForTest(player)
	avatar.ApplyAppearancePayload(payload3)
	await get_tree().process_frame
	assert_str(str(avatar.GetHairDyeIdForTest())).is_equal("")
	assert_int(int(avatar.GetTeamForTest())).is_equal(2)

	# Team 0 with TeamHairDye maps to vanilla teamColor[0] white.
	player.SetTeamForTest(0)
	assert_bool(await _use_hair_item(player, "TeamHairDye")).is_true()
	assert_str(player.GetEffectiveHairColorForTest().to_html(false)).is_equal(
		str(player.TeamColorHexForTest(0)))

	avatar.queue_free()
	player.SetTeamForTest(0)
	await Helper.dispose_world(self, world)
