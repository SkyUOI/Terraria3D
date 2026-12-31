extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2:
# - Feral Claws 211: autoReuseGlove + meleeSpeed +0.12 (no kbGlove, no meleeScaleGlove).
# - Berserker's Glove 3992: kbGlove + autoReuseGlove + meleeScaleGlove + meleeSpeed +0.12
#   + defense 8 (aggro +400 not modeled by 3D NPC targeting).
# - Magma Stone 1322: magmaStone Hellfire/OnFire3 proc identical to Fire Gauntlet
#   (direct 6/4/2s, melee projectile 6/2/1s).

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

func test_feral_claws_and_berserker_glove_flags_stats_and_knockback() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var original_auto: bool = bool(player.AutoReuseAllItemsForTest)
	player.AutoReuseAllItemsForTest = false

	# Feral Claws: +12% melee speed + autoReuseGlove, but no kbGlove / scale / magmaStone.
	_equip(player, ["FeralClaws"])
	assert_bool(bool(player.HasAutoReuseGlove)).is_true()
	assert_bool(bool(player.HasKbGlove)).is_false()
	assert_bool(bool(player.HasMeleeScaleGlove)).is_false()
	assert_bool(bool(player.HasMagmaStone)).is_false()
	_close(float(player.MeleeSpeedMultiplier), 1.12, "Feral Claws +12% melee speed")
	_close(float(player.MeleeScaleMultiplier), 1.0, "Feral Claws no melee hitbox scale")
	assert_int(int(player.ComputeMeleeDamageForTest(100))).is_equal(100)
	assert_int(int(player.EffectiveDefense)).is_equal(0)
	_select(player, "CopperShortsword")
	assert_bool(bool(player.SelectedItemIsMeleeWeapon)).is_true()
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
		"Feral Claws should allow melee held-use autoswing").is_true()
	_close(float(player.SelectedItemKnockbackForTest(5.0)), 5.0,
		"Feral Claws must not double knockback")
	_select(player, "WoodenBow")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).is_false()
	player.AutoReuseAllItemsForTest = true
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).is_true()
	player.AutoReuseAllItemsForTest = false

	# Berserker's Glove: kbGlove + autoReuseGlove + meleeScaleGlove + meleeSpeed + defense 8.
	_equip(player, ["BerserkerGlove"])
	assert_bool(bool(player.HasKbGlove)).is_true()
	assert_bool(bool(player.HasAutoReuseGlove)).is_true()
	assert_bool(bool(player.HasMeleeScaleGlove)).is_true()
	assert_bool(bool(player.HasMagmaStone)).is_false()
	_close(float(player.MeleeScaleMultiplier), 1.1, "Berserker's Glove melee hitbox scale")
	_close(float(player.MeleeSpeedMultiplier), 1.12, "Berserker's Glove +12% melee speed")
	assert_int(int(player.ComputeMeleeDamageForTest(100))).is_equal(100)
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"Berserker's Glove +8 defense").is_equal(8)
	_select(player, "CopperShortsword")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).is_true()
	_close(float(player.SelectedItemKnockbackForTest(5.0)), 10.0,
		"Berserker's Glove doubles melee knockback")
	_select(player, "LastPrism")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).is_false()
	_close(float(player.SelectedItemKnockbackForTest(5.0)), 5.0,
		"Berserker's Glove must not double magic knockback")

	# Berserker's Glove + Feral Claws stack data-driven melee speed, but the x2 knockback
	# and x1.1 hitbox scale remain boolean flags (do not compound).
	_equip(player, ["BerserkerGlove", "FeralClaws"])
	_close(float(player.MeleeSpeedMultiplier), 1.24, "two +12% melee speed accessories stack", 0.003)
	_close(float(player.MeleeScaleMultiplier), 1.1, "melee scale glove is boolean (1.1x)")
	_select(player, "CopperShortsword")
	_close(float(player.SelectedItemKnockbackForTest(5.0)), 10.0, "kbGlove is boolean (x2)")

	player.AutoReuseAllItemsForTest = original_auto
	player.ClearMainInventory()
	await Helper.dispose_world(self, world)

func test_magma_stone_procs_hellfire_like_fire_gauntlet() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Magma Stone has only magmaStone: no glove/auto-reuse flags.
	_equip(player, ["MagmaStone"])
	assert_bool(bool(player.HasMagmaStone)).is_true()
	assert_bool(bool(player.HasKbGlove)).is_false()
	assert_bool(bool(player.HasAutoReuseGlove)).is_false()
	assert_bool(bool(player.HasMeleeScaleGlove)).is_false()
	_close(float(player.MeleeScaleMultiplier), 1.0, "Magma Stone no hitbox scale")
	_select(player, "CopperShortsword")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).is_false()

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

	player.ResetMeleeGloveTestState()
	var direct_cases := [[0, 6.0], [2, 4.0], [5, 2.0]]
	var expected_procs := 0
	for entry in direct_cases:
		enemy.ClearEntityDebuffsForTest()
		player.MagmaStoneDirectRollOverrideForTest = int(entry[0])
		var result := int(player.ApplyMeleeHitEffectsForTest(enemy, 100))
		assert_int(result).is_equal(100)
		assert_bool(enemy.HasDebuff("OnFire3")).override_failure_message(
			"Magma Stone direct roll %d should apply Hellfire" % int(entry[0])).is_true()
		_close(float(enemy.GetDebuffRemaining("OnFire3")), float(entry[1]),
			"Magma Stone direct roll %d duration" % int(entry[0]), 0.05)
		expected_procs += 1
		assert_int(int(player.MagmaStoneProcsForTest)).is_equal(expected_procs)
		assert_str(str(player.MagmaStoneLastBuffIdForTest)).is_equal("OnFire3")

	var projectile_cases := [[0, 6.0], [1, 2.0], [3, 1.0]]
	for entry in projectile_cases:
		enemy.ClearEntityDebuffsForTest()
		player.MagmaStoneProjectileRollOverrideForTest = int(entry[0])
		player.ApplyMeleeProjectileHitEffectsForTest(enemy, 100)
		assert_bool(enemy.HasDebuff("OnFire3")).override_failure_message(
			"Magma Stone projectile roll %d should apply Hellfire" % int(entry[0])).is_true()
		_close(float(enemy.GetDebuffRemaining("OnFire3")), float(entry[1]),
			"Magma Stone projectile roll %d duration" % int(entry[0]), 0.05)
		expected_procs += 1
		assert_int(int(player.MagmaStoneProcsForTest)).is_equal(expected_procs)

	# Feral Claws still has no magmaStone proc.
	_equip(player, ["FeralClaws"])
	player.ResetMeleeGloveTestState()
	enemy.ClearEntityDebuffsForTest()
	player.MagmaStoneDirectRollOverrideForTest = 0
	player.ApplyMeleeHitEffectsForTest(enemy, 100)
	assert_bool(enemy.HasDebuff("OnFire3")).is_false()
	assert_int(int(player.MagmaStoneProcsForTest)).is_equal(0)

	enemy.ClearEntityDebuffsForTest()
	enemy.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	player.ClearMainInventory()
	await Helper.dispose_world(self, world)
