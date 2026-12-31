extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Brain of Confusion 3223 / Spore Sac 3336 / shield noKnockback:
# - Brain of Confusion: 1/6 dodge when buff 321 absent (80 ticks / 120 longInvince,
#   Buff 321 for 240 ticks: +10 all crit, +10% minion damage); retaliation chance
#   (300 + damage*2)/500 Confused nearby NPCs (90+d/3..300+d/2 ticks) + Projectile 565 cloud.
# - Spore Sac: 1/15 tick spawn roll, second 1/15<active or active>=10 abort, max 10 spores,
#   Projectile 567/568 damage 70 summon, knockback 1.5, pierce 1, Poisoned 5-10s, 60s life,
#   static immunity group 567 (10 ticks), 340px homing at 4px/tick smoothing 40:1, unequip fade.
# - noKnockback shields: Cobalt 156, Obsidian 397, Paladin 938, Frozen 3997, Hero 3998,
#   Ankh 1613, RoyalGuardHarness 6177, SilverShield 6183, RestorationShield 6188.

func _spawn_world(disable_process: bool = true) -> Array:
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
	player.HealthMax = 1000000
	player.Health = 1000000
	player.Mana = 500
	player.ManaMax = 500
	player.Godmode = false
	player.InvincibilityTime = 0.66
	player.IncomingDamageVarianceRollOverrideForTest = 0
	player.Team = 0
	player.set_physics_process(false)
	if disable_process:
		player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ResetDamageInvincibilityForTest()
	player.ResetBrainOfConfusionStateForTest()
	player.ResetSporeSacStateForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, world.get_node("MainGameUI")]

func _equip_list(player: CharacterBody3D, item_ids: Array) -> void:
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearAllBuffsForTest()
	for item_id in item_ids:
		player.GiveItem(str(item_id), 1)
		assert_bool(player.EquipAccessory(str(item_id))).override_failure_message(
			"Failed to equip " + str(item_id)).is_true()
	player.RefreshIceBarrierStateForTest()

func _hit(player: CharacterBody3D, amount: int, knockback: Vector3 = Vector3.ZERO) -> int:
	player.ResetDamageInvincibilityForTest()
	var before := int(player.Health)
	player.TakeDamage(amount, knockback, 5.0 if knockback != Vector3.ZERO else 0.0, 0)
	return before - int(player.Health)

func _close(actual: float, expected: float, context: String, eps: float = 0.001) -> void:
	assert_bool(absf(actual - expected) <= eps).override_failure_message(
		"%s: expected %.4f, got %.4f" % [context, expected, actual]).is_true()

func _spawn_zombie(world: Node, pos: Vector3) -> Node:
	world.SpawnManager.SpawnMinion("Zombie", pos)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and str(enemy.TypeId) == "Zombie":
			enemy.set_physics_process(false)
			enemy.global_position = pos
			enemy.velocity = Vector3.ZERO
			enemy.Health.Defense = 0
			enemy.Health.MaxHealth = 500000
			enemy.Health.CurrentHealth = 500000
			return enemy
	return null

