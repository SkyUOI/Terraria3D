class_name TestThrownKnivesPoisonedBoneShadowflame
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 thrown knives:
# - PoisonedKnife 287: useTime 15 autoReuse consumable, shootSpeed 12, damage 14,
#   KB 2.4, Projectile 54 aiStyle2 width12 penetrate2 ranged; 50% chance Poisoned
#   (buff 20) for 600 ticks (10s).
# - BoneDagger 3379: useTime 14 autoReuse consumable, shootSpeed 10, damage 14,
#   KB 1.5, Projectile 599 aiStyle2 width22 penetrate6 ranged.
# - ShadowFlameKnife 3054: reusable thrown melee weapon, useTime 12, shootSpeed 13,
#   damage 43, crit +3, KB 5.75, Projectile 497 aiStyle2 width30 penetrate3 melee;
#   gravity +0.5 / drag 0.99 after 30 ticks; on entity hit while penetrate != 1
#   reflects velocity * -0.9 and resets ai[0] = 25; applies ShadowFlame (buff 153)
#   for 60-180 ticks (1-3s).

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
	assert_object(dummy).override_failure_message("Failed to spawn thrown knife dummy").is_not_null()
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

func test_poisoned_knife_and_bone_dagger_stats_consumption_and_poison() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()
	for sprite_id in [54, 497, 599]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing thrown knife sprite Projectile_%d.png" % sprite_id).is_true()

	# Poisoned Knife: useTime 15, damage 14, KB 2.4, speed 12, pierce 2.
	player.ResetThrownConsumablesForTest()
	_select(player, "PoisonedKnife", 5)
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 15.0 / 60.0, "Poisoned Knife useTime 15 ticks")
	assert_int(int(player.CountInventoryItem("PoisonedKnife"))).override_failure_message(
		"Poisoned Knife should consume one per throw").is_equal(4)
	assert_int(int(player.ThrownConsumableShotsForTest)).is_equal(1)
	var poisoned_shots := _projectiles_for("PoisonedKnife")
	assert_int(poisoned_shots.size()).is_equal(1)
	var pk = poisoned_shots[0] if poisoned_shots.size() == 1 else null
	assert_object(pk).is_not_null()
	if pk != null:
		assert_str(str(pk.SpriteName)).is_equal("Projectile_54")
		assert_int(int(pk.SpriteFrames)).is_equal(1)
		assert_int(int(pk.Damage)).is_equal(14)
		_close(pk.Velocity.length(), 12.0 * 1.875, "Poisoned Knife speed 12 px/tick")
		assert_bool(pk.Velocity.normalized().dot(forward) > 0.99).is_true()
		assert_int(int(pk.PierceRemaining)).is_equal(2)
		assert_float(float(pk.Knockback)).is_equal_approx(2.4, 0.001)
		_close(float(pk.LifeSeconds), 60.0, "Poisoned Knife timeLeft 3600")
		_close(float(pk.GravityScale), 0.4 * (0.5 / 16.0) * 3600.0 / 9.8, "Poisoned Knife gravity 0.4", 0.005)
		_close(float(pk.GravityDelaySeconds), 20.0 / 60.0, "Poisoned Knife gravity after 20 ticks", 0.001)
		assert_float(float(pk.AirDragPerTick)).is_equal_approx(0.97, 0.001)
		_close(float(pk.MaxFallSpeed), 32.0 * 1.875, "Poisoned Knife max fall 32 px/tick")
		assert_bool(bool(pk.DieOnTerrain)).is_true()
		assert_str(str(pk.HitBuffId)).is_equal("Poisoned")
		assert_float(float(pk.HitBuffSeconds)).is_equal_approx(10.0, 0.001)
		assert_float(float(pk.HitBuffChance)).is_equal_approx(0.5, 0.001)
	await _clear_combat()

	# Bone Throwing Knife: useTime 14, damage 14, KB 1.5, speed 10, pierce 6.
	_select(player, "BoneDagger", 5)
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 14.0 / 60.0, "Bone Throwing Knife useTime 14 ticks")
	assert_int(int(player.CountInventoryItem("BoneDagger"))).override_failure_message(
		"Bone Throwing Knife should consume one per throw").is_equal(4)
	var bone_shots := _projectiles_for("BoneDagger")
	assert_int(bone_shots.size()).is_equal(1)
	var bd = bone_shots[0] if bone_shots.size() == 1 else null
	assert_object(bd).is_not_null()
	if bd != null:
		assert_str(str(bd.SpriteName)).is_equal("Projectile_599")
		assert_int(int(bd.SpriteFrames)).is_equal(1)
		assert_int(int(bd.Damage)).is_equal(14)
		_close(bd.Velocity.length(), 10.0 * 1.875, "Bone Throwing Knife speed 10 px/tick")
		assert_int(int(bd.PierceRemaining)).is_equal(6)
		assert_float(float(bd.Knockback)).is_equal_approx(1.5, 0.001)
		_close(float(bd.LifeSeconds), 60.0, "Bone Throwing Knife timeLeft 3600")
		_close(float(bd.GravityScale), 0.4 * (0.5 / 16.0) * 3600.0 / 9.8, "Bone Throwing Knife gravity 0.4", 0.005)
		_close(float(bd.GravityDelaySeconds), 20.0 / 60.0, "Bone Throwing Knife gravity after 20 ticks", 0.001)
		assert_bool(bool(bd.DieOnTerrain)).is_true()
		assert_str(str(bd.HitBuffId)).is_equal("")
	await _clear_combat()

	# Poisoned Knife hit applies Poisoned for 10s (deterministic hit buff roll).
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "PoisonedKnife", 2)
	player.UseSelectedItem()
	var live_shots := _projectiles_for("PoisonedKnife")
	var shot = live_shots[0] if live_shots.size() > 0 else null
	if shot != null:
		shot.HitBuffChance = 1.0
	var hp_before := int(dummy.Health.CurrentHealth) if dummy != null else 0
	var hit := false
	for _i in range(120):
		await get_tree().physics_frame
		if dummy != null and int(dummy.Health.CurrentHealth) < hp_before \
				and bool(dummy.HasDebuff("Poisoned")):
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Poisoned Knife should hit dummy and apply Poisoned 10s").is_true()
	if dummy != null:
		var remaining := float(dummy.GetDebuffRemaining("Poisoned"))
		assert_float(remaining).is_between(9.0, 10.0)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_shadowflame_knife_stats_reflect_and_debuff() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()

	_select(player, "ShadowFlameKnife", 1)
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 12.0 / 60.0, "Shadowflame Knife useTime 12 ticks")
	assert_int(int(player.CountInventoryItem("ShadowFlameKnife"))).override_failure_message(
		"Shadowflame Knife must not be consumed").is_equal(1)
	assert_int(int(player.ShadowFlameKnivesThrownForTest)).is_equal(1)
	var knives := _projectiles_for("ShadowFlameKnife")
	assert_int(knives.size()).is_equal(1)
	var knife = knives[0] if knives.size() == 1 else null
	assert_object(knife).is_not_null()
	if knife == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(knife.SpriteName)).is_equal("Projectile_497")
	assert_int(int(knife.SpriteFrames)).is_equal(1)
	assert_int(int(knife.Damage)).is_equal(43)
	_close(knife.Velocity.length(), 13.0 * 1.875, "Shadowflame Knife speed 13 px/tick")
	assert_bool(knife.Velocity.normalized().dot(forward) > 0.99).is_true()
	assert_int(int(knife.PierceRemaining)).is_equal(3)
	assert_float(float(knife.Knockback)).is_equal_approx(5.75, 0.001)
	_close(float(knife.LifeSeconds), 60.0, "Shadowflame Knife timeLeft 3600")
	_close(float(knife.GravityScale), 0.5 * (0.5 / 16.0) * 3600.0 / 9.8, "Shadowflame Knife gravity 0.5", 0.005)
	_close(float(knife.GravityDelaySeconds), 30.0 / 60.0, "Shadowflame Knife gravity after 30 ticks", 0.001)
	assert_float(float(knife.AirDragPerTick)).is_equal_approx(0.99, 0.001)
	_close(float(knife.MaxFallSpeed), 32.0 * 1.875, "Shadowflame Knife max fall 32 px/tick")
	assert_bool(bool(knife.ReflectOnEntityHit)).is_true()
	assert_float(float(knife.EntityHitVelocityScale)).is_equal_approx(0.9, 0.001)
	assert_bool(bool(knife.ResetGravityDelayOnEntityHit)).is_true()
	assert_float(float(knife.EntityHitGravityDelayTicks)).is_equal_approx(25.0, 0.001)
	assert_str(str(knife.HitBuffId)).is_equal("ShadowFlame")
	assert_float(float(knife.HitBuffSeconds)).is_equal_approx(1.0, 0.001)
	assert_float(float(knife.HitBuffSecondsMax)).is_equal_approx(3.0, 0.001)
	assert_bool(bool(knife.DieOnTerrain)).is_true()
	await _clear_combat()

	# Hit dummy: damage + ShadowFlame 1-3s + velocity reflected *-0.9 and pierce 3 -> 2.
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.2 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "ShadowFlameKnife", 1)
	player.UseSelectedItem()
	var shots := _projectiles_for("ShadowFlameKnife")
	var live = shots[0] if shots.size() > 0 else null
	var hp_before := int(dummy.Health.CurrentHealth) if dummy != null else 0
	var hit := false
	for _i in range(120):
		await get_tree().physics_frame
		if dummy != null and int(dummy.Health.CurrentHealth) < hp_before:
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"Shadowflame Knife should hit dummy").is_true()
	if dummy != null:
		assert_bool(bool(dummy.HasDebuff("ShadowFlame"))).override_failure_message(
			"Shadowflame Knife should apply ShadowFlame").is_true()
		var remaining := float(dummy.GetDebuffRemaining("ShadowFlame"))
		assert_float(remaining).is_between(1.0, 3.0)
	if live != null and is_instance_valid(live):
		assert_bool(bool(live.Finished)).override_failure_message(
			"Shadowflame Knife pierce 3 must survive its first hit").is_false()
		assert_int(int(live.PierceRemaining)).is_equal(2)
		var outgoing: Vector3 = live.Velocity.normalized()
		assert_bool(outgoing.dot(forward) < -0.5).override_failure_message(
			"Shadowflame Knife should reflect backwards * -0.9 on entity hit, dot=%.3f" % outgoing.dot(forward)).is_true()
		_close(live.Velocity.length(), 13.0 * 1.875 * 0.9, "Reflected velocity magnitude * 0.9", 0.15)
	await _clear_combat()
	await Helper.dispose_world(self, world)
