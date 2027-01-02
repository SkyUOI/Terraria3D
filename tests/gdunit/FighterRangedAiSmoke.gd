extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ROSTER := [
	{
		"id": "SkeletonArcher", "sprite": "NPC_110", "frames": 20, "kind": 1,
		"hp": 210, "def": 14, "contact": 45,
		"cycle": 70, "fire": 35, "damage": 35, "speed": 11.0,
		"projectile": "Projectile_82", "speed_mult": 1.0, "volley": 1, "volley_speed": 0.0, "proj_frames": 4, "life": 60.0, "gravity_px": 0.0, "gravity_delay": 0, "drag": 1.0, "drag_delay": 0, "range": 700.0,
	},
	{
		"id": "GoblinArcher", "sprite": "NPC_111", "frames": 21, "kind": 2,
		"hp": 80, "def": 6, "contact": 20,
		"cycle": 180, "fire": 90, "damage": 11, "speed": 9.0,
		"projectile": "Projectile_81", "speed_mult": 1.0, "volley": 1, "volley_speed": 0.0, "proj_frames": 4, "life": 60.0, "gravity_px": 0.07, "gravity_delay": 20, "drag": 1.0, "drag_delay": 0, "range": 700.0,
	},
	{
		"id": "GreekSkeleton", "sprite": "NPC_481", "frames": 19, "kind": 4,
		"hp": 70, "def": 10, "contact": 22,
		"cycle": 100, "fire": 50, "damage": 18, "speed": 8.0,
		"projectile": "Projectile_508", "speed_mult": 1.0, "volley": 1, "volley_speed": 0.0, "proj_frames": 4, "life": 60.0,
		"gravity_px": 0.3, "gravity_delay": 60, "drag": 0.98, "drag_delay": 60, "range": 400.0,
	},
	{
		"id": "BoneThrowingSkeleton", "sprite": "NPC_449", "frames": 19, "kind": 3,
		"hp": 60, "def": 8, "contact": 20,
		"cycle": 70, "fire": 35, "damage": 15, "speed": 7.0,
		"projectile": "Projectile_471", "speed_mult": 1.0, "volley": 1, "volley_speed": 0.0, "proj_frames": 1, "life": 60.0, "gravity_px": 0.0, "gravity_delay": 0, "drag": 1.0, "drag_delay": 0, "range": 200.0,
	},
	{
		"id": "BoneThrowingSkeleton2", "sprite": "NPC_450", "frames": 19, "kind": 3,
		"hp": 55, "def": 12, "contact": 20,
		"cycle": 70, "fire": 35, "damage": 15, "speed": 7.0,
		"projectile": "Projectile_471", "speed_mult": 1.0, "volley": 1, "volley_speed": 0.0, "proj_frames": 1, "life": 60.0, "gravity_px": 0.0, "gravity_delay": 0, "drag": 1.0, "drag_delay": 0, "range": 200.0,
	},
	{
		"id": "BoneThrowingSkeleton3", "sprite": "NPC_451", "frames": 19, "kind": 3,
		"hp": 65, "def": 8, "contact": 18,
		"cycle": 70, "fire": 35, "damage": 15, "speed": 7.0,
		"projectile": "Projectile_471", "speed_mult": 1.0, "volley": 1, "volley_speed": 0.0, "proj_frames": 1, "life": 60.0, "gravity_px": 0.0, "gravity_delay": 0, "drag": 1.0, "drag_delay": 0, "range": 200.0,
	},
	{
		"id": "BoneThrowingSkeleton4", "sprite": "NPC_452", "frames": 20, "kind": 3,
		"hp": 60, "def": 8, "contact": 22,
		"cycle": 70, "fire": 35, "damage": 15, "speed": 7.0,
		"projectile": "Projectile_471", "speed_mult": 1.0, "volley": 1, "volley_speed": 0.0, "proj_frames": 1, "life": 60.0, "gravity_px": 0.0, "gravity_delay": 0, "drag": 1.0, "drag_delay": 0, "range": 200.0,
	},
	{
		"id": "SkeletonSniper", "sprite": "NPC_291", "frames": 21, "kind": 6,
		"hp": 400, "def": 28, "contact": 60,
		"cycle": 200, "fire": 100, "damage": 100, "speed": 11.0,
		"projectile": "Projectile_302", "speed_mult": 8.0, "volley": 1, "volley_speed": 0.0, "proj_frames": 1, "life": 5.0,
		"gravity_px": 0.0, "gravity_delay": 0, "drag": 1.0, "drag_delay": 0, "range": 700.0,
	},
	{
		"id": "TacticalSkeleton", "sprite": "NPC_292", "frames": 21, "kind": 7,
		"hp": 400, "def": 28, "contact": 60,
		"cycle": 120, "fire": 60, "damage": 50, "speed": 11.0,
		"projectile": "Projectile_180", "speed_mult": 2.0, "volley": 4, "volley_speed": 12.0, "proj_frames": 1, "life": 3.0,
		"gravity_px": 0.0, "gravity_delay": 0, "drag": 1.0, "drag_delay": 0, "range": 700.0,
	},
	{
		"id": "SkeletonCommando", "sprite": "NPC_293", "frames": 20, "kind": 8,
		"hp": 400, "def": 28, "contact": 60,
		"cycle": 90, "fire": 45, "damage": 60, "speed": 4.0,
		"projectile": "Projectile_303", "speed_mult": 1.0, "volley": 1, "volley_speed": 0.0, "proj_frames": 1, "life": 60.0,
		"gravity_px": 0.0, "gravity_delay": 0, "drag": 1.0, "drag_delay": 0, "range": 700.0,
	},
	{
		"id": "IcyMerman", "sprite": "NPC_206", "frames": 20, "kind": 9,
		"hp": 280, "def": 30, "contact": 60,
		"cycle": 50, "fire": 25, "damage": 37, "speed": 7.0,
		"projectile": "Projectile_177", "speed_mult": 1.0, "volley": 1, "volley_speed": 0.0, "proj_frames": 1, "life": 60.0,
		"gravity_px": 0.0, "gravity_delay": 0, "drag": 1.0, "drag_delay": 0, "range": 700.0,
	},
	{
		"id": "CultistArcherBlue", "sprite": "NPC_379", "frames": 12, "kind": 10,
		"hp": 210, "def": 14, "contact": 45,
		"cycle": 70, "fire": 35, "damage": 40, "speed": 11.0,
		"projectile": "Projectile_81", "speed_mult": 1.0, "volley": 1, "volley_speed": 0.0, "proj_frames": 4, "life": 60.0,
		"gravity_px": 0.07, "gravity_delay": 20, "drag": 1.0, "drag_delay": 0, "range": 700.0,
	},
	{
		"id": "CultistArcherWhite", "sprite": "NPC_380", "frames": 12, "kind": 10,
		"hp": 210, "def": 14, "contact": 45,
		"cycle": 70, "fire": 35, "damage": 40, "speed": 11.0,
		"projectile": "Projectile_81", "speed_mult": 1.0, "volley": 1, "volley_speed": 0.0, "proj_frames": 4, "life": 60.0,
		"gravity_px": 0.07, "gravity_delay": 20, "drag": 1.0, "drag_delay": 0, "range": 700.0,
	},
	{
		"id": "DrManFly", "sprite": "NPC_468", "frames": 20, "kind": 11,
		"hp": 500, "def": 24, "contact": 65,
		"cycle": 70, "fire": 35, "damage": 50, "speed": 7.5,
		"projectile": "Projectile_501", "speed_mult": 1.0, "volley": 1, "volley_speed": 0.0, "proj_frames": 1, "life": 60.0,
		"gravity_px": 0.2, "gravity_delay": 18, "drag": 0.995, "drag_delay": 18, "range": 400.0,
		"move_while_attacking": true,
	},
	{
		"id": "Paladin", "sprite": "NPC_290", "frames": 12, "kind": 12,
		"hp": 5000, "def": 50, "contact": 100,
		"cycle": 30, "fire": 15, "damage": 60, "speed": 9.0,
		"projectile": "Projectile_300", "speed_mult": 1.0, "volley": 1, "volley_speed": 0.0, "proj_frames": 1, "life": 60.0,
		"gravity_px": 0.2, "gravity_delay": 60, "drag": 0.99, "drag_delay": 60, "range": 700.0,
	},
]

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _clear_entities() -> void:
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_skeleton_and_goblin_archers_ai003_ranged_cycle() -> void:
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
	var roster: Array = ROSTER.duplicate()
	for i in range(1, 10):
		var suffix := "" if i == 1 else str(i)
		roster.append({
			"id": "Salamander" + suffix, "sprite": "NPC_%d" % (497 + i), "frames": 11, "kind": 5,
			"hp": 65, "def": 10, "contact": 18,
			"cycle": 70, "fire": 35, "damage": 14, "speed": 7.0,
			"projectile": "Projectile_572", "speed_mult": 1.0, "volley": 1, "volley_speed": 0.0, "proj_frames": 1, "life": 3.0,
			"gravity_px": 0.0, "gravity_delay": 0, "drag": 1.0, "drag_delay": 0, "range": 190.0,
		})
	for entry in roster:
		var type_id: String = str(entry["id"])
		await _clear_entities()
		world.SpawnManager.SpawnMinion(type_id, player.global_position + Vector3(0.0, 60.0, 0.0))
		var archer: Node = _find_enemy(type_id)
		assert_object(archer).override_failure_message("Failed to spawn " + type_id).is_not_null()
		if archer == null:
			continue
		archer.set_physics_process(false)
		if archer.has_node("Ai"):
			archer.get_node("Ai").set_physics_process(false)
		assert_bool(bool(archer.IsFighterRanged)).is_true()
		assert_int(int(archer.FighterRangedKind)).is_equal(int(entry["kind"]))
		assert_bool(bool(archer.IsFlying)).is_false()
		assert_int(int(archer.Health.MaxHealth)).is_equal(int(entry["hp"]))
		assert_int(int(archer.Health.Defense)).is_equal(int(entry["def"]))
		assert_int(int(archer.ContactDamage)).is_equal(int(entry["contact"]))
		var sprite = archer.get_node_or_null("Hd2dSprite")
		assert_object(sprite).override_failure_message(type_id + " missing Hd2dSprite").is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal(str(entry["sprite"]))
			assert_int(int(sprite.TotalFrames)).is_equal(int(entry["frames"]))

		# Open-air lane above terrain for deterministic LOS/aim.
		archer.global_position = player.global_position + Vector3(0.0, 60.0, 0.0)
		player.global_position = archer.global_position + Vector3(3.0, 0.0, 0.0)
		player.velocity = Vector3.ZERO
		archer.ForceFighterRangedGroundedForTest(true)
		archer.SetFighterRangedJitterForTest(0.0, 0.0, 0.0)
		archer.ResetFighterRangedStateForTest()

		# Start tick sets ai[1] = cycle; fire when ai[1] == fireTick.
		var pre_fire_ticks: int = int(entry["cycle"]) - int(entry["fire"])
		archer.AdvanceFighterRangedForTest(pre_fire_ticks)
		assert_int(int(archer.FighterRangedShotsFired)).override_failure_message(
			"%s must not fire before cooldown reaches fire tick" % type_id).is_equal(0)
		assert_int(int(archer.FighterRangedAttackDirection)).override_failure_message(
			"%s should be in attack state" % type_id).is_greater(0)
		assert_int(int(archer.FighterRangedAttackCooldown)).is_equal(int(entry["fire"]) + 1)
		archer.AdvanceFighterRangedForTest(1)
		var volley_count: int = int(entry.get("volley", 1))
		assert_int(int(archer.FighterRangedShotsFired)).override_failure_message(
			"%s should fire %d projectile(s) at ai[1] == %d" % [type_id, volley_count, int(entry["fire"])]).is_equal(volley_count)
		assert_int(int(archer.FighterRangedAttackCooldown)).is_equal(int(entry["fire"]))
		assert_int(int(archer.FighterRangedLastShotDamage)).is_equal(int(entry["damage"]))
		assert_str(str(archer.FighterRangedLastShotSprite)).is_equal(str(entry["projectile"]))
		var shot_px: Vector3 = archer.FighterRangedLastShotVelocityPxPerTick
		var shot_speed_px: float = float(entry["volley_speed"]) if volley_count > 1 else float(entry["speed"])
		assert_float(shot_px.length()).override_failure_message(
			"%s projectile speed" % type_id).is_equal_approx(shot_speed_px, 0.001)
		assert_bool(shot_px.x > 0.0).override_failure_message(
			"%s should aim toward player +X" % type_id).is_true()

		var projectiles := get_tree().get_nodes_in_group("boss_projectile")
		assert_int(projectiles.size()).override_failure_message(
			"%s projectile count" % type_id).is_equal(volley_count)
		var world_speed: float = shot_speed_px * float(entry["speed_mult"]) * 0.03125 * 60.0
		for projectile in projectiles:
			var arrow: Node = projectile
			assert_str(str(arrow.SpriteName)).is_equal(str(entry["projectile"]))
			assert_int(int(arrow.SpriteFrames)).is_equal(int(entry["proj_frames"]))
			assert_float(float(arrow.LifeSeconds)).is_equal_approx(float(entry["life"]), 0.001)
			assert_int(int(arrow.Damage)).is_equal(int(entry["damage"]))
			assert_float((arrow.Velocity as Vector3).length()).override_failure_message(
				"%s projectile world speed" % type_id).is_equal_approx(world_speed, 0.05)
			var gravity_px: float = float(entry["gravity_px"])
			if gravity_px > 0.0:
				assert_float(float(arrow.ArcGravity)).override_failure_message(
					"%s projectile gravity" % type_id).is_equal_approx(
						gravity_px * 0.03125 * 3600.0, 0.05)
				assert_float(float(arrow.ArcGravityDelaySeconds)).is_equal_approx(
					float(entry["gravity_delay"]) / 60.0, 0.001)
			else:
				assert_float(float(arrow.ArcGravity)).is_equal_approx(0.0, 0.0001)
				assert_float(float(arrow.ArcGravityDelaySeconds)).is_equal_approx(0.0, 0.0001)
			var drag: float = float(entry["drag"])
			if drag < 1.0:
				assert_float(float(arrow.DragPerSecond)).override_failure_message(
					"%s projectile drag" % type_id).is_equal_approx(-60.0 * log(drag), 0.01)
				assert_float(float(arrow.DragStartSeconds)).is_equal_approx(
					float(entry["drag_delay"]) / 60.0, 0.001)
			else:
				assert_float(float(arrow.DragPerSecond)).is_equal_approx(0.0, 0.0001)
			if str(entry["projectile"]) == "Projectile_300":
				assert_bool(bool(arrow.DisableTerrainCollision)).is_true()

		# Vanilla stops while attacking except DrManFly outside Solar Eclipse (flag17).
		player.global_position = archer.global_position + Vector3(2.5, 0.0, 0.0)
		archer.ResetFighterRangedStateForTest()
		archer.AdvanceFighterRangedForTest(1)
		assert_bool(int(archer.FighterRangedAttackDirection) > 0).is_true()
		var attack_velocity: Vector3 = archer.FighterRangedVelocityPxPerTick
		if bool(entry.get("move_while_attacking", false)):
			assert_float(attack_velocity.length()).override_failure_message(
				"%s should keep moving while attacking outside eclipse" % type_id).is_equal_approx(0.07, 0.01)
		else:
			assert_float(attack_velocity.length()).override_failure_message(
				"%s should stop while attacking" % type_id).is_equal_approx(0.0, 0.001)

		# Ground approach: 0.07 px/tick accel capped at 1 px/tick; no attack beyond spec range.
		var out_dist_world: float = (float(entry["range"]) + 20.0) * 0.03125
		player.global_position = archer.global_position + Vector3(out_dist_world, 0.0, 0.0)
		archer.ResetFighterRangedStateForTest()
		archer.AdvanceFighterRangedForTest(10)
		assert_int(int(archer.FighterRangedShotsFired)).is_equal(0)
		assert_int(int(archer.FighterRangedAttackDirection)).override_failure_message(
			"%s must not start attack outside %d px range" % [type_id, int(entry["range"])]).is_equal(0)
		var v10: Vector3 = archer.FighterRangedVelocityPxPerTick
		assert_float(v10.length()).override_failure_message(
			"%s 10-tick accel should be 0.7 px/tick" % type_id).is_equal_approx(0.7, 0.02)
		assert_bool(v10.x > 0.0).is_true()
		archer.AdvanceFighterRangedForTest(30)
		assert_float(archer.FighterRangedVelocityPxPerTick.length()).override_failure_message(
			"%s move speed cap" % type_id).is_equal_approx(1.0, 0.001)

		# Within range: starts attack; hit cancels attack and sets vanilla ai[1] = 30 cooldown.
		player.global_position = archer.global_position + Vector3(2.5, 0.0, 0.0)
		archer.ResetFighterRangedStateForTest()
		archer.AdvanceFighterRangedForTest(1)
		assert_bool(int(archer.FighterRangedAttackDirection) > 0).is_true()
		archer.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		assert_int(int(archer.FighterRangedAttackDirection)).override_failure_message(
			"%s hit must cancel attack" % type_id).is_equal(0)
		assert_int(int(archer.FighterRangedAttackCooldown)).override_failure_message(
			"%s hit must set ai[1] = 30" % type_id).is_equal(30)

	# Vanilla AI_003 50295-50303: Vortex stealth == 0 with no itemAnimation blocks
	# starting the archer attack cycle until stealth/item use allows it again.
	await _clear_entities()
	world.SpawnManager.SpawnMinion("SkeletonArcher", player.global_position + Vector3(0.0, 60.0, 0.0))
	var stealth_archer: Node = _find_enemy("SkeletonArcher")
	assert_object(stealth_archer).is_not_null()
	if stealth_archer != null:
		stealth_archer.set_physics_process(false)
		stealth_archer.global_position = player.global_position + Vector3(0.0, 60.0, 0.0)
		player.global_position = stealth_archer.global_position + Vector3(3.0, 0.0, 0.0)
		player.velocity = Vector3.ZERO
		player.SetStealthForTest(0.0)
		stealth_archer.ForceFighterRangedGroundedForTest(true)
		stealth_archer.SetFighterRangedJitterForTest(0.0, 0.0, 0.0)
		stealth_archer.ResetFighterRangedStateForTest()
		stealth_archer.AdvanceFighterRangedForTest(120)
		assert_int(int(stealth_archer.FighterRangedShotsFired)).override_failure_message(
			"Stealth 0 + no itemAnimation must block archer attack start").is_equal(0)
		assert_int(int(stealth_archer.FighterRangedAttackDirection)).is_equal(0)
		assert_int(int(stealth_archer.FighterRangedAttackCooldown)).is_equal(0)
		player.SetStealthForTest(0.5)
		stealth_archer.AdvanceFighterRangedForTest(1)
		assert_int(int(stealth_archer.FighterRangedAttackDirection)).override_failure_message(
			"Stealth > 0 should allow archer to start attack cycle").is_greater(0)
		assert_int(int(stealth_archer.FighterRangedShotsFired)).is_equal(0)
		player.SetStealthForTest(1.0)

	# Paladin Expert projectile damage uses GetAttackDamage_ForProjectiles(60, 45).
	await _clear_entities()
	world.SetWorldDifficulty("Expert")
	world.SpawnManager.SpawnMinion("Paladin", player.global_position + Vector3(0.0, 60.0, 0.0))
	var expert_paladin: Node = _find_enemy("Paladin")
	assert_object(expert_paladin).is_not_null()
	if expert_paladin != null:
		expert_paladin.set_physics_process(false)
		expert_paladin.global_position = player.global_position + Vector3(0.0, 60.0, 0.0)
		player.global_position = expert_paladin.global_position + Vector3(3.0, 0.0, 0.0)
		player.velocity = Vector3.ZERO
		expert_paladin.ForceFighterRangedGroundedForTest(true)
		expert_paladin.SetFighterRangedJitterForTest(0.0, 0.0, 0.0)
		expert_paladin.ResetFighterRangedStateForTest()
		expert_paladin.AdvanceFighterRangedForTest(16)
		assert_int(int(expert_paladin.FighterRangedShotsFired)).is_equal(1)
		assert_int(int(expert_paladin.FighterRangedLastShotDamage)).is_equal(45)
		var expert_projectiles := get_tree().get_nodes_in_group("boss_projectile")
		assert_int(expert_projectiles.size()).is_equal(1)
		if expert_projectiles.size() == 1:
			assert_int(int(expert_projectiles[0].Damage)).is_equal(45)
	world.SetWorldDifficulty("Classic")
	await _clear_entities()
	await Helper.dispose_world(self, world)
