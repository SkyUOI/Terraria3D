class_name TestBoomerangWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 boomerang / chakram family (Projectile.cs aiStyle 3):
# 12 items from Item.cs shoot values, return speeds/accels, extraUpdates,
# terrain reflection, local immunity and debuffs.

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
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in ["boomerang_projectile", "magic_projectile", "magic_hazard", "moon_event_enemy", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group_name):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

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

func _all(item_id: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("boomerang_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SourceItemId) == item_id:
			out.append(node)
	return out

func _single(item_id: String) -> Node:
	var all := _all(item_id)
	return all[0] if all.size() > 0 else null

func _use_melee(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.Mana = 500

func test_boomerang_sprites_exist() -> void:
	for sprite_id in [52, 6, 113, 867, 19, 33, 333, 1000, 272, 106, 301, 1052]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing copied boomerang sprite Projectile_%d.png" % sprite_id).is_true()

func test_boomerang_use_dispatch_and_vanilla_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	# item_id: [projectile_id, damage, use_ticks, speed_world, outbound_ticks, return_speed, return_accel, reflect, local, buff, buff_secs, buff_chance]
	var cases := {
		"WoodenBoomerang": [52, 10, 20, 12.1875, 30.0, 16.875, 0.75, false, false, "", 0.0, 0.0],
		"EnchantedBoomerang": [6, 17, 20, 18.75, 30.0, 16.875, 0.75, false, false, "", 0.0, 0.0],
		"IceBoomerang": [113, 21, 20, 21.5625, 30.0, 16.875, 0.75, false, false, "Frostburn", 3.0, 0.5],
		"Shroomerang": [867, 23, 20, 19.6875, 30.0, 16.875, 0.75, false, false, "", 0.0, 0.0],
		"Flamarang": [19, 49, 20, 26.25, 30.0, 37.5, 2.8125, false, false, "OnFire", 6.0, 0.5],
		"ThornChakram": [33, 25, 15, 26.25, 30.0, 33.75, 2.25, true, false, "Poisoned", 7.0, 0.5],
		"FruitcakeChakram": [333, 19, 15, 20.625, 30.0, 22.5, 1.125, false, false, "", 0.0, 0.0],
		"Trimarang": [1000, 21, 20, 21.5625, 30.0, 17.8125, 0.75, false, false, "", 0.0, 0.0],
		"Bananarang": [272, 45, 11, 30.0, 30.0, 37.5, 2.8125, false, false, "", 0.0, 0.0],
		"LightDisc": [106, 60, 14, 30.0, 45.0, 30.0, 2.25, true, false, "", 0.0, 0.0],
		"PaladinsHammer": [301, 100, 15, 78.75, 20.0, 84.375, 50.625, false, true, "BrokenArmor", 1.5, 1.0],
		"Axearang": [1052, 20, 20, 19.6875, 30.0, 16.875, 0.75, false, false, "", 0.0, 0.0],
	}
	for item_id in cases:
		await _clear_combat()
		var e = cases[item_id]
		await _use_melee(player, item_id)
		player.UseSelectedItem()
		assert_int(int(player.Mana)).override_failure_message(
			"%s should be a melee weapon (no mana)" % item_id).is_equal(500)
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			"%s use cooldown should be %d ticks" % [item_id, int(e[2])]).is_equal_approx(
				float(e[2]) / 60.0, 0.005)
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			"%s should not be consumed" % item_id).is_equal(1)
		var spawned := _all(item_id)
		assert_int(spawned.size()).override_failure_message(
			"%s UseSelectedItem should spawn one boomerang" % item_id).is_equal(1)
		if spawned.size() != 1:
			continue
		var proj = spawned[0]
		assert_str(str(proj.SpriteName)).override_failure_message(
			"%s sprite" % item_id).is_equal("Projectile_%d" % int(e[0]))
		assert_int(int(proj.Damage)).override_failure_message(
			"%s damage" % item_id).is_equal(int(e[1]))
		assert_float(proj.Velocity.length()).override_failure_message(
			"%s initial speed" % item_id).is_equal_approx(float(e[3]), 0.02)
		assert_float(proj.OutboundTicks).override_failure_message(
			"%s outbound ticks" % item_id).is_equal_approx(float(e[4]), 0.01)
		assert_float(proj.ReturnSpeedWorld).override_failure_message(
			"%s return speed" % item_id).is_equal_approx(float(e[5]), 0.02)
		assert_float(proj.ReturnAccelPerTick).override_failure_message(
			"%s return accel" % item_id).is_equal_approx(float(e[6]), 0.02)
		assert_bool(proj.ReflectOutboundOnTerrain).override_failure_message(
			"%s reflect" % item_id).is_equal(bool(e[7]))
		assert_bool(proj.UsesLocalImmunity).override_failure_message(
			"%s local immunity" % item_id).is_equal(bool(e[8]))
		assert_str(str(proj.HitBuffId)).override_failure_message(
			"%s hit buff" % item_id).is_equal(str(e[9]))
		if str(e[9]) != "":
			assert_float(proj.HitBuffSeconds).override_failure_message(
				"%s buff duration" % item_id).is_equal_approx(float(e[10]), 0.01)
			assert_float(proj.HitBuffChance).override_failure_message(
				"%s buff chance" % item_id).is_equal_approx(float(e[11]), 0.01)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_boomerang_flight_return_and_enemy_hit() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	var target_pos: Vector3 = cam.global_position - cam.global_basis.z.normalized() * 4.0
	var dummy = _spawn_dummy(world, target_pos)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_melee(player, "EnchantedBoomerang")
	player.UseSelectedItem()
	var proj = _single("EnchantedBoomerang")
	assert_object(proj).override_failure_message("Enchanted Boomerang did not spawn").is_not_null()
	if proj != null:
		assert_bool(proj.IsReturning).is_false()
		var saw_returning := false
		for _i in range(180):
			await get_tree().physics_frame
			if not is_instance_valid(proj) or proj.is_queued_for_deletion():
				break
			if bool(proj.IsReturning):
				saw_returning = true
				break
		assert_bool(saw_returning).override_failure_message(
			"Boomerang should enter return phase after outbound ticks").is_true()
		# Vanilla boomerangs keep outward momentum briefly before return steering turns them around.
		var steered_back := false
		if saw_returning:
			for _i in range(80):
				await get_tree().physics_frame
				if not is_instance_valid(proj) or proj.is_queued_for_deletion():
					break
				var to_owner: Vector3 = player.global_position + Vector3.UP * 1.1 - proj.global_position
				if proj.Velocity.dot(to_owner) > 0.0:
					steered_back = true
					break
			assert_bool(steered_back).override_failure_message(
				"Returning boomerang should steer back to owner").is_true()
		# Continue until it returns to the owner and despawns.
		for _i in range(240):
			await get_tree().physics_frame
			if not is_instance_valid(proj) or proj.is_queued_for_deletion():
				break
		assert_bool(not is_instance_valid(proj) or proj.is_queued_for_deletion()).override_failure_message(
			"Boomerang should despawn after reaching the owner").is_true()
	assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
		"Boomerang should hit the dummy for 17 (or crit 34)").is_less(hp_before)
	assert_int(int(player.CountInventoryItem("EnchantedBoomerang"))).is_equal(1)
	await _clear_combat()
	if is_instance_valid(dummy):
		dummy.queue_free()
	await Helper.dispose_world(self, world)

