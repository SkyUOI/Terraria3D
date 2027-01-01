extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _find_projectile_472() -> Node:
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == "Projectile_472":
			return node
	return null

func _free_combat() -> void:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.queue_free()
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_wall_creeper_ai040_wall_forms_stats_chase_and_expert_spit() -> void:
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
	await _free_combat()
	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_472.png")).override_failure_message(
		"missing vanilla Projectile_472.png").is_true()
	var arena: Vector3 = player.global_position + Vector3(0.0, 60.0, 0.0)
	var rows := [
		["WallCreeperWall", "NPC_164", 5, 80, 10, 30],
		["JungleCreeperWall", "NPC_237", 4, 400, 28, 100],
		["BlackRecluseWall", "NPC_238", 4, 350, 40, 100],
		["BloodCrawlerWall", "NPC_240", 4, 60, 8, 30],
		["DesertScorpionWall", "NPC_531", 4, 320, 24, 66],
	]
	for i in range(rows.size()):
		var row: Array = rows[i]
		world.SpawnManager.SpawnMinion(str(row[0]), arena + Vector3(i * 2.0, 0.0, 0.0))
		var enemy: Node = _find_enemy(str(row[0]))
		assert_object(enemy).override_failure_message("Failed to spawn " + str(row[0])).is_not_null()
		if enemy == null:
			continue
		# Freeze before the first AI_040 tick: in open air with no walls,
		# localAI1==0 would immediately reverse-transform to the ground form.
		enemy.set_physics_process(false)
		await get_tree().process_frame
		assert_bool(bool(enemy.IsWallCreeperAi040)).is_true()
		assert_bool(bool(enemy.IsFlying)).is_true()
		assert_int(int(enemy.collision_mask)).override_failure_message(
			str(row[0]) + " must keep tile collision").is_not_equal(0)
		assert_int(int(enemy.Health.MaxHealth)).override_failure_message(
			str(row[0]) + " HP").is_equal(int(row[3]))
		assert_int(int(enemy.Health.Defense)).is_equal(int(row[4]))
		assert_int(int(enemy.ContactDamage)).is_equal(int(row[5]))
		var sprite = enemy.get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal(str(row[1]))
			assert_int(int(sprite.TotalFrames)).is_equal(int(row[2]))

	var recluse: Node = _find_enemy("BlackRecluseWall")
	assert_object(recluse).override_failure_message("BlackRecluseWall missing for runtime checks").is_not_null()
	if recluse == null:
		await Helper.dispose_world(self, world)
		return

	# Open-air line of sight: accelerates +X toward snapped player (2 px/tick max, 0.08 accel).
	player.global_position = recluse.global_position + Vector3(3.0, -0.8, 0.0)
	recluse.ResetWallCreeperStateForTest()
	recluse.SetWallCreeperCooldownForTest(12.0)
	var x0: float = recluse.global_position.x
	recluse.AdvanceWallCreeperForTest(5)
	assert_float(float(recluse.WallCreeperAi0)).is_equal(0.0)
	assert_float(float(recluse.WallCreeperVelocityPx.x)).override_failure_message(
		"Black Recluse should accelerate +X toward visible player").is_greater(0.0)
	assert_float(recluse.global_position.x).is_greater(x0)

	# Expert Black Recluse fires Projectile 472 on threshold roll 0: base 18 *
	# HostileProjectileDamageMultiplier Expert 2 = 36 dmg, 8 px/tick, Venom.
	world.SetWorldDifficulty("Expert")
	recluse.ResetWallCreeperStateForTest()
	recluse.SetWallCreeperCooldownForTest(12.0)
	recluse.WallCreeperAttackThresholdOverride = 0
	recluse.WallCreeperHitRollOverride = 20
	player.global_position = recluse.global_position + Vector3(3.0, -0.8, 0.0)
	recluse.AdvanceWallCreeperForTest(1)
	assert_int(int(recluse.WallCreeperProjectilesFired)).override_failure_message(
		"Expert Black Recluse should fire one Projectile 472").is_equal(1)
	var spit: Node = _find_projectile_472()
	assert_object(spit).override_failure_message("Projectile_472 hazard was not spawned").is_not_null()
	if spit != null:
		assert_int(int(spit.Damage)).is_equal(36)
		assert_float(float(spit.LifeSeconds)).is_equal_approx(1.0, 0.01)
		assert_str(str(spit.HitBuffId)).is_equal("Venom")
		assert_float(float(spit.HitBuffDurationSeconds)).override_failure_message(
			"Venom duration should be 30..149 ticks = 0.5..2.48 s").is_between(0.49, 2.5)
		assert_float(float(spit.ArcGravity)).is_equal_approx(0.0, 0.0001)
		assert_float(spit.Velocity.length()).override_failure_message(
			"Projectile 472 speed should be 8 px/tick = 15 m/s").is_equal_approx(15.0, 0.05)
		assert_float(spit.Velocity.x).is_greater(0.0)

	# Non-eligible WallCreeperWall does not fire even in Expert.
	world.SetWorldDifficulty("Expert")
	var wall: Node = _find_enemy("WallCreeperWall")
	if wall != null:
		wall.ResetWallCreeperStateForTest()
		wall.SetWallCreeperCooldownForTest(12.0)
		wall.WallCreeperAttackThresholdOverride = 0
		player.global_position = wall.global_position + Vector3(3.0, -0.8, 0.0)
		wall.AdvanceWallCreeperForTest(3)
		assert_int(int(wall.WallCreeperProjectilesFired)).is_equal(0)

	# With no nearby walls and localAI1==0, a wall form reverts to its ground
	# form on AI_040 tick (NPC.cs 25187-25194) with cooldown 12.
	recluse.ResetWallCreeperStateForTest()
	recluse.AdvanceWallCreeperForTest(1)
	assert_str(str(recluse.TypeId)).override_failure_message(
		"Wall form without walls should revert to ground form").is_equal("BlackRecluse")
	assert_bool(bool(recluse.IsWallCreeperAi040)).is_false()
	assert_bool(bool(recluse.IsAi003Fighter)).is_true()
	assert_int(int(recluse.WallCreeperGroundTransforms)).is_equal(1)
	assert_float(float(recluse.Ai003LocalAi1)).is_equal(12.0)

	await _free_combat()
	await Helper.dispose_world(self, world)
