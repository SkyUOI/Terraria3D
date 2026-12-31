class_name TestThrownConsumables
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 thrown Weapon-category consumables:
# - Shuriken (42 / Projectile 3): damage 10, shootSpeed 9, useTime 15, pierce 4,
#   timeLeft 3600, aiStyle 2: +0.4 gravity / 0.97 drag after 20 ticks, dies on terrain.
# - ThrowingKnife (279 / Projectile 48): damage 12, KB 2, speed 10, useTime 15,
#   pierce 2, same aiStyle 2 motion.
# - SpikyBall (161 / Projectile 24): damage 16, KB 1, speed 5, useTime 15 autoReuse,
#   pierce 7, timeLeft 4800 (80s), aiStyle 14: +0.2 gravity after 5 ticks, terrain
#   bounce 0.5 (min 1 px/tick), ground drag 0.97.
# - Grenade (168 / Projectile 30), StickyGrenade (2586 / 397), BouncyGrenade (3116 / 517):
#   damage 60/60/65, KB 8, speed 5.5/5.5/6.5, useTime 45/45/40, fuse 180 ticks,
#   gravity +0.2 after 10 ticks, bounce 0.4 (sticky halts on contact), 128x128 px
#   (= 2.0 world radius) fuse explosion, dust 31 x20 + Item_14.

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
	for group_name in ["magic_projectile", "magic_hazard", "moon_event_enemy", "enemy", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _select(player: CharacterBody3D, item_id: String, count: int = 5) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn thrown weapon dummy").is_not_null()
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

func test_shuriken_and_throwing_knife_thrown_stats_and_pierce() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()

	for sprite_id in [3, 48, 24, 30, 397, 517]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing thrown consumable projectile sprite Projectile_%d.png" % sprite_id).is_true()

	# Shuriken: statistics, consumption, gravity/drag gate.
	player.ResetThrownConsumablesForTest()
	_select(player, "Shuriken", 5)
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 15.0 / 60.0, "Shuriken useTime 15 ticks")
	assert_int(int(player.CountInventoryItem("Shuriken"))).override_failure_message(
		"Shuriken should consume one per throw").is_equal(4)
	assert_int(int(player.ThrownConsumableShotsForTest)).is_equal(1)
	var shurikens := _projectiles_for("Shuriken")
	assert_int(shurikens.size()).is_equal(1)
	if shurikens.size() == 1:
		var s = shurikens[0]
		assert_str(str(s.SpriteName)).is_equal("Projectile_3")
		assert_int(int(s.SpriteFrames)).is_equal(1)
		assert_int(int(s.Damage)).is_equal(10)
		_close(s.Velocity.length(), 9.0 * 1.875, "Shuriken speed 9 px/tick")
		assert_bool(s.Velocity.normalized().dot(forward) > 0.99).is_true()
		assert_int(int(s.PierceRemaining)).is_equal(4)
		assert_float(float(s.Knockback)).is_equal_approx(0.0, 0.001)
		_close(float(s.LifeSeconds), 60.0, "Shuriken timeLeft 3600")
		_close(float(s.GravityScale), 0.4 * (0.5 / 16.0) * 3600.0 / 9.8, "Shuriken gravity 0.4", 0.005)
		_close(float(s.GravityDelaySeconds), 20.0 / 60.0, "Shuriken gravity after 20 ticks", 0.001)
		assert_float(float(s.AirDragPerTick)).is_equal_approx(0.97, 0.001)
		_close(float(s.MaxFallSpeed), 32.0 * 1.875, "Shuriken max fall 32 px/tick")
		assert_bool(bool(s.DieOnTerrain)).is_true()
		assert_bool(bool(s.BounceOnTerrain)).is_false()
		assert_int(int(s.FinishDustId)).is_equal(1)
		assert_int(int(s.FinishDustCount)).is_equal(10)
	await _clear_combat()

	# Throwing Knife: pierce 2, KB 2, speed 10.
	_select(player, "ThrowingKnife", 5)
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 15.0 / 60.0, "Throwing Knife useTime 15 ticks")
	assert_int(int(player.CountInventoryItem("ThrowingKnife"))).is_equal(4)
	var knives := _projectiles_for("ThrowingKnife")
	assert_int(knives.size()).is_equal(1)
	if knives.size() == 1:
		var k = knives[0]
		assert_str(str(k.SpriteName)).is_equal("Projectile_48")
		assert_int(int(k.Damage)).is_equal(12)
		_close(k.Velocity.length(), 10.0 * 1.875, "Throwing Knife speed 10 px/tick")
		assert_float(float(k.Knockback)).is_equal_approx(2.0, 0.001)
		assert_int(int(k.PierceRemaining)).is_equal(2)
		_close(float(k.GravityScale), 0.4 * (0.5 / 16.0) * 3600.0 / 9.8, "Throwing Knife gravity 0.4", 0.005)
		_close(float(k.GravityDelaySeconds), 20.0 / 60.0, "Throwing Knife gravity after 20 ticks", 0.001)
		assert_float(float(k.AirDragPerTick)).is_equal_approx(0.97, 0.001)
		assert_bool(bool(k.DieOnTerrain)).is_true()
	await _clear_combat()

	# Hit a dummy: Shuriken deals damage and keeps flying with pierce reduced 4 -> 3.
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "Shuriken", 2)
	player.UseSelectedItem()
	var shot = _projectiles_for("Shuriken")[0] if _projectiles_for("Shuriken").size() > 0 else null
	var hp_before := int(dummy.Health.CurrentHealth) if dummy != null else 0
	var hit := false
	for _i in range(90):
		await get_tree().physics_frame
		if dummy != null and int(dummy.Health.CurrentHealth) < hp_before:
			hit = true
			break
	assert_bool(hit).override_failure_message("Shuriken should hit dummy").is_true()
	if shot != null and is_instance_valid(shot):
		assert_bool(bool(shot.Finished)).override_failure_message(
			"Shuriken pierce 4 must survive its first hit").is_false()
		assert_int(int(shot.PierceRemaining)).override_failure_message(
			"Shuriken should decrement pierce after hit").is_equal(3)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_spiky_ball_vanilla_bounce_pierce_and_lifetime() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	player.ResetThrownConsumablesForTest()
	_select(player, "SpikyBall", 5)
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 15.0 / 60.0, "Spiky Ball useTime 15 ticks")
	assert_int(int(player.CountInventoryItem("SpikyBall"))).override_failure_message(
		"Spiky Ball should consume one per throw").is_equal(4)
	var balls := _projectiles_for("SpikyBall")
	assert_int(balls.size()).is_equal(1)
	if balls.size() == 1:
		var b = balls[0]
		assert_str(str(b.SpriteName)).is_equal("Projectile_24")
		assert_int(int(b.Damage)).is_equal(16)
		assert_float(float(b.Knockback)).is_equal_approx(1.0, 0.001)
		_close(b.Velocity.length(), 5.0 * 1.875, "Spiky Ball speed 5 px/tick")
		assert_int(int(b.PierceRemaining)).is_equal(7)
		_close(float(b.LifeSeconds), 80.0, "Spiky Ball timeLeft 4800 = 80s")
		_close(float(b.GravityScale), 0.2 * (0.5 / 16.0) * 3600.0 / 9.8, "Spiky Ball gravity 0.2", 0.005)
		_close(float(b.GravityDelaySeconds), 5.0 / 60.0, "Spiky Ball gravity after 5 ticks", 0.001)
		assert_bool(bool(b.BounceOnTerrain)).is_true()
		assert_int(int(b.MaxTerrainBounces)).is_equal(-1)
		assert_float(float(b.TerrainBounceDamping)).is_equal_approx(0.5, 0.001)
		assert_float(float(b.TerrainBounceMinSpeedPx)).is_equal_approx(1.0, 0.001)
		assert_float(float(b.TerrainGroundFrictionPerTick)).is_equal_approx(0.97, 0.001)
		assert_bool(bool(b.DieOnTerrain)).is_true()
		assert_bool(bool(b.ExplodeOnDeath)).is_false()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_grenades_fuse_physics_explosion_radius_and_variants() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()

	# [item, sprite, damage, speed_px, use_ticks, bouncy, sticky]
	var variants := [
		["Grenade", "Projectile_30", 60, 5.5, 45, true, false],
		["StickyGrenade", "Projectile_397", 60, 5.5, 45, false, true],
		["BouncyGrenade", "Projectile_517", 65, 6.5, 40, true, false],
	]
	for row in variants:
		var item_id := str(row[0])
		var sprite := str(row[1])
		var base_damage := int(row[2])
		var speed_px := float(row[3])
		var use_ticks := int(row[4])
		var bouncy := bool(row[5])
		var sticky := bool(row[6])
		await _clear_combat()
		_select(player, item_id, 5)
		player.UseSelectedItem()
		_close(float(player.GetUseCooldownForTest()), float(use_ticks) / 60.0,
			"%s useTime %d ticks" % [item_id, use_ticks])
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			"%s should consume one per throw" % item_id).is_equal(4)
		var proj_list := _projectiles_for(item_id)
		assert_int(proj_list.size()).is_equal(1)
		if proj_list.size() == 1:
			var p = proj_list[0]
			assert_str(str(p.SpriteName)).is_equal(sprite)
			assert_int(int(p.SpriteFrames)).is_equal(1)
			assert_int(int(p.Damage)).is_equal(base_damage)
			assert_float(float(p.Knockback)).is_equal_approx(8.0, 0.001)
			_close(p.Velocity.length(), speed_px * 1.875, "%s shootSpeed" % item_id)
			assert_bool(p.Velocity.normalized().dot(forward) > 0.99).is_true()
			_close(float(p.LifeSeconds), 3.0, "%s fuse 180 ticks" % item_id, 0.001)
			_close(float(p.GravityScale), 0.2 * (0.5 / 16.0) * 3600.0 / 9.8,
				"%s gravity 0.2" % item_id, 0.005)
			_close(float(p.GravityDelaySeconds), 10.0 / 60.0,
				"%s gravity after 10 ticks" % item_id, 0.001)
			_close(float(p.MaxFallSpeed), 16.0 * 1.875, "%s max fall 16 px/tick" % item_id)
			assert_bool(bool(p.BounceOnTerrain)).override_failure_message(
				"%s bounce=%s expected %s" % [item_id, str(p.BounceOnTerrain), str(bouncy)]).is_equal(bouncy)
			assert_bool(bool(p.StickOnTerrain)).override_failure_message(
				"%s sticky=%s expected %s" % [item_id, str(p.StickOnTerrain), str(sticky)]).is_equal(sticky)
			if bouncy:
				assert_float(float(p.TerrainBounceDamping)).is_equal_approx(0.4, 0.001)
			assert_bool(bool(p.DieOnTerrain)).is_true()
			assert_float(float(p.TerrainGroundFrictionPerTick)).is_equal_approx(0.97, 0.001)
			assert_bool(bool(p.IgnoreEntityHits)).is_true()
			assert_bool(bool(p.ExplodeOnDeath)).is_true()
			assert_float(float(p.ExplosionRadius)).is_equal_approx(2.0, 0.001)
			assert_int(int(p.ExplosionDamage)).is_equal(base_damage)
			assert_float(float(p.ExplosionKnockback)).is_equal_approx(8.0, 0.001)
			assert_int(int(p.FinishDustId)).is_equal(31)
			assert_int(int(p.FinishDustCount)).is_equal(20)

	# Fuse explosion AoE: 128x128 px radius (2.0 world) damages a nearby dummy,
	# not a far one; spin-off counters and explosion state update.
	await _clear_combat()
	var center = cam.global_position + forward * 2.4 - Vector3.UP * 0.7
	var near_dummy = _spawn_dummy(world, center)
	var far_dummy = _spawn_dummy(world, center + Vector3(4.5, 0.0, 0.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var center_pos: Vector3 = near_dummy.global_position + Vector3.UP * 0.7
	var far_hp := int(far_dummy.Health.CurrentHealth)
	var near_hp := int(near_dummy.Health.CurrentHealth)
	var grenade = player.ThrowThrownConsumableForTest(
		"Grenade", center_pos, Vector3.FORWARD, 60, 0)
	assert_object(grenade).is_not_null()
	if grenade != null:
		assert_int(int(grenade.ExplosionsTriggered)).is_equal(0)
		grenade.FinishProjectile()
		assert_int(int(grenade.ExplosionsTriggered)).override_failure_message(
			"Grenade fuse explosion should trigger once").is_equal(1)
		assert_bool(bool(grenade.HasExploded)).is_true()
		assert_int(int(grenade.ExplosionHits)).override_failure_message(
			"Grenade explosion should hit nearby dummy").is_greater_equal(1)
		assert_int(int(near_dummy.Health.CurrentHealth)).override_failure_message(
			"Near dummy should take explosion damage").is_less(near_hp)
		assert_int(int(far_dummy.Health.CurrentHealth)).override_failure_message(
			"Far dummy outside 2.0 world radius must not take damage").is_equal(far_hp)
		await get_tree().process_frame
	await _clear_combat()
	await Helper.dispose_world(self, world)