func test_brain_of_confusion_dodge_buff_and_retaliation() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.HealthMax = 100000
	player.Health = 100000

	# No accessory: forced dodge roll cannot dodge.
	_equip_list(player, [])
	player.BrainOfConfusionDodgeRollOverrideForTest = 0
	assert_int(_hit(player, 100)).override_failure_message(
		"Without Brain of Confusion 100 damage should apply").is_equal(100)
	assert_int(int(player.BrainOfConfusionDodges)).is_equal(0)

	# Equip Brain: 1/6 dodge roll 0 dodges, grants 80-tick immunity + Buff 321.
	_equip_list(player, ["BrainOfConfusion"])
	player.ResetBrainOfConfusionStateForTest()
	player.BrainOfConfusionDodgeRollOverrideForTest = 0
	player.velocity = Vector3.ZERO
	player.ResetDamageInvincibilityForTest()
	var hp_before := int(player.Health)
	player.TakeDamage(100, Vector3.RIGHT, 5.0, 0)
	assert_int(int(player.Health)).override_failure_message(
		"Brain of Confusion dodge must prevent all damage").is_equal(hp_before)
	assert_int(int(player.BrainOfConfusionDodges)).is_equal(1)
	assert_bool(player.BrainOfConfusionBuffActive).is_true()
	assert_bool(player.HasBuff("BrainOfConfusionBuff")).is_true()
	assert_int(int(player.BrainOfConfusionDodgeAnimationCounter)).is_equal(300)
	_close(float(player.BrainOfConfusionLastDodgeImmunitySeconds), 80.0 / 60.0, "dodge i-frames")
	assert_float(float(player.GetBuffRemainingTime("BrainOfConfusionBuff"))).is_between(3.9, 4.0)
	assert_bool(player.velocity.is_equal_approx(Vector3.ZERO)).override_failure_message(
		"Dodge must happen before knockback").is_true()

	# Buff 321: +10 melee/ranged/magic crit, +10% minion damage only.
	player.ProcessBuffsForTest(0.0)
	assert_int(int(player.MeleeCritChance)).is_equal(10)
	assert_int(int(player.RangedCritChance)).is_equal(10)
	assert_int(int(player.MagicCritChance)).is_equal(10)
	_close(float(player.SummonDamageMultiplier), 1.1, "Buff 321 summon damage")
	_close(float(player.MeleeDamageMultiplier), 1.0, "Buff 321 no melee damage bonus")
	_close(float(player.RangedDamageMultiplier), 1.0, "Buff 321 no ranged damage bonus")
	_close(float(player.MagicDamageMultiplier), 1.0, "Buff 321 no magic damage bonus")

	# Buff 321 blocks further dodge rolls (vanilla FindBuffIndex(321) == -1 gate).
	player.ResetDamageInvincibilityForTest()
	assert_int(_hit(player, 100)).override_failure_message(
		"Buff 321 must block additional dodge").is_equal(100)
	assert_int(int(player.BrainOfConfusionDodges)).is_equal(1)

	# HUD Buff_321 icon + vanilla localization.
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.VisibleBuffSlotCount)).is_greater_equal(1)
	var icon0 := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon0).is_not_null()
	if icon0 != null:
		var tex := icon0.find_child("Icon", true, false) as TextureRect
		assert_object(tex).is_not_null()
		if tex != null and tex.texture != null:
			assert_str(str(tex.texture.resource_path)).ends_with("Buff_321.png")
	for key in ["Game.BuffName.BrainOfConfusionBuff", "Game.BuffDescription.BrainOfConfusionBuff"]:
		var translated := str(TranslationServer.translate(key))
		assert_bool(translated != key and not translated.is_empty()).override_failure_message(
			"Missing translation for " + key).is_true()

	# Long Invince (Cross Necklace) raises dodge immunity to 120 ticks.
	player.RemoveBuff("BrainOfConfusionBuff")
	player.GiveItem("CrossNecklace", 1)
	assert_bool(player.EquipAccessory("CrossNecklace")).is_true()
	player.ResetBrainOfConfusionStateForTest()
	player.BrainOfConfusionDodgeRollOverrideForTest = 0
	player.ResetDamageInvincibilityForTest()
	player.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	_close(float(player.BrainOfConfusionLastDodgeImmunitySeconds), 120.0 / 60.0, "longInvince dodge i-frames")
	player.RemoveBuff("BrainOfConfusionBuff")

	# Retaliation on a non-dodged hit: Confused nearby Zombie + Projectile 565 cloud.
	for old_cloud in get_tree().get_nodes_in_group("brain_of_confusion_cloud"):
		if is_instance_valid(old_cloud):
			old_cloud.queue_free()
	await get_tree().process_frame
	player.ClearAllBuffsForTest()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearMainInventory()
	player.GiveItem("BrainOfConfusion", 1)
	assert_bool(player.EquipAccessory("BrainOfConfusion")).is_true()
	player.ResetBrainOfConfusionStateForTest()
	player.BrainOfConfusionDodgeRollOverrideForTest = 5 # never dodge
	player.BrainOfConfusionConfuseRollOverrideForTest = 0 # always pass 300+2d/500
	player.BrainOfConfusionDurationTicksOverrideForTest = 120
	var zombie := _spawn_zombie(world, player.global_position + Vector3(2.0, 0.0, 0.0))
	assert_object(zombie).is_not_null()
	if zombie == null:
		await Helper.dispose_world(self, world)
		return
	zombie.ClearEntityDebuffsForTest()
	player.Health = 100000
	player.IncomingDamageVarianceRollOverrideForTest = 0
	player.ResetDamageInvincibilityForTest()
	player.TakeDamage(100, Vector3.ZERO, 0.0, 0)
	assert_int(int(player.BrainOfConfusionRetaliations)).is_equal(1)
	assert_int(int(player.BrainOfConfusionConfusedTargets)).override_failure_message(
		"Nearby Zombie should be Confused by Brain retaliation").is_equal(1)
	assert_bool(zombie.HasDebuff("Confused")).is_true()
	assert_float(float(zombie.GetDebuffRemaining("Confused"))).is_between(1.9, 2.0)
	assert_int(int(player.BrainOfConfusionCloudsSpawned)).is_equal(1)
	var clouds := get_tree().get_nodes_in_group("brain_of_confusion_cloud")
	assert_int(clouds.size()).is_equal(1)
	if clouds.size() > 0:
		var cloud := clouds[0]
		assert_str(str(cloud.SpriteName)).is_equal("Projectile_565")
		assert_int(int(cloud.Damage)).is_equal(0)
		assert_int(int(cloud.SpriteFrames)).is_equal(4)

	# Far enemy outside Confuse range is not affected.
	var far_zombie := _spawn_zombie(world, player.global_position + Vector3(40.0, 0.0, 0.0))
	assert_object(far_zombie).is_not_null()
	if far_zombie != null:
		far_zombie.ClearEntityDebuffsForTest()
		player.ResetDamageInvincibilityForTest()
		player.TakeDamage(10, Vector3.ZERO, 0.0, 0)
		assert_bool(far_zombie.HasDebuff("Confused")).override_failure_message(
			"Far enemy beyond ~300px should not be Confused").is_false()

	await Helper.dispose_world(self, world)

