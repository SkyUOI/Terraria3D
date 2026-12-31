class_name TestRangedQuiverParity
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 quiver / ranged accessory PickAmmo parity:
# - MagicQuiver (1321), StalkersQuiver (4006), MoltenQuiver (4002), PhoenixQuiver (6181)
#   grant +0.1 arrowDamageAdditiveStack each, magicQuiver flag (arrow/stake speed*1.1,
#   weapon KB*1.1, 1/5 arrow/stake ammo save, arrow extraUpdates>=1), not generic
#   rangedDamageBonus or generic AmmoSaveChance.
# - MoltenQuiver/PhoenixQuiver also hasMoltenQuiver: Projectile 1 -> Projectile 2
#   FlamingArrow with +2 ammo damage.
# - SharpBarb (deprecated 6160, unobtainable): +8 ranged crit, +1 arrow damage.
# - Legacy arrow classes (ArrowProjectile, MagicProjectile 932/710) trigger Phantasm
#   631 echoes while phantasmTime is active; PulseBow Projectile 357 has arrow=false
#   in vanilla SetDefaults and must not trigger them.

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
	player.ClearSpecialAmmoStaticHitsForTest()
	player.ClearAllBuffsForTest()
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
	for group_name in ["special_arrow_projectile", "special_ranged_projectile",
			"special_gun_projectile", "magic_projectile", "arrow_projectile",
			"phantasm_held_projectile", "phantasm_echo_projectile", "ranged_projectile",
			"special_ammo_projectile", "dropped_item", "vanilla_dust", "confetti_dust",
			"moon_event_enemy", "enemy"]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _clear_ammo(player: CharacterBody3D) -> void:
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)

func _clear_accessories(player: CharacterBody3D) -> void:
	player.SpecialEquip.ClearAccessoriesForTest()

func _equip(player: CharacterBody3D, item_id: String) -> void:
	player.GiveItem(item_id, 1)
	assert_bool(player.EquipAccessory(item_id)).override_failure_message(
		"Failed to equip " + item_id).is_true()

