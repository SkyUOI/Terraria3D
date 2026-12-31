class_name TestBeeWeaponsHivePack
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 bee weapons and Hive Pack (Item 3333 strongBees):
# - Bee Gun (1121 / Projectile 181 weak, 566 strong): 1-3 bees +1/6 +1/6
#   (+1/3 strongBees); beeType 50% strong when equipped; beeDamage +0..1 weak,
#   +1..3 strong; beeKB strong 0.5 + kb*1.1; weak 6 px/tick homing / pierce 3 /
#   timeLeft 600 / static immunity 10; strong 6.8 px/tick homing / pierce 4 /
#   timeLeft 660; mana 5, useTime 12.
# - Wasp Gun (1155 / Projectile 189): 2-4 wasps; 9 px/tick homing, pierce 3,
#   timeLeft 600, armor penetration 10 (+5 strongBees), damage +5 strongBees;
#   mana 10, useTime 18.
# - Bee Keeper (1123): on-hit spawns 1-3 (+1/3 strongBees) melee bees for
#   dmgRandomized / 3 with beeType/beeDamage/beeKB(0); useTime 20.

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
	player.set_physics_process(false)
	player.Mana = 500
	player.ManaMax = 500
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
	for group_name in ["magic_projectile", "magic_hazard", "moon_event_enemy", "enemy", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _equip(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.EquipAccessory(item_id)).override_failure_message(
		"EquipAccessory failed for " + item_id).is_true()
	player.ClearMainInventory()

func _select(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _bees_for(player: CharacterBody3D, source_item_id: String) -> Array:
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
	return dummy

func test_bee_gun_and_wasp_gun_multishot_stats_and_hive_pack() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()

	# Bee Gun without Hive Pack: weak Projectile 181 bees, mana 5, 12-tick cooldown.
	player.ResetBeeWeaponsForTest()
	player.Mana = 500
	_select(player, "BeeGun")
	player.UseSelectedItem()
	assert_int(int(player.Mana)).override_failure_message("Bee Gun mana cost 5").is_equal(495)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(12.0 / 60.0, 0.006)
	assert_int(int(player.BeeGunShotsForTest)).is_equal(1)
	var weak_bees := _bees_for(player, "BeeGun")
	assert_bool(weak_bees.size() >= 1 and weak_bees.size() <= 5).override_failure_message(
		"Bee Gun weak count out of 1..5: %d" % weak_bees.size()).is_true()
	for bee in weak_bees:
		assert_str(str(bee.SpriteName)).is_equal("Projectile_181")
		assert_float(float(bee.Velocity.length())).is_equal_approx(11.25, 0.01)
		assert_int(int(bee.PierceRemaining)).is_equal(3)
		assert_float(float(bee.LifeSeconds)).is_equal_approx(10.0, 0.01)
		assert_float(float(bee.HomingSpeed)).is_equal_approx(11.25, 0.01)
		assert_float(float(bee.HomingRange)).is_equal_approx(25.0, 0.01)
		assert_float(float(bee.Knockback)).is_equal_approx(0.25, 0.001)
		assert_bool(bool(bee.UsesStaticNPCImmunity)).is_true()
		assert_str(str(bee.ImmunityKey)).is_equal("Projectile_181")
		assert_bool(int(bee.Damage) >= 9 and int(bee.Damage) <= 10).override_failure_message(
			"Bee Gun weak damage expected 9..10, got %d" % int(bee.Damage)).is_true()
	await _clear_combat()

	# Insufficient mana must not fire or alter mana.
	player.Mana = 4
	_select(player, "BeeGun")
	var before_shots := int(player.BeeGunShotsForTest)
	player.UseSelectedItem()
	assert_int(int(player.Mana)).is_equal(4)
	assert_int(int(player.BeeGunShotsForTest)).is_equal(before_shots)
	assert_int(_bees_for(player, "BeeGun").size()).is_equal(0)
	await _clear_combat()

	# Wasp Gun without Hive Pack: 2-4 Projectile 189 wasps, mana 10, 18-tick cooldown.
	player.Mana = 500
	_select(player, "WaspGun")
	player.UseSelectedItem()
	assert_int(int(player.Mana)).override_failure_message("Wasp Gun mana cost 10").is_equal(490)
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(18.0 / 60.0, 0.006)
	assert_int(int(player.WaspGunShotsForTest)).is_equal(1)
	var wasps := _bees_for(player, "WaspGun")
	assert_bool(wasps.size() >= 2 and wasps.size() <= 4).override_failure_message(
		"Wasp Gun count out of 2..4: %d" % wasps.size()).is_true()
	for wasp in wasps:
		assert_str(str(wasp.SpriteName)).is_equal("Projectile_189")
		assert_float(float(wasp.Velocity.length())).is_equal_approx(16.875, 0.01)
		assert_int(int(wasp.PierceRemaining)).is_equal(3)
		assert_float(float(wasp.LifeSeconds)).is_equal_approx(10.0, 0.01)
		assert_float(float(wasp.HomingSpeed)).is_equal_approx(16.875, 0.01)
		assert_float(float(wasp.HomingTurn)).is_equal_approx(0.20, 0.001)
		assert_int(int(wasp.ArmorPenetration)).is_equal(10)
		assert_int(int(wasp.Damage)).is_equal(31)
		assert_float(float(wasp.Knockback)).is_equal_approx(0.25, 0.001)
		assert_str(str(wasp.ImmunityKey)).is_equal("Projectile_189")
	await _clear_combat()

	# Hive Pack: strong Projectile 566 bees with pierce 4, 11s, 6.8 px/tick homing,
	# beeDamage +1..3 and beeKB 0.5 + kb*1.1.
	assert_bool(bool(player.StrongBeesActive)).is_false()
	_equip(player, "HiveBackpack")
	assert_bool(bool(player.StrongBeesActive)).override_failure_message(
		"HiveBackpack must enable strongBees").is_true()
	player.ResetBeeWeaponsForTest()
	player.BeeProjectileTypeOverrideForTest = 566
	player.BeeCountOverrideForTest = 1
	player.Mana = 500
	_select(player, "BeeGun")
	assert_bool(player.TryCastMagicWeaponForTest("BeeGun", 20)).is_true()
	assert_int(int(player.Mana)).is_equal(495)
	var strong_bees := _bees_for(player, "BeeGun")
	assert_int(strong_bees.size()).is_equal(1)
	if strong_bees.size() == 1:
		var strong_bee = strong_bees[0]
		assert_str(str(strong_bee.SpriteName)).is_equal("Projectile_566")
		assert_float(float(strong_bee.Velocity.length())).is_equal_approx(12.75, 0.01)
		assert_int(int(strong_bee.PierceRemaining)).is_equal(4)
		assert_float(float(strong_bee.LifeSeconds)).is_equal_approx(11.0, 0.01)
		assert_float(float(strong_bee.HomingSpeed)).is_equal_approx(12.75, 0.01)
		assert_float(float(strong_bee.HomingTurn)).is_equal_approx(0.14, 0.001)
		assert_float(float(strong_bee.Knockback)).is_equal_approx(0.775, 0.001)
		assert_bool(int(strong_bee.Damage) >= 21 and int(strong_bee.Damage) <= 23).override_failure_message(
			"Strong bee damage expected 21..23, got %d" % int(strong_bee.Damage)).is_true()
	await _clear_combat()

	# Hive Pack Wasp Gun: +5 damage and +5 armor penetration (10 -> 15).
	player.Mana = 500
	_select(player, "WaspGun")
	assert_bool(player.TryCastMagicWeaponForTest("WaspGun", 31)).is_true()
	assert_int(int(player.Mana)).is_equal(490)
	var strong_wasps := _bees_for(player, "WaspGun")
	assert_int(strong_wasps.size()).is_equal(1)
	if strong_wasps.size() == 1:
		assert_int(int(strong_wasps[0].Damage)).override_failure_message(
			"Hive Pack Wasp Gun adds +5 damage").is_equal(36)
		assert_int(int(strong_wasps[0].ArmorPenetration)).override_failure_message(
			"Hive Pack Wasp Gun adds +5 armor penetration").is_equal(15)
		assert_str(str(strong_wasps[0].SpriteName)).is_equal("Projectile_189")
	await _clear_combat()

	# Hive Pack removed: strongBees turns off again.
	player.ClearEquippedGear()
	player.ClearMainInventory()
	assert_bool(bool(player.StrongBeesActive)).is_false()
	await Helper.dispose_world(self, world)

func test_bee_keeper_on_hit_spawns_bees_and_hive_pack_strong_bees() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam := await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()

	# Without Hive Pack: forced strong bee type is downgraded to 181; 1-3 weak bees.
	player.ResetBeeWeaponsForTest()
	player.BeeProjectileTypeOverrideForTest = 566
	player.BeeCountOverrideForTest = 2
	player.ClearWeaponHitImmunityForTest()
	_select(player, "BeeKeeper")
	var dummy1 = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
	assert_object(dummy1).is_not_null()
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.velocity = Vector3.ZERO
	player.UseSelectedItem()
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(20.0 / 60.0, 0.006)
	for _i in range(3):
		await get_tree().physics_frame
	assert_int(int(player.BeeKeeperBeeBurstsForTest)).override_failure_message(
		"BeeKeeper melee hit must trigger bee burst").is_equal(1)
	var weak_bees := _bees_for(player, "BeeKeeper")
	assert_int(weak_bees.size()).is_equal(2)
	for bee in weak_bees:
		assert_str(str(bee.SpriteName)).override_failure_message(
			"BeeKeeper without Hive Pack cannot spawn Projectile 566").is_equal("Projectile_181")
		assert_int(int(bee.PierceRemaining)).is_equal(3)
		assert_float(float(bee.LifeSeconds)).is_equal_approx(10.0, 0.01)
		assert_float(float(bee.HomingSpeed)).is_equal_approx(11.25, 0.01)
		assert_float(float(bee.Knockback)).is_equal_approx(0.0, 0.001)
		assert_bool(int(bee.Damage) >= 10 and int(bee.Damage) <= 11).override_failure_message(
			"BeeKeeper weak bee damage expected 10..11, got %d" % int(bee.Damage)).is_true()
	await _clear_combat()

	# With Hive Pack: strong Projectile 566 bees, pierce 4, 11s, 6.8 px/tick,
	# damage base hitDamage/3 +1..3, knockback 0.5.
	_equip(player, "HiveBackpack")
	assert_bool(bool(player.StrongBeesActive)).is_true()
	player.ResetBeeWeaponsForTest()
	player.BeeProjectileTypeOverrideForTest = 566
	player.BeeCountOverrideForTest = 2
	player.ClearWeaponHitImmunityForTest()
	_select(player, "BeeKeeper")
	var dummy2 = _spawn_dummy(world, cam.global_position + forward * 2.0 - Vector3.UP * 0.7)
	assert_object(dummy2).is_not_null()
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.velocity = Vector3.ZERO
	player.UseSelectedItem()
	for _i in range(3):
		await get_tree().physics_frame
	assert_int(int(player.BeeKeeperBeeBurstsForTest)).is_equal(1)
	var strong_bees := _bees_for(player, "BeeKeeper")
	assert_int(strong_bees.size()).is_equal(2)
	for bee in strong_bees:
		assert_str(str(bee.SpriteName)).is_equal("Projectile_566")
		assert_bool(bee.Velocity.length() > 0.1).is_true()
		assert_int(int(bee.PierceRemaining)).is_equal(4)
		assert_float(float(bee.LifeSeconds)).is_equal_approx(11.0, 0.01)
		assert_float(float(bee.HomingSpeed)).is_equal_approx(12.75, 0.01)
		assert_float(float(bee.Knockback)).is_equal_approx(0.5, 0.001)
		assert_bool(int(bee.Damage) >= 11 and int(bee.Damage) <= 13).override_failure_message(
			"BeeKeeper strong bee damage expected 11..13, got %d" % int(bee.Damage)).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)
