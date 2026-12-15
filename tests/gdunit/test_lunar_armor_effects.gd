class_name TestLunarArmorEffects
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for non-Solar lunar armor set effects:
# - Vortex per-piece ranged stats + double-tap stealth (damage/crit/aggression/speed)
# - Nebula per-piece magic stats + booster pickups/buffs (life/mana/damage stacks)
# - Stardust per-piece summon stats + Stardust Guardian + expanded minion cap


func _spawn(world_out: Array) -> CharacterBody3D:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	world_out.append(world)
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	return player


func _equip_set(player: CharacterBody3D, pieces: Array) -> void:
	for piece in pieces:
		player.GiveItem(piece, 1)
		assert_bool(player.EquipSelectedArmor(piece)).override_failure_message("Could not equip " + str(piece)).is_true()
	player.RefreshAppearance()


func _close(actual: float, expected: float, message: String, epsilon: float = 0.002) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]
	).is_true()


func test_vortex_per_piece_stats_and_double_tap_stealth() -> void:
	var holder := []
	var player: CharacterBody3D = await _spawn(holder)
	var world: Node = holder[0]
	_equip_set(player, ["VortexHelmet", "VortexBreastplate", "VortexLeggings"])
	await get_tree().process_frame

	assert_int(player.EffectiveDefense).is_equal(62)
	_close(player.RangedDamageMultiplier, 1.36, "Vortex full set ranged damage")
	assert_int(player.RangedCritChance).is_equal(27)
	_close(player.AmmoSaveChance, 0.25, "Vortex breastplate ammo save")
	_close(player.EffectiveSpeed, 3.3, "Vortex leggings speed")
	assert_int(player.ComputeRangedDamage(100, true)).is_equal(272)
	assert_int(player.ComputeRangedDamage(100, false)).is_equal(136)
	assert_bool(player.HasArmorSet("Vortex")).is_true()

	player.ToggleVortexStealth()
	assert_bool(player.VortexStealthActive).is_true()
	_close(player.EffectiveSpeed, 0.99, "Vortex stealth slows movement to 30%")
	await get_tree().create_timer(0.65).timeout
	assert_bool(player.Stealth <= 0.02).override_failure_message("Vortex stealth should drain to 0 after ~0.42s").is_true()
	_close(player.RangedDamageMultiplier, 2.16, "Vortex fully stealthed ranged damage")
	assert_int(player.RangedCritChance).is_equal(47)
	assert_int(player.ComputeRangedDamage(100, false)).is_equal(216)
	assert_int(player.ComputeRangedDamage(100, true)).is_equal(432)

	player.ToggleVortexStealth()
	assert_bool(player.VortexStealthActive).is_false()
	_close(player.EffectiveSpeed, 3.3, "Vortex speed restored when stealth off")
	await get_tree().create_timer(0.65).timeout
	assert_bool(player.Stealth >= 0.98).override_failure_message("Stealth should recover to 1.0").is_true()
	_close(player.RangedDamageMultiplier, 1.36, "Vortex unstealthed ranged damage")

	player.ToggleVortexStealth()
	player.GiveItem("CopperHelmet", 1)
	player.EquipSelectedArmor("CopperHelmet")
	await get_tree().process_frame
	assert_bool(player.HasArmorSet("Vortex")).is_false()
	assert_bool(player.VortexStealthActive).is_false()
	_close(player.Stealth, 1.0, "Stealth resets when Vortex set is removed")

	await Helper.dispose_world(self, world)


