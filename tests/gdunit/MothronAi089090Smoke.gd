extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_combat() -> void:
	for group in ["mothron_enemy", "mothron_young", "mothron_dust", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _find_mothron_young(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("mothron_young"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func test_mothron_egg_and_baby_ai089_ai090_runtime() -> void:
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.WorldEvents.HardmodeOverrideForTest = 1
	world.WorldEvents.EclipseNaturalRollOverrideForTest = -1.0
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	var events = world.WorldEvents
	assert_bool(bool(events.StartEclipse())).is_true()
	var base: Vector3 = player.global_position

	# AI_089 runtime: egg ticks fixed 60Hz, records rotation and hatch timer,
	# and transforms into Baby Mothron 479 near its threshold.
	var egg = events.SpawnMothronEnemyForTest(478, base + Vector3(0.0, 0.2, 2.0))
	assert_object(egg).override_failure_message("Failed to spawn MothronEgg").is_not_null()
	if egg == null:
		await Helper.dispose_world(self, world)
		return
	for _i in range(6):
		await get_tree().physics_frame
	assert_float(float(egg.HatchTimerTicks)).override_failure_message(
		"AI_089 should advance hatch timer each fixed tick").is_greater(0.0)
	assert_float(absf(float(egg.EggRotationRadians))).is_greater_equal(0.0)
	egg.SetHatchTimerForTest(899.0)
	var baby: Node = null
	for _i in range(20):
		await get_tree().physics_frame
		baby = _find_mothron_young("MothronSpawn")
		if baby != null:
			break
	assert_object(baby).override_failure_message(
		"AI_089 egg should hatch into Baby Mothron 479").is_not_null()
	if baby != null:
		assert_int(int(baby.NpcId)).is_equal(479)
		assert_int(int(baby.Health.MaxHealth)).is_equal(700)
		assert_bool(bool(baby.IsFlying)).is_true()
		# AI_090 state fields are initialized by runtime and stay finite.
		var px_v: Vector3 = baby.SpawnAi090VelocityPx
		assert_bool(is_finite(px_v.x) and is_finite(px_v.y) and is_finite(px_v.z)).is_true()
		# Force state 2 (Charge) with ai[1]=9 so one/two physics frames cross >10
		# into state 21 ChargeDash with velocity magnitude 9 px/tick.
		baby.ForceMothronAttackForTest("Charge")
		assert_str(str(baby.StateName)).is_equal("Charge")
		for _i in range(8):
			await get_tree().physics_frame
		assert_str(str(baby.StateName)).override_failure_message(
			"AI_090 state 2 should transition to state 2.1 ChargeDash").is_equal("ChargeDash")
		assert_int(int(baby.SwoopDashCount)).is_greater_equal(1)
		assert_float(baby.velocity.length()).is_greater(6.0)
		var expected_px = (baby.velocity / (0.03125 * 60.0)).length()
		assert_float(baby.SpawnAi090VelocityPx.length()).is_equal_approx(expected_px, 0.15)
		baby.queue_free()
	await _clear_combat()

	# AI_090 without eclipse: baby floats upward (Godot +Y) and enters escape
	# despawn path instead of diving downward.
	events.StopEclipse()
	assert_bool(bool(events.IsSolarEclipse)).is_false()
	var escape_baby = events.SpawnMothronEnemyForTest(479,
		base + Vector3(-1.5, 4.0, 3.0))
	assert_object(escape_baby).override_failure_message(
		"Failed to spawn escaping Baby Mothron").is_not_null()
	if escape_baby != null:
		for _i in range(5):
			await get_tree().physics_frame
		assert_bool(bool(escape_baby.IsEscaping)).override_failure_message(
			"AI_090 should escape when Solar Eclipse ends").is_true()
		assert_float(escape_baby.velocity.y).override_failure_message(
			"AI_090 escape must move upward (Godot +Y) per vanilla screen velocity.Y -= .2").is_greater(0.0)
		assert_float(float(escape_baby.SpawnAi090VelocityPx.y)).is_greater(0.0)
		escape_baby.queue_free()

	await _clear_combat()
	await Helper.dispose_world(self, world)
