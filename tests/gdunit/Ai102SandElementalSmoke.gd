extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _find_boss_projectile(sprite_name: String) -> Node:
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == sprite_name:
			return node
	return null

func _count_boss_projectiles(sprite_name: String) -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == sprite_name:
			count += 1
	return count

func _free_combat() -> void:
	for group in ["enemy", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame

func test_ai102_sand_elemental_runtime_cast_and_sandnado() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	var ground_pos: Vector3 = player.global_position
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
	await _free_combat()

	var start_pos: Vector3 = ground_pos + Vector3(2.0, 2.5, 0.0)
	world.SpawnManager.SpawnMinion("SandElemental", start_pos)
	await get_tree().process_frame
	var enemy = _find_enemy("SandElemental")
	assert_object(enemy).override_failure_message("Failed to spawn SandElemental").is_not_null()
	if enemy == null:
		await _free_combat()
		await Helper.dispose_world(self, world)
		return
	enemy.set_physics_process(false)
	enemy.global_position = start_pos
	enemy.velocity = Vector3.ZERO
	assert_bool(bool(enemy.IsFlying)).is_true()
	assert_bool(bool(enemy.IsAi102SandElemental)).is_true()
	assert_int(int(enemy.Health.MaxHealth)).is_equal(5000)
	assert_int(int(enemy.Health.Defense)).is_equal(30)
	assert_int(int(enemy.ContactDamage)).is_equal(40)
	var sprite = enemy.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_541")
		assert_int(int(sprite.TotalFrames)).is_equal(13)

	# Basic AI_102 movement: face player, accelerate horizontally and settle
	# above the floor without falling through voxel terrain.
	enemy.ResetAi102SandElementalForTest()
	enemy.SetAi102SandElementalStateForTest(-300.0, 0.0, Vector3.ZERO, 1, 1, Vector3.RIGHT)
	var start_x: float = enemy.global_position.x
	enemy.AdvanceAi102SandElementalForTest(1)
	assert_float(float(enemy.Ai102Ai0)).is_equal(-299.0)
	assert_float(float(enemy.Ai102VelocityPx.x)).is_less(0.0)
	assert_int(int(enemy.Ai102Direction)).is_equal(-1)
	enemy.AdvanceAi102SandElementalForTest(120)
	assert_float(float(enemy.Ai102Ai0)).is_equal(-179.0)
	assert_float(enemy.global_position.x).is_less(start_x)
	assert_float(enemy.global_position.y).override_failure_message(
		"Sand Elemental fell through the surface").is_greater(ground_pos.y + 0.8)

	# Below 50% health vanilla sets knockBackResist to 0 (resistance 1 here);
	# restoring health restores the registry resistance (0.95).
	enemy.Health.CurrentHealth = 2499
	enemy.AdvanceAi102SandElementalForTest(1)
	assert_float(float(enemy.Health.KnockbackResistance)).is_equal_approx(1.0, 0.001)
	enemy.Health.CurrentHealth = 5000
	enemy.AdvanceAi102SandElementalForTest(1)
	assert_float(float(enemy.Health.KnockbackResistance)).is_equal_approx(0.95, 0.01)

	# ai[0] 53 -> 54 triggers up to three Projectile 658 markers around the
	# player's lead point when within 900 px.
	enemy.global_position = ground_pos + Vector3(2.0, 1.6, 0.0)
	enemy.ResetAi102SandElementalForTest()
	enemy.SetAi102SandElementalStateForTest(53.0, 0.0, Vector3.ZERO, 1, 1, Vector3.RIGHT)
	enemy.AdvanceAi102SandElementalForTest(1)
	assert_float(float(enemy.Ai102Ai0)).is_equal(54.0)
	assert_int(int(enemy.Ai102SandnadoSpawnRequests)).is_equal(1)
	var marker_count := _count_boss_projectiles("Projectile_658")
	assert_int(int(enemy.Ai102SandnadoMarkersSpawned)).is_between(1, 3)
	assert_int(marker_count).is_equal(int(enemy.Ai102SandnadoMarkersSpawned))
	var marker = _find_boss_projectile("Projectile_658")
	assert_object(marker).is_not_null()
	if marker != null:
		marker.set_physics_process(false)
		assert_bool(bool(marker.IsSandnadoMarker)).is_true()
		marker.AdvanceSandnadoForTest(59)
		assert_int(int(marker.SandnadoMarkerTicks)).is_equal(59)
		assert_object(_find_boss_projectile("Projectile_657")).is_null()
		marker.AdvanceSandnadoForTest(1)
		assert_int(int(marker.SandnadoMarkerTicks)).is_equal(60)
		var column = _find_boss_projectile("Projectile_657")
		assert_object(column).override_failure_message(
			"Projectile 658 should spawn Projectile 657 at tick 60").is_not_null()
		if column != null:
			column.set_physics_process(false)
			assert_bool(bool(column.IsSandnadoColumn)).is_true()
			assert_int(int(column.SandnadoColumnDamage)).is_equal(30)
			column.AdvanceSandnadoForTest(1)
			assert_bool(bool(column.SandnadoColumnLayoutReady)).is_true()
			var h := float(column.SandnadoColumnHeightWorld)
			var w := float(column.SandnadoColumnWidthWorld)
			assert_float(h).is_greater(1.0)
			assert_float(w).is_equal_approx(h * 0.13, 0.01)
			assert_float(float(column.SandnadoColumnMaxY)).is_greater(float(column.SandnadoColumnMinY))
			player.global_position = Vector3(
				column.global_position.x,
				column.global_position.y - 0.8,
				column.global_position.z)
			player.Health = 1000
			column.AdvanceSandnadoForTest(1)
			assert_int(int(player.Health)).override_failure_message(
				"Sandnado column should damage player inside hitbox").is_less(1000)
			assert_bool(is_instance_valid(column)).is_true()
	await _free_combat()
	await Helper.dispose_world(self, world)
