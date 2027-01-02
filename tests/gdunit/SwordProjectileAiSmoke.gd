extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _clear_entities() -> void:
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_sword_projectile_ai023_cycle() -> void:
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
	await _clear_entities()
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
	world.SpawnManager.SpawnMinion("EnchantedSword", player.global_position + Vector3(0.0, 30.0, 0.0))
	var sword: Node = _find_enemy("EnchantedSword")
	assert_object(sword).override_failure_message("Failed to spawn EnchantedSword").is_not_null()
	if sword == null:
		await Helper.dispose_world(self, world)
		return
	sword.set_physics_process(false)
	assert_bool(bool(sword.IsSwordProjectile)).is_true()
	assert_int(int(sword.get("collision_mask"))).is_equal(0)
	assert_int(int(sword.Health.MaxHealth)).is_equal(200)
	assert_int(int(sword.Health.Defense)).is_equal(18)
	assert_int(int(sword.ContactDamage)).is_equal(80)
	var sprite = sword.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_84")
		assert_int(int(sprite.TotalFrames)).is_equal(6)
	var sword_light = sword.get_node_or_null("SwordProjectileLight")
	assert_object(sword_light).override_failure_message(
		"EnchantedSword must have AI_023 light").is_not_null()
	if sword_light != null:
		assert_bool(sword_light.light_color.is_equal_approx(Color(0.05, 0.2, 0.3))).override_failure_message(
			"EnchantedSword AI_023 light color mismatch").is_true()

	# 40 world units away (1280 px): aim 9 px/tick +X, center aligned vertically.
	sword.global_position = player.global_position + Vector3(0.0, 30.0, 0.0)
	player.global_position = sword.global_position + Vector3(40.0, -0.8, 0.0)
	player.velocity = Vector3.ZERO
	sword.ResetSwordProjectileStateForTest()
	var start_pos: Vector3 = sword.global_position
	sword.AdvanceSwordProjectileForTest(1)
	assert_int(int(sword.SwordProjectileMode)).is_equal(1)
	assert_float(float(sword.SwordProjectileTimer)).is_equal(0.0)
	assert_float(float(sword.SwordProjectileVelocityPx.x)).is_equal_approx(9.0, 0.001)
	assert_float(float(sword.SwordProjectileRotationRadians)).is_equal_approx(PI / 4.0, 0.001)
	assert_float(sword.global_position.x - start_pos.x).override_failure_message(
		"Aim tick should move 9 px = 0.28125 world units").is_equal_approx(0.28125, 0.001)
	var sword_model = sword.get_node_or_null("Enemy3dModel")
	assert_object(sword_model).override_failure_message(
		"EnchantedSword visual model missing").is_not_null()
	if sword_model != null:
		assert_float(sword_model.rotation.z).override_failure_message(
			"AI_023 model roll should mirror rotation state").is_equal_approx(
				-float(sword.SwordProjectileRotationRadians), 0.001)

	# Dash decays 0.99/tick for 100 ticks, then stops and enters spin mode.
	sword.AdvanceSwordProjectileForTest(99)
	assert_int(int(sword.SwordProjectileMode)).is_equal(1)
	assert_float(float(sword.SwordProjectileTimer)).is_equal(99.0)
	assert_float(sword.SwordProjectileVelocityPx.length()).is_equal_approx(9.0 * pow(0.99, 99), 0.01)
	sword.AdvanceSwordProjectileForTest(1)
	assert_int(int(sword.SwordProjectileMode)).is_equal(2)
	assert_float(float(sword.SwordProjectileTimer)).is_equal(0.0)
	assert_float(sword.SwordProjectileVelocityPx.length()).is_equal(0.0)
	sword.AdvanceSwordProjectileForTest(120)
	assert_int(int(sword.SwordProjectileMode)).is_equal(0)
	assert_float(float(sword.SwordProjectileTimer)).is_equal(0.0)
	# Re-aim tick: player still 22+ units ahead so velocity aims +X at 9 px/tick again.
	sword.AdvanceSwordProjectileForTest(1)
	assert_int(int(sword.SwordProjectileMode)).is_equal(1)
	assert_float(float(sword.SwordProjectileVelocityPx.x)).is_equal_approx(9.0, 0.001)

	# Hit during dash switches to spin, keeps one decay step, increments timer to 1.
	sword.SetSwordProjectileStateForTest(1, 10.0, Vector3(9.0, 0.0, 0.0), 1)
	sword.TakeDamage(1, Vector3.ZERO, 0.0, 0)
	sword.AdvanceSwordProjectileForTest(1)
	assert_int(int(sword.SwordProjectileMode)).override_failure_message(
		"justHit during dash must switch to spin mode").is_equal(2)
	assert_float(float(sword.SwordProjectileTimer)).is_equal(1.0)
	assert_float(float(sword.SwordProjectileVelocityPx.x)).is_equal_approx(8.91, 0.001)
	# Next spin tick decay 0.96 and rotation += (0.1 + 2/120*0.4)*direction.
	var rotation_before: float = float(sword.SwordProjectileRotationRadians)
	sword.AdvanceSwordProjectileForTest(1)
	assert_float(float(sword.SwordProjectileTimer)).is_equal(2.0)
	assert_float(float(sword.SwordProjectileVelocityPx.x)).is_equal_approx(8.91 * 0.96, 0.001)
	assert_float(float(sword.SwordProjectileRotationRadians) - rotation_before).is_equal_approx(
		0.1 + 2.0 / 120.0 * 0.4, 0.001)

	# Cursed Hammer (83) / Crimson Axe (179) share AI_023 and noTileCollide.
	var roster := [
		["CursedHammer", "NPC_83", 6],
		["CrimsonAxe", "NPC_179", 5],
	]
	for entry in roster:
		await _clear_entities()
		world.SpawnManager.SpawnMinion(str(entry[0]), player.global_position + Vector3(0.0, 30.0, 0.0))
		var weapon: Node = _find_enemy(str(entry[0]))
		assert_object(weapon).override_failure_message("Failed to spawn " + str(entry[0])).is_not_null()
		if weapon == null:
			continue
		weapon.set_physics_process(false)
		assert_bool(bool(weapon.IsSwordProjectile)).is_true()
		assert_int(int(weapon.get("collision_mask"))).is_equal(0)
		assert_int(int(weapon.Health.MaxHealth)).is_equal(200)
		assert_int(int(weapon.Health.Defense)).is_equal(18)
		assert_int(int(weapon.ContactDamage)).is_equal(80)
		var s = weapon.get_node_or_null("Hd2dSprite")
		assert_object(s).is_not_null()
		if s != null:
			assert_str(str(s.SpriteName)).is_equal(str(entry[1]))
			assert_int(int(s.TotalFrames)).is_equal(int(entry[2]))
		var l = weapon.get_node_or_null("SwordProjectileLight")
		assert_object(l).override_failure_message(
			"AI_023 light missing for " + str(entry[0])).is_not_null()
		if l != null:
			var expected_color := Color(0.2, 0.05, 0.3) if str(entry[0]) == "CursedHammer" else Color(0.3, 0.15, 0.05)
			assert_bool(l.light_color.is_equal_approx(expected_color)).override_failure_message(
				"AI_023 light color mismatch for " + str(entry[0])).is_true()

	await Helper.dispose_world(self, world)
