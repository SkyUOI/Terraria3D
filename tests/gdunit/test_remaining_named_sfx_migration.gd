extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-REMAINING-NEGATIVE-DB-MIGRATION:
# CoinPortalProjectile's payout cue now resolves Coin_0 through legacy type38
# (random Coin_0..4, volume 1, pitch jitter 0.08) at the portal instead of the
# old fixed -8 dB named Play call.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player floor.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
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
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.SetSoundVolumeForTest(1.0)
	sm.SetAmbientVolumeForTest(1.0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, sm]

func test_coin_portal_payout_uses_legacy_coin_cue() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var portal = load("res://src/items/CoinPortalProjectile.cs").new()
	world.add_child(portal)
	portal.global_position = player.global_position + Vector3(20.0, 5.0, 20.0)
	var before := int(sm.SpatialPlayedCount)
	# CoinPortalProjectile emits every 0.6s; wait one interval.
	await get_tree().create_timer(0.85).timeout
	assert_int(int(sm.SpatialPlayedCount)).is_greater_equal(before + 1)
	assert_bool(str(sm.LastSpatialSound).begins_with("Coin_")).override_failure_message(
		"CoinPortal payout should use legacy Coin_0..4, got " + str(sm.LastSpatialSound)).is_true()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastSpatialVolumeDb)).is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.08, 0.0001)
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(portal.global_position))).is_true()
	if is_instance_valid(portal):
		portal.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