func test_spore_sac_spawn_rolls_cap_projectile_hit_and_unequip_fade() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	_equip_list(player, ["SporeSac"])
	player.ResetSporeSacStateForTest()

	# First 1/15 roll fails (non-zero).
	player.SporeSacFirstRollOverrideForTest = 1
	player.AdvanceSporeSacForTest(1.0 / 60.0)
	assert_int(int(player.SporeSacSpawnRolls)).is_equal(1)
	assert_int(int(player.SporeSacSpawnAttempts)).is_equal(0)
	# First roll passes, second roll 14 < active? active 0 -> passes second gate.
	player.SporeSacFirstRollOverrideForTest = 0
	player.SporeSacSecondRollOverrideForTest = 14
	player.AdvanceSporeSacForTest(1.0 / 60.0)
	assert_int(int(player.SporeSacSpawnRolls)).is_equal(2)
	assert_int(int(player.SporeSacSpawnAttempts)).is_equal(1)
	player.ResetSporeSacStateForTest()
	await get_tree().process_frame

	# Explicit spawns respect the 10 active cap and projectile fields.
	var base_pos := player.global_position + Vector3(1.0, 1.0, 0.0)
	for i in range(10):
		assert_bool(player.ForceSporeSacSpawnAtForTest(base_pos + Vector3(0.15 * i, 0.0, 0.0), 567)).override_failure_message(
			"Spore %d should spawn" % i).is_true()
	assert_int(int(player.SporeSacActiveSporeCount)).is_equal(10)
	assert_bool(player.ForceSporeSacSpawnAtForTest(base_pos, 567)).override_failure_message(
		"11th spore must be blocked by max 10").is_false()
	var spores := get_tree().get_nodes_in_group("spore_sac_spore")
	assert_int(spores.size()).is_equal(10)
	var spore := spores[0]
	assert_str(str(spore.SpriteName)).is_equal("Projectile_567")
	assert_int(int(spore.Damage)).is_equal(70)
	_close(float(spore.Knockback), 1.5, "spore knockback")
	assert_int(int(spore.PierceRemaining)).is_equal(1)
	_close(float(spore.LifeSeconds), 60.0, "spore lifetime")
	_close(float(spore.HomingRange), 340.0 / 32.0, "spore homing range")
	_close(float(spore.HomingSpeed), 4.0 * 1.875, "spore homing speed")
	_close(float(spore.HomingTurn), 1.0 / 41.0, "spore homing smoothing")
	assert_bool(bool(spore.UsesStaticNPCImmunity)).is_true()
	assert_str(str(spore.ImmunityKey)).is_equal("SporeSac567")
	_close(float(spore.StaticHitCooldownSeconds), 10.0 / 60.0, "spore static immunity")
	assert_str(str(spore.HitBuffId)).is_equal("Poisoned")
	_close(float(spore.HitBuffSeconds), 5.0, "spore poison min")
	_close(float(spore.HitBuffSecondsMax), 10.0, "spore poison max")
	assert_bool(bool(spore.DieOnTerrain)).is_false()

	# With 10 active, first roll passes but count >= 10 aborts before placement attempts.
	var rolls_before := int(player.SporeSacSpawnRolls)
	var attempts_before := int(player.SporeSacSpawnAttempts)
	player.SporeSacFirstRollOverrideForTest = 0
	player.SporeSacSecondRollOverrideForTest = 0
	player.AdvanceSporeSacForTest(1.0 / 60.0)
	assert_int(int(player.SporeSacSpawnRolls)).is_equal(rolls_before + 1)
	assert_int(int(player.SporeSacSpawnAttempts)).is_equal(attempts_before)

	# Reset and verify homing hit + Poisoned on a target (spawn at rest, homing must move it).
	player.ResetSporeSacStateForTest()
	await get_tree().process_frame
	var zombie := _spawn_zombie(world, player.global_position + Vector3(2.0, 0.0, 0.0))
	assert_object(zombie).is_not_null()
	if zombie == null:
		await Helper.dispose_world(self, world)
		return
	zombie.ClearEntityDebuffsForTest()
	var hp_before := int(zombie.Health.CurrentHealth)
	assert_bool(player.ForceSporeSacSpawnAtForTest(zombie.global_position + Vector3(1.2, 0.0, 0.0), 568)).is_true()
	for _i in range(45):
		await get_tree().physics_frame
		if int(zombie.Health.CurrentHealth) < hp_before:
			break
	var drop := hp_before - int(zombie.Health.CurrentHealth)
	assert_int(drop).override_failure_message(
		"Spore Sac spore should home to and damage target (drop=%d)" % drop).is_between(55, 85)
	assert_bool(zombie.HasDebuff("Poisoned")).override_failure_message(
		"Spore Sac hit must apply Poisoned 5-10s").is_true()
	assert_float(float(zombie.GetDebuffRemaining("Poisoned"))).is_between(4.5, 10.0)

	# Unequip while spores exist: fade after ~54 ticks (0.9s).
	player.ResetSporeSacStateForTest()
	await get_tree().process_frame
	assert_bool(player.ForceSporeSacSpawnAtForTest(player.global_position + Vector3(5.0, 5.0, 5.0), 567)).is_true()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.AdvanceSporeSacForTest(0.5)
	assert_int(int(player.SporeSacActiveSporeCount)).override_failure_message(
		"Spores should still exist before 54-tick fade").is_equal(1)
	player.AdvanceSporeSacForTest(0.5)
	await get_tree().process_frame
	assert_int(int(player.SporeSacActiveSporeCount)).override_failure_message(
		"Spores should fade after unequipping Spore Sac").is_equal(0)

	await Helper.dispose_world(self, world)