func _use_weapon(player: CharacterBody3D, item_id: String, ammo_id: String = "",
		ammo_count: int = 50) -> void:
	player.ClearMainInventory()
	_clear_ammo(player)
	player.GiveItem(item_id, 1)
	if ammo_id != "":
		player.GiveItem(ammo_id, ammo_count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.velocity = Vector3.ZERO
	player.Mana = 500

func _arrows(projectile_id: int = -1) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("special_arrow_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if bool(node.Finished):
			continue
		if projectile_id >= 0 and int(node.ProjectileId) != projectile_id:
			continue
		out.append(node)
	return out

func _special_ranged(projectile_id: int = -1) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("special_ranged_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if bool(node.Finished):
			continue
		if projectile_id >= 0 and int(node.ProjectileId) != projectile_id:
			continue
		out.append(node)
	return out

func _spawned_sprite(group_name: String, sprite_name: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group_name):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if str(node.get("SpriteName")) == sprite_name:
			out.append(node)
	return out

func _legacy_arrows() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("arrow_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get("OwnerPlayer") != null:
			# SpecialArrowProjectile also joins arrow_projectile; keep only ArrowProjectile legacy nodes.
			if node.get("SourceItemId") == null:
				out.append(node)
	return out

func _forward(cam: Camera3D) -> Vector3:
	return -cam.global_basis.z.normalized()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn quiver test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func test_quiver_accessory_stats_and_generic_ranged_exclusion() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	_clear_accessories(player)
	await get_tree().process_frame
	assert_float(float(player.RangedDamageMultiplier)).is_equal_approx(1.0, 0.001)
	assert_int(int(player.RangedCritChance)).is_equal(0)
	assert_float(float(player.AmmoSaveChance)).is_equal_approx(0.0, 0.001)
	assert_float(float(player.ArrowDamageAdditiveStack)).is_equal_approx(0.0, 0.001)
	assert_float(float(player.GetAmmoSaveChanceForAmmo("arrow"))).is_equal_approx(0.0, 0.001)

	# Magic Quiver: no generic ranged damage, no generic ammo save, arrow-only effects.
	_equip(player, "MagicQuiver")
	assert_float(float(player.RangedDamageMultiplier)).override_failure_message(
		"MagicQuiver must not add generic rangedDamage").is_equal_approx(1.0, 0.001)
	assert_float(float(player.AmmoSaveChance)).override_failure_message(
		"MagicQuiver must not add generic AmmoSaveChance").is_equal_approx(0.0, 0.001)
	assert_float(float(player.ArrowDamageAdditiveStack)).is_equal_approx(0.1, 0.001)
	assert_bool(bool(player.HasMagicQuiver)).is_true()
	assert_bool(bool(player.HasMoltenQuiver)).is_false()
	assert_int(int(player.EquippedQuiverCount)).is_equal(1)
	assert_float(float(player.GetAmmoSaveChanceForAmmo("arrow"))).is_equal_approx(0.2, 0.001)
	assert_float(float(player.GetAmmoSaveChanceForAmmo("stake"))).is_equal_approx(0.2, 0.001)
	assert_float(float(player.GetAmmoSaveChanceForAmmo("bullet"))).override_failure_message(
		"MagicQuiver save is arrow/stake only").is_equal_approx(0.0, 0.001)
	assert_float(float(player.GetAmmoSaveChanceForAmmo("rocket"))).is_equal_approx(0.0, 0.001)
	# Split weapon/ammo flooring: 100*1.1=110, 50*1.1=55.
	assert_int(int(player.ComputeArrowDamageFromParts(100, 50, false))).is_equal(165)
	assert_int(int(player.ComputeRangedDamage(150, false))).is_equal(150)

	# Stalker's Quiver has the same PickAmmo behavior as Magic Quiver.
	_clear_accessories(player)
	_equip(player, "StalkersQuiver")
	assert_float(float(player.RangedDamageMultiplier)).is_equal_approx(1.0, 0.001)
	assert_float(float(player.ArrowDamageAdditiveStack)).is_equal_approx(0.1, 0.001)
	assert_float(float(player.GetAmmoSaveChanceForAmmo("arrow"))).is_equal_approx(0.2, 0.001)
	assert_float(float(player.AmmoSaveChance)).is_equal_approx(0.0, 0.001)

	# Multiple quivers stack arrowDamageAdditiveStack but keep one 1/5 save roll.
	_equip(player, "MagicQuiver")
	assert_int(int(player.EquippedQuiverCount)).is_equal(2)
	assert_float(float(player.ArrowDamageAdditiveStack)).is_equal_approx(0.2, 0.001)
	assert_float(float(player.GetAmmoSaveChanceForAmmo("arrow"))).is_equal_approx(0.2, 0.001)
	assert_float(float(player.RangedDamageMultiplier)).is_equal_approx(1.0, 0.001)

	# Molten Quiver adds hasMoltenQuiver on top of Magic Quiver.
	_clear_accessories(player)
	_equip(player, "MoltenQuiver")
	assert_bool(bool(player.HasMagicQuiver)).is_true()
	assert_bool(bool(player.HasMoltenQuiver)).is_true()
	assert_float(float(player.ArrowDamageAdditiveStack)).is_equal_approx(0.1, 0.001)
	assert_float(float(player.GetAmmoSaveChanceForAmmo("arrow"))).is_equal_approx(0.2, 0.001)
	assert_float(float(player.RangedDamageMultiplier)).is_equal_approx(1.0, 0.001)

	# Phoenix Quiver combines Magic+Molten quiver behavior.
	_clear_accessories(player)
	_equip(player, "PhoenixQuiver")
	assert_bool(bool(player.HasMagicQuiver)).is_true()
	assert_bool(bool(player.HasMoltenQuiver)).is_true()
	assert_float(float(player.ArrowDamageAdditiveStack)).is_equal_approx(0.1, 0.001)
	assert_float(float(player.GetAmmoSaveChanceForAmmo("arrow"))).is_equal_approx(0.2, 0.001)
	assert_float(float(player.RangedDamageMultiplier)).is_equal_approx(1.0, 0.001)
	assert_int(int(player.RangedCritChance)).is_equal(0)

	# Deprecated internal SharpBarb: +8 ranged crit, arrow ammo +1 damage only.
	_clear_accessories(player)
	player.EquipAccessoryForTest("SharpBarb", 0)
	assert_bool(bool(player.HasSharpBarb)).is_true()
	assert_int(int(player.RangedCritChance)).override_failure_message(
		"SharpBarb grants +8 ranged crit").is_equal(8)
	assert_float(float(player.ArrowDamageAdditiveStack)).is_equal_approx(0.0, 0.001)
	assert_float(float(player.RangedDamageMultiplier)).is_equal_approx(1.0, 0.001)
	assert_float(float(player.AmmoSaveChance)).is_equal_approx(0.0, 0.001)
	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_magic_quiver_arrow_speed_knockback_extraupdates_and_archery() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	# Baseline DemonBow + WoodenArrow.
	await _use_weapon(player, "DemonBow", "WoodenArrow", 50)
	player.UseSelectedItem()
	var base := _arrows(1)
	assert_int(base.size()).is_equal(1)
	if base.size() == 1:
		var b = base[0]
		assert_int(int(b.Damage)).is_equal(19) # 14 + 5
		assert_float(float(b.Knockback)).is_equal_approx(3.0, 0.02) # 1 + 2
		assert_int(int(b.ExtraUpdates)).is_equal(0)
		assert_float(float(b.LifeSeconds)).is_equal_approx(20.0, 0.01)
		var base_speed: float = float(b.Velocity.length())
		assert_float(base_speed).is_equal_approx((6.7 + 3.0) * 1.875, 0.05)
	# MagicQuiver: +0.1 arrow additive damage, speed*1.1, weapon KB*1.1,
	# WoodenArrow (extraUpdates 0) raised to extraUpdates 1.
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "MagicQuiver")
	await _use_weapon(player, "DemonBow", "WoodenArrow", 50)
	player.UseSelectedItem()
	var quiver := _arrows(1)
	assert_int(quiver.size()).is_equal(1)
	if quiver.size() == 1:
		var a = quiver[0]
		assert_int(int(a.Damage)).override_failure_message(
			"DemonBow 14*1.1=15 + WoodenArrow 5*1.1=5 should be 20").is_equal(20)
		assert_float(float(a.Knockback)).override_failure_message(
			"MagicQuiver scales weapon KB only: 1*1.1 + 2 = 3.1").is_equal_approx(3.1, 0.02)
		assert_int(int(a.ExtraUpdates)).override_failure_message(
			"MagicQuiver raises arrow extraUpdates 0 -> 1").is_equal(1)
		assert_float(float(a.LifeSeconds)).override_failure_message(
			"extraUpdates=1 halves real seconds lifetime to 10s").is_equal_approx(10.0, 0.01)
		var speed_px := (6.7 + 3.0) * 1.1
		var speed_world: float = float(a.Velocity.length())
		assert_float(speed_world).override_failure_message(
			"MagicQuiver speed + extraUpdates=1: expected %.4f, got %.4f" % [
				speed_px * 2.0 * 1.875, speed_world]).is_equal_approx(speed_px * 2.0 * 1.875, 0.06)
		assert_float(a.Velocity.normalized().dot(_forward(get_tree().root.get_camera_3d()))).is_greater(0.999)
	# Archery applies after MagicQuiver speed *1.1 (base speed <20), and its 1.1
	# damage stacks multiplicatively with the +0.1 arrow additive stack.
	await _clear_combat()
	player.ApplyBuff("Archery", 60.0)
	await _use_weapon(player, "WoodenBow", "WoodenArrow", 50)
	player.UseSelectedItem()
	var archery := _arrows(1)
	assert_int(archery.size()).is_equal(1)
	if archery.size() == 1:
		var a = archery[0]
		# bowMultiplier = (1 + 0.1) * 1.1 = 1.21: floor(4*1.21)=4, floor(5*1.21)=6.
		assert_int(int(a.Damage)).override_failure_message(
			"MagicQuiver + Archery WoodenBow damage should be 10").is_equal(10)
		var speed_px := (6.1 + 3.0) * 1.1 * 1.2
		var speed_world: float = float(a.Velocity.length())
		assert_float(speed_world).override_failure_message(
			"MagicQuiver + Archery speed expected %.4f, got %.4f" % [
				speed_px * 2.0 * 1.875, speed_world]).is_equal_approx(speed_px * 2.0 * 1.875, 0.06)
		assert_int(int(a.ExtraUpdates)).is_equal(1)
	player.ClearAllBuffsForTest()
	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_molten_quiver_conversion_and_sharpbarb_damage_crit() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "MoltenQuiver")
	# MoltenQuiver converts Projectile 1 WoodenArrow -> Projectile 2 FlamingArrow
	# and adds +2 ammo damage.
	await _use_weapon(player, "DemonBow", "WoodenArrow", 50)
	player.UseSelectedItem()
	var molten := _arrows(2)
	assert_int(molten.size()).override_failure_message(
		"MoltenQuiver should convert WoodenArrow Projectile 1 into Projectile 2 FlamingArrow").is_equal(1)
	if molten.size() == 1:
		var a = molten[0]
		assert_int(int(a.ProjectileId)).is_equal(2)
		assert_str(str(a.SpriteName)).is_equal("Projectile_2")
		# DemonBow 14*1.1=15 + (5+2)*1.1=7 => 22.
		assert_int(int(a.Damage)).override_failure_message(
			"MoltenQuiver DemonBow + WoodenArrow damage should be 22").is_equal(22)
		assert_float(float(a.Knockback)).is_equal_approx(3.1, 0.02)
		assert_int(int(a.ExtraUpdates)).is_equal(1)
		var speed_world: float = float(a.Velocity.length())
		assert_float(speed_world).is_equal_approx((6.7 + 3.0) * 1.1 * 2.0 * 1.875, 0.06)
	# Non-Projectile-1 ammo keeps its projectile and gets no +2 conversion bonus.
	await _clear_combat()
	await _use_weapon(player, "DemonBow", "VenomArrow", 50)
	player.UseSelectedItem()
	var venom := _arrows(282)
	assert_int(venom.size()).is_equal(1)
	if venom.size() == 1:
		var a = venom[0]
		assert_int(int(a.Damage)).override_failure_message(
			"DemonBow 14*1.1=15 + VenomArrow 19*1.1=20 -> 35").is_equal(35)
		assert_float(float(a.Knockback)).is_equal_approx(1.0 * 1.1 + 4.2, 0.02)
		assert_int(int(a.ExtraUpdates)).is_equal(1) # native
		var speed_world: float = float(a.Velocity.length())
		assert_float(speed_world).is_equal_approx((6.7 + 4.3) * 1.1 * 2.0 * 1.875, 0.06)
	# Endless Quiver item ProjectileId=1 converts too and stays unconsumed.
	await _clear_combat()
	await _use_weapon(player, "DemonBow", "EndlessQuiver", 1)
	player.UseSelectedItem()
	var endless := _arrows(2)
	assert_int(endless.size()).is_equal(1)
	assert_int(int(player.CountInventoryItem("EndlessQuiver"))).is_equal(1)
	if endless.size() == 1:
		assert_int(int(endless[0].Damage)).is_equal(22)
	# SharpBarb alone: +1 arrow ammo damage, +8 ranged crit, no velocity/save/generic bonus.
	await _clear_combat()
	_clear_accessories(player)
	player.EquipAccessoryForTest("SharpBarb", 0)
	await _use_weapon(player, "DemonBow", "WoodenArrow", 50)
	player.UseSelectedItem()
	var sharp := _arrows(1)
	assert_int(sharp.size()).is_equal(1)
	assert_int(int(player.CountInventoryItem("WoodenArrow"))).override_failure_message(
		"SharpBarb must not save ammo").is_equal(49)
	if sharp.size() == 1:
		var a = sharp[0]
		assert_int(int(a.Damage)).override_failure_message(
			"SharpBarb DemonBow damage 14 + (5+1) = 20").is_equal(20)
		assert_int(int(a.CritChance)).override_failure_message(
			"SharpBarb +8 ranged crit flows into the spawned arrow").is_equal(8)
		assert_float(float(a.Knockback)).is_equal_approx(3.0, 0.02)
		assert_int(int(a.ExtraUpdates)).is_equal(0)
		assert_float(float(a.Velocity.length())).is_equal_approx((6.7 + 3.0) * 1.875, 0.05)
	# MoltenQuiver (includes MagicQuiver) + SharpBarb: conversion, +1, speed/KB/crit.
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "MoltenQuiver")
	player.EquipAccessoryForTest("SharpBarb", 0)
	await _use_weapon(player, "DemonBow", "WoodenArrow", 50)
	player.UseSelectedItem()
	var combo := _arrows(2)
	assert_int(combo.size()).is_equal(1)
	if combo.size() == 1:
		var a = combo[0]
		# 14*1.1=15 + (5+2+1)*1.1=8 => 23.
		assert_int(int(a.Damage)).override_failure_message(
			"Molten+SharpBarb DemonBow damage should be 23").is_equal(23)
		assert_int(int(a.CritChance)).is_equal(8)
		assert_float(float(a.Knockback)).is_equal_approx(3.1, 0.02)
		assert_int(int(a.ExtraUpdates)).is_equal(1)
	# Two quivers stack arrowDamageAdditiveStack (+0.2) while speed/KB/save stay single.
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "MagicQuiver")
	_equip(player, "MoltenQuiver")
	await _use_weapon(player, "DemonBow", "WoodenArrow", 50)
	player.UseSelectedItem()
	var stacked := _arrows(2)
	assert_int(stacked.size()).is_equal(1)
	if stacked.size() == 1:
		var a = stacked[0]
		# bowMultiplier 1.2: floor(14*1.2)=16 + floor(7*1.2)=8 => 24.
		assert_int(int(a.Damage)).override_failure_message(
			"Two quivers stack arrow damage additively to +0.2").is_equal(24)
		assert_float(float(a.Knockback)).is_equal_approx(3.1, 0.02)
		var speed_world: float = float(a.Velocity.length())
		assert_float(speed_world).is_equal_approx((6.7 + 3.0) * 1.1 * 2.0 * 1.875, 0.06)
	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_magic_quiver_ammo_save_only_arrows_and_stakes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	_clear_accessories(player)
	_equip(player, "MagicQuiver")
	# Bullets get no quiver save: 20 shots consume exactly 20 MusketBalls.
	await _use_weapon(player, "Musket", "MusketBall", 50)
	for _i in range(20):
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
	assert_int(int(player.CountInventoryItem("MusketBall"))).override_failure_message(
		"MagicQuiver must not save Bullet ammo").is_equal(30)
	await _clear_combat()
	# Arrows get the vanilla independent 1/5 save roll (~20% saved of 120 shots).
	await _use_weapon(player, "WoodenBow", "WoodenArrow", 200)
	for _i in range(120):
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
	var arrow_left := int(player.CountInventoryItem("WoodenArrow"))
	var arrow_consumed := 200 - arrow_left
	assert_int(arrow_consumed).override_failure_message(
		"MagicQuiver arrow save should consume 70..114 of 120 shots, got %d" % arrow_consumed).is_between(70, 114)
	await _clear_combat()
	# Stakes also count as Arrow-family ammo in vanilla AmmoID.Sets.IsArrow.
	await _use_weapon(player, "StakeLauncher", "Stake", 200)
	for _i in range(120):
		player.ResetUseCooldownForTest()
		player.UseSelectedItem()
	var stake_left := int(player.CountInventoryItem("Stake"))
	var stake_consumed := 200 - stake_left
	assert_int(stake_consumed).override_failure_message(
		"MagicQuiver stake save should consume 70..114 of 120 shots, got %d" % stake_consumed).is_between(70, 114)
	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_quiver_effects_on_pulsebow_and_stakelauncher() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "MagicQuiver")
	# PulseBow uses SpecialRangedCatalog arrow ammo: damage parts 80*1.1 + 5*1.1 = 93,
	# KB 3*1.1 + 2 = 5.3, speed (7.75+3)*1.1 px/tick with native extraUpdates 2.
	await _use_weapon(player, "PulseBow", "WoodenArrow", 50)
	player.UseSelectedItem()
	var pulse := _special_ranged(357)
	assert_int(pulse.size()).is_equal(1)
	if pulse.size() == 1:
		var p = pulse[0]
		assert_int(int(p.Damage)).override_failure_message(
			"MagicQuiver PulseBow damage 80*1.1 + 5*1.1 = 93").is_equal(93)
		assert_float(float(p.Knockback)).is_equal_approx(5.3, 0.02)
		assert_int(int(p.ExtraUpdates)).is_equal(2)
		assert_str(str(p.SpriteName)).is_equal("Projectile_357")
		var speed_world: float = float(p.Velocity.length())
		assert_float(speed_world).override_failure_message(
			"MagicQuiver PulseBow speed should be 66.515625, got %.4f" % speed_world).is_equal_approx(
				(7.75 + 3.0) * 1.1 * 3.0 * 1.875, 0.08)
	var pulse_left := int(player.CountInventoryItem("WoodenArrow"))
	assert_bool(pulse_left == 49 or pulse_left == 50).is_true()
	# MoltenQuiver on PulseBow adds +2 ammo damage (8 total) but projectile remains 357.
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "MoltenQuiver")
	await _use_weapon(player, "PulseBow", "WoodenArrow", 50)
	player.UseSelectedItem()
	var molten_pulse := _special_ranged(357)
	assert_int(molten_pulse.size()).is_equal(1)
	if molten_pulse.size() == 1:
		var p = molten_pulse[0]
		assert_int(int(p.Damage)).override_failure_message(
			"MoltenQuiver PulseBow damage 80*1.1 + (5+2)*1.1 = 95").is_equal(95)
		assert_int(int(p.ProjectileId)).is_equal(357)
		assert_float(float(p.Velocity.length())).is_equal_approx(
			(7.75 + 3.0) * 1.1 * 3.0 * 1.875, 0.08)
	# StakeLauncher is Arrow-family (AmmoID.Stake): MagicQuiver 75*1.1 + 25*1.1 = 109,
	# KB 6.5*1.1, speed 16.875*1.1, and quiver save possible.
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "MagicQuiver")
	await _use_weapon(player, "StakeLauncher", "Stake", 50)
	player.UseSelectedItem()
	var stakes := _spawned_sprite("ranged_projectile", "Projectile_323")
	assert_int(stakes.size()).is_equal(1)
	if stakes.size() == 1:
		var s = stakes[0]
		assert_int(int(s.Damage)).override_failure_message(
			"MagicQuiver StakeLauncher damage should be 109").is_equal(109)
		assert_float(float(s.Knockback)).is_equal_approx(7.15, 0.03)
		assert_float(float(s.Velocity.length())).is_equal_approx(16.875 * 1.1, 0.06)
		assert_int(int(s.PierceRemaining)).is_equal(10)
		assert_int(int(s.CritChance)).is_equal(10)
	var stake_left := int(player.CountInventoryItem("Stake"))
	assert_bool(stake_left == 49 or stake_left == 50).is_true()
	# MagicQuiver + SharpBarb on StakeLauncher: +1 ammo damage and +8 ranged crit.
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "MagicQuiver")
	player.EquipAccessoryForTest("SharpBarb", 0)
	await _use_weapon(player, "StakeLauncher", "Stake", 50)
	player.UseSelectedItem()
	var sharp_stakes := _spawned_sprite("ranged_projectile", "Projectile_323")
	assert_int(sharp_stakes.size()).is_equal(1)
	if sharp_stakes.size() == 1:
		var s = sharp_stakes[0]
		# 75*1.1=82 + (25+1)*1.1=28 => 110.
		assert_int(int(s.Damage)).override_failure_message(
			"MagicQuiver+SharpBarb StakeLauncher damage should be 110").is_equal(110)
		assert_int(int(s.CritChance)).override_failure_message(
			"StakeLauncher crit 10 + SharpBarb 8 = 18").is_equal(18)
	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_legacy_eventide_and_aerialbane_arrows_trigger_phantasm_echoes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	_clear_accessories(player)

	# Eventide: 4 ArrowProjectile + 1 MagicProjectile 932 (both arrow=true).
	await _clear_combat()
	var dummy = _spawn_dummy(world, cam.global_position + forward * 2.4 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.GiveItem("FairyQueenRangedItem", 1)
	player.GiveItem("Phantasm", 1)
	player.GiveItem("WoodenArrow", 50)
	assert_bool(player.SelectItemById("FairyQueenRangedItem")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(_legacy_arrows().size()).override_failure_message(
		"Eventide should spawn 4 legacy ArrowProjectile arrows").is_equal(4)
	assert_int(_spawned_sprite("magic_projectile", "Projectile_932").size()).is_equal(1)
	var echo_before := int(player.PhantasmEchoesSpawned)
	# Switch to Phantasm and establish phantasmTime before the Eventide arrows land.
	assert_bool(player.SelectItemById("Phantasm")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await get_tree().physics_frame
	for node in get_tree().get_nodes_in_group("special_arrow_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	var spawned := false
	for _i in range(30):
		await get_tree().physics_frame
		if int(player.PhantasmEchoesSpawned) >= echo_before + 15:
			spawned = true
			break
	assert_bool(spawned).override_failure_message(
		"Eventide 5 arrow hits (4 ArrowProjectile + 932 MagicProjectile) should spawn 15 echoes, got %d" % (
			int(player.PhantasmEchoesSpawned) - echo_before)).is_true()
	assert_int(int(player.PhantasmEchoesSpawned) - echo_before).override_failure_message(
		"Each Eventide arrow hit spawns exactly 3 echoes (15 total)").is_equal(15)

	# Without phantasmTime active, Eventide hits spawn zero echoes.
	await _clear_combat()
	var dummy_plain = _spawn_dummy(world, cam.global_position + forward * 2.4 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hp_plain := int(dummy_plain.Health.CurrentHealth)
	player.ClearMainInventory()
	player.GiveItem("FairyQueenRangedItem", 1)
	player.GiveItem("WoodenArrow", 50)
	assert_bool(player.SelectItemById("FairyQueenRangedItem")).is_true()
	player.ResetUseCooldownForTest()
	var echo_plain_before := int(player.PhantasmEchoesSpawned)
	player.UseSelectedItem()
	var hit_plain := false
	for _i in range(30):
		await get_tree().physics_frame
		if int(dummy_plain.Health.CurrentHealth) < hp_plain:
			hit_plain = true
			break
	assert_bool(hit_plain).is_true()
	assert_int(int(player.PhantasmEchoesSpawned)).override_failure_message(
		"No phantasmTime -> no 631 echoes").is_equal(echo_plain_before)

	# Aerial Bane (DD2BetsyBow) fires MagicProjectile 710 arrows (arrow=true) and
	# its split shards also carry the echo flag.
	await _clear_combat()
	var dummy_aerial = _spawn_dummy(world, cam.global_position + forward * 3.2 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.ClearMainInventory()
	player.GiveItem("DD2BetsyBow", 1)
	player.GiveItem("Phantasm", 1)
	player.GiveItem("WoodenArrow", 50)
	assert_bool(player.SelectItemById("DD2BetsyBow")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(_spawned_sprite("magic_projectile", "Projectile_710").size()).is_greater_equal(6)
	var echo_aerial_before := int(player.PhantasmEchoesSpawned)
	assert_bool(player.SelectItemById("Phantasm")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await get_tree().physics_frame
	for node in get_tree().get_nodes_in_group("special_arrow_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	var aerial_spawned := false
	for _i in range(24):
		await get_tree().physics_frame
		if int(player.PhantasmEchoesSpawned) >= echo_aerial_before + 3:
			aerial_spawned = true
			break
	var aerial_delta := int(player.PhantasmEchoesSpawned) - echo_aerial_before
	assert_bool(aerial_spawned).override_failure_message(
		"Aerial Bane 710 arrow hits should spawn Phantasm echoes, got %d" % aerial_delta).is_true()
	assert_int(aerial_delta % 3).override_failure_message(
		"Aerial Bane echo count must be a multiple of 3, got %d" % aerial_delta).is_equal(0)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_phantasm_quiver_volleys_use_pickammo_modifiers() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "MagicQuiver")
	await _use_weapon(player, "Phantasm", "WoodenArrow", 50)
	player.UseSelectedItem()
	for _i in range(2):
		await get_tree().physics_frame
	var arrows := _arrows(1)
	assert_int(arrows.size()).is_equal(4)
	if arrows.size() == 4:
		var base_speed_px := (14.0 + 20.0 + 3.0) * 1.1
		for a in arrows:
			# bowMultiplier 1.1: floor(50*1.1)=55 + floor(5*1.1)=5 => 60.
			assert_int(int(a.Damage)).override_failure_message(
				"MagicQuiver Phantasm + WoodenArrow damage should be 60").is_equal(60)
			assert_float(float(a.Knockback)).is_equal_approx(2.0 * 1.1 + 2.0, 0.02)
			assert_int(int(a.ExtraUpdates)).override_failure_message(
				"MagicQuiver raises Phantasm WoodenArrow extraUpdates to 1").is_equal(1)
			var speed_world: float = float(a.Velocity.length())
			var min_speed := base_speed_px * 0.6 * 2.0 * 1.875
			var max_speed := base_speed_px * 1.4 * 2.0 * 1.875
			assert_float(speed_world).override_failure_message(
				"MagicQuiver Phantasm speed %.3f outside %.3f..%.3f" % [speed_world, min_speed, max_speed]).is_between(min_speed - 0.1, max_speed + 0.1)
	# MoltenQuiver converts WoodenArrow to Projectile 2 and adds +2 ammo damage;
	# SharpBarb adds +1 and +8 crit.
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "MoltenQuiver")
	player.EquipAccessoryForTest("SharpBarb", 0)
	await _use_weapon(player, "Phantasm", "WoodenArrow", 50)
	player.UseSelectedItem()
	for _i in range(2):
		await get_tree().physics_frame
	var molten := _arrows(2)
	assert_int(molten.size()).is_equal(4)
	if molten.size() == 4:
		for a in molten:
			# 50*1.1=55 + (5+2+1)*1.1=8 => 63.
			assert_int(int(a.Damage)).override_failure_message(
				"Molten+SharpBarb Phantasm damage should be 63").is_equal(63)
			assert_int(int(a.CritChance)).override_failure_message(
				"SharpBarb +8 crit feeds Phantasm arrows").is_equal(8)
			assert_float(float(a.Knockback)).is_equal_approx(4.2, 0.02)
			assert_int(int(a.ExtraUpdates)).is_equal(1)
	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_pulsebow_projectile_357_does_not_trigger_phantasm_echoes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := _forward(cam)
	_clear_accessories(player)
	await _clear_combat()
	# Place the dummy far enough that PulseBolt 357 (native extraUpdates 2,
	# speed 10.75 px/tick) lands after Phantasm establishes phantasmTime.
	var dummy = _spawn_dummy(world, cam.global_position + forward * 4.5 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.GiveItem("PulseBow", 1)
	player.GiveItem("Phantasm", 1)
	player.GiveItem("WoodenArrow", 50)
	assert_bool(player.SelectItemById("PulseBow")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(_special_ranged(357).size()).is_equal(1)
	var hp_before := int(dummy.Health.CurrentHealth)
	var echo_before := int(player.PhantasmEchoesSpawned)
	assert_bool(player.SelectItemById("Phantasm")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await get_tree().physics_frame
	for node in get_tree().get_nodes_in_group("special_arrow_projectile"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	var pulse_hit := false
	for _i in range(40):
		await get_tree().physics_frame
		if int(dummy.Health.CurrentHealth) < hp_before:
			pulse_hit = true
			break
	assert_bool(pulse_hit).override_failure_message(
		"PulseBow Projectile 357 should hit the dummy").is_true()
	assert_int(int(player.PhantasmEchoesSpawned)).override_failure_message(
		"Vanilla Projectile 357 has arrow=false; it must not trigger 631 echoes").is_equal(echo_before)
	await _clear_combat()
	await Helper.dispose_world(self, world)
