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

func _projectiles(sprite_name: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and \
				str(node.SpriteName) == sprite_name:
			out.append(node)
	return out

func test_ai001_queen_slime_minions_use_real_enemy_ai_and_vanilla_projectiles() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var holder: Dictionary = await Helper.spawn_clean_world(self, true)
	var world: Node = holder["world"]
	var player: CharacterBody3D = holder["player"]
	get_tree().current_scene = world
	world.SpawnManager.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	player.Health = 100000
	player.HealthMax = 100000
	await _clear_groups(["boss", "boss_minion", "boss_projectile", "enemy"])

	var base: Vector3 = player.global_position
	var crystal = world.SpawnManager.SpawnQueenSlimeMinion(
		null, "Crystal", base + Vector3(-1.5, 0.6, 0.0))
	var bouncy = world.SpawnManager.SpawnQueenSlimeMinion(
		null, "Bouncy", base + Vector3(1.5, 0.6, 0.0))
	var heavenly = world.SpawnManager.SpawnQueenSlimeMinion(
		null, "Heavenly", base + Vector3(9.0, 1.2, 0.0))
	assert_object(crystal).override_failure_message("Crystal Slime 658 did not spawn").is_not_null()
	assert_object(bouncy).override_failure_message("Bouncy Slime 659 did not spawn").is_not_null()
	assert_object(heavenly).override_failure_message("Heavenly Slime 660 did not spawn").is_not_null()
	if crystal == null or bouncy == null or heavenly == null:
		await Helper.dispose_world(self, world)
		return

	assert_str(str(crystal.TypeId)).is_equal("QueenSlimeMinionBlue")
	assert_str(str(bouncy.TypeId)).is_equal("QueenSlimeMinionPink")
	assert_str(str(heavenly.TypeId)).is_equal("QueenSlimeMinionPurple")
	for minion in [crystal, bouncy, heavenly]:
		assert_bool(minion.is_in_group("enemy")).is_true()
		assert_bool(minion.is_in_group("boss_minion")).is_true()
		assert_object(minion.get_node_or_null("Enemy3dModel")).override_failure_message(
			"Queen Slime minion %s missing 3D model" % str(minion.TypeId)).is_not_null()
	assert_bool(bool(crystal.IsAi001Slime)).is_true()
	assert_bool(bool(bouncy.IsAi001Slime)).is_true()
	assert_bool(bool(heavenly.IsDemon)).is_true()
	assert_bool(bool(heavenly.Ai014IsQueenSlimeMinion)).is_true()
	assert_int(int(crystal.Health.MaxHealth)).is_equal(150)
	assert_int(int(crystal.Health.Defense)).is_equal(35)
	assert_int(int(crystal.ContactDamage)).is_equal(40)
	assert_int(int(bouncy.Health.MaxHealth)).is_equal(150)
	assert_int(int(bouncy.ContactDamage)).is_equal(40)
	assert_int(int(heavenly.Health.MaxHealth)).is_equal(120)
	assert_int(int(heavenly.Health.Defense)).is_equal(30)
	assert_int(int(heavenly.ContactDamage)).is_equal(50)

	# NPC 660 uses exact AI_014 flight and closes in on the player.
	var heav_before: float = heavenly.global_position.distance_to(player.global_position)
	for _i in range(35):
		await get_tree().physics_frame
	var heav_after: float = heavenly.global_position.distance_to(player.global_position)
	assert_bool(heav_after < heav_before - 0.5).override_failure_message(
		"Heavenly Slime AI_014 should approach player (%.2f -> %.2f)" % [heav_before, heav_after]).is_true()

	# NPC 658/659 run AI_001_Slimes: ground hops and scripted Projectile 920/921.
	var saw_920 := false
	var saw_921 := false
	var deadline: int = Engine.get_physics_frames() + 360
	while Engine.get_physics_frames() < deadline and not (saw_920 and saw_921):
		for p in _projectiles("Projectile_920"):
			saw_920 = true
			assert_int(int(p.Damage)).is_equal(15)
			assert_int(int(p.SpriteFrames)).is_equal(3)
			assert_float(float(p.ArcGravity)).is_greater(0.0)
		for p in _projectiles("Projectile_921"):
			saw_921 = true
			assert_int(int(p.Damage)).is_equal(15)
			assert_int(int(p.SpriteFrames)).is_equal(1)
			assert_float(float(p.ArcGravity)).is_greater(0.0)
		if not (saw_920 and saw_921):
			await get_tree().physics_frame
	assert_bool(saw_920).override_failure_message(
		"NPC 658 Crystal Slime did not fire vanilla Projectile_920").is_true()
	assert_bool(saw_921).override_failure_message(
		"NPC 659 Bouncy Slime did not fire vanilla Projectile_921").is_true()
	# While the player is in firing range the vanilla 658/659 scripted block
	# keeps ai[0] at -40 every tick (no hop charge). Move out of range to
	# observe AI_001_Slimes ground hop charge and jump bands.
	player.global_position = base + Vector3(30.0, 0.0, 0.0)
	var hop_deadline: int = Engine.get_physics_frames() + 240
	while Engine.get_physics_frames() < hop_deadline and \
			(int(crystal.Ai001Jumps) < 1 or int(bouncy.Ai001Jumps) < 1):
		await get_tree().physics_frame
	assert_int(int(crystal.Ai001Jumps)).override_failure_message(
		"NPC 658 Crystal Slime should use AI_001 hop charge out of range").is_greater_equal(1)
	assert_int(int(bouncy.Ai001Jumps)).override_failure_message(
		"NPC 659 Bouncy Slime should use AI_001 hop charge out of range").is_greater_equal(1)

	# Expert Crystal Slime (<5 Crystal Slimes) fires the vanilla 3-spike volley
	# for 17 MultiLerp damage (NPC.cs 51650-51671).
	await _clear_groups(["boss_minion", "boss_projectile", "enemy"])
	player.global_position = base
	world.SetWorldDifficulty("Expert")
	var expert = world.SpawnManager.SpawnQueenSlimeMinion(
		null, "Crystal", player.global_position + Vector3(2.0, 0.6, 0.0))
	assert_object(expert).is_not_null()
	if expert != null:
		assert_int(int(expert.Health.MaxHealth)).is_equal(225)
		assert_int(int(expert.ContactDamage)).is_equal(80)
		var volley_deadline: int = Engine.get_physics_frames() + 300
		while Engine.get_physics_frames() < volley_deadline and \
				int(expert.Ai001ProjectileShotsFired) < 3:
			await get_tree().physics_frame
		assert_int(int(expert.Ai001ProjectileShotsFired)).override_failure_message(
			"Expert 658 triple volley should spawn 3 Projectile_920").is_greater_equal(3)
		assert_int(int(expert.Ai001LastProjectileType)).is_equal(920)
		var expert_spikes := _projectiles("Projectile_920")
		assert_int(expert_spikes.size()).override_failure_message(
			"Expert 658 volley projectiles should exist").is_greater_equal(3)
		for p in expert_spikes:
			assert_int(int(p.Damage)).is_equal(17)

	world.SetWorldDifficulty("Classic")
	await _clear_groups(["boss", "boss_minion", "boss_projectile", "enemy"])
	await Helper.dispose_world(self, world)
