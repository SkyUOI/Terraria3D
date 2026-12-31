extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 melee gloves:
# - Titan Glove 536: kbGlove (melee knockback x2) + meleeScaleGlove (melee hitbox x1.1).
# - Power Glove 897: Titan + autoReuseGlove + melee speed +12%.
# - Mechanical Glove 936: Power + melee damage +12%.
# - Fire Gauntlet 1343: Mechanical + magmaStone (melee Hellfire/OnFire3):
#   direct 6s/4s/2s (1/4, 3/8, 3/8), projectile 6s/2s/1s (1/7, 2/7, 4/7).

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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetMeleeGloveTestState()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _equip(player: CharacterBody3D, ids: Array) -> void:
	player.ClearEquippedGear()
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	for item_id in ids:
		player.GiveItem(str(item_id), 1)
		assert_bool(player.EquipAccessory(str(item_id))).override_failure_message(
			"EquipAccessory failed for " + str(item_id)).is_true()
		player.ClearMainInventory()

func _select(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectHotbarSlot(0)

func _close(actual: float, expected: float, message: String, epsilon: float = 0.002) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func _spawn_enemy(world: Node, player: CharacterBody3D, type_id: String) -> Node:
	world.SpawnManager.MaxSpawns = 50
	world.SpawnManager.SpawnMinion(type_id, player.global_position + Vector3(3.0, 0.5, 0.0))
	await get_tree().process_frame
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			if node.has_node("Ai"):
				node.get_node("Ai").set_physics_process(false)
			node.set_physics_process(false)
			return node
	return null

func test_melee_glove_flags_stats_autoreuse_and_knockback() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var original_auto: bool = bool(player.AutoReuseAllItemsForTest)
	player.AutoReuseAllItemsForTest = false

	# Titan Glove: kbGlove + meleeScaleGlove only (no autoReuseGlove, no stat bonuses).
	_equip(player, ["TitanGlove"])
	assert_bool(bool(player.HasKbGlove)).is_true()
	assert_bool(bool(player.HasMeleeScaleGlove)).is_true()
	assert_bool(bool(player.HasAutoReuseGlove)).is_false()
	assert_bool(bool(player.HasMagmaStone)).is_false()
	_close(float(player.MeleeScaleMultiplier), 1.1, "Titan Glove melee hitbox scale")
	_close(float(player.MeleeSpeedMultiplier), 1.0, "Titan Glove has no melee speed bonus")
	assert_int(int(player.ComputeMeleeDamageForTest(100))).is_equal(100)

	_select(player, "CopperShortsword")
	assert_bool(bool(player.SelectedItemIsMeleeWeapon)).is_true()
	_close(float(player.SelectedItemKnockbackForTest(5.0)), 10.0, "kbGlove doubles melee knockback")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).is_false()
	_select(player, "WoodenBow")
	assert_bool(bool(player.SelectedItemIsMeleeWeapon)).is_false()
	_close(float(player.SelectedItemKnockbackForTest(5.0)), 5.0, "kbGlove must not double bow knockback")
	_select(player, "DiamondStaff")
	assert_bool(bool(player.SelectedItemIsMeleeWeapon)).is_false()
	_close(float(player.SelectedItemKnockbackForTest(5.0)), 5.0, "kbGlove must not double magic knockback")

	# Power Glove: adds autoReuseGlove +12% melee speed.
	_equip(player, ["PowerGlove"])
	assert_bool(bool(player.HasKbGlove)).is_true()
	assert_bool(bool(player.HasAutoReuseGlove)).is_true()
	assert_bool(bool(player.HasMeleeScaleGlove)).is_true()
	assert_bool(bool(player.HasMagmaStone)).is_false()
	_close(float(player.MeleeSpeedMultiplier), 1.12, "Power Glove +12% melee speed")
	_close(float(player.MeleeScaleMultiplier), 1.1, "Power Glove hitbox scale")
	assert_int(int(player.ComputeMeleeDamageForTest(100))).is_equal(100)
	_select(player, "CopperShortsword")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
		"Power Glove should allow held-use autoswing for melee weapons").is_true()
	assert_bool(bool(player.SelectedItemGloveAutoswingEligible)).is_true()
	# With Autofire On, any damaging item repeats; off, glove only covers melee.
	_select(player, "WoodenBow")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
		"Power Glove must not grant autoswing to bows").is_false()
	player.AutoReuseAllItemsForTest = true
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).is_true()
	player.AutoReuseAllItemsForTest = false

	# Mechanical Glove: adds +12% melee damage.
	_equip(player, ["MechanicalGlove"])
	assert_bool(bool(player.HasAutoReuseGlove)).is_true()
	assert_bool(bool(player.HasMagmaStone)).is_false()
	_close(float(player.MeleeSpeedMultiplier), 1.12, "Mechanical Glove +12% melee speed")
	assert_int(int(player.ComputeMeleeDamageForTest(100))).override_failure_message(
		"Mechanical Glove +12% melee damage").is_equal(112)
	_select(player, "CopperShortsword")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).is_true()

	# Fire Gauntlet: Mechanical stats + magmaStone.
	_equip(player, ["FireGauntlet"])
	assert_bool(bool(player.HasKbGlove)).is_true()
	assert_bool(bool(player.HasAutoReuseGlove)).is_true()
	assert_bool(bool(player.HasMeleeScaleGlove)).is_true()
	assert_bool(bool(player.HasMagmaStone)).is_true()
	_close(float(player.MeleeSpeedMultiplier), 1.12, "Fire Gauntlet +12% melee speed")
	assert_int(int(player.ComputeMeleeDamageForTest(100))).is_equal(112)
	_select(player, "CopperShortsword")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).is_true()
	_close(float(player.SelectedItemKnockbackForTest(7.0)), 14.0, "Fire Gauntlet doubles melee knockback")

	# Whips are summon weapons: kbGlove does not double their knockback, and glove autoswing
	# marks them eligible through the summoner attack-speed branch.
	_select(player, "LeatherWhip")
	assert_bool(bool(player.SelectedItemIsMeleeWeapon)).is_false()
	_close(float(player.SelectedItemKnockbackForTest(4.0)), 4.0, "kbGlove must not double whip knockback")
	assert_bool(bool(player.SelectedItemGloveAutoswingEligible)).is_true()

	# Drawing a melee weapon with a prefix and glove multiplies prefix knockback then x2.
	player.ClearMainInventory()
	player.GiveItemWithPrefixForTest("CopperShortsword", 1, 4) # Savage: KnockbackMult 1.1
	player.SelectHotbarSlot(0)
	_close(float(player.SelectedItemKnockbackForTest(5.0)), 11.0, "prefix then kbGlove knockback", 0.01)

	player.AutoReuseAllItemsForTest = original_auto
	player.ClearMainInventory()
	await Helper.dispose_world(self, world)