func test_shield_no_knockback_flags() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.HealthMax = 100000
	player.Health = 100000
	player.IncomingDamageVarianceRollOverrideForTest = 0

	# No shield: knockback applies.
	_equip_list(player, [])
	player.velocity = Vector3.ZERO
	player.ResetDamageInvincibilityForTest()
	player.TakeDamage(10, Vector3.RIGHT, 5.0, 0)
	assert_bool(player.velocity.is_equal_approx(Vector3(5.0, 0.0, 0.0))).override_failure_message(
		"Without noKnockback shield velocity should gain 5 m/s, got %s" % str(player.velocity)).is_true()
	assert_bool(player.NoKnockbackActive).is_false()

	var shields := ["CobaltShield", "ObsidianShield", "PaladinsShield", "FrozenShield",
		"HeroShield", "AnkhShield", "RoyalGuardHarness", "SilverShield", "RestorationShield"]
	for shield_id in shields:
		_equip_list(player, [shield_id])
		assert_bool(player.HasNoKnockbackAccessory).override_failure_message(
			shield_id + " should set noKnockback").is_true()
		assert_bool(player.NoKnockbackActive).is_true()
		player.velocity = Vector3.ZERO
		player.ResetDamageInvincibilityForTest()
		player.TakeDamage(10, Vector3.RIGHT, 5.0, 0)
		assert_bool(player.velocity.is_equal_approx(Vector3.ZERO)).override_failure_message(
			shield_id + " should suppress knockback, got %s" % str(player.velocity)).is_true()

	await Helper.dispose_world(self, world)
