extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _fill_box(tool, from: Vector3i, to: Vector3i, value: int) -> void:
	for x in range(from.x, to.x + 1):
		for y in range(from.y, to.y + 1):
			for z in range(from.z, to.z + 1):
				tool.set_voxel(Vector3i(x, y, z), value)

func _clear_entities() -> void:
	for group in ["lunar_enemy", "enemy", "dropped_item", "boss_projectile",
			"stardust_mark"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _settle_voxels() -> void:
	for _f in range(10):
		await get_tree().process_frame
		await get_tree().physics_frame
	await get_tree().create_timer(0.15).timeout

func _crawl_segments(head: Node) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and bool(node.IsLunarAi006CrawltipedeSegment):
			out.append(node)
	out.sort_custom(func(a, b):
		var ia := int(a.LunarAi006CrawltipedeSegmentIndex)
		var ib := int(b.LunarAi006CrawltipedeSegmentIndex)
		return ia < ib)
	return out

func test_crawltipede_412_413_414_chain_and_tail_damage() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message(
		"Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.set_physics_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	await _clear_entities()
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

	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var arena_world: Vector3 = player.global_position + Vector3(0.0, 20.0, 0.0)
	player.global_position = arena_world
	for _f in range(8):
		await get_tree().process_frame
		await get_tree().physics_frame
	var local_anchor: Vector3 = terrain.to_local(arena_world)
	var cx := floori(local_anchor.x)
	var cz := floori(local_anchor.z)
	var fy := floori(local_anchor.y)
	var stone: int = world.GetBlockModel("Stone")
	_fill_box(tool, Vector3i(cx - 14, fy - 1, cz - 14),
		Vector3i(cx + 14, fy, cz + 14), stone)
	_fill_box(tool, Vector3i(cx - 14, fy + 1, cz - 14),
		Vector3i(cx + 14, fy + 20, cz + 14), 0)
	await _settle_voxels()
	var floor_center: Vector3 = terrain.to_global(
		Vector3(cx + 0.5, fy + 1.0, cz + 0.5))
	player.global_position = floor_center + Vector3(3.0, 0.9, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(ResourceLoader.exists(
		"res://resources/images/NPC_412.png")).is_true()
	assert_bool(ResourceLoader.exists(
		"res://resources/images/NPC_413.png")).is_true()
	assert_bool(ResourceLoader.exists(
		"res://resources/images/NPC_414.png")).is_true()
	assert_bool(ResourceLoader.exists(
		"res://src/entities/enemies/models/SolarCrawltipedeHead.scn")).is_true()
	assert_bool(ResourceLoader.exists(
		"res://src/entities/enemies/models/SolarCrawltipedeBody.scn")).is_true()
	assert_bool(ResourceLoader.exists(
		"res://src/entities/enemies/models/SolarCrawltipedeTail.scn")).is_true()

	# --- Spawn head 412; verify stats/model/legacy hidden trail ---
	var head = world.SpawnManager.SpawnLunarEnemy(
		"SolarCrawltipede", floor_center + Vector3(-4.0, 3.0, 0.0),
		"SolarPillar")
	assert_object(head).override_failure_message(
		"Failed to spawn SolarCrawltipede 412").is_not_null()
	if head == null:
		await Helper.dispose_world(self, world)
		return
	head.set_physics_process(false)
	head.global_position = Vector3(floor_center.x - 4.0,
		floor_center.y + 3.0, floor_center.z)
	head.velocity = Vector3.ZERO
	assert_bool(bool(head.IsLunarAi006Crawltipede)).is_true()
	assert_bool(bool(head.IsFlying)).is_true()
	assert_bool(bool(head.DamageImmune)).is_true()
	assert_int(int(head.Health.MaxHealth)).is_equal(10000)
	assert_int(int(head.Health.Defense)).is_equal(1000)
	assert_int(int(head.ContactDamage)).is_equal(120)
	assert_float(float(head.Health.KnockbackResistance)).is_equal_approx(1.0, 0.001)
	var sprite = head.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_412")
		assert_int(int(sprite.TotalFrames)).is_equal(1)
	assert_object(head.get_node_or_null("Enemy3dModel")).is_not_null()
	var trail0 = head.get_node_or_null("Trail_0")
	var trail6 = head.get_node_or_null("Trail_6")
	assert_object(trail0).is_not_null()
	assert_object(trail6).is_not_null()
	if trail0 != null:
		assert_bool(bool(trail0.visible)).is_false()

	# --- First AI tick spawns 29 bodies + 1 tail (30 segments) ---
	head.ResetLunarAi006CrawltipedeStateForTest()
	head.SetLunarAi006CrawltipedeHeadStateWithHeadingForTest(
		Vector3.ZERO, 0.0, Vector3.RIGHT)
	head.AdvanceLunarAi006CrawltipedeForTest(1)
	assert_bool(bool(head.LunarAi006CrawltipedeChainSpawned)).is_true()
	assert_int(int(head.LunarAi006CrawltipedeSegmentCountSpawned)).is_equal(30)
	assert_int(int(head.LunarAi006CrawltipedeBodyCountSpawned)).is_equal(29)
	var tail = head.LunarAi006CrawltipedeTail
	assert_object(tail).is_not_null()
	var segments := _crawl_segments(head)
	assert_int(segments.size()).is_equal(30)
	for seg in segments:
		seg.set_physics_process(false)
	if tail != null:
		assert_bool(bool(tail.IsLunarAi006CrawltipedeSegment)).is_true()
		assert_bool(bool(tail.IsLunarAi006CrawltipedeTail)).is_true()
		assert_int(int(tail.LunarAi006CrawltipedeSegmentIndex)).is_equal(29)
		assert_str(str(tail.TypeId)).is_equal("SolarCrawltipedeTail")
		assert_int(int(tail.Health.MaxHealth)).is_equal(10000)
		assert_int(int(tail.Health.Defense)).is_equal(0)
		assert_int(int(tail.ContactDamage)).is_equal(50)
		assert_bool(bool(tail.DamageImmune)).is_false()
		assert_float(float(tail.DamageTakenMultiplier)).is_equal_approx(10.0, 0.001)
		var tail_sprite = tail.get_node_or_null("Hd2dSprite")
		if tail_sprite != null:
			assert_str(str(tail_sprite.SpriteName)).is_equal("NPC_414")
	assert_bool(segments[0].LunarAi006CrawltipedeHead == head).is_true()
	assert_str(str(segments[0].TypeId)).is_equal("SolarCrawltipedeBody")
	assert_int(int(segments[0].Health.Defense)).is_equal(1000)
	assert_int(int(segments[0].ContactDamage)).is_equal(80)
	assert_bool(bool(segments[0].DamageImmune)).is_true()
	var body_sprite = segments[0].get_node_or_null("Hd2dSprite")
	if body_sprite != null:
		assert_str(str(body_sprite.SpriteName)).is_equal("NPC_413")

	# Follower spacing: each segment is 26 px = 0.8125 world from its parent.
	var parent_pos: Vector3 = head.global_position
	for seg in segments:
		var dist: float = seg.global_position.distance_to(parent_pos)
		assert_float(dist).override_failure_message(
			"segment %d link distance" % int(seg.LunarAi006CrawltipedeSegmentIndex)
			).is_equal_approx(0.8125, 0.09)
		assert_bool(is_finite(float(seg.LunarAi006CrawltipedeSegmentRotationRadians))).is_true()
		parent_pos = seg.global_position

	# Head floor scan/steering: player on arena floor -> floor found, 10/.3,
	# hover target active (floor top is within 800 px below player top).
	assert_bool(bool(head.LunarAi006CrawltipedeFloorFound)).override_failure_message(
		"412 floor scan should find arena floor below player").is_true()
	assert_float(float(head.LunarAi006CrawltipedeActiveMaxSpeedPx)).is_equal_approx(10.0, 0.001)
	assert_float(float(head.LunarAi006CrawltipedeActiveAccelPx)).is_equal_approx(0.3, 0.001)

	# --- Body/head immunity; tail 10x shared damage ---
	segments[0].TakeDamage(5000, Vector3.RIGHT, 4.0, 0)
	assert_int(int(segments[0].Health.CurrentHealth)).is_equal(10000)
	assert_int(int(head.Health.CurrentHealth)).is_equal(10000)
	head.TakeDamage(5000, Vector3.RIGHT, 4.0, 0)
	assert_int(int(head.Health.CurrentHealth)).is_equal(10000)
	assert_int(int(tail.Health.CurrentHealth)).is_equal(10000)
	# 100 damage -> math max(1, 100*10) at defense 0 = 1000 shared life.
	tail.TakeDamage(100, Vector3.RIGHT, 4.0, 0)
	assert_int(int(tail.Health.CurrentHealth)).is_equal(9000)
	assert_int(int(head.Health.CurrentHealth)).is_equal(9000)
	assert_int(int(head.LunarAi006CrawltipedeDamagePropagated)).is_equal(1000)
	for seg in segments:
		assert_int(int(seg.Health.CurrentHealth)).is_equal(9000)

	# Tail localAI[2]/[3]: justHit charges 3 and starts +128; decrement 16/tick.
	tail.AdvanceLunarAi006CrawltipedeTailForTest(1)
	assert_float(float(tail.LunarAi006CrawltipedeTailLocalAi2)).is_equal_approx(128.0, 0.001)
	assert_float(float(tail.LunarAi006CrawltipedeTailLocalAi3)).is_equal_approx(2.0, 0.001)
	tail.AdvanceLunarAi006CrawltipedeTailForTest(8)
	assert_float(float(tail.LunarAi006CrawltipedeTailLocalAi2)).is_equal_approx(-128.0, 0.001)
	tail.AdvanceLunarAi006CrawltipedeTailForTest(8)
	assert_float(float(tail.LunarAi006CrawltipedeTailLocalAi2)).is_equal_approx(0.0, 0.001)
	tail.AdvanceLunarAi006CrawltipedeTailForTest(1)
	assert_float(float(tail.LunarAi006CrawltipedeTailLocalAi2)).is_equal_approx(128.0, 0.001)
	assert_float(float(tail.LunarAi006CrawltipedeTailLocalAi3)).is_equal_approx(1.0, 0.001)

	# --- Lethal tail hit kills shared head and cleans all 30 segments ---
	await _clear_entities()
	var head2 = world.SpawnManager.SpawnLunarEnemy(
		"SolarCrawltipede", floor_center + Vector3(-4.0, 3.0, 0.0),
		"SolarPillar")
	assert_object(head2).is_not_null()
	if head2 != null:
		head2.set_physics_process(false)
		head2.global_position = Vector3(floor_center.x - 4.0,
			floor_center.y + 3.0, floor_center.z)
		head2.ResetLunarAi006CrawltipedeStateForTest()
		head2.AdvanceLunarAi006CrawltipedeForTest(1)
		var tail2 = head2.LunarAi006CrawltipedeTail
		assert_object(tail2).is_not_null()
		var head2_id = head2.get_instance_id()
		if tail2 != null:
			tail2.TakeDamage(999999, Vector3.RIGHT, 0.0, 0)
		assert_bool(bool(head2.IsDead)).is_true()
		await get_tree().process_frame
		await get_tree().physics_frame
		var remaining := 0
		for node in get_tree().get_nodes_in_group("lunar_enemy"):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				if node.get_instance_id() == head2_id or bool(node.IsLunarAi006CrawltipedeSegment):
					remaining += 1
		assert_int(remaining).override_failure_message(
			"Lethal tail hit should remove head and all 30 segments").is_equal(0)

	# --- Chain break kills head ---
	await _clear_entities()
	var head3 = world.SpawnManager.SpawnLunarEnemy(
		"SolarCrawltipede", floor_center + Vector3(-4.0, 3.0, 0.0),
		"SolarPillar")
	assert_object(head3).is_not_null()
	if head3 != null:
		head3.set_physics_process(false)
		head3.ResetLunarAi006CrawltipedeStateForTest()
		head3.AdvanceLunarAi006CrawltipedeForTest(1)
		var segs3 := _crawl_segments(head3)
		assert_int(segs3.size()).is_equal(30)
		segs3[0].queue_free()
		await get_tree().process_frame
		head3.AdvanceLunarAi006CrawltipedeForTest(1)
		assert_bool(bool(head3.IsDead)).is_true()
		await get_tree().process_frame
		await get_tree().physics_frame
		var left3 := 0
		for node in get_tree().get_nodes_in_group("lunar_enemy"):
			if is_instance_valid(node) and not node.is_queued_for_deletion() \
					and bool(node.IsLunarAi006CrawltipedeSegment):
				left3 += 1
		assert_int(left3).is_equal(0)

	# --- Real _PhysicsProcess spawns and animates chain ---
	await _clear_entities()
	player.global_position = floor_center + Vector3(3.0, 0.9, 0.0)
	var real_head = world.SpawnManager.SpawnLunarEnemy(
		"SolarCrawltipede", floor_center + Vector3(-4.0, 3.0, 0.0),
		"SolarPillar")
	assert_object(real_head).is_not_null()
	if real_head != null:
		await get_tree().physics_frame
		await get_tree().physics_frame
		for _i in range(8):
			await get_tree().physics_frame
		assert_bool(bool(real_head.LunarAi006CrawltipedeChainSpawned)).is_true()
		assert_int(int(real_head.LunarAi006CrawltipedeSegmentCountSpawned)).is_equal(30)
		assert_float(real_head.LunarAi006CrawltipedeVelocityPx.length()).is_greater(0.01)
		var real_segs := _crawl_segments(real_head)
		assert_int(real_segs.size()).is_equal(30)
		var real_parent: Vector3 = real_head.global_position
		for seg in real_segs:
			assert_float(seg.global_position.distance_to(real_parent)).is_equal_approx(0.8125, 0.12)
			real_parent = seg.global_position
		real_head.set_physics_process(false)

	await _clear_entities()
	await Helper.dispose_world(self, world)