func test_boomerang_terrain_reflection_and_wall_return() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ground_pos := player.global_position
	await _stage(player)
	await _clear_combat()
	# Thorn Chakram-like reflector keeps flying outward after bouncing off the floor.
	var reflector = load("res://src/items/BoomerangProjectile.cs").new()
	reflector.OwnerPlayer = player
	reflector.SourceItemId = "ThornChakram"
	reflector.Damage = 1
	reflector.OutboundTicks = 180.0
	reflector.ReturnSpeedWorld = 16.0
	reflector.ReturnAccelPerTick = 0.75
	reflector.CollisionRadius = 0.5
	reflector.ReflectOutboundOnTerrain = true
	reflector.Velocity = Vector3(0.0, -12.0, 0.0)
	world.add_child(reflector)
	reflector.global_position = ground_pos + Vector3(0.0, 2.5, 0.0)
	for _i in range(45):
		await get_tree().physics_frame
		if int(reflector.Bounces) >= 1:
			break
	assert_int(int(reflector.Bounces)).override_failure_message(
		"Reflecting boomerang should bounce off terrain").is_greater_equal(1)
	assert_bool(reflector.IsReturning).override_failure_message(
		"Reflecting boomerang should stay in outbound phase").is_false()
	assert_bool(reflector.Velocity.y > 0.0).override_failure_message(
		"Reflecting boomerang should reflect upward").is_true()
	await _clear_combat()
	# Normal boomerang reverses into return phase when hitting a wall/floor.
	var reverser = load("res://src/items/BoomerangProjectile.cs").new()
	reverser.OwnerPlayer = player
	reverser.SourceItemId = "WoodenBoomerang"
	reverser.Damage = 1
	reverser.OutboundTicks = 180.0
	reverser.ReturnSpeedWorld = 16.0
	reverser.ReturnAccelPerTick = 0.75
	reverser.CollisionRadius = 0.5
	reverser.ReflectOutboundOnTerrain = false
	reverser.Velocity = Vector3(0.0, -12.0, 0.0)
	world.add_child(reverser)
	reverser.global_position = ground_pos + Vector3(0.0, 2.5, 0.0)
	for _i in range(45):
		await get_tree().physics_frame
		if bool(reverser.IsReturning):
			break
	assert_bool(reverser.IsReturning).override_failure_message(
		"Non-reflecting boomerang should enter return phase on terrain hit").is_true()
	assert_int(int(reverser.Bounces)).is_greater_equal(1)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_paladins_hammer_local_immunity_and_broken_armor() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	var target_pos: Vector3 = cam.global_position - cam.global_basis.z.normalized() * 3.0
	var dummy = _spawn_dummy(world, target_pos)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _use_melee(player, "PaladinsHammer")
	player.UseSelectedItem()
	var hammer = _single("PaladinsHammer")
	assert_object(hammer).override_failure_message("Paladin's Hammer did not spawn").is_not_null()
	if hammer != null:
		assert_bool(hammer.UsesLocalImmunity).is_true()
		assert_float(hammer.LocalHitCooldownSeconds).is_equal_approx(10.0 / 60.0, 0.01)
		assert_bool(hammer.ZeroVelocityOnReturn).is_true()
		assert_float(hammer.CollisionRadius).is_equal_approx(1.3, 0.01)
	for _i in range(20):
		await get_tree().physics_frame
		if dummy.HasDebuff("BrokenArmor"):
			break
	assert_bool(dummy.HasDebuff("BrokenArmor")).override_failure_message(
		"Paladin's Hammer should apply Broken Armor for 90 ticks").is_true()
	var taken := hp_before - int(dummy.Health.CurrentHealth)
	assert_bool(taken >= 85).override_failure_message(
		"Paladin's Hammer should deal at least 100 ±15%% damage, got %d" % taken).is_true()
	await _clear_combat()
	if is_instance_valid(dummy):
		dummy.queue_free()
	await Helper.dispose_world(self, world)
