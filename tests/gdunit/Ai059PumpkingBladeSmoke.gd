extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _clear_groups(groups: Array) -> void:
	for group in groups:
		for node in get_tree().get_nodes_in_group(str(group)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func _blades() -> Array:
	var result: Array = []
	for node in get_tree().get_nodes_in_group("pumpking_blade"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			result.append(node)
	return result

func _find_blade(side: int) -> Node:
	for node in _blades():
		if int(node.ArmSide) == side:
			return node
	return null

func test_ai059_pumpking_blades_runtime_hotbox_contact_damage_sync_and_cleanup() -> void:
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
			npc.velocity = Vector3.ZERO
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	player.velocity = Vector3.ZERO
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.SpawnManager.MaxSpawns = 200
	await _clear_groups(["boss", "boss_part", "boss_minion", "pumpking_blade", "moon_projectile",
		"moon_boss_dust", "dropped_item"])

	var base: Vector3 = player.global_position + Vector3(2.0, 4.0, -8.0)
	var pumpking = world.SpawnManager.SpawnBossAt("Pumpking", base)
	assert_object(pumpking).override_failure_message("Pumpking 327 did not spawn").is_not_null()
	if pumpking == null:
		await Helper.dispose_world(self, world)
		return
	for _i in range(3):
		await get_tree().physics_frame
	assert_int(int(pumpking.MoonEventArmCount)).is_equal(2)
	assert_int(int(pumpking.MoonEventArmPartCount)).override_failure_message(
		"Pumpking should spawn two real NPC 328 PumpkingBlade entities").is_equal(2)
	var blades := _blades()
	assert_int(blades.size()).is_equal(2)
	var left = _find_blade(-1)
	var right = _find_blade(1)
	assert_object(left).override_failure_message("Left Pumpking Blade side=-1 missing").is_not_null()
	assert_object(right).override_failure_message("Right Pumpking Blade side=1 missing").is_not_null()
	if left == null or right == null:
		await Helper.dispose_world(self, world)
		return
	for blade in [left, right]:
		assert_str(str(blade.TypeId)).is_equal("PumpkingBlade")
		assert_bool(blade.is_in_group("boss_part")).is_true()
		assert_bool(blade.is_in_group("pumpking_blade")).is_true()
		assert_int(int(blade.Health.MaxHealth)).is_equal(5000)
		assert_int(int(blade.Health.Defense)).is_equal(14)
		assert_int(int(blade.ContactDamage)).is_equal(65)
		assert_bool(bool(blade.DamageImmune)).override_failure_message(
			"NPC 328 dontTakeDamage=true").is_true()
		assert_bool(bool(blade.ArmSynced)).is_true()
		assert_bool(bool(blade.ArmActive)).is_true()
		assert_int(int(blade.ArmSpriteDirection)).is_equal(-int(blade.ArmSide))
		assert_float(absf(float(blade.global_position.x) - float(blade.ArmCenterXPx) * 0.03125)).is_less(0.001)
		assert_float(absf(float(blade.global_position.y) + float(blade.ArmCenterYScreenPx) * 0.03125)).is_less(0.001)
		assert_float(absf(float(blade.global_position.z) - float(pumpking.global_position.z))).is_less(0.02)
		var before_hp: int = int(blade.Health.CurrentHealth)
		blade.TakeDamage(99999, Vector3.ZERO, 0.0, 0)
		await get_tree().physics_frame
		assert_int(int(blade.Health.CurrentHealth)).override_failure_message(
			"Invulnerable NPC 328 blade must ignore damage").is_equal(before_hp)
	assert_int(int(right.ArmAi3)).is_greater_equal(150)

	# Vanilla contact damage: overlap player body with left blade.
	var health_before: int = int(player.Health)
	var arm_pos: Vector3 = left.global_position
	player.global_position = arm_pos
	for _i in range(3):
		await get_tree().physics_frame
	assert_int(int(player.Health)).override_failure_message(
		"NPC 328 blade contact should damage the player").is_less(health_before)
	var contact_damage: int = health_before - int(player.Health)
	assert_bool(contact_damage >= 1 and contact_damage <= 75).override_failure_message(
		"NPC 328 65-contact damage (after player defense/variance) out of range: %d" % contact_damage).is_true()

	# Arms keep moving with AI_059 and stay synchronized.
	var old_center: float = float(left.ArmCenterXPx)
	for _i in range(12):
		await get_tree().physics_frame
	assert_bool(absf(float(left.ArmCenterXPx) - old_center) > 0.001).is_true()
	assert_float(absf(float(left.global_position.x) - float(left.ArmCenterXPx) * 0.03125)).is_less(0.001)

	# Master difficulty scaling: 5000*3 HP, 14 defense, 65*3 contact.
	world.SetWorldDifficulty("Master")
	var base_master: Vector3 = player.global_position + Vector3(-8.0, 4.0, -8.0)
	var master = world.SpawnManager.SpawnBossAt("Pumpking", base_master)
	assert_object(master).is_not_null()
	for _i in range(3):
		await get_tree().physics_frame
	player.global_position = base_master + Vector3(30.0, 0.0, 0.0)
	var master_blades := _blades()
	assert_int(master_blades.size()).is_equal(4)
	var found_master := false
	for blade in master_blades:
		if is_instance_valid(blade) and blade.OwnerBoss != null and \
				blade.OwnerBoss.get_instance_id() == master.get_instance_id():
			found_master = true
			assert_int(int(blade.Health.MaxHealth)).is_equal(15000)
			assert_int(int(blade.ContactDamage)).is_equal(195)
			assert_int(int(blade.Health.Defense)).is_equal(14)
	assert_bool(found_master).is_true()

	# Killing the Master Pumpking cleans up its two blade entities; the first pair remains.
	master.Health.Kill()
	for _i in range(4):
		await get_tree().physics_frame
		await get_tree().process_frame
	assert_int(_blades().size()).override_failure_message(
		"Killing a Pumpking should free only its own blade entities").is_equal(2)
	await _clear_groups(["boss", "boss_part", "boss_minion", "pumpking_blade", "moon_projectile",
		"moon_boss_dust", "dropped_item"])
	await Helper.dispose_world(self, world)
