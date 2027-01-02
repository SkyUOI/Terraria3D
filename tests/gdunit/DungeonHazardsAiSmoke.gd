extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _free_enemies() -> void:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_spike_ball_ai020_and_blazing_wheel_ai021_runtime() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 200
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await _free_enemies()
	var arena: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)

	world.SpawnManager.SpawnMinion("SpikeBall", arena)
	world.SpawnManager.SpawnMinion("BlazingWheel", arena + Vector3(8.0, 0.0, 0.0))
	var spike: Node = _find_enemy("SpikeBall")
	var wheel: Node = _find_enemy("BlazingWheel")
	if spike != null:
		spike.set_physics_process(false)
	if wheel != null:
		wheel.set_physics_process(false)
	await get_tree().process_frame
	await get_tree().process_frame
	spike = spike if is_instance_valid(spike) else _find_enemy("SpikeBall")
	wheel = wheel if is_instance_valid(wheel) else _find_enemy("BlazingWheel")
	assert_object(spike).override_failure_message("Failed to spawn SpikeBall").is_not_null()
	assert_object(wheel).override_failure_message("Failed to spawn BlazingWheel").is_not_null()
	if spike == null or wheel == null:
		await Helper.dispose_world(self, world)
		return
	spike.set_physics_process(false)
	wheel.set_physics_process(false)

	assert_bool(bool(spike.IsSpikeBall)).is_true()
	assert_bool(bool(spike.IsFlying)).is_true()
	assert_int(int(spike.collision_mask)).is_equal(0)
	assert_int(int(spike.Health.MaxHealth)).is_equal(100)
	assert_int(int(spike.Health.Defense)).is_equal(100)
	assert_int(int(spike.ContactDamage)).is_equal(32)
	var spike_sprite = spike.get_node_or_null("Hd2dSprite")
	assert_object(spike_sprite).is_not_null()
	if spike_sprite != null:
		assert_str(str(spike_sprite.SpriteName)).is_equal("NPC_70")
		assert_int(int(spike_sprite.TotalFrames)).is_equal(1)

	assert_bool(bool(wheel.IsBlazingWheel)).is_true()
	assert_bool(bool(wheel.IsFlying)).is_true()
	assert_int(int(wheel.Health.MaxHealth)).is_equal(100)
	assert_int(int(wheel.Health.Defense)).is_equal(100)
	assert_int(int(wheel.ContactDamage)).is_equal(24)
	var wheel_sprite = wheel.get_node_or_null("Hd2dSprite")
	assert_object(wheel_sprite).is_not_null()
	if wheel_sprite != null:
		assert_str(str(wheel_sprite.SpriteName)).is_equal("NPC_72")
		assert_int(int(wheel_sprite.TotalFrames)).is_equal(4)
	var wheel_light = wheel.get_node_or_null("BlazingWheelLight")
	assert_object(wheel_light).override_failure_message(
		"BlazingWheel must have AI_021 warm light").is_not_null()
	if wheel_light != null:
		assert_bool(wheel_light.light_color.is_equal_approx(Color(0.9, 0.55, 0.2))).override_failure_message(
			"BlazingWheel light RGB mismatch").is_true()

	# SpikeBall test hook: just before launch -> one vertical tick -> launch tick.
	spike.ResetSpikeBallStateForTest(1.0, 1.0, 1.0, 1.0, Vector3(0.0, -6.0, 0.0))
	var launch_tick: int = int(spike.SpikeBallLaunchTick)
	spike.ResetSpikeBallStateForTest(float(launch_tick - 1), 1.0, 1.0, 1.0, Vector3(0.0, -6.0, 0.0))
	var sp0: Vector3 = spike.global_position
	spike.AdvanceSpikeBallForTest(1)
	assert_float(float(spike.SpikeBallAi0)).is_equal_approx(float(launch_tick), 0.001)
	assert_float(spike.SpikeBallVelocityPx.y).is_equal_approx(-6.0, 0.001)
	assert_float(spike.global_position.y).is_less(sp0.y)
	spike.AdvanceSpikeBallForTest(1)
	assert_float(float(spike.SpikeBallAi0)).override_failure_message(
		"Spike Ball should enter loop ai[0]=-1 on launch tick").is_equal_approx(-1.0, 0.001)
	assert_float(float(spike.SpikeBallDirectionY)).is_equal_approx(-1.0, 0.001)
	assert_float(spike.SpikeBallVelocityPx.x).override_failure_message(
		"Spike Ball launch should set velocity.X=6*scale*direction").is_equal_approx(6.0, 0.001)
	assert_float(spike.SpikeBallVelocityPx.y).is_equal_approx(0.0, 0.001)

	# SpikeBall real runtime physics branch: first tick initializes random scale and moves vertically.
	spike.ResetSpikeBallStateForTest(0.0, 1.0, 1.0, 0.0, Vector3.ZERO)
	spike.set_physics_process(true)
	for _i in range(3):
		await get_tree().physics_frame
	spike.set_physics_process(false)
	assert_float(float(spike.SpikeBallAi0)).is_greater(0.0)
	assert_float(float(spike.SpikeBallScale)).is_between(1.0, 2.4)
	assert_float(absf(spike.SpikeBallVelocityPx.y)).is_greater(1.0)

	# BlazingWheel test hook + real runtime branch (in air, constant diagonal 6 px/tick).
	wheel.ResetBlazingWheelStateForTest(1.0, 1.0)
	assert_float(wheel.BlazingWheelVelocityPx.x).is_equal_approx(6.0, 0.001)
	assert_float(wheel.BlazingWheelVelocityPx.y).is_equal_approx(-6.0, 0.001)
	player.global_position = wheel.global_position + Vector3(-4.0, 0.0, 0.0)
	wheel.ResetBlazingWheelStateForTest(1.0, 1.0)
	var w0: Vector3 = wheel.global_position
	wheel.set_physics_process(true)
	for _i in range(10):
		await get_tree().physics_frame
	wheel.set_physics_process(false)
	assert_float(wheel.global_position.x).override_failure_message(
		"Blazing Wheel direction +X should move right").is_greater(w0.x + 0.5)
	assert_float(wheel.global_position.y).override_failure_message(
		"Blazing Wheel directionY=1 Terraria-down should move down in Godot").is_less(w0.y - 0.5)
	assert_float(float(wheel.BlazingWheelRotationRadians)).is_greater(0.5)
	var wheel_model = wheel.get_node_or_null("Enemy3dModel")
	assert_object(wheel_model).override_failure_message(
		"BlazingWheel visual model missing").is_not_null()
	if wheel_model != null:
		assert_float(wheel_model.rotation.z).override_failure_message(
			"BlazingWheel model roll should match -rotation state").is_equal_approx(
				-float(wheel.BlazingWheelRotationRadians), 0.001)

	# SpikeBall AI_020 initial spawn offset +25px screen-down (Godot -Y),
	# followed by the first vertical phase tick.
	spike.global_position = arena
	spike.ResetSpikeBallStateForTest(0.0, 1.0, 1.0, 0.0, Vector3.ZERO)
	var spawn_y: float = spike.global_position.y
	spike.set_physics_process(true)
	await get_tree().physics_frame
	spike.set_physics_process(false)
	assert_float(float(spike.SpikeBallAi0)).is_greater(0.0)
	assert_float(spike.global_position.y).override_failure_message(
		"SpikeBall first tick must apply 25px downward spawn offset plus vertical velocity").is_less(spawn_y - 0.75)

	await _free_enemies()
	await Helper.dispose_world(self, world)
