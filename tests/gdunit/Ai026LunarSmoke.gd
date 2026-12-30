extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _find_lunar(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _find_projectiles(sprite_name: String) -> Array:
	var result := []
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == sprite_name:
			result.append(node)
	return result

func _free_combat() -> void:
	for group in ["lunar_enemy", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_ai026_lunar_stardust_twinkle_and_nebula_beast_runtime() -> void:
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
	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_538.png")).override_failure_message(
		"missing vanilla Projectile_538.png").is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_575.png")).override_failure_message(
		"missing vanilla Projectile_575.png").is_true()
	var arena: Vector3 = player.global_position + Vector3(0.0, 60.0, -12.0)
	var twinkle = world.SpawnManager.SpawnLunarEnemy("StardustTwinkle", arena, "StardustPillar")
	var beast = world.SpawnManager.SpawnLunarEnemy("NebulaBeast", arena + Vector3(0.0, 0.0, 6.0), "NebulaPillar")
	assert_object(twinkle).override_failure_message("Failed to spawn StardustTwinkle").is_not_null()
	assert_object(beast).override_failure_message("Failed to spawn NebulaBeast").is_not_null()
	if twinkle == null or beast == null:
		await _free_combat()
		await Helper.dispose_world(self, world)
		return
	twinkle.set_physics_process(false)
	beast.set_physics_process(false)

	# Stats, ground flag and native sprites match NPC.cs SetDefaults.
	assert_bool(bool(twinkle.IsLunarAi026)).is_true()
	assert_bool(bool(twinkle.IsLunarAi026StardustTwinkle)).is_true()
	assert_bool(bool(twinkle.IsLunarAi026NebulaBeast)).is_false()
	assert_bool(bool(twinkle.IsFlying)).is_false()
	assert_int(int(twinkle.Health.MaxHealth)).is_equal(200)
	assert_int(int(twinkle.Health.Defense)).is_equal(10)
	assert_int(int(twinkle.ContactDamage)).is_equal(80)
	var twinkle_sprite = twinkle.get_node_or_null("Hd2dSprite")
	assert_object(twinkle_sprite).is_not_null()
	if twinkle_sprite != null:
		assert_str(str(twinkle_sprite.SpriteName)).is_equal("NPC_410")
		assert_int(int(twinkle_sprite.TotalFrames)).is_equal(5)

	assert_bool(bool(beast.IsLunarAi026)).is_true()
	assert_bool(bool(beast.IsLunarAi026NebulaBeast)).is_true()
	assert_bool(bool(beast.IsFlying)).is_false()
	assert_int(int(beast.Health.MaxHealth)).is_equal(850)
	assert_int(int(beast.Health.Defense)).is_equal(46)
	assert_int(int(beast.ContactDamage)).is_equal(90)
	var beast_sprite = beast.get_node_or_null("Hd2dSprite")
	assert_object(beast_sprite).is_not_null()
	if beast_sprite != null:
		assert_str(str(beast_sprite.SpriteName)).is_equal("NPC_423")
		assert_int(int(beast_sprite.TotalFrames)).is_equal(12)

	# Runtime chase: enable physics for Twinkle with player to its +X side.
	twinkle.global_position = arena
	beast.global_position = arena + Vector3(0.0, 0.0, 8.0)
	player.global_position = twinkle.global_position + Vector3(3.0, -0.8, 0.0)
	twinkle.ResetLunarAi026StateForTest(Vector3(1.0, 0.0, 0.0), Vector3.ZERO)
	var twinkle_x0: float = twinkle.global_position.x
	twinkle.set_physics_process(true)
	for _i in range(12):
		await get_tree().physics_frame
	twinkle.set_physics_process(false)
	assert_float(twinkle.global_position.x).override_failure_message(
		"StardustTwinkle runtime AI_026 should accelerate/chase toward player +X").is_greater(twinkle_x0 + 0.02)
	assert_float(float(twinkle.LunarAi026VelocityPx.x)).is_greater(0.0)

	# Twinkle ai[1] 239 -> 240 fires three Projectile 538 shards and despawns.
	twinkle.global_position = arena
	player.global_position = twinkle.global_position + Vector3(3.0, -0.8, 0.0)
	twinkle.ResetLunarAi026StateForTest(Vector3(1.0, 0.0, 0.0), Vector3.ZERO)
	twinkle.SetLunarAi026StateForTest(0.0, 239.0, 0.0, 0.0, Vector3.ZERO, Vector3(1.0, 0.0, 0.0))
	twinkle.AdvanceLunarAi026ForTest(1)
	assert_bool(twinkle.is_queued_for_deletion()).override_failure_message(
		"StardustTwinkle should despawn at ai[1]=240").is_true()
	assert_int(int(twinkle.LunarAi026Despawns)).is_equal(1)
	assert_int(int(twinkle.LunarAi026ProjectilesFired)).is_equal(3)
	var shards: Array = _find_projectiles("Projectile_538")
	assert_int(shards.size()).override_failure_message(
		"StardustTwinkle should spawn exactly three Projectile_538 shards").is_equal(3)
	for shard in shards:
		assert_int(int(shard.Damage)).is_equal(50)
		assert_float(float(shard.LifeSeconds)).is_equal_approx(2.0, 0.01)
		assert_bool(bool(shard.VanillaProjectile538)).is_true()
		assert_float(shard.Velocity.y).is_greater(7.0)
		assert_float(shard.Velocity.length()).is_less_equal(26.4)
	# Let the shards run their Projectile 538 AI_014 growth ticks briefly.
	for _frame in range(7):
		await get_tree().physics_frame
	var growing_shards := 0
	for shard in _find_projectiles("Projectile_538"):
		if int(shard.Vanilla538Ai0) >= 5 and float(shard.Vanilla538Alpha) < 255.0:
			growing_shards += 1
	assert_int(growing_shards).override_failure_message(
		"Projectile 538 should run its grow/fade AI_014 tick path").is_greater_equal(1)

	# Evolution Beast charge tick 29 -> 30 fires backward Projectile 575.
	beast.global_position = arena + Vector3(0.0, 0.0, 8.0)
	player.global_position = beast.global_position + Vector3(3.0, -0.8, 0.0)
	beast.ResetLunarAi026StateForTest(Vector3(1.0, 0.0, 0.0), Vector3.ZERO)
	beast.SetLunarAi026StateForTest(0.0, 29.0, 1.0, 0.0, Vector3(4.0, 0.0, 0.0), Vector3(1.0, 0.0, 0.0))
	var beast_start: Vector3 = beast.global_position
	beast.AdvanceLunarAi026ForTest(1)
	assert_bool(beast.is_queued_for_deletion()).is_false()
	assert_int(int(beast.LunarAi026ProjectilesFired)).is_equal(1)
	var orbs: Array = _find_projectiles("Projectile_575")
	assert_int(orbs.size()).override_failure_message(
		"NebulaBeast should fire one Projectile_575 at charge tick 30").is_equal(1)
	if orbs.size() == 1:
		var orb = orbs[0]
		assert_int(int(orb.Damage)).is_equal(50)
		assert_float(float(orb.LifeSeconds)).is_equal_approx(7.0, 0.01)
		assert_int(int(orb.SpriteFrames)).is_equal(4)
		assert_bool(bool(orb.DisableTerrainCollision)).is_true()
		assert_float(float(orb.HomingTurnRatePerSecond)).is_equal_approx(6.0, 0.01)
		assert_float(float(orb.HomingTargetSpeed)).is_equal_approx(9.375, 0.05)
		assert_float(float(orb.HomingMinDistance)).is_equal_approx(1.25, 0.01)
		assert_float(orb.Velocity.x).is_equal_approx(-13.125, 0.05)
		assert_float(orb.Velocity.z).is_equal_approx(0.0, 0.05)
		assert_float(orb.global_position.x).is_equal_approx(beast_start.x - 0.625, 0.02)
		assert_float(orb.global_position.y).is_equal_approx(beast_start.y, 0.02)

	# Expert difficulty uses 35 projectile damage for 575.
	await _free_combat()
	world.SetWorldDifficulty("Expert")
	beast = world.SpawnManager.SpawnLunarEnemy("NebulaBeast", arena, "NebulaPillar")
	assert_object(beast).is_not_null()
	if beast != null:
		beast.set_physics_process(false)
		player.global_position = beast.global_position + Vector3(3.0, -0.8, 0.0)
		beast.ResetLunarAi026StateForTest(Vector3(1.0, 0.0, 0.0), Vector3.ZERO)
		beast.SetLunarAi026StateForTest(0.0, 29.0, 1.0, 0.0, Vector3(4.0, 0.0, 0.0), Vector3(1.0, 0.0, 0.0))
		beast.AdvanceLunarAi026ForTest(1)
		var expert_orbs: Array = _find_projectiles("Projectile_575")
		assert_int(expert_orbs.size()).is_equal(1)
		if expert_orbs.size() == 1:
			assert_int(int(expert_orbs[0].Damage)).is_equal(35)
	world.SetWorldDifficulty("Classic")

	await _free_combat()
	await Helper.dispose_world(self, world)
