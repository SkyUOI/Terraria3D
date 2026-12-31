class_name TestRangedSpecialWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 special ranged weapons:
# Shotgun (534), Tactical Shotgun (679), Quad-Barrel Shotgun (4703), Onyx Blaster (3788),
# Minishark (98), Megashark (533), Sniper Rifle (1254), Uzi (1265), Pulse Bow (2223).
# Projectiles: Bullet 14, BulletHighVelocity 242, PulseBolt 357, BlackBolt 661.

func _spawn_world() -> Array:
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
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.Mana = 500
	player.ManaMax = 500
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearWeaponHitImmunityForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _stage(player: CharacterBody3D) -> Camera3D:
	player.global_position = player.global_position + Vector3(0.0, 27.0, -10.0)
	for _i in range(4):
		await get_tree().physics_frame
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	player.SetThirdPersonView(false)
	player.velocity = Vector3.ZERO
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in ["special_ranged_projectile", "ranged_projectile", "arrow_projectile",
			"vanilla_sword_projectile", "magic_projectile", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group_name):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _clear_ammo(player: CharacterBody3D) -> void:
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)

func _use_weapon(player: CharacterBody3D, item_id: String, ammo_id: String, ammo_count: int = 50) -> void:
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem(item_id, 1)
	player.GiveItem(ammo_id, ammo_count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.velocity = Vector3.ZERO
	player.Mana = 500

func _projectiles(item_id: String = "", projectile_id: int = -1) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("special_ranged_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if item_id != "" and str(node.SourceItemId) != item_id:
			continue
		if projectile_id >= 0 and int(node.ProjectileId) != projectile_id:
			continue
		out.append(node)
	return out

func _forward(cam: Camera3D) -> Vector3:
	return -cam.global_basis.z.normalized()

func _right(cam: Camera3D) -> Vector3:
	return cam.global_basis.x.normalized()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn weapon test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
	return dummy

func _spawn_wall(world: Node, cam: Camera3D, forward: Vector3, distance: float) -> StaticBody3D:
	var wall := StaticBody3D.new()
	wall.name = "SpecialRangedTestWall"
	var shape_node := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(8.0, 8.0, 0.5)
	shape_node.shape = box
	wall.add_child(shape_node)
	world.add_child(wall)
	wall.global_position = cam.global_position + forward * distance
	wall.look_at(cam.global_position, Vector3.UP)
	await get_tree().physics_frame
	await get_tree().physics_frame
	return wall

func _is_base_or_crit(damage: int, base_damage: int) -> bool:
	return damage == base_damage or damage == base_damage * 2

func test_ranged_special_sprites_exist() -> void:
	for sprite_id in [14, 242, 357, 661]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing copied ranged projectile sprite Projectile_%d.png" % sprite_id).is_true()

func test_ranged_special_use_selected_item_dispatch_and_vanilla_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	# item: [primary proj, bullet proj, black bolt?, base dmg incl. default ammo, kb incl. default ammo,
	#        use ticks, extra updates, life, pierce, sprite, speed world, spread speed tolerance,
	#        exact pellet count or 0 for 4-5 random]
	var cases := {
		"Shotgun": [14, 14, false, 31, 8.5, 45, 1, 5.0, 1, "Projectile_14", 41.25, 4.0, 0],
		"TacticalShotgun": [14, 14, false, 43, 9.0, 34, 1, 5.0, 1, "Projectile_14", 37.5, 4.0, 6],
		"QuadBarrelShotgun": [14, 14, false, 21, 8.5, 55, 1, 5.0, 1, "Projectile_14", 41.25, 4.0, 8],
		"OnyxBlaster": [14, 14, true, 31, 8.5, 48, 1, 5.0, 1, "Projectile_14", 41.25, 5.0, 4],
		"Minishark": [14, 14, false, 13, 2.0, 8, 1, 5.0, 1, "Projectile_14", 41.25, 2.5, 1],
		"Megashark": [14, 14, false, 32, 3.0, 7, 1, 5.0, 1, "Projectile_14", 52.5, 3.0, 1],
		"SniperRifle": [242, 242, false, 207, 10.0, 36, 7, 1.25, 3, "Projectile_242", 300.0, 0.1, 1],
		"Uzi": [242, 242, false, 37, 5.5, 9, 7, 1.25, 3, "Projectile_242", 255.0, 20.0, 1],
		"PulseBow": [357, 357, false, 85, 5.0, 20, 2, 600.0 / 180.0, 6, "Projectile_357", 60.46875, 0.1, 1],
	}
	player.UseHeldOverrideForTest = true
	for item_id in cases:
		await _clear_combat()
		var e = cases[item_id]
		var ammo_id := "WoodenArrow" if item_id == "PulseBow" else "MusketBall"
		await _use_weapon(player, item_id, ammo_id, 50)
		player.UseSelectedItem()
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			"%s should not be consumed" % item_id).is_equal(1)
		var ammo_left := int(player.CountInventoryItem(ammo_id))
		if item_id == "Minishark" or item_id == "Megashark":
			assert_bool(ammo_left >= 49 and ammo_left <= 50).override_failure_message(
				"%s should save ammo with vanilla chance" % item_id).is_true()
		else:
			assert_int(ammo_left).override_failure_message(
				"%s should consume exactly one %s" % [item_id, ammo_id]).is_equal(49)
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			"%s use cooldown should be %d ticks" % [item_id, int(e[5])]).is_equal_approx(
				float(e[5]) / 60.0, 0.006)
		var spawned := _projectiles(item_id)
		var primary := _projectiles(item_id, int(e[0]))
		if bool(e[2]):
			assert_int(spawned.size()).override_failure_message(
				"%s should spawn 4 bullets + 1 Black Bolt" % item_id).is_equal(5)
			assert_int(primary.size()).override_failure_message(
				"%s should spawn 4 projectile 14 bullets" % item_id).is_equal(4)
			var bolts := _projectiles(item_id, 661)
			assert_int(bolts.size()).override_failure_message(
				"%s should spawn one Black Bolt 661" % item_id).is_equal(1)
			assert_int(int(player.SpecialRangedBlackBoltsSpawned)).is_equal(1)
			if bolts.size() == 1:
				var bolt = bolts[0]
				assert_bool(str(bolt.SpriteName) == "Projectile_661").is_true()
				assert_bool(bool(bolt.ExplodeOnDeath)).is_true()
				assert_bool(_is_base_or_crit(int(bolt.Damage), 62)).override_failure_message(
					"Onyx Black Bolt damage should be 2x (24+7)=62 or crit 124, got %d" % int(bolt.Damage)).is_true()
				assert_float(float(bolt.Knockback)).is_equal_approx(8.5, 0.01)
				assert_int(int(bolt.ExtraUpdates)).is_equal(1)
				assert_float(float(bolt.LifeSeconds)).is_equal_approx(40.0 / 120.0, 0.005)
				assert_int(int(bolt.PierceRemaining)).is_equal(1)
				assert_float(float(bolt.ExplosionRadius)).is_equal_approx(2.5, 0.001)
				assert_float(bolt.Velocity.length()).is_equal_approx(53.625, 0.02)
				assert_float(absf(bolt.Velocity.dot(forward))).is_equal_approx(53.625, 0.02)
				assert_bool(bool(bolt.BounceOnTerrain)).is_false()
		else:
			var expected_count := int(e[12])
			if expected_count == 0:
				assert_int(spawned.size()).override_failure_message(
					"%s should spawn 4 or 5 pellets" % item_id).is_between(4, 5)
			else:
				assert_int(spawned.size()).override_failure_message(
					"%s should spawn %d projectiles" % [item_id, expected_count]).is_equal(expected_count)
			assert_int(primary.size()).is_equal(spawned.size())
		for proj in primary:
			assert_str(str(proj.SpriteName)).override_failure_message(
				"%s sprite" % item_id).is_equal(str(e[9]))
			assert_int(int(proj.ProjectileId)).is_equal(int(e[0]))
			assert_bool(_is_base_or_crit(int(proj.Damage), int(e[3]))).override_failure_message(
				"%s damage expected %d, got %d" % [item_id, int(e[3]), int(proj.Damage)]).is_true()
			assert_float(float(proj.Knockback)).override_failure_message(
				"%s knockback (weapon + ammo)" % item_id).is_equal_approx(float(e[4]), 0.02)
			assert_int(int(proj.ExtraUpdates)).override_failure_message(
				"%s extraUpdates" % item_id).is_equal(int(e[6]))
			assert_float(float(proj.LifeSeconds)).override_failure_message(
				"%s lifetime" % item_id).is_equal_approx(float(e[7]), 0.02)
			assert_int(int(proj.PierceRemaining)).override_failure_message(
				"%s starting pierce" % item_id).is_equal(int(e[8]))
			var forward_speed: float = proj.Velocity.dot(forward)
			assert_float(forward_speed).override_failure_message(
				"%s forward speed expected %.3f, got %.3f" % [item_id, float(e[10]), forward_speed]).is_equal_approx(
					float(e[10]), maxf(0.5, float(e[11])))
			if item_id != "Shotgun" and item_id != "TacticalShotgun" and item_id != "QuadBarrelShotgun" \
					and item_id != "OnyxBlaster":
				assert_float(forward_speed).override_failure_message(
					"%s should fire along aim direction" % item_id).is_greater(0.0)
			if item_id == "QuadBarrelShotgun":
				assert_float(primary[0].Velocity.dot(forward)).override_failure_message(
					"Quad-Barrel center bullet should be exact").is_equal_approx(41.25, 0.02)
			if item_id == "PulseBow":
				assert_bool(bool(proj.BounceOnTerrain)).is_true()
				assert_float(float(proj.HitDamageDecay)).is_equal_approx(0.8, 0.001)
				assert_float(float(proj.BounceDamageDecay)).is_equal_approx(0.9, 0.001)
				assert_bool(get_tree().get_nodes_in_group("arrow_projectile").has(proj)).override_failure_message(
					"Pulse Bow projectile should retain arrow_projectile group compatibility").is_true()
	player.UseHeldOverrideForTest = false
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_ranged_special_no_ammo_does_not_fire() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("Shotgun", 1)
	assert_bool(player.SelectItemById("Shotgun")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(_projectiles("Shotgun").size()).override_failure_message(
		"Shotgun must not fire without bullet ammo").is_equal(0)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(45.0 / 60.0, 0.006)
	await Helper.dispose_world(self, world)

func test_onyx_blaster_black_bolt_explodes_and_damages_nearby_enemies() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	var right := _right(cam)
	await _clear_combat()
	var wall = await _spawn_wall(world, cam, forward, 2.5)
	var center := cam.global_position + forward * 3.8 - Vector3.UP * 0.7
	var dummy_a = _spawn_dummy(world, center + right * 1.1)
	var dummy_b = _spawn_dummy(world, center - right * 1.1)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_a := int(dummy_a.Health.CurrentHealth)
	var hp_b := int(dummy_b.Health.CurrentHealth)
	await _use_weapon(player, "OnyxBlaster", "MusketBall", 10)
	player.UseSelectedItem()
	var bolts := _projectiles("OnyxBlaster", 661)
	assert_int(bolts.size()).is_equal(1)
	if bolts.size() == 1:
		var bolt = bolts[0]
		assert_float(float(bolt.ExplosionRadius)).is_equal_approx(2.5, 0.001)
		var exploded := false
		for _i in range(120):
			await get_tree().physics_frame
			if not is_instance_valid(bolt) or bool(bolt.HasExploded):
				exploded = true
				break
		assert_bool(exploded).override_failure_message(
			"Onyx Black Bolt should detonate on the test wall").is_true()
	assert_int(int(dummy_a.Health.CurrentHealth)).override_failure_message(
		"Onyx Black Bolt AoE should damage nearby left dummy").is_less(hp_a)
	assert_int(int(dummy_b.Health.CurrentHealth)).override_failure_message(
		"Onyx Black Bolt AoE should damage nearby right dummy").is_less(hp_b)
	if dummy_a != null and is_instance_valid(dummy_a):
		dummy_a.queue_free()
	if dummy_b != null and is_instance_valid(dummy_b):
		dummy_b.queue_free()
	if wall != null and is_instance_valid(wall):
		wall.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_pulse_bow_enemy_hit_decays_damage() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	var dummy = _spawn_dummy(world, cam.global_position + forward * 1.8 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_weapon(player, "PulseBow", "WoodenArrow", 20)
	player.UseSelectedItem()
	var bolts := _projectiles("PulseBow", 357)
	assert_int(bolts.size()).is_equal(1)
	if bolts.size() == 1:
		var bolt = bolts[0]
		var initial_damage := int(bolt.Damage)
		assert_bool(_is_base_or_crit(initial_damage, 85)).override_failure_message(
			"Pulse Bolt initial damage should be 85 or crit 170, got %d" % initial_damage).is_true()
		var hit := false
		for _i in range(90):
			await get_tree().physics_frame
			if not is_instance_valid(bolt):
				break
			if int(bolt.HitCount) >= 1:
				hit = true
				break
		assert_bool(hit).override_failure_message("Pulse Bolt should hit the dummy").is_true()
		if hit:
			assert_int(int(bolt.Damage)).override_failure_message(
				"Pulse Bolt damage should decay by 0.8 on enemy hit").is_equal(int(initial_damage * 0.8))
			assert_int(int(bolt.PierceRemaining)).is_equal(5)
			assert_bool(bool(bolt.Finished)).is_false()
	assert_int(int(dummy.Health.CurrentHealth)).is_less(hp_before)
	if dummy != null and is_instance_valid(dummy):
		dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_pulse_bow_bounces_off_wall_decays_damage_and_keeps_pierce() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	await _clear_combat()
	var wall = await _spawn_wall(world, cam, forward, 2.5)
	await _use_weapon(player, "PulseBow", "WoodenArrow", 20)
	player.UseSelectedItem()
	var bolts := _projectiles("PulseBow", 357)
	assert_int(bolts.size()).is_equal(1)
	if bolts.size() == 1:
		var bolt = bolts[0]
		var initial_damage := int(bolt.Damage)
		assert_bool(_is_base_or_crit(initial_damage, 85)).is_true()
		assert_float(proj_forward_dot(bolt.Velocity, forward)).is_greater(50.0)
		var bounced := false
		for _i in range(90):
			await get_tree().physics_frame
			if not is_instance_valid(bolt):
				break
			if int(bolt.BounceCount) >= 1:
				bounced = true
				break
		assert_bool(bounced).override_failure_message("Pulse Bolt should bounce off the wall").is_true()
		if bounced and is_instance_valid(bolt):
			assert_int(int(bolt.BounceCount)).is_equal(1)
			assert_int(int(bolt.Damage)).override_failure_message(
				"Pulse Bolt damage should decay by 0.9 on tile bounce").is_equal(int(initial_damage * 0.9))
			assert_int(int(bolt.PierceRemaining)).is_equal(5)
			assert_float(proj_forward_dot(bolt.Velocity, forward)).override_failure_message(
				"Pulse Bolt velocity should reflect away from the wall").is_less(0.0)
			assert_bool(bool(bolt.Finished)).is_false()
	if wall != null and is_instance_valid(wall):
		wall.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func proj_forward_dot(velocity: Vector3, forward: Vector3) -> float:
	return velocity.dot(forward)

func _assert_high_velocity_pierces_three(player: CharacterBody3D, world: Node, cam: Camera3D, item_id: String) -> void:
	await _clear_combat()
	var forward := _forward(cam)
	var start := cam.global_position
	var dummies: Array = []
	var hp_before: Array = []
	for i in range(3):
		var pos := start + forward * (3.0 + i * 1.4) - Vector3.UP * 0.7
		var dummy = _spawn_dummy(world, pos)
		dummies.append(dummy)
		hp_before.append(int(dummy.Health.CurrentHealth))
	await get_tree().physics_frame
	await get_tree().physics_frame
	await _use_weapon(player, item_id, "MusketBall", 10)
	player.UseSelectedItem()
	assert_int(_projectiles(item_id, 242).size()).override_failure_message(
		"%s should fire Projectile 242" % item_id).is_equal(1)
	var hit_all := false
	for _i in range(90):
		await get_tree().physics_frame
		var all_hit := true
		for i in range(dummies.size()):
			if int(dummies[i].Health.CurrentHealth) >= int(hp_before[i]):
				all_hit = false
				break
		if all_hit:
			hit_all = true
			break
	assert_bool(hit_all).override_failure_message(
		"%s Projectile 242 should pierce and hit all three lined-up dummies" % item_id).is_true()
	for dummy in dummies:
		if dummy != null and is_instance_valid(dummy):
			dummy.queue_free()
	await _clear_combat()

func test_sniper_and_uzi_use_high_velocity_piercing_bullets() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _assert_high_velocity_pierces_three(player, world, cam, "SniperRifle")
	await _assert_high_velocity_pierces_three(player, world, cam, "Uzi")
	await Helper.dispose_world(self, world)

func test_minishark_and_megashark_ammo_save_and_rapid_fire() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	assert_float(float(player.GetSpecialRangedAmmoSaveChanceForTest("Minishark"))).is_equal_approx(1.0 / 3.0, 0.001)
	assert_float(float(player.GetSpecialRangedAmmoSaveChanceForTest("Megashark"))).is_equal_approx(0.5, 0.001)
	# Fire 40 shots of each with 80 ammo; both vanilla save chances must actually trigger.
	var specs := {
		"Minishark": {"use": 8.0 / 60.0, "min_consumed": 8, "max_consumed": 38, "speed": 41.25},
		"Megashark": {"use": 7.0 / 60.0, "min_consumed": 4, "max_consumed": 37, "speed": 52.5},
	}
	for item_id in specs:
		await _clear_combat()
		await _use_weapon(player, item_id, "MusketBall", 80)
		var shots := 40
		for _i in range(shots):
			player.UseSelectedItem()
		assert_int(_projectiles(item_id).size()).override_failure_message(
			"%s should spawn one bullet per shot" % item_id).is_equal(shots)
		assert_int(int(player.SpecialRangedVolleysFired)).is_greater_equal(shots)
		var remaining := int(player.CountInventoryItem("MusketBall"))
		var consumed := 80 - remaining
		assert_int(consumed).override_failure_message(
			"%s consumed %d of %d shots" % [item_id, consumed, shots]).is_between(
				int(specs[item_id]["min_consumed"]), int(specs[item_id]["max_consumed"]))
		assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(
			float(specs[item_id]["use"]), 0.006)
		for proj in _projectiles(item_id):
			assert_float(proj.Velocity.length()).override_failure_message(
				"%s bullet speed" % item_id).is_equal_approx(
					float(specs[item_id]["speed"]), 4.0)
			break
		await _clear_combat()
	await Helper.dispose_world(self, world)

func test_special_ammo_damage_speed_priority_and_endless() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	# Silver Bullet: 9 damage, +4.5 shootSpeed, consumed once.
	await _clear_combat()
	await _use_weapon(player, "Shotgun", "SilverBullet", 3)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("SilverBullet"))).is_equal(2)
	var pellets := _projectiles("Shotgun", 981)
	assert_bool(pellets.size() >= 4 and pellets.size() <= 5).is_true()
	if pellets.size() >= 1:
		var p = pellets[0]
		assert_bool(_is_base_or_crit(int(p.Damage), 33)).override_failure_message(
			"Shotgun + Silver Bullet damage should be 24+9=33 or 66, got %d" % int(p.Damage)).is_true()
		assert_float(p.Velocity.dot(forward)).is_equal_approx(43.125, 0.05)
	# Ammo slots take priority over main inventory bullets.
	await _clear_combat()
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem("Shotgun", 1)
	player.GiveItem("MusketBall", 5)
	player.SetAmmoSlotForTest(0, "CrystalBullet", 5, 0)
	assert_bool(player.SelectItemById("Shotgun")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(player.GetSpecialRangedAmmoSlotAmountForTest(0))).override_failure_message(
		"Crystal Bullet in ammo slot should be consumed").is_equal(4)
	assert_int(int(player.CountInventoryItem("MusketBall"))).override_failure_message(
		"Main-inventory Musket Balls should stay untouched while ammo slot has bullets").is_equal(5)
	var crystal_pellets := _projectiles("Shotgun", 89)
	if crystal_pellets.size() >= 1:
		assert_bool(_is_base_or_crit(int(crystal_pellets[0].Damage), 33)).is_true()
		assert_float(crystal_pellets[0].Velocity.dot(forward)).is_equal_approx(45.0, 0.05)
	# Endless Musket Pouch is never consumed.
	await _clear_combat()
	await _use_weapon(player, "Minishark", "EndlessMusketPouch", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("EndlessMusketPouch"))).override_failure_message(
		"Endless Musket Pouch must not be consumed").is_equal(1)
	var minigun_bullets := _projectiles("Minishark", 14)
	assert_int(minigun_bullets.size()).is_equal(1)
	if minigun_bullets.size() == 1:
		assert_bool(_is_base_or_crit(int(minigun_bullets[0].Damage), 13)).is_true()
	# Endless Quiver is never consumed and Pulse Bow uses WoodenArrow value (5 damage, 3 speed).
	await _clear_combat()
	await _use_weapon(player, "PulseBow", "EndlessQuiver", 1)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("EndlessQuiver"))).override_failure_message(
		"Endless Quiver must not be consumed").is_equal(1)
	var pulse_bolts := _projectiles("PulseBow", 357)
	assert_int(pulse_bolts.size()).is_equal(1)
	if pulse_bolts.size() == 1:
		assert_bool(_is_base_or_crit(int(pulse_bolts[0].Damage), 85)).is_true()
		assert_float(pulse_bolts[0].Velocity.dot(forward)).is_equal_approx(60.46875, 0.02)
	await _clear_combat()
	await Helper.dispose_world(self, world)
