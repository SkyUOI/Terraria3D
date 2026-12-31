class_name TestRemainingMagicWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 final four magic weapons:
# - Magical Harp (494, Projectiles 76-78, aiStyle 21)
# - Shadowbeam Staff (1444, Projectile 294, aiStyle 48)
# - Soul Drain (3006, Projectile 476, aiStyle 185)
# - Toxic Flask (3105, Projectile 510 -> gas clouds 511-513, aiStyle 92)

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
	player.Health = 100000
	player.HealthMax = 100000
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
	for group_name in ["magic_projectile", "magic_hazard", "magic_beam_projectile", "summon_minion", "yoyo_projectile", "moon_event_enemy", "dropped_item"]:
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
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SourceItemId) == item_id:
			out.append(node)
	return out

func _single(item_id: String) -> Node:
	var all := _all(item_id)
	return all[0] if all.size() > 0 else null

func _use_item(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func test_sprites_exist() -> void:
	for sprite_id in [76, 77, 78, 476, 510, 511, 512, 513]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing copied projectile sprite Projectile_%d.png" % sprite_id).is_true()

func test_remaining_magic_weapons_dispatch_and_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	var cases := {
		"MagicalHarp": [5, 12],
		"ShadowbeamStaff": [7, 15],
		"SoulDrain": [10, 12],
		"ToxicFlask": [30, 45],
	}
	for item_id in cases:
		await _clear_combat()
		var expected_cost := int(cases[item_id][0])
		var expected_ticks := int(cases[item_id][1])
		assert_int(int(player.GetMagicManaCost(item_id))).override_failure_message(
			"%s cost" % item_id).is_equal(expected_cost)
		await _use_item(player, item_id)
		player.Mana = 500
		player.UseSelectedItem()
		assert_int(int(player.Mana)).override_failure_message(
			"%s mana consumed" % item_id).is_equal(500 - expected_cost)
		var spawned := _all(item_id)
		assert_int(spawned.size()).override_failure_message(
			"%s UseSelectedItem should spawn one projectile" % item_id).is_equal(1)
		assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
			"%s use cooldown" % item_id).is_equal_approx(expected_ticks / 60.0, 0.005)
		if spawned.size() == 1:
			var proj = spawned[0]
			match item_id:
				"MagicalHarp":
					assert_bool(str(proj.SpriteName) in ["Projectile_76", "Projectile_77", "Projectile_78"]).is_true()
					assert_int(proj.PierceRemaining).is_equal(5)
					assert_float(proj.LifeSeconds).is_equal_approx(3.0, 0.01)
					assert_bool(proj.BounceOnTerrain).is_true()
					assert_int(proj.MaxTerrainBounces).is_equal(-1)
					assert_float(proj.TerrainBounceDamping).is_equal_approx(1.0, 0.01)
					assert_bool(proj.UsesLocalNPCImmunity).is_true()
					assert_float(proj.LocalHitCooldownSeconds).is_equal_approx(30.0 / 60.0, 0.01)
					assert_float(proj.LinearDecelerationPerTick).is_greater(0.0)
					assert_bool(float(proj.LinearDecelerationFloor) > 0.0 and float(proj.LinearDecelerationFloor) <= 5.63).is_true()
					assert_bool(proj.Velocity.length() > float(proj.LinearDecelerationFloor)).is_true()
				"ShadowbeamStaff":
					assert_float(proj.VisualDuration).is_equal_approx(0.2, 0.01)
					assert_float(proj.MaxDistance).is_equal_approx(56.25, 0.01)
					var beam_dmg := int(proj.Damage)
					assert_bool(beam_dmg == 80 or beam_dmg == 160).override_failure_message(
						"Shadowbeam Staff damage should be 80 (or crit 160), got %d" % beam_dmg).is_true()
				"SoulDrain":
					assert_str(str(proj.HitBuffId)).is_equal("SoulDrain")
					assert_float(proj.HitBuffSeconds).is_equal_approx(0.5, 0.01)
					assert_float(proj.CollisionRadius).is_equal_approx(3.125, 0.01)
					assert_float(proj.LifeSeconds).is_equal_approx(3.0 / 60.0, 0.01)
					assert_int(proj.PierceRemaining).is_greater(1000000)
					assert_bool(proj.DieOnTerrain).is_false()
				"ToxicFlask":
					assert_str(str(proj.SpriteName)).is_equal("Projectile_510")
					assert_float(proj.Velocity.length()).is_equal_approx(26.25, 0.01)
					assert_float(proj.GravityScale).is_equal_approx(0.4 * 112.5 / 9.8, 0.02)
					assert_float(proj.GravityDelaySeconds).is_equal_approx(20.0 / 60.0, 0.01)
					assert_float(proj.AirDragPerTick).is_equal_approx(0.97, 0.01)
					assert_float(proj.MaxFallSpeed).is_equal_approx(60.0, 0.01)
					assert_float(proj.LifeSeconds).is_equal_approx(60.0, 0.01)
					assert_int(proj.PierceRemaining).is_equal(1)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_shadowbeam_staff_hitscan_and_terrain_ricochet() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ground_pos := player.global_position
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	# Dummy placed 4 units ahead of the camera ray.
	var target_pos: Vector3 = cam.global_position - cam.global_basis.z.normalized() * 4.0
	var dummy = _spawn_dummy(world, target_pos)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	player.Mana = 500
	await _use_item(player, "ShadowbeamStaff")
	player.UseSelectedItem()
	var beam = _single("ShadowbeamStaff")
	assert_object(beam).override_failure_message("Shadowbeam Staff beam was not spawned").is_not_null()
	for _i in range(3):
		await get_tree().physics_frame
	if beam != null and is_instance_valid(beam):
		assert_bool(beam.TraceDone).is_true()
		assert_int(beam.PathPointCount).is_greater_equal(2)
		assert_float(beam.TracedDistance).is_greater(0.0)
		assert_int(beam.HitCount).override_failure_message(
			"Beam should hit the dummy in its path").is_greater_equal(1)
	assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
		"Shadowbeam Staff should deal 80 (or 160 crit)").is_less(hp_before)
	await _clear_combat()

	# Direct beam ricochet off real voxel terrain: shoot downward from 3 units above floor.
	var bouncer = load("res://src/items/MagicBeamProjectile.cs").new()
	bouncer.OwnerPlayer = player
	bouncer.SourceItemId = "ShadowbeamStaff"
	bouncer.Damage = 1
	bouncer.Direction = Vector3.DOWN
	bouncer.MaxDistance = 10.0
	bouncer.VisualDuration = 1.0
	bouncer.CollisionRadius = 0.5
	world.add_child(bouncer)
	bouncer.global_position = ground_pos + Vector3(0.0, 3.0, 0.0)
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(bouncer.TraceDone).is_true()
	assert_int(bouncer.RicochetCount).override_failure_message(
		"Shadowbeam should ricochet off terrain").is_greater_equal(1)
	assert_int(bouncer.PathPointCount).is_greater_equal(3)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_soul_drain_field_debuff_and_regen() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	var dummy = _spawn_dummy(world, player.global_position + Vector3(0.0, 1.0, -4.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.Health = 500
	player.HealthMax = 100000
	player.Mana = 500
	await _use_item(player, "SoulDrain")
	player.UseSelectedItem()
	var field = _single("SoulDrain")
	assert_object(field).override_failure_message("SoulDrain Projectile 476 field missing").is_not_null()
	# Move the dummy to the field's farthest reachable spawn point before physics processes hits.
	if field != null:
		dummy.global_position = field.global_position
	var hp_before := int(dummy.Health.CurrentHealth)
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(dummy.HasDebuff("SoulDrain")).override_failure_message(
		"Projectile 476 should apply Soul Drain (buff 151) for 30 ticks").is_true()
	if dummy.HasDebuff("SoulDrain"):
		assert_float(float(dummy.GetDebuffRemaining("SoulDrain"))).is_greater(0.3)
	var damage_taken := hp_before - int(dummy.Health.CurrentHealth)
	# Projectile 476: 35 ±15% (Main.DamageVar), or doubled on crit.
	assert_bool((damage_taken >= 30 and damage_taken <= 40) or
		(damage_taken >= 60 and damage_taken <= 80)).override_failure_message(
		"Soul Drain damage should be 35 ±15%% (or crit), got %d" % damage_taken).is_true()
	# While Soul Drain stays selected, debuffed enemies within 1100px give regen stacks.
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.SoulDrainStacks)).override_failure_message(
		"Soul Drain should have an active regen stack").is_greater_equal(1)
	var health_before_regen := int(player.Health)
	for _i in range(20):
		await get_tree().process_frame
	assert_int(int(player.Health)).override_failure_message(
		"Soul Drain regen should heal the player").is_greater(health_before_regen)
	assert_int(int(player.SoulDrainHealingTotal)).is_greater_equal(1)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_toxic_flask_shatter_and_gas_clouds() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.Mana = 500
	await _use_item(player, "ToxicFlask")
	player.UseSelectedItem()
	var flask = _single("ToxicFlask")
	assert_object(flask).override_failure_message("Toxic Flask Projectile 510 missing").is_not_null()
	if flask != null:
		flask.set_physics_process(false)
		flask.FinishProjectile()
		var spawned := int(flask.ToxicCloudsSpawned)
		assert_bool(spawned >= 20 and spawned <= 30).override_failure_message(
			"Toxic Flask should shatter into 20-30 gas clouds, got %d" % spawned).is_true()
		var clouds := _all("ToxicFlaskCloud")
		assert_int(clouds.size()).override_failure_message(
			"Gas cloud count should match shatter count").is_equal(spawned)
		if clouds.size() > 0:
			var cloud = clouds[0]
			assert_bool(str(cloud.SpriteName) in ["Projectile_511", "Projectile_512", "Projectile_513"]).is_true()
			assert_float(cloud.LifeSeconds).is_equal_approx(260.0 / 60.0, 0.01)
			assert_float(cloud.AirDragPerTick).is_equal_approx(0.96, 0.01)
			assert_int(cloud.PierceRemaining).is_greater(1000000)
			assert_bool(cloud.UsesStaticNPCImmunity).is_true()
			assert_float(cloud.StaticHitCooldownSeconds).is_equal_approx(10.0 / 60.0, 0.01)
			assert_bool(cloud.BounceOnTerrain).is_true()
			assert_bool(cloud.DieOnTerrain).is_true()
			var cloud_speed := float(cloud.Velocity.length())
			assert_bool(cloud_speed >= 0.1 and cloud_speed <= 3.8).override_failure_message(
				"Gas cloud speed %.3f outside 0.1..2 px/tick" % cloud_speed).is_true()
	await _clear_combat()

	# Real enemy impact path: flask collides and spawns clouds around the dummy.
	var dummy = _spawn_dummy(world, player.global_position + Vector3(0.0, 1.0, -4.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.Mana = 500
	await _use_item(player, "ToxicFlask")
	player.UseSelectedItem()
	var flask2 = _single("ToxicFlask")
	if flask2 != null:
		flask2.global_position = dummy.global_position
	var hp_before := int(dummy.Health.CurrentHealth)
	for _i in range(4):
		await get_tree().physics_frame
	assert_int(_all("ToxicFlaskCloud").size()).override_failure_message(
		"Toxic Flask impact should spawn gas clouds").is_greater_equal(20)
	assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
		"Toxic Flask should damage the enemy").is_less(hp_before)
	dummy.queue_free()
	await _clear_combat()
	await Helper.dispose_world(self, world)
