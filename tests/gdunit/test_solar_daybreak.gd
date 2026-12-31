class_name TestSolarDaybreak
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2:
# - Daybreak 3543: useTime 16, autoReuse, noMelee melee, shootSpeed 10, damage 150,
#   KB 5, Projectile 636 aiStyle113 thrown spear (gravity +0.15 / drag 0.995 after
#   45 ticks). On hit sticks to target for 5s (300 ticks), deals 100 DPS true damage
#   per spear, max 8 attached per target, applies Daybreak (buff 189) 5s. Expiry /
#   death / oldest eviction kills it and spawns Projectile 953 expanding solar
#   explosion: scale 0.85-2.0, width=height 52*scale px, Damage() once, KB 10,
#   re-applies Daybreak 5s.
# - SolarEruption 3473: useTime 20, channel autoReuse noMelee melee, shootSpeed 24,
#   damage 105, KB 2, held Projectile 611 30-tick solar chain: 6-tick local immunity,
#   applies Daybreak 5s, spawns Projectile 612 explosion on hit every 4 ticks with
#   scale 0.85-2.0, damage same, KB 10, Daybreak 5s.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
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
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetThrownConsumablesForTest()
	player.ResetSolarDaybreakForTest()
	player.ClearWeaponHitImmunityForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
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
	for group_name in ["magic_projectile", "magic_hazard", "solar_eruption", "moon_event_enemy", "enemy", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _select(player: CharacterBody3D, item_id: String, count: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn solar weapon dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.DefensePenalty = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _projectiles_for(item_id: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.SourceItemId) == item_id:
			out.append(node)
	return out

func _close(actual: float, expected: float, message: String, epsilon: float = 0.002) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func test_daybreak_spear_attach_dps_and_explosion() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()
	for sprite_id in [611, 612, 636, 953]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing Solar/Daybreak sprite Projectile_%d.png" % sprite_id).is_true()

	_select(player, "DayBreak", 1)
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 16.0 / 60.0, "Daybreak useTime 16 ticks")
	assert_int(int(player.CountInventoryItem("DayBreak"))).override_failure_message(
		"Daybreak must not be consumed").is_equal(1)
	assert_int(int(player.DaybreakSpearsThrownForTest)).is_equal(1)
	var spears := _projectiles_for("DayBreak")
	assert_int(spears.size()).is_equal(1)
	var spear = spears[0] if spears.size() == 1 else null
	assert_object(spear).is_not_null()
	if spear == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(spear.SpriteName)).is_equal("Projectile_636")
	assert_int(int(spear.SpriteFrames)).is_equal(1)
	assert_int(int(spear.Damage)).is_equal(150)
	_close(spear.Velocity.length(), 10.0 * 1.875, "Daybreak shootSpeed 10 px/tick")
	assert_bool(spear.Velocity.normalized().dot(forward) > 0.99).is_true()
	assert_int(int(spear.PierceRemaining)).is_equal(9999)
	assert_float(float(spear.Knockback)).is_equal_approx(5.0, 0.001)
	_close(float(spear.LifeSeconds), 30.0, "Daybreak spear timeLeft")
	_close(float(spear.GravityScale), 0.15 * (0.5 / 16.0) * 3600.0 / 9.8, "Daybreak gravity 0.15", 0.005)
	_close(float(spear.GravityDelaySeconds), 45.0 / 60.0, "Daybreak gravity after 45 ticks", 0.001)
	assert_float(float(spear.AirDragPerTick)).is_equal_approx(0.995, 0.001)
	assert_bool(bool(spear.DieOnTerrain)).is_true()
	assert_bool(bool(spear.AttachOnHit)).is_true()
	assert_float(float(spear.AttachDurationSeconds)).is_equal_approx(5.0, 0.001)
	assert_float(float(spear.AttachDamagePerSecond)).is_equal_approx(100.0, 0.001)
	assert_int(int(spear.AttachMaxPerTarget)).is_equal(8)
	assert_str(str(spear.AttachDebuffId)).is_equal("Daybreak")
	assert_float(float(spear.AttachDebuffSeconds)).is_equal_approx(5.0, 0.001)
	await _clear_combat()

	# Hit dummy: attach, Daybreak 5s, 100 DPS per attached spear.
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "DayBreak", 1)
	player.UseSelectedItem()
	var live_spears := _projectiles_for("DayBreak")
	var live = live_spears[0] if live_spears.size() > 0 else null
	var hp_before := int(dummy.Health.CurrentHealth) if dummy != null else 0
	var attached := false
	for _i in range(120):
		await get_tree().physics_frame
		if live != null and is_instance_valid(live) and bool(live.IsAttached) \
				and dummy != null and bool(dummy.HasDebuff("Daybreak")):
			attached = true
			break
	assert_bool(attached).override_failure_message(
		"Daybreak spear should stick to dummy and apply Daybreak").is_true()
	if dummy != null:
		var remaining := float(dummy.GetDebuffRemaining("Daybreak"))
		assert_float(remaining).is_between(4.0, 5.0)
	if live != null and is_instance_valid(live):
		assert_int(int(live.PierceRemaining)).is_greater_equal(1000)
		var dps_before := int(live.AttachedTotalDamage)
		for _i in range(60):
			await get_tree().physics_frame
		var dps_dealt := int(live.AttachedTotalDamage) - dps_before
		assert_int(dps_dealt).override_failure_message(
			"Daybreak spear should deal ~100 DPS true damage over 1s, got %d" % dps_dealt).is_between(75, 125)

	# Expire the attached spear: spawns Projectile 953 solar explosion with override scale 1.5.
	player.DaybreakExplosionScaleOverrideForTest = 1.5
	var hp_before_explosion := int(dummy.Health.CurrentHealth) if dummy != null else 0
	if live != null and is_instance_valid(live):
		live.FinishProjectile()
	assert_int(int(player.DaybreakExplosionsSpawnedForTest)).is_equal(1)
	var explosions := _projectiles_for("DaybreakExplosion")
	assert_int(explosions.size()).is_equal(1)
	var blast = explosions[0] if explosions.size() == 1 else null
	assert_object(blast).is_not_null()
	if blast != null:
		assert_str(str(blast.SpriteName)).is_equal("Projectile_953")
		assert_int(int(blast.SpriteFrames)).is_equal(5)
		assert_bool(bool(blast.HasExploded)).is_true()
		assert_int(int(blast.ExplosionsTriggered)).is_equal(1)
		assert_int(int(blast.ExplosionHits)).is_greater_equal(1)
		assert_int(int(blast.ExplosionDamage)).is_equal(150)
		assert_float(float(blast.ExplosionKnockback)).is_equal_approx(10.0, 0.001)
		assert_str(str(blast.ExplosionBuffId)).is_equal("Daybreak")
		assert_float(float(blast.ExplosionBuffSeconds)).is_equal_approx(5.0, 0.001)
		_close(float(blast.ExplosionRadius), 26.0 * 1.5 * (0.5 / 16.0), "Daybreak explosion radius 52*scale px")
	if dummy != null:
		assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
			"Daybreak explosion should damage dummy").is_less(hp_before_explosion)
		assert_bool(bool(dummy.HasDebuff("Daybreak"))).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_solar_eruption_sweep_daybreak_and_explosion() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	player.SolarExplosionScaleOverrideForTest = 1.25
	var dummy = _spawn_dummy(world, player.global_position + Vector3(3.5, 0.4, 0.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth) if dummy != null else 0
	var player_pos := player.global_position
	_select(player, "SolarEruption", 1)
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 20.0 / 60.0, "Solar Eruption useTime 20 ticks")
	assert_int(int(player.CountInventoryItem("SolarEruption"))).is_equal(1)
	assert_int(int(player.SolarEruptionsCastForTest)).is_equal(1)
	var sweeps := get_tree().get_nodes_in_group("solar_eruption")
	assert_int(sweeps.size()).is_equal(1)
	var sweep = sweeps[0] if sweeps.size() == 1 else null
	assert_object(sweep).is_not_null()
	if sweep == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(int(sweep.Damage)).is_equal(105)
	assert_float(float(sweep.Knockback)).is_equal_approx(2.0, 0.001)
	_close(float(sweep.DurationSeconds), 0.5, "Solar Eruption Projectile 611 30-tick life")
	_close(float(sweep.LocalHitCooldownSeconds), 6.0 / 60.0, "Solar Eruption local immunity 6 ticks")
	assert_float(float(sweep.BeamLength)).is_equal_approx(10.0, 0.001)
	var angle_start := float(sweep.SweepAngle)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(absf(float(sweep.SweepAngle) - angle_start) > 0.01).is_true()

	var hit := false
	for _i in range(45):
		await get_tree().physics_frame
		if dummy != null and int(dummy.Health.CurrentHealth) < hp_before \
				and bool(dummy.HasDebuff("Daybreak")):
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Solar Eruption sweep should hit dummy and apply Daybreak").is_true()
	assert_bool(player.global_position.distance_to(player_pos) < 0.2).is_true()
	assert_int(int(sweep.HitsRegistered)).is_greater_equal(1)
	assert_str(str(sweep.LastHitTypeId)).is_not_equal("")
	if dummy != null:
		var remaining := float(dummy.GetDebuffRemaining("Daybreak"))
		assert_float(remaining).is_between(4.0, 5.0)

	assert_int(int(sweep.ExplosionsSpawned)).is_greater_equal(1)
	assert_int(int(player.SolarExplosionsSpawnedForTest)).is_greater_equal(1)
	var explosions := _projectiles_for("SolarEruptionExplosion")
	assert_int(explosions.size()).is_greater_equal(1)
	var blast = explosions[0] if explosions.size() > 0 else null
	if blast != null:
		assert_str(str(blast.SpriteName)).is_equal("Projectile_612")
		assert_int(int(blast.SpriteFrames)).is_equal(5)
		assert_bool(bool(blast.HasExploded)).is_true()
		assert_int(int(blast.ExplosionHits)).is_greater_equal(1)
		assert_int(int(blast.ExplosionDamage)).is_equal(105)
		assert_float(float(blast.ExplosionKnockback)).is_equal_approx(10.0, 0.001)
		assert_str(str(blast.ExplosionBuffId)).is_equal("Daybreak")
		_close(float(blast.ExplosionRadius), 26.0 * 1.25 * (0.5 / 16.0), "Solar explosion radius 52*scale px")

	var expired := false
	for _i in range(90):
		await get_tree().physics_frame
		if get_tree().get_nodes_in_group("solar_eruption").size() == 0:
			expired = true
			break
	assert_bool(expired).override_failure_message(
		"Solar Eruption Projectile 611 should expire after 30 ticks").is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)
