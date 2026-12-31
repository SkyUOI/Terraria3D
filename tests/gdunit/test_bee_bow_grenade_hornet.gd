class_name TestBeeBowGrenadeHornet
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 remaining Queen Bee weapons:
# - BeesKnees (2888): bow useTime 23, damage 23, KB 3, speed 8; Wooden Arrow (1)
#   converts to Projectile 469: arrow gravity 0.1 after 15 updates, timeLeft 1200,
#   pierce 1; Kill_Inner spawns 3-6 Projectile 181/566 bees (odd loop slots 1/3),
#   spawned back 8px per slot, velocity old/6 + ±0.35 px/tick, beeDamage(dmg/3),
#   beeKB(0), ranged, penetrate 2.
# - Beenade (1130): thrown consumable, useTime 15, shootSpeed 6, damage 12, KB 1,
#   Projectile 183 aiStyle 14: gravity 0.2 after 5 updates, bounce 0.5, timeLeft 180,
#   pierce 1; Kill_Inner spawns 15-24 bees using beeDamage(projectile damage), KB 0.
# - HornetStaff (2364): summon staff useTime 22, damage 12, KB 2, minion Projectile 373
#   (3-frame 44x114 sheet); AI_062 fires Projectile 374 stingers at 10 px/tick,
#   timeLeft 300, gravity 0.1 after 15 updates, Poisoned buff 4-6s; strongBees
#   reduces fire interval 90 -> 70 ticks.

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
	player.ResetBeeWeaponsForTest()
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
	for group_name in ["magic_projectile", "magic_hazard", "special_arrow_projectile",
			"arrow_projectile", "summon_minion", "moon_event_enemy", "enemy", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _clear_ammo(player: CharacterBody3D) -> void:
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)

func _equip(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.EquipAccessory(item_id)).override_failure_message(
		"EquipAccessory failed for " + item_id).is_true()
	player.ClearMainInventory()