func test_nebula_boosters_stack_and_apply_magic_life_mana_effects() -> void:
	var holder := []
	var player: CharacterBody3D = await _spawn(holder)
	var world: Node = holder[0]
	var base_max_mana: int = player.EffectiveMaxMana
	var base_max_health: int = player.EffectiveMaxHealth
	_equip_set(player, ["NebulaHelmet", "NebulaBreastplate", "NebulaLeggings"])
	await get_tree().process_frame

	assert_int(player.EffectiveMaxMana).is_equal(base_max_mana + 60)
	assert_int(player.EffectiveDefense).is_equal(46)
	_close(player.ManaCostMultiplier, 0.85, "Nebula mana cost multiplier")
	assert_int(player.GetMagicManaCost("WaterBolt")).is_equal(8)
	assert_int(player.GetMagicManaCost("WandOfSparking")).is_equal(1)
	_close(player.MagicDamageMultiplier, 1.26, "Nebula magic damage")
	assert_int(player.MagicCritChance).is_equal(16)
	assert_int(player.ComputeMagicDamage(100, false)).is_equal(126)
	assert_int(player.ComputeMagicDamage(100, true)).is_equal(252)
	_close(player.EffectiveSpeed, 3.3, "Nebula leggings speed")

	# Dropped booster pickup actually flies to the player and grants the Life Nebula buff.
	assert_bool(player.TrySpawnNebulaBooster(player.global_position + Vector3(0.8, 0.8, 0.0), 0, true)).is_true()
	var pickups := get_tree().get_nodes_in_group("nebula_pickup")
	assert_int(pickups.size()).is_equal(1)
	await get_tree().physics_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	assert_int(player.NebulaLifeLevel).is_equal(1)
	assert_bool(player.HasBuff("NebulaLife1")).is_true()
	assert_int(player.NebulaLifeRegenBonus).is_equal(6)
	# 30-tick cooldown blocks an immediate second drop.
	assert_bool(player.TrySpawnNebulaBooster(player.global_position, 1, true)).is_false()
	await get_tree().create_timer(0.6).timeout

	player.CollectNebulaBooster(0)
	player.CollectNebulaBooster(0)
	assert_int(player.NebulaLifeLevel).is_equal(3)
	assert_bool(player.HasBuff("NebulaLife3") and not player.HasBuff("NebulaLife1")).is_true()
	player.CollectNebulaBooster(0)
	assert_int(player.NebulaLifeLevel).is_equal(3)

	player.CollectNebulaBooster(2)
	assert_int(player.NebulaDamageLevel).is_equal(1)
	_close(player.MagicDamageMultiplier, 1.41, "Nebula damage booster +15% magic")
	_close(player.RangedDamageMultiplier, 1.15, "Nebula damage booster +15% ranged")
	_close(player.MeleeDamageMultiplier, 1.15, "Nebula damage booster +15% melee")
	_close(player.SummonDamageMultiplier, 1.15, "Nebula damage booster +15% summon")
	assert_int(player.ComputeMagicDamage(100, false)).is_equal(141)

	player.CollectNebulaBooster(1)
	player.CollectNebulaBooster(1)
	player.CollectNebulaBooster(1)
	assert_int(player.NebulaManaLevel).is_equal(3)
	player.Mana = 0
	await get_tree().create_timer(0.5).timeout
	assert_int(player.Mana).override_failure_message("Mana Nebula should regenerate ~30 mana/s at level 3").is_greater_equal(10)

	player.Health = player.EffectiveMaxHealth - 80
	await get_tree().create_timer(0.5).timeout
	assert_int(player.Health).override_failure_message("Life Nebula should regenerate health").is_greater(player.EffectiveMaxHealth - 80)

	# Vanilla Nebula buffs remain effective for their 8s timer after the set is removed,
	# while new boosters can no longer drop.
	player.GiveItem("CopperHelmet", 1)
	player.EquipSelectedArmor("CopperHelmet")
	await get_tree().process_frame
	assert_bool(player.HasArmorSet("Nebula")).is_false()
	assert_int(player.NebulaLifeLevel).is_equal(3)
	assert_int(player.NebulaManaLevel).is_equal(3)
	assert_int(player.NebulaDamageLevel).is_equal(1)
	player.RemoveBuff("NebulaDamage1")
	assert_bool(player.TrySpawnNebulaBooster(player.global_position, 2, true)).is_false()
	# Expiry downgrades in vanilla order: level 2 -> level 1 (fresh 8s) -> 0.
	player.ApplyBuff("NebulaDamage2", 0.15)
	await get_tree().create_timer(0.3).timeout
	assert_int(player.NebulaDamageLevel).is_equal(1)
	assert_bool(player.HasBuff("NebulaDamage1")).is_true()
	assert_bool(player.HasBuff("NebulaDamage2")).is_false()

	await Helper.dispose_world(self, world)


func test_stardust_guardian_and_minion_cap() -> void:
	var holder := []
	var player: CharacterBody3D = await _spawn(holder)
	var world: Node = holder[0]
	var base_minions: int = player.MaxMinionCount
	_equip_set(player, ["StardustHelmet", "StardustBreastplate", "StardustLeggings"])
	await get_tree().process_frame
	await get_tree().physics_frame

	assert_int(player.EffectiveDefense).is_equal(38)
	assert_int(player.MaxMinionCount).is_equal(base_minions + 5)
	_close(player.SummonDamageMultiplier, 1.66, "Stardust summon damage")
	_close(player.WhipRangeMultiplier, 1.30, "Stardust whip range")
	assert_int(player.ComputeSummonDamage(100)).is_equal(166)
	assert_bool(player.HasStardustGuardian).is_true()
	assert_bool(player.HasBuff("StardustGuardian")).is_true()
	var guardians := get_tree().get_nodes_in_group("stardust_guardian")
	assert_int(guardians.size()).is_equal(1)
	if guardians.size() == 1:
		var guardian = guardians[0]
		var sprite = guardian.get_node_or_null("GuardianSprite")
		assert_object(sprite).override_failure_message("Stardust Guardian sprite missing").is_not_null()
		if sprite != null:
			assert_str(sprite.SpriteName).is_equal("Projectile_623")
			assert_int(sprite.TotalFrames).is_equal(19)

	# Alien Hornet (enemy) is hunted and punched by the guardian.
	var target = world.SpawnManager.SpawnLunarEnemy("VortexHornet", player.global_position + Vector3(2.6, 0.8, 0.5), "VortexPillar")
	assert_object(target).is_not_null()
	if target != null:
		target.set_physics_process(false)
		var before: int = target.Health.CurrentHealth
		var deadline := Time.get_ticks_msec() + 2500
		while Time.get_ticks_msec() < deadline and target.Health.CurrentHealth == before:
			await get_tree().create_timer(0.05).timeout
		assert_int(target.Health.CurrentHealth).override_failure_message("Stardust Guardian did not punch its target").is_less(before)
		if guardians.size() == 1:
			assert_int(guardians[0].PunchCount).is_greater_equal(1)

	# Stardust set raises the minion cap from 3 to 8 and evicts the oldest minion.
	for _i in range(10):
		player.SpawnPlayerMinion("SlimeStaff", 10)
	await get_tree().process_frame
	await get_tree().physics_frame
	var minions := 0
	for node in get_tree().get_nodes_in_group("summon_minion"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			minions += 1
	assert_int(minions).is_equal(base_minions + 5)

	player.GiveItem("CopperHelmet", 1)
	player.EquipSelectedArmor("CopperHelmet")
	await get_tree().process_frame
	await get_tree().physics_frame
	assert_bool(player.HasArmorSet("Stardust")).is_false()
	assert_bool(player.HasStardustGuardian).is_false()
	assert_bool(player.HasBuff("StardustGuardian")).is_false()
	assert_int(player.MaxMinionCount).is_equal(base_minions + 4) # breastplate + leggings remain equipped
	assert_int(get_tree().get_nodes_in_group("stardust_guardian").size()).is_equal(0)

	await Helper.dispose_world(self, world)
