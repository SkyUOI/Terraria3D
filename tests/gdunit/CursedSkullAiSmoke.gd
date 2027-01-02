extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for NPC-CURSED-SKULL-AI010-FLIGHT (NPC 34, AI_010):
# exact vanilla SetDefaults stats plus custom noGravity/noTileCollide flight wired through
# Enemy._Ready/_PhysicsProcess and deterministic test stepping.

func _find_enemy(world: Node, type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			return node
	return null

func test_cursed_skull_ai010_flight_and_boost() -> void:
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
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

	world.SpawnManager.MaxSpawns = 200
	world.SpawnManager.SpawnMinion("CursedSkull",
		player.global_position + Vector3(6.0, 0.5, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var skull: Node = _find_enemy(world, "CursedSkull")
	assert_object(skull).is_not_null()
	if skull == null:
		await Helper.dispose_world(self, world)
		return
	skull.set_physics_process(false)
	assert_bool(bool(skull.IsCursedSkull)).is_true()
	assert_int(int(skull.Health.MaxHealth)).is_equal(40)
	assert_int(int(skull.Health.Defense)).is_equal(6)
	assert_int(int(skull.ContactDamage)).is_equal(35)

	# Far range (>350 px): first tick accelerates at vanilla 0.3 px/tick.
	# Align player/skull center heights (player center uses +0.8, skull +0.6).
	player.global_position = skull.global_position + Vector3(12.0, -0.2, 0.0)
	skull.ResetCursedSkullStateForTest()
	var start_x: float = float(skull.global_position.x)
	skull.AdvanceCursedSkullForTest(1)
	assert_int(int(skull.CursedSkullTimerTicks)).is_equal(1)
	var velocity: Vector3 = skull.CursedSkullVelocityPxPerTick
	assert_float(float(velocity.x)).override_failure_message(
		"Far-range acceleration should be 0.3 px/tick").is_equal_approx(0.3, 0.0001)
	assert_int(int(skull.CursedSkullSpriteDirection)).is_equal(-1)
	assert_float(float(skull.CursedSkullRotationRadians)).is_equal_approx(0.0, 0.01)
	assert_float(float(skull.global_position.x) - start_x).is_equal_approx(0.3 * 0.03125, 0.0001)

	# Boost window (>600 ticks) with target within 250 px uses speed 4 / accel 0.088.
	player.global_position = skull.global_position + Vector3(4.0, -0.2, 0.0)
	skull.SetCursedSkullTimerForTest(600.0)
	skull.AdvanceCursedSkullForTest(1)
	assert_int(int(skull.CursedSkullTimerTicks)).is_equal(601)
	velocity = skull.CursedSkullVelocityPxPerTick
	assert_float(float(velocity.x)).override_failure_message(
		"Boost acceleration should be 0.088 px/tick").is_equal_approx(0.088, 0.001)
	assert_float(float(skull.CursedSkullOscillator)).is_equal_approx(0.0, 0.0001)

	# ai[1] resets at >650 while that tick still accelerates with boost values.
	skull.SetCursedSkullTimerForTest(650.0)
	skull.AdvanceCursedSkullForTest(1)
	assert_int(int(skull.CursedSkullTimerTicks)).is_equal(0)
	assert_float(float(skull.CursedSkullVelocityPxPerTick.x)).is_equal_approx(0.088, 0.001)

	await Helper.dispose_world(self, world)