func _select(player: CharacterBody3D, item_id: String, count: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _arrows(projectile_id: int) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("special_arrow_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and not bool(node.Finished) and int(node.ProjectileId) == projectile_id:
			out.append(node)
	return out

func _projectiles_for(source_item_id: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.SourceItemId) == source_item_id:
			out.append(node)
	return out

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn bee weapon dummy").is_not_null()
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

func _assert_range(value: int, min_value: int, max_value: int, message: String) -> void:
	assert_bool(value >= min_value and value <= max_value).override_failure_message(
		"%s expected %d..%d, got %d" % [message, min_value, max_value, value]).is_true()

func test_bees_knees_bow_projectile_469_and_bee_burst() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()
	_clear_ammo(player)

	for sprite_id in [373, 374, 469, 183]:
		assert_bool(ResourceLoader.exists("res://resources/images/Projectile_%d.png" % sprite_id)).override_failure_message(
			"Missing bee weapon projectile sprite Projectile_%d.png" % sprite_id).is_true()

	# Wooden Arrow (1) converts to Projectile 469 with vanilla bow stats.
	player.ResetBeeWeaponsForTest()
	_select(player, "BeesKnees")
	player.GiveItem("WoodenArrow", 5)
	player.UseSelectedItem()
	assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
		"Bees Knees useTime 23 ticks").is_equal_approx(23.0 / 60.0, 0.006)
	assert_int(int(player.CountInventoryItem("WoodenArrow"))).is_equal(4)
	var arrows := _arrows(469)
	assert_int(arrows.size()).override_failure_message(
		"Bees Knees + WoodenArrow should fire Projectile 469").is_equal(1)
	if arrows.size() == 1:
		var a = arrows[0]
		assert_str(str(a.SpriteName)).is_equal("Projectile_469")
		assert_int(int(a.SpriteFrames)).is_equal(5)
		assert_int(int(a.TimeLeftUpdates)).is_equal(1200)
		assert_int(int(a.ExtraUpdates)).is_equal(0)
		assert_int(int(a.PierceRemaining)).is_equal(1)
		assert_int(int(a.Damage)).override_failure_message(
			"Bees Knees damage should be 23+5=28, got %d" % int(a.Damage)).is_equal(28)
		assert_float(float(a.Knockback)).is_equal_approx(5.0, 0.02)
		assert_float(a.Velocity.dot(forward)).override_failure_message(
			"Bees Knees + WoodenArrow forward speed expected %.4f" % ((8.0 + 3.0) * 1.875)).is_equal_approx(20.625, 0.05)
		assert_float(float(a.GravityPxPerUpdateSquared)).is_equal_approx(0.1, 0.0005)
		assert_int(int(a.GravityDelayUpdates)).is_equal(15)
		assert_bool(bool(a.SpawnBeesOnDeath)).is_true()
	await _clear_combat()

	# Non-WoodenArrow ammo keeps its own projectile and does not convert to 469.
	_clear_ammo(player)
	_select(player, "BeesKnees")
	player.GiveItem("FlamingArrow", 5)
	player.UseSelectedItem()
	assert_int(_arrows(2).size()).override_failure_message(
		"Bees Knees + FlamingArrow should keep Projectile 2").is_equal(1)
	assert_int(_arrows(469).size()).is_equal(0)
	await _clear_combat()

	# Hit dummy: arrow death spawns 3-6 weak ranged bees (penetrate 2).
	player.ResetBeeWeaponsForTest()
	_clear_ammo(player)
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "BeesKnees")
	player.GiveItem("WoodenArrow", 5)
	var hp_before := int(dummy.Health.CurrentHealth)
	player.UseSelectedItem()
	var hit := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(player.BeesKneesBeeBurstsForTest) >= 1 and int(dummy.Health.CurrentHealth) < hp_before:
			hit = true
			break
	assert_bool(hit).override_failure_message("Bees Knees arrow should hit dummy and spawn bees").is_true()
	assert_int(int(player.BeesKneesBeeBurstsForTest)).is_equal(1)
	var bees := _projectiles_for("BeesKnees")
	_assert_range(bees.size(), 3, 6, "Bees Knees bee count")
	for bee in bees:
		assert_str(str(bee.SpriteName)).is_equal("Projectile_181")
		assert_int(int(bee.PierceRemaining)).override_failure_message(
			"Bees Knees bees override penetrate to 2").is_equal(2)
		assert_float(float(bee.LifeSeconds)).is_equal_approx(10.0, 0.01)
		assert_float(float(bee.HomingSpeed)).is_equal_approx(11.25, 0.01)
		assert_float(float(bee.Knockback)).is_equal_approx(0.0, 0.001)
		_assert_range(int(bee.Damage), 9, 10, "Bees Knees weak bee damage")
	await _clear_combat()

	# Hive Pack strongBees: Projectile 566, penetrate 4, life 11s, 6.8 px/tick homing,
	# damage int(28/3)=9 + 1..3, knockback 0.5; count remains 3-6.
	_equip(player, "HiveBackpack")
	assert_bool(bool(player.StrongBeesActive)).is_true()
	player.ResetBeeWeaponsForTest()
	player.BeeProjectileTypeOverrideForTest = 566
	_clear_ammo(player)
	var dummy2 = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "BeesKnees")
	player.GiveItem("WoodenArrow", 5)
	player.UseSelectedItem()
	var strong_hit := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(player.BeesKneesBeeBurstsForTest) >= 1:
			strong_hit = true
			break
	assert_bool(strong_hit).override_failure_message("Strong Bees Knees arrow should spawn bees").is_true()
	var strong_bees := _projectiles_for("BeesKnees")
	_assert_range(strong_bees.size(), 3, 6, "Strong Bees Knees bee count")
	for bee in strong_bees:
		assert_str(str(bee.SpriteName)).is_equal("Projectile_566")
		assert_int(int(bee.PierceRemaining)).is_equal(2)
		assert_float(float(bee.LifeSeconds)).is_equal_approx(11.0, 0.01)
		assert_float(float(bee.HomingSpeed)).is_equal_approx(12.75, 0.01)
		assert_float(float(bee.Knockback)).is_equal_approx(0.5, 0.001)
		_assert_range(int(bee.Damage), 10, 12, "Bees Knees strong bee damage")
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_beenade_throw_projectile_183_fuse_and_bee_swarm() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()

	# Throw into a dummy: Projectile 183 hits (penetrate 1) and bursts 15-24 weak bees.
	player.ResetBeeWeaponsForTest()
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.2 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "Beenade", 5)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(0.0, 0.001)
	player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("Beenade"))).override_failure_message(
		"Beenade should consume one per throw").is_equal(4)
	assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
		"Beenade useTime 15 ticks").is_equal_approx(15.0 / 60.0, 0.006)
	assert_int(int(player.BeenadeThrowsForTest)).is_equal(1)
	var thrown := _projectiles_for("Beenade")
	assert_int(thrown.size()).is_equal(1)
	if thrown.size() == 1:
		var p = thrown[0]
		assert_str(str(p.SpriteName)).is_equal("Projectile_183")
		assert_int(int(p.SpriteFrames)).is_equal(1)
		assert_int(int(p.Damage)).is_equal(12)
		assert_bool(bool(p.ApplyDamageVariance)).is_true()
		assert_float(p.Velocity.length()).override_failure_message(
			"Beenade shootSpeed 6 px/tick = 11.25 world/s").is_equal_approx(11.25, 0.02)
		assert_float(p.Velocity.normalized().dot(forward)).is_greater(0.99)
		assert_float(float(p.LifeSeconds)).is_equal_approx(3.0, 0.001)
		assert_int(int(p.PierceRemaining)).is_equal(1)
		assert_float(float(p.Knockback)).is_equal_approx(1.0, 0.001)
		assert_float(float(p.GravityScale)).is_equal_approx(
			0.2 * (0.5 / 16.0) * 3600.0 / 9.8, 0.005)
		assert_float(float(p.GravityDelaySeconds)).is_equal_approx(5.0 / 60.0, 0.001)
		assert_bool(bool(p.BounceOnTerrain)).is_true()
		assert_int(int(p.MaxTerrainBounces)).is_equal(-1)
		assert_float(float(p.TerrainBounceDamping)).is_equal_approx(0.5, 0.001)
		assert_bool(bool(p.DieOnTerrain)).is_true()
	var hp_before := int(dummy.Health.CurrentHealth) if dummy != null else 0
	var burst := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(player.BeenadeBeeBurstsForTest) >= 1:
			burst = true
			break
	assert_bool(burst).override_failure_message("Beenade should burst into bees on hit").is_true()
	if dummy != null:
		assert_int(int(dummy.Health.CurrentHealth)).is_less(hp_before)
	assert_int(int(player.BeenadeBeeBurstsForTest)).is_equal(1)
	_assert_range(int(player.LastBeenadeBeeCount), 15, 24, "Beenade bee count")
	var bees := _projectiles_for("Beenade")
	assert_int(bees.size()).is_equal(int(player.LastBeenadeBeeCount))
	for bee in bees:
		assert_str(str(bee.SpriteName)).is_equal("Projectile_181")
		assert_int(int(bee.PierceRemaining)).is_equal(3)
		assert_float(float(bee.LifeSeconds)).is_equal_approx(10.0, 0.01)
		assert_float(float(bee.HomingSpeed)).is_equal_approx(11.25, 0.01)
		assert_float(float(bee.Knockback)).is_equal_approx(0.0, 0.001)
		_assert_range(int(bee.Damage), 12, 13, "Beenade weak bee damage")
	await _clear_combat()

	# Fuse expiration (FinishProjectile) also releases the swarm; calling finish twice
	# must not duplicate bees.
	player.ResetBeeWeaponsForTest()
	player.BeenadeBeeCountOverrideForTest = 3
	_select(player, "Beenade", 2)
	player.UseSelectedItem()
	var fuse_proj := _projectiles_for("Beenade")
	assert_int(fuse_proj.size()).is_equal(1)
	if fuse_proj.size() == 1:
		fuse_proj[0].FinishProjectile()
		assert_int(int(player.BeenadeBeeBurstsForTest)).is_equal(1)
		assert_int(int(player.LastBeenadeBeeCount)).is_equal(3)
		assert_int(_projectiles_for("Beenade").size()).is_equal(3)
		fuse_proj[0].FinishProjectile()
		assert_int(int(player.BeenadeBeeBurstsForTest)).is_equal(1)
	await _clear_combat()

	# Hive Pack strongBees: Projectile 566 bees with 13-15 damage, KB 0.5, pierce 4,
	# 11s life, 12.75 homing speed.
	_equip(player, "HiveBackpack")
	player.ResetBeeWeaponsForTest()
	player.BeeProjectileTypeOverrideForTest = 566
	player.BeenadeBeeCountOverrideForTest = 2
	_select(player, "Beenade", 2)
	player.UseSelectedItem()
	var strong_proj := _projectiles_for("Beenade")
	assert_int(strong_proj.size()).is_equal(1)
	if strong_proj.size() == 1:
		strong_proj[0].FinishProjectile()
	assert_int(int(player.BeenadeBeeBurstsForTest)).is_equal(1)
	var strong_bees := _projectiles_for("Beenade")
	assert_int(strong_bees.size()).is_equal(2)
	for bee in strong_bees:
		assert_str(str(bee.SpriteName)).is_equal("Projectile_566")
		assert_int(int(bee.PierceRemaining)).is_equal(4)
		assert_float(float(bee.LifeSeconds)).is_equal_approx(11.0, 0.01)
		assert_float(float(bee.HomingSpeed)).is_equal_approx(12.75, 0.01)
		assert_float(float(bee.Knockback)).is_equal_approx(0.5, 0.001)
		_assert_range(int(bee.Damage), 13, 15, "Beenade strong bee damage")
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_hornet_staff_minion_projectile_373_and_374_stinger() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	player.ResetBeeWeaponsForTest()

	var target_pos: Vector3 = player.global_position + Vector3(0.0, 1.0, -3.2)
	var dummy = _spawn_dummy(world, target_pos)
	await get_tree().physics_frame
	await get_tree().physics_frame

	_select(player, "HornetStaff")
	player.UseSelectedItem()
	assert_float(float(player.GetUseCooldownForTest())).override_failure_message(
		"Hornet Staff useTime 22 ticks").is_equal_approx(22.0 / 60.0, 0.006)
	assert_int(int(player.Mana)).override_failure_message(
		"Summon staffs cost no mana").is_equal(500)
	var minions := get_tree().get_nodes_in_group("summon_minion")
	assert_int(minions.size()).is_equal(1)
	if minions.size() != 1:
		await Helper.dispose_world(self, world)
		return
	var minion = minions[0]
	assert_str(str(minion.MinionKind)).is_equal("Hornet")
	assert_str(str(minion.AiProfile)).is_equal("RangedStinger")
	assert_str(str(minion.ActiveSpriteName)).is_equal("Projectile_373")
	assert_int(int(minion.BaseDamage)).is_equal(12)

	var fired := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(minion.RangedShotsFired) >= 1:
			fired = true
			break
	assert_bool(fired).override_failure_message(
		"Hornet minion should fire a stinger").is_true()
	assert_str(str(minion.LastAiAction)).is_equal("HornetSting")
	assert_int(int(minion.LastRangedCooldownTicks)).override_failure_message(
		"Hornet vanilla fire interval is 90 ticks").is_equal(90)
	var shots := _projectiles_for("Minion_Hornet")
	assert_int(shots.size()).is_greater_equal(1)
	if shots.size() >= 1:
		var stinger = shots[0]
		assert_str(str(stinger.SpriteName)).is_equal("Projectile_374")
		assert_int(int(stinger.SpriteFrames)).is_equal(1)
		assert_int(int(stinger.Damage)).is_equal(12)
		assert_float(stinger.Velocity.length()).override_failure_message(
			"Hornet stinger speed 10 px/tick = 18.75 world/s").is_equal_approx(18.75, 0.05)
		assert_float(float(stinger.LifeSeconds)).is_equal_approx(5.0, 0.01)
		assert_int(int(stinger.PierceRemaining)).is_equal(1)
		assert_float(float(stinger.Knockback)).is_equal_approx(2.0, 0.001)
		assert_str(str(stinger.HitBuffId)).is_equal("Poisoned")
		assert_float(float(stinger.HitBuffSeconds)).is_between(4.0, 6.0)
		assert_float(float(stinger.GravityScale)).is_equal_approx(
			0.1 * (0.5 / 16.0) * 3600.0 / 9.8, 0.005)
		assert_float(float(stinger.GravityDelaySeconds)).is_equal_approx(15.0 / 60.0, 0.001)
		assert_bool(bool(stinger.DieOnTerrain)).is_true()

	# Stinger hits the dummy and applies Poisoned for 4-6s.
	var hp_before := int(dummy.Health.CurrentHealth) if dummy != null else 0
	var poisoned := false
	for _i in range(120):
		await get_tree().physics_frame
		if dummy != null and (bool(dummy.HasDebuff("Poisoned")) or int(dummy.Health.CurrentHealth) < hp_before):
			poisoned = true
			break
	assert_bool(poisoned).override_failure_message(
		"Hornet stinger should hit the dummy").is_true()
	if dummy != null:
		assert_bool(bool(dummy.HasDebuff("Poisoned"))).override_failure_message(
			"Projectile 374 applies Poisoned (buff 20)").is_true()
		var remaining := float(dummy.GetDebuffRemaining("Poisoned"))
		assert_float(remaining).override_failure_message(
			"Poisoned duration should be 4-6s, got %.3f" % remaining).is_between(3.5, 6.0)
	await _clear_combat()

	# Hive Pack strongBees shortens Hornet fire interval from 90 to 70 ticks.
	_equip(player, "HiveBackpack")
	var dummy2 = _spawn_dummy(world, target_pos)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_select(player, "HornetStaff")
	player.UseSelectedItem()
	var minions2 := get_tree().get_nodes_in_group("summon_minion")
	assert_int(minions2.size()).is_equal(1)
	if minions2.size() == 1:
		var hornet = minions2[0]
		var strong_fired := false
		for _i in range(120):
			await get_tree().physics_frame
			if int(hornet.RangedShotsFired) >= 1:
				strong_fired = true
				break
		assert_bool(strong_fired).override_failure_message(
			"Strong Hornet minion should fire").is_true()
		assert_int(int(hornet.LastRangedCooldownTicks)).override_failure_message(
			"Hive Pack strongBees reduces Hornet fire interval to 70 ticks").is_equal(70)
	await _clear_combat()
	await Helper.dispose_world(self, world)
