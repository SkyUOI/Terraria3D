extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _first_geometry(node: Node) -> GeometryInstance3D:
	if node is GeometryInstance3D:
		return node
	for child in node.get_children():
		var found := _first_geometry(child)
		if found != null:
			return found
	return null

func _sharkron_transparency(shark: Node) -> float:
	var model = shark.get_node_or_null("Enemy3dModel")
	var geom: GeometryInstance3D = _first_geometry(model) if model != null else null
	if geom != null:
		return float(geom.transparency)
	var quad = shark.get_node_or_null("Hd2dSprite/Hd2dQuad")
	if quad is GeometryInstance3D:
		return float((quad as GeometryInstance3D).transparency)
	return -1.0

func test_sharkron_ai071_emerge_wobble_launch_fade_and_crash() -> void:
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
	await get_tree().process_frame
	await get_tree().process_frame
	var ground_pos: Vector3 = player.global_position
	var arena: Vector3 = ground_pos + Vector3(0.0, 20.0, 0.0)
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
	assert_bool(ResourceLoader.exists("res://resources/sounds/NPC_Killed_19.wav")).override_failure_message(
		"missing vanilla NPC_Killed_19.wav for AI_071 launch sound").is_true()
	world.SpawnManager.MaxSpawns = 200

	# Sharkron 372: stats, invisible while rising, 90-tick launch at 16 px/tick, flight fade.
	world.SpawnManager.SpawnMinion("Sharkron", arena)
	await get_tree().process_frame
	await get_tree().process_frame
	var shark: Node = _find_enemy("Sharkron")
	assert_object(shark).override_failure_message("Failed to spawn Sharkron").is_not_null()
	if shark == null:
		await Helper.dispose_world(self, world)
		return
	shark.set_physics_process(false)
	assert_bool(bool(shark.IsSharkron)).is_true()
	assert_bool(bool(shark.IsFlying)).is_true()
	assert_int(int(shark.collision_mask)).is_equal(0)
	assert_int(int(shark.Health.MaxHealth)).is_equal(100)
	assert_int(int(shark.Health.Defense)).is_equal(100)
	assert_int(int(shark.ContactDamage)).is_equal(100)
	var sprite = shark.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_372")
		assert_int(int(sprite.TotalFrames)).is_equal(4)
	var model = shark.get_node_or_null("Enemy3dModel")
	var geom: GeometryInstance3D = _first_geometry(model) if model != null else null
	var transparency := _sharkron_transparency(shark)
	assert_float(transparency).override_failure_message(
		"Sharkron should expose 3D model or Hd2dQuad transparency").is_greater_equal(0.0)
	if geom != null:
		assert_float(float(geom.transparency)).override_failure_message(
			"NPC alpha 255 should render fully transparent (transparency=1)").is_equal_approx(1.0, 0.01)
	shark.ResetSharkronStateForTest()
	shark.SetSharkronVelocityForTest(Vector3.ZERO)
	player.global_position = arena + Vector3(6.0, -0.85, 0.0)
	shark.AdvanceSharkronForTest(1)
	assert_float(float(shark.SharkronAlpha)).is_equal_approx(255.0, 0.01)
	assert_float(float(shark.SharkronVisualOpacity)).is_equal_approx(0.0, 0.01)
	assert_int(int(shark.SharkronLaunchSoundCount)).is_equal(0)
	assert_bool(bool(shark.DamageImmune)).override_failure_message(
		"Sharkron rising ai[0]==0 must set dontTakeDamage").is_true()
	var shark_hp: int = int(shark.Health.CurrentHealth)
	shark.TakeDamage(10, Vector3.ZERO, 0.0, 0)
	assert_int(int(shark.Health.CurrentHealth)).override_failure_message(
		"Rising Sharkron must ignore damage").is_equal(shark_hp)
	shark.SetSharkronStateForTest(0.0, 89.0, 0.0, 0.0, 255.0, 1.0)
	shark.AdvanceSharkronForTest(1)
	assert_bool(bool(shark.SharkronLaunched)).override_failure_message(
		"372 should launch after 90 rise ticks").is_true()
	assert_int(int(shark.SharkronLaunchSoundCount)).override_failure_message(
		"AI_071 launch must play NPC_Killed_19 exactly once").is_equal(1)
	assert_bool(bool(shark.DamageImmune)).override_failure_message(
		"Launch tick still keeps dontTakeDamage from rise").is_true()
	var v: Vector3 = shark.SharkronVelocityPx
	assert_float(v.x).override_failure_message(
		"Launch velocity should point at player at 16 px/tick, got %s" % str(v)).is_equal_approx(16.0, 0.01)
	assert_float(absf(v.y)).is_less(0.01)
	assert_float(absf(v.z)).is_less(0.01)
	assert_float(float(shark.SharkronAlpha)).is_equal_approx(255.0, 0.01)
	shark.AdvanceSharkronForTest(1)
	assert_float(float(shark.SharkronAlpha)).is_equal_approx(195.0, 0.01)
	assert_bool(bool(shark.DamageImmune)).override_failure_message(
		"First flight tick ai[1]>=1 clears dontTakeDamage").is_false()
	assert_float(float(shark.SharkronVisualOpacity)).is_equal_approx(60.0 / 255.0, 0.01)
	assert_float(_sharkron_transparency(shark)).is_equal_approx(195.0 / 255.0, 0.01)
	shark.AdvanceSharkronForTest(4)
	assert_float(float(shark.SharkronAlpha)).is_equal_approx(0.0, 0.01)
	assert_float(float(shark.SharkronVisualOpacity)).is_equal_approx(1.0, 0.01)
	assert_float(_sharkron_transparency(shark)).is_equal_approx(0.0, 0.01)
	# Flight rotation = atan2(-vy, vx); (0,16) -> -PI/2 mapped to model -Z roll.
	shark.SetSharkronVelocityForTest(Vector3(0.0, 16.0, 0.0))
	shark.AdvanceSharkronForTest(1)
	assert_float(float(shark.SharkronRotationRadians)).is_equal_approx(-PI / 2.0, 0.01)
	assert_object(model).override_failure_message(
		"Sharkron missing 3D model for AI_071 rotation").is_not_null()
	if model != null:
		assert_float(model.rotation.z).override_failure_message(
			"Sharkron model roll should mirror -RotationRadians").is_equal_approx(PI / 2.0, 0.01)

	# Sharkron2 373: defaults ai[2]=150 wobble width, ai[3]=-1.5 upward velocity in Godot Y-up.
	var arena2: Vector3 = arena + Vector3(0.0, 4.0, 0.0)
	world.SpawnManager.SpawnMinion("Sharkron2", arena2)
	await get_tree().process_frame
	await get_tree().process_frame
	var shark2: Node = _find_enemy("Sharkron2")
	assert_object(shark2).override_failure_message("Failed to spawn Sharkron2").is_not_null()
	if shark2 != null:
		shark2.set_physics_process(false)
		assert_int(int(shark2.Health.MaxHealth)).is_equal(100)
		assert_int(int(shark2.ContactDamage)).is_equal(120)
		var sprite2 = shark2.get_node_or_null("Hd2dSprite")
		if sprite2 != null:
			assert_str(str(sprite2.SpriteName)).is_equal("NPC_373")
			assert_int(int(sprite2.TotalFrames)).is_equal(4)
		shark2.ResetSharkronStateForTest()
		shark2.SetSharkronVelocityForTest(Vector3.ZERO)
		var pos_before: Vector3 = shark2.global_position
		player.global_position = arena2 + Vector3(6.0, -0.85, 0.0)
		shark2.AdvanceSharkronForTest(1)
		assert_float(float(shark2.SharkronVelocityPx.y)).override_failure_message(
			"373 should rise at +1.5 px/tick in Godot Y-up (vanilla ai[3]=-1.5)").is_equal_approx(1.5, 0.001)
		assert_float(shark2.global_position.x).is_greater(pos_before.x + 0.02)
		assert_float(float(shark2.SharkronAlpha)).override_failure_message(
			"373 alpha fades -6 on first rise tick").is_equal_approx(249.0, 0.01)
		assert_float(float(shark2.SharkronVisualOpacity)).is_equal_approx(6.0 / 255.0, 0.01)
		shark2.AdvanceSharkronForTest(42)
		assert_float(float(shark2.SharkronAlpha)).is_equal_approx(0.0, 0.01)
		shark2.SetSharkronStateForTest(0.0, 89.0, 150.0, -1.5, 0.0, 1.0)
		var dir_to_player: Vector3 = (player.global_position + Vector3.UP * 0.85 - shark2.global_position).normalized()
		shark2.AdvanceSharkronForTest(1)
		assert_bool(bool(shark2.SharkronLaunched)).is_true()
		assert_int(int(shark2.SharkronLaunchSoundCount)).is_equal(1)
		var v2: Vector3 = shark2.SharkronVelocityPx
		assert_float(v2.length()).override_failure_message(
			"373 launch speed should be 16 px/tick, got %f" % v2.length()).is_equal_approx(16.0, 0.02)
		assert_float(v2.normalized().dot(dir_to_player)).override_failure_message(
			"373 launch should aim toward player center, velocity=%s dir=%s" % [str(v2), str(dir_to_player)]
			).is_greater(0.95)
		shark2.queue_free()
		await get_tree().process_frame

	# Crash into solid: placed inside terrain, launched state crashes and removes silently.
	world.SpawnManager.SpawnMinion("Sharkron", ground_pos + Vector3(0.0, -0.8, 0.0))
	await get_tree().process_frame
	await get_tree().process_frame
	var crash_shark: Node = null
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "Sharkron" and node != shark:
			crash_shark = node
			break
	assert_object(crash_shark).override_failure_message("Failed to spawn crash-test Sharkron").is_not_null()
	if crash_shark != null:
		crash_shark.set_physics_process(false)
		crash_shark.ResetSharkronStateForTest()
		crash_shark.SetSharkronStateForTest(1.0, 1.0, 0.0, 0.0, 50.0, 1.0)
		crash_shark.SetSharkronVelocityForTest(Vector3(0.0, 0.0, -16.0))
		crash_shark.AdvanceSharkronForTest(1)
		assert_bool(bool(crash_shark.SharkronCrashDeath)).override_failure_message(
			"AI_071 flight inside solid should crash and die").is_true()
		assert_float(float(crash_shark.SharkronAlpha)).is_equal_approx(90.0, 0.01)
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(not is_instance_valid(crash_shark) or crash_shark.is_queued_for_deletion()).override_failure_message(
			"Crashed Sharkron should leave the scene silently").is_true()

	await Helper.dispose_world(self, world)
