extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_saucer_stuff() -> void:
	for group in ["martian_projectile", "martian_saucer_part", "boss", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _count_sprite(sprite: String) -> int:
	var n := 0
	for node in get_tree().get_nodes_in_group("martian_projectile"):
		if is_instance_valid(node) and str(node.get("SpriteName")) == sprite:
			n += 1
	return n

func test_ai075_martian_saucer_state_core_age_count_and_enraged_deathray() -> void:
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
	world.WorldEvents.SetRain(false)
	await _clear_saucer_stuff()

	var base_pos: Vector3 = player.global_position + Vector3(0.0, 6.0, -8.0)
	var saucer = world.WorldEvents.SpawnMartianSaucerForTest(base_pos)
	assert_object(saucer).override_failure_message("MartianSaucer failed to spawn").is_not_null()
	if saucer == null:
		await Helper.dispose_world(self, world)
		return
	await get_tree().physics_frame
	assert_int(int(saucer.MartianSaucerState)).is_equal(0)
	assert_bool(bool(saucer.DamageImmune)).is_true()

	# Part follow now uses vanilla AI_075 offsets (screen px -> world -Y) and core rotation.
	for part in get_tree().get_nodes_in_group("martian_saucer_part"):
		if not is_instance_valid(part):
			continue
		var off: Vector3 = part.global_position - saucer.global_position
		if str(part.TypeId) == "MartianSaucerTurret":
			assert_float(absf(absf(off.x) - 60.0 * 0.03125)).is_less_equal(0.01)
			assert_float(absf(off.y - (-29.0 * 0.03125))).is_less_equal(0.01)
		else:
			assert_float(absf(absf(off.x) - 49.0 * 0.03125)).is_less_equal(0.01)
			assert_float(absf(off.y - (13.0 * 0.03125))).is_less_equal(0.01)

	# Core normal loop reaches ai[3] == 20 -> body 392 spawns 447 deathray automatically.
	var saw_deathray := false
	var deadline: int = Engine.get_physics_frames() + 90
	while Engine.get_physics_frames() < deadline and not saw_deathray:
		await get_tree().physics_frame
		if _count_sprite("Projectile_447") > 0 and str(saucer.LastMartianSaucerAttack) == "Deathray":
			saw_deathray = true
	assert_bool(saw_deathray).override_failure_message(
		"Normal 600-tick loop should auto-spawn a 447 deathray at ai[3] 20").is_true()
	assert_int(int(saucer.MartianSaucerLoopTick)).is_greater_equal(20)
	await _clear_saucer_stuff()

	# Expert: all parts destroyed -> spin 150 ticks -> enraged; automatic enraged
	# deathray at enraged ai[3] 60 (80 base * Expert 2 = 160).
	world.SetWorldDifficulty("Expert")
	saucer = world.WorldEvents.SpawnMartianSaucerForTest(base_pos)
	assert_object(saucer).is_not_null()
	if saucer != null:
		await get_tree().physics_frame
		for part in get_tree().get_nodes_in_group("martian_saucer_part"):
			if is_instance_valid(part) and not part.IsDead:
				part.Health.Kill()
		await get_tree().physics_frame
		assert_int(int(saucer.MartianSaucerState)).override_failure_message(
			"Expert core should enter spin state 1 after all parts die").is_equal(1)
		assert_bool(bool(saucer.DamageImmune)).is_false()
		saucer.SkipMartianSaucerSpinForTest()
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_int(int(saucer.MartianSaucerState)).is_equal(2)
		assert_bool(bool(saucer.MartianSaucerEnraged)).is_true()
		for proj in get_tree().get_nodes_in_group("martian_projectile"):
			if is_instance_valid(proj):
				proj.queue_free()
		await get_tree().physics_frame
		var enraged_deadline: int = Engine.get_physics_frames() + 110
		var saw_enraged := false
		while Engine.get_physics_frames() < enraged_deadline and not saw_enraged:
			await get_tree().physics_frame
			if _count_sprite("Projectile_447") > 0 and str(saucer.LastMartianSaucerAttack) == "EnragedDeathray":
				saw_enraged = true
		assert_bool(saw_enraged).override_failure_message(
			"Enraged loop should auto-spawn 447 at ai[3] 60").is_true()
		assert_int(int(saucer.MartianSaucerLoopTick)).is_greater_equal(60)
		await _clear_saucer_stuff()

	world.SetWorldDifficulty("Classic")
	await _clear_saucer_stuff()
	await Helper.dispose_world(self, world)
