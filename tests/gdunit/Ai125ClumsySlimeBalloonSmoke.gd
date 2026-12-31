extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_enemies() -> void:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func test_ai125_clumsy_balloon_slime_targeting_wind_cap_and_town_slime_transform() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.set_physics_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetWindForTest(0.0, 0.0)
	await _clear_enemies()

	var spawn_pos: Vector3 = player.global_position + Vector3(0.0, 8.0, 0.0)
	var mimic = world.SpawnManager.SpawnMinionEntity("BoundTownSlimePurple", spawn_pos)
	assert_object(mimic).override_failure_message(
		"Clumsy Balloon Slime 686 should spawn via SpawnMinionEntity").is_not_null()
	if mimic == null:
		await Helper.dispose_world(self, world)
		return
	mimic.set_physics_process(false)
	await get_tree().process_frame
	assert_bool(bool(mimic.IsAi125ClumsySlimeBalloon)).is_true()
	assert_bool(bool(mimic.IsFlying)).is_true()
	assert_int(int(mimic.Health.MaxHealth)).is_equal(1)
	assert_int(int(mimic.Health.Defense)).is_equal(0)
	assert_int(int(mimic.ContactDamage)).is_equal(0)
	assert_str(str(mimic.TypeId)).is_equal("BoundTownSlimePurple")
	var sprite = mimic.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_686")
		assert_int(int(sprite.TotalFrames)).is_equal(1)
	assert_object(mimic.get_node_or_null("Enemy3dModel")).is_not_null()
	assert_int(int(mimic.Ai125Direction)).is_equal(1)
	assert_float(float(mimic.Ai125LocalAi0)).is_equal_approx(0.0, 0.001)

	# First tick: TargetClosest picks the player (left -> direction -1), horizontal
	# acceleration adds -0.04, clear no-obstacle column adds +0.05 down.
	var near_pos: Vector3 = player.global_position + Vector3.UP * 0.85 + Vector3.RIGHT * 2.0
	mimic.PlaceAi125ForTest(near_pos, 1, 0.0, 0.0, true)
	mimic.AdvanceAi125ForTest(1)
	assert_float(float(mimic.Ai125LocalAi0)).is_equal_approx(1.0, 0.001)
	assert_int(int(mimic.Ai125Direction)).is_equal(-1)
	assert_int(int(mimic.Ai125SpriteDirection)).is_equal(-1)
	assert_float(float(mimic.Ai125Rotation)).is_equal_approx(0.0, 0.001)
	# 64 px from player center (<400) with clear LOS: vertical approach nudges
	# -9.01? No: Clumsy Balloon Slime uses -0.035 (not Statue Mimic jump).
	assert_float(float(mimic.Ai125VelocityXPx)).is_equal_approx(-0.04, 0.0001)
	assert_float(float(mimic.Ai125VelocityYPx)).is_equal_approx(-0.035, 0.0001)
	assert_float(mimic.global_position.x).is_less(near_pos.x)
	assert_float(mimic.global_position.y).is_greater(near_pos.y)

	# Wind speed cap: WorldEvents clamps target to 0.8 => cap = 3 + 0.8*2 = 4.6;
	# -4.58 -> -4.62 clamps to -4.6.
	world.WorldEvents.SetWindForTest(0.0, 0.8)
	var wind_pos: Vector3 = player.global_position + Vector3(20.0, 6.0, 0.0)
	mimic.PlaceAi125ForTest(wind_pos, -1, -4.58, 0.0, false)
	mimic.AdvanceAi125ForTest(1)
	assert_float(float(mimic.Ai125VelocityXPx)).is_equal_approx(-4.6, 0.0001)
	assert_int(int(mimic.Ai125SpriteDirection)).is_equal(-1)
	assert_float(float(mimic.Ai125Rotation)).is_equal_approx(-4.58 * 0.05, 0.0001)
	world.WorldEvents.SetWindForTest(0.0, 0.0)

	# Pop via lethal damage uses the same NPC 686 death path: NPCDeath63 sound,
	# 1 HP pop, and Transform(680) into TownSlimePurple at Bottom+48px.
	mimic.PlaceAi125ForTest(player.global_position + Vector3(0.0, 6.0, 0.0),
		1, 0.0, 0.0, false)
	mimic.TakeDamage(1, Vector3.ZERO, 0.0, 0)
	assert_int(int(mimic.Ai125PopCount)).is_equal(1)
	assert_int(int(mimic.Ai125PopSoundCount)).is_equal(1)
	assert_int(int(mimic.Ai125TransformCount)).is_equal(1)
	assert_int(int(mimic.Ai125TransformSpawnCount)).is_equal(1)
	await get_tree().process_frame
	var town_slime = null
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == "TownSlimePurple":
			town_slime = npc
			break
	assert_object(town_slime).override_failure_message(
		"NPC 686 death must transform into TownSlimePurple 680").is_not_null()
	if town_slime != null:
		assert_str(str(town_slime.NpcId)).is_equal("TownSlimePurple")
		assert_int(int(town_slime.Health.MaxHealth)).is_equal(250)
		var town_sprite = town_slime.get_node_or_null("Hd2dSprite")
		assert_object(town_sprite).is_not_null()
		if town_sprite != null:
			assert_str(str(town_sprite.SpriteName)).is_equal("NPC_680")
		town_slime.queue_free()
	await _clear_enemies()
	await Helper.dispose_world(self, world)
