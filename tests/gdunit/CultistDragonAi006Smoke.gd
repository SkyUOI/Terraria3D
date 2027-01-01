extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_boss_stuff() -> void:
	for group in ["boss", "boss_part", "boss_minion", "dropped_item", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func test_ai006_cultist_dragon_head_fade_steering_and_follower_chain() -> void:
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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	await _clear_boss_stuff()

	var boss_pos: Vector3 = player.global_position + Vector3(0.0, 4.0, -6.0)
	var cultist = world.SpawnManager.SpawnBossAt("LunaticCultist", boss_pos)
	assert_object(cultist).override_failure_message("LunaticCultist failed to spawn").is_not_null()
	if cultist == null:
		await Helper.dispose_world(self, world)
		return
	cultist.set_physics_process(false)
	var start_pos: Vector3 = player.global_position + Vector3(4.0, 2.5, -2.0)
	var dragon = world.SpawnManager.SpawnCultistDragon(cultist, start_pos)
	assert_object(dragon).override_failure_message("CultistDragon failed to spawn").is_not_null()
	if dragon == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(int(dragon.SegmentCount)).is_equal(30)
	assert_float(float(dragon.CultistDragonHeadAlpha)).is_equal(255.0)
	# Vanilla AI_006 spawn pattern: index 0=456, 2=455, 27=457, 28=458, 29=459.
	var seg0 = dragon.get_node_or_null("DragonSegment_0")
	var seg2 = dragon.get_node_or_null("DragonSegment_2")
	var seg29 = dragon.get_node_or_null("DragonSegment_29")
	assert_object(seg0).is_not_null()
	assert_object(seg2).is_not_null()
	assert_object(seg29).is_not_null()
	if seg0 != null and seg2 != null and seg29 != null:
		assert_str(str(seg0.SpriteName)).is_equal("NPC_456")
		assert_str(str(seg2.SpriteName)).is_equal("NPC_455")
		assert_str(str(seg29.SpriteName)).is_equal("NPC_459")
		assert_int(int(dragon.CultistDragonTrailingNpcId(0))).is_equal(456)
		assert_int(int(dragon.CultistDragonTrailingNpcId(2))).is_equal(455)
		assert_int(int(dragon.CultistDragonTrailingNpcId(29))).is_equal(459)

	# First AI tick fades alpha 255 -> 213, keeps dontTakeDamage, steers velocity.
	var fade_deadline: int = Engine.get_physics_frames() + 5
	while Engine.get_physics_frames() < fade_deadline and float(dragon.CultistDragonHeadAlpha) >= 255.0:
		await get_tree().physics_frame
	await get_tree().physics_frame
	assert_float(float(dragon.CultistDragonHeadAlpha)).override_failure_message(
		"AI_006 head should fade alpha by 42/tick from 255").is_less(255.0)
	assert_bool(bool(dragon.DamageImmune)).override_failure_message(
		"Head stays immune while alpha > 0").is_true()
	assert_bool(Vector3(dragon.CultistDragonVelocityPx).length() > 0.5).override_failure_message(
		"AI_006 head should steer toward the player").is_true()

	# After alpha reaches 0 the head becomes vulnerable; head moves toward target.
	var alpha_deadline: int = Engine.get_physics_frames() + 20
	while Engine.get_physics_frames() < alpha_deadline and float(dragon.CultistDragonHeadAlpha) > 0.0:
		await get_tree().physics_frame
	await get_tree().physics_frame
	assert_float(float(dragon.CultistDragonHeadAlpha)).is_equal(0.0)
	var immune_deadline: int = Engine.get_physics_frames() + 5
	while Engine.get_physics_frames() < immune_deadline and bool(dragon.DamageImmune):
		await get_tree().physics_frame
	assert_bool(bool(dragon.DamageImmune)).override_failure_message(
		"Head should become damageable once alpha is 0").is_false()
	var drag_pos: Vector3 = dragon.global_position
	assert_float(drag_pos.distance_to(start_pos)).override_failure_message(
		"Dragon head should move under AI_006 steering").is_greater(0.2)

	# Followers snap to 36 px (1.125 world at 0.03125/px) behind their predecessor;
	# first segment fade follows parent-alpha < 85 gate and eventually reaches 0.
	for _i in range(30):
		await get_tree().physics_frame
	var head_pos: Vector3 = dragon.global_position
	var expected_spacing: float = 36.0 * 0.03125
	for i in range(3):
		var current = dragon.get_node_or_null("DragonSegment_%d" % i)
		assert_object(current).is_not_null()
		if current == null:
			continue
		var lead_pos: Vector3 = head_pos if i == 0 else dragon.get_node("DragonSegment_%d" % (i - 1)).global_position
		var dist: float = (current.global_position as Vector3).distance_to(lead_pos)
		assert_float(dist).override_failure_message(
			"Segment %d should hold 36px link spacing, got %.4f" % [i, dist]).is_equal_approx(
			expected_spacing, 0.08)
	var seg_alpha_deadline: int = Engine.get_physics_frames() + 40
	while Engine.get_physics_frames() < seg_alpha_deadline and float(dragon.CultistDragonSegmentAlpha(0)) > 0.0:
		await get_tree().physics_frame
	assert_float(float(dragon.CultistDragonSegmentAlpha(0))).override_failure_message(
		"Follower alpha should fade once parent alpha drops below 85").is_equal(0.0)

	await _clear_boss_stuff()
	world.SetWorldDifficulty("Classic")
	await Helper.dispose_world(self, world)
