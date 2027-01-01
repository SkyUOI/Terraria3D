extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_stuff() -> void:
	for group in ["martian_enemy", "martian_force_bubble", "martian_enemy_dust", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func _dust_puffs(group: String, dust_id: int) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group(group):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if int(node.DustId) == dust_id:
			total += int(node.PuffCount)
	return total

func test_ai072_force_bubble_follow_immunity_exact_cooldown_and_owner_vanish_dust() -> void:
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
	world.WorldEvents.set_process(false)
	await _clear_stuff()

	var base_pos: Vector3 = player.global_position + Vector3(2.5, 0.1, -3.0)
	var officer = world.WorldEvents.SpawnMartianEnemyForTest(383, base_pos)
	assert_object(officer).override_failure_message("Martian Officer 383 failed to spawn").is_not_null()
	if officer == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(bool(officer.HasForceBubble)).is_false()
	assert_bool(bool(officer.DamageImmune)).is_false()
	var spawn_deadline: int = Engine.get_physics_frames() + 5
	while Engine.get_physics_frames() < spawn_deadline and not bool(officer.HasForceBubble):
		await get_tree().physics_frame
	assert_bool(bool(officer.HasForceBubble)).override_failure_message(
		"AI_072 bubble should deploy on the officer's first AI tick").is_true()
	assert_bool(bool(officer.DamageImmune)).is_true()
	assert_int(int(officer.ForceBubblesSpawned)).is_equal(1)
	var bubble = officer.ForceBubble
	assert_object(bubble).is_not_null()
	if bubble == null:
		await _clear_stuff()
		await Helper.dispose_world(self, world)
		return
	# AI_072 snaps the bubble to owner center every tick (with only the documented 0.12 camera bias).
	officer.global_position += Vector3(1.1, 0.35, -0.4)
	await get_tree().physics_frame
	assert_float((bubble.global_position as Vector3).distance_to(officer.global_position)).is_less_equal(0.2)

	# Damage to the protected officer is ignored while the bubble is linked.
	var officer_hp := int(officer.Health.CurrentHealth)
	officer.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	assert_int(int(officer.Health.CurrentHealth)).is_equal(officer_hp)

	# Kill the bubble: on the next officer tick the slot clears and cooldown starts at 179.
	bubble.Health.Kill()
	assert_bool(bool(officer.HasForceBubble)).is_false()
	var tick_deadline: int = Engine.get_physics_frames() + 5
	var cooldown_after_tick := -1
	while Engine.get_physics_frames() < tick_deadline and cooldown_after_tick != 179:
		await get_tree().physics_frame
		cooldown_after_tick = int(officer.ForceBubbleRespawnTicks)
	assert_int(cooldown_after_tick).override_failure_message(
		"Officer tick after bubble death should decrement localAI[0] from 180 to 179").is_equal(179)
	assert_bool(bool(officer.HasForceBubble)).is_false()
	assert_bool(bool(officer.DamageImmune)).is_false()
	officer.set_physics_process(false)

	# Exact cadence: after 114 ticks remaining=65, after 60 more remaining=5, still no bubble.
	officer.AdvanceForceBubbleRespawnForTest(1.9)
	assert_int(int(officer.ForceBubbleRespawnTicks)).is_equal(65)
	assert_bool(bool(officer.HasForceBubble)).is_false()
	officer.AdvanceForceBubbleRespawnForTest(1.0)
	assert_int(int(officer.ForceBubbleRespawnTicks)).is_equal(5)
	assert_bool(bool(officer.HasForceBubble)).is_false()
	officer.AdvanceForceBubbleRespawnForTest(0.05) # 3 ticks -> remaining 2
	assert_int(int(officer.ForceBubbleRespawnTicks)).is_equal(2)
	assert_bool(bool(officer.HasForceBubble)).is_false()
	officer.AdvanceForceBubbleRespawnForTest(0.06) # 2->1->0 then deploy on tick 3
	assert_bool(bool(officer.HasForceBubble)).override_failure_message(
		"Bubble should redeploy on the tick after localAI[0] reaches 0").is_true()
	assert_int(int(officer.ForceBubblesSpawned)).is_equal(2)
	assert_bool(bool(officer.DamageImmune)).is_true()

	# Killing the officer removes the bubble through AI_072 owner-gone: 70 dust 226, no bubble
	# death sound on the active=false path.
	var bubble2 = officer.ForceBubble
	assert_object(bubble2).is_not_null()
	var dust_before := _dust_puffs("martian_enemy_dust", 226)
	officer.Health.Kill()
	var dust_after := _dust_puffs("martian_enemy_dust", 226)
	assert_int(dust_after - dust_before).override_failure_message(
		"AI_072 owner-gone HitEffect must spawn 70 dust 226").is_equal(70)
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	assert_int(get_tree().get_nodes_in_group("martian_force_bubble").size()).is_equal(0)

	world.SetWorldDifficulty("Classic")
	await _clear_stuff()
	await Helper.dispose_world(self, world)