func test_fire_gauntlet_magma_stone_direct_and_projectile_procs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	var enemy: Node = await _spawn_enemy(world, player, "GreenSlime")
	assert_object(enemy).is_not_null()
	if enemy == null:
		await Helper.dispose_world(self, world)
		return
	var health = enemy.get_node("Health")
	health.MaxHealth = 100000
	health.CurrentHealth = 100000
	health.Defense = 0
	health.DefensePenalty = 0

	# Direct melee distribution: 0..1 -> 6s, 2..4 -> 4s, 5..7 -> 2s.
	_equip(player, ["FireGauntlet"])
	player.ResetMeleeGloveTestState()
	var direct_cases := [[0, 6.0], [1, 6.0], [2, 4.0], [4, 4.0], [5, 2.0], [7, 2.0]]
	var expected_procs := 0
	for entry in direct_cases:
		enemy.ClearEntityDebuffsForTest()
		player.MagmaStoneDirectRollOverrideForTest = int(entry[0])
		var result := int(player.ApplyMeleeHitEffectsForTest(enemy, 100))
		assert_int(result).is_equal(100)
		assert_bool(enemy.HasDebuff("OnFire3")).override_failure_message(
			"Fire Gauntlet direct roll %d should apply Hellfire" % int(entry[0])).is_true()
		_close(float(enemy.GetDebuffRemaining("OnFire3")), float(entry[1]),
			"direct magmaStone roll %d duration" % int(entry[0]), 0.05)
		expected_procs += 1
		assert_int(int(player.MagmaStoneProcsForTest)).is_equal(expected_procs)
		assert_str(str(player.MagmaStoneLastBuffIdForTest)).is_equal("OnFire3")

	# Melee projectile distribution: 0 -> 6s, 1..2 -> 2s, 3..6 -> 1s.
	var projectile_cases := [[0, 6.0], [1, 2.0], [2, 2.0], [3, 1.0], [6, 1.0]]
	for entry in projectile_cases:
		enemy.ClearEntityDebuffsForTest()
		player.MagmaStoneProjectileRollOverrideForTest = int(entry[0])
		var result := int(player.ApplyMeleeProjectileHitEffectsForTest(enemy, 100))
		assert_int(result).is_equal(100)
		assert_bool(enemy.HasDebuff("OnFire3")).override_failure_message(
			"Fire Gauntlet projectile roll %d should apply Hellfire" % int(entry[0])).is_true()
		_close(float(enemy.GetDebuffRemaining("OnFire3")), float(entry[1]),
			"projectile magmaStone roll %d duration" % int(entry[0]), 0.05)
		expected_procs += 1
		assert_int(int(player.MagmaStoneProcsForTest)).is_equal(expected_procs)

	# Mechanical Glove has no magmaStone proc even on a roll-0 hit.
	_equip(player, ["MechanicalGlove"])
	player.ResetMeleeGloveTestState()
	enemy.ClearEntityDebuffsForTest()
	player.MagmaStoneDirectRollOverrideForTest = 0
	player.ApplyMeleeHitEffectsForTest(enemy, 100)
	assert_bool(enemy.HasDebuff("OnFire3")).is_false()
	assert_int(int(player.MagmaStoneProcsForTest)).is_equal(0)

	# Existing weapon-imbue flask still stacks with magmaStone when both are present.
	_equip(player, ["FireGauntlet"])
	player.ResetMeleeGloveTestState()
	enemy.ClearEntityDebuffsForTest()
	player.ApplyBuff("WeaponImbueFire", 1200.0)
	player.MagmaStoneDirectRollOverrideForTest = 5
	player.ApplyMeleeHitEffectsForTest(enemy, 100)
	assert_bool(enemy.HasDebuff("OnFire")).is_true()
	assert_bool(enemy.HasDebuff("OnFire3")).is_true()
	_close(float(enemy.GetDebuffRemaining("OnFire3")), 2.0, "magmaStone stacks with flask", 0.05)
	player.RemoveBuff("WeaponImbueFire")

	enemy.ClearEntityDebuffsForTest()
	enemy.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	player.ClearMainInventory()
	await Helper.dispose_world(self, world)
