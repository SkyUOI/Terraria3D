class_name TestSnakeBandCatalystHoney
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 follow-up accessory batch:
# - Snake Band 6157 / Ouroboros Ring 6162 / Druidic Serpent Cloak 6186:
#   every 3rd whip attack (starting with the first attack after 2s whip idle) triggers an
#   extra simultaneous whip swing: 30% damage (min 3), 25% knockback, full tag effect;
#   uses next whip after selected inventory slot only when maxTagEffects > 1, else the
#   currently used whip.
# - Philosopher's Stone 535 / Charm of Myths 860 / Catalyst Band 6185 pStone:
#   Potion Sickness duration x0.75 on apply; equipping/unequipping adjusts remaining
#   Potion Sickness duration (x0.75 / divide by 0.75).
# - Catalyst Band 6185 catalystBand: player hits apply AcceleratePoisons 5s on target;
#   boostable afflictions (Poisoned, OnFire, etc.) deal double DoT while active.
# - Honey buff: +1 HP/s regen and cancels up to 2 HP/s of negative life regen first
#   (Poisoned 2 DPS + Honey => +1 HP/s; On Fire 4 DPS + Honey => -1 HP/s).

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
	player.Godmode = false
	player.InvincibilityTime = 0.66
	player.IncomingDamageVarianceRollOverrideForTest = 0
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearWeaponHitImmunityForTest()
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ResetSnakeBandStateForTest()
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)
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
	for group_name in ["magic_projectile", "special_arrow_projectile", "arrow_projectile",
			"special_ranged_projectile", "special_gun_projectile", "ranged_projectile",
			"dropped_item", "vanilla_dust", "deerclops_dust", "moon_event_enemy", "enemy"]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _clear_accessories(player: CharacterBody3D) -> void:
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearMainInventory()

func _equip(player: CharacterBody3D, item_id: String) -> void:
	player.GiveItem(item_id, 1)
	assert_bool(player.EquipAccessory(item_id)).override_failure_message(
		"Failed to equip " + item_id).is_true()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn accessory dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _set_whip_slots(player: CharacterBody3D, first_whip: String, second_whip: String = "") -> void:
	player.ClearMainInventory()
	player.SetMainSlotForTest(0, first_whip, 1, 0)
	player.SetMainSlotForTest(1, second_whip, (1 if second_whip != "" else 0), 0)
	player.SelectHotbarSlot(0)

func _whip_swing(player: CharacterBody3D) -> void:
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()

func _clear_buff_sickness(player: CharacterBody3D) -> void:
	player.RemoveBuff("PotionSickness")
	await get_tree().process_frame

func _drink_potion(player: CharacterBody3D, potion_id: String = "HealingPotion") -> void:
	player.ClearMainInventory()
	player.GiveItem(potion_id, 1)
	assert_bool(player.SelectItemById(potion_id)).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await get_tree().process_frame

func test_snake_band_extra_whip_swing_rules() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()
	_clear_accessories(player)
	var dummy = _spawn_dummy(world, cam.global_position + forward * 3.4)
	await get_tree().physics_frame
	await get_tree().physics_frame

	# Without Snake Band no extra swings.
	player.ResetSnakeBandStateForTest()
	_set_whip_slots(player, "LeatherWhip", "BoneWhip")
	for _i in range(4):
		_whip_swing(player)
	assert_int(int(player.SnakeBandExtraSwings)).is_equal(0)
	assert_int(int(player.WhipTargetsHitLastSwing)).is_equal(1)

	# Snake Band alone (maxTagEffects 1): first attack triggers extra swing using same whip,
	# then extra occurs again on the 4th attack (counter 0,1,2,3: 0 and 3 are %3==0).
	await _clear_combat()
	dummy = _spawn_dummy(world, cam.global_position + forward * 3.4)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_equip(player, "SnakeBand")
	player.ResetSnakeBandStateForTest()
	assert_bool(player.HasSnakeBandEffect).is_true()
	assert_int(int(player.MaxTagEffects)).override_failure_message(
		"Snake Band alone grants no extra tag effect slot").is_equal(1)
	_set_whip_slots(player, "LeatherWhip", "BoneWhip")
	_whip_swing(player)
	assert_int(int(player.SnakeBandWhipSwings)).is_equal(0)
	assert_int(int(player.SnakeBandExtraSwings)).is_equal(1)
	assert_str(str(player.SnakeBandLastExtraItemId)).is_equal("LeatherWhip")
	assert_int(int(player.SnakeBandExtraHitsLastSwing)).is_equal(1)
	assert_int(int(player.SnakeBandLastExtraDamage)).override_failure_message(
		"LeatherWhip 14 * 0.3 = 4 extra damage").is_equal(4)
	assert_float(float(player.SnakeBandLastExtraKnockback)).override_failure_message(
		"LeatherWhip KB 1 * 0.25 = 0.25").is_equal_approx(0.25, 0.001)
	assert_bool(bool(dummy.get_meta("whip_tagged", false))).is_true()
	assert_str(str(dummy.get_meta("whip_tag_item", ""))).is_equal("LeatherWhip")
	for _i in range(2):
		_whip_swing(player)
	assert_int(int(player.SnakeBandWhipSwings)).is_equal(2)
	assert_int(int(player.SnakeBandExtraSwings)).override_failure_message(
		"2nd and 3rd swings should not trigger Snake Band extra swing").is_equal(1)
	_whip_swing(player)
	assert_int(int(player.SnakeBandWhipSwings)).is_equal(3)
	assert_int(int(player.SnakeBandExtraSwings)).override_failure_message(
		"4th swing (counter 3) should trigger Snake Band").is_equal(2)

	# 2-second whip idle resets repeatWhipSwings to -1, so the next attack triggers again.
	player.AdvanceSnakeBandResetForTest(1.5)
	assert_int(int(player.SnakeBandWhipSwings)).is_equal(3)
	player.AdvanceSnakeBandResetForTest(0.6)
	assert_int(int(player.SnakeBandWhipSwings)).is_equal(-1)
	_whip_swing(player)
	assert_int(int(player.SnakeBandWhipSwings)).is_equal(0)
	assert_int(int(player.SnakeBandExtraSwings)).is_equal(3)

	# maxTagEffects > 1 (Silver Bracer): extra swing uses the next whip in inventory after
	# the selected slot; full tag effect and 3x tagDuration (4s -> 12s) applied.
	_equip(player, "SilverBracer")
	assert_int(int(player.MaxTagEffects)).override_failure_message(
		"Silver Bracer adds +1 tag effect slot").is_equal(2)
	assert_float(float(player.TagEffectDurationMultiplier)).is_equal_approx(3.0, 0.001)
	player.ResetSnakeBandStateForTest()
	_set_whip_slots(player, "LeatherWhip", "BoneWhip")
	var before_tag := Time.get_ticks_msec() * 0.001
	_whip_swing(player)
	assert_int(int(player.SnakeBandExtraSwings)).is_equal(1)
	assert_str(str(player.SnakeBandLastExtraItemId)).override_failure_message(
		"maxTagEffects>1 should use next inventory whip BoneWhip").is_equal("BoneWhip")
	assert_int(int(player.SnakeBandLastExtraDamage)).override_failure_message(
		"BoneWhip 29 * 0.3 = 8 extra damage").is_equal(8)
	assert_float(float(player.SnakeBandLastExtraKnockback)).is_equal_approx(0.5, 0.001)
	assert_str(str(dummy.get_meta("whip_tag_item", ""))).is_equal("BoneWhip")
	assert_int(int(dummy.get_meta("whip_tag_bonus", 0))).is_equal(7)
	var expire := float(dummy.get_meta("whip_tag_expire", 0.0))
	assert_bool(expire - before_tag > 11.0 and expire - before_tag < 13.0).override_failure_message(
		"Silver Bracer BoneWhip tag should last 12s, got %.2f" % (expire - before_tag)).is_true()

	# Also ensure slot ordering: a whip before selected slot is ignored; next slot is used.
	player.ClearMainInventory()
	player.SetMainSlotForTest(0, "BoneWhip", 1, 0)
	player.SetMainSlotForTest(1, "LeatherWhip", 1, 0)
	player.SetMainSlotForTest(2, "SlimeWhip", 1, 0)
	player.SelectHotbarSlot(1)
	player.ResetSnakeBandStateForTest()
	_whip_swing(player)
	assert_str(str(player.SnakeBandLastExtraItemId)).is_equal("SlimeWhip")

	# Ouroboros Ring and Druidic Serpent Cloak inherit Snake Band; OuroborosRing also
	# grants Mobius Strip (+1 tag slot +10% whip range), DruidicSerpentCloak does not.
	for entry in ["OuroborosRing", "DruidicSerpentCloak"]:
		_clear_accessories(player)
		_equip(player, str(entry))
		player.ResetSnakeBandStateForTest()
		_set_whip_slots(player, "LeatherWhip", "BoneWhip")
		_whip_swing(player)
		assert_int(int(player.SnakeBandExtraSwings)).override_failure_message(
			str(entry) + " must trigger Snake Band extra swing").is_equal(1)
		if str(entry) == "OuroborosRing":
			assert_int(int(player.MaxTagEffects)).is_equal(2)
			assert_str(str(player.SnakeBandLastExtraItemId)).is_equal("BoneWhip")
		else:
			assert_int(int(player.MaxTagEffects)).is_equal(1)
			assert_str(str(player.SnakeBandLastExtraItemId)).is_equal("LeatherWhip")

	# Other maxTagEffects accessories: MobiusStrip+1, WickedArmlet+1, TwilightGrasp+2.
	for entry in [["MobiusStrip", 2], ["WickedArmlet", 2], ["TwilightGrasp", 3]]:
		_clear_accessories(player)
		_equip(player, str(entry[0]))
		assert_int(int(player.MaxTagEffects)).override_failure_message(
			str(entry[0]) + " MaxTagEffects").is_equal(int(entry[1]))

	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_philosopher_stone_catalyst_band_charm_potion_delay() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	_clear_accessories(player)
	player.Health = 100
	player.HealthMax = 1000
	player.Health = 100

	# Baseline Healing Potion: 60s Potion Sickness.
	await _drink_potion(player)
	assert_bool(player.HasBuff("PotionSickness")).is_true()
	var base_remaining := float(player.GetBuffRemainingTime("PotionSickness"))
	assert_float(base_remaining).override_failure_message(
		"Baseline Healing Potion PotionSickness should be 60s, got %.2f" % base_remaining
		).is_between(59.0, 60.0)
	await _clear_buff_sickness(player)

	# CatalystBand / PhilosophersStone / CharmofMyths all set pStone: 60 * 0.75 = 45s.
	for item_id in ["CatalystBand", "PhilosophersStone", "CharmofMyths"]:
		_clear_accessories(player)
		_equip(player, item_id)
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(player.HasPhilosopherStoneEffect).override_failure_message(
			item_id + " must set pStone effect").is_true()
		player.Health = 100
		player.HealthMax = 1000
		await _drink_potion(player)
		var remaining := float(player.GetBuffRemainingTime("PotionSickness"))
		assert_float(remaining).override_failure_message(
			item_id + " pStone PotionSickness should be 45s, got %.2f" % remaining
			).is_between(44.0, 45.0)
		# Removing the accessory adjusts remaining PotionSickness by /0.75 back up.
		_clear_accessories(player)
		await get_tree().process_frame
		await get_tree().process_frame
		var restored := float(player.GetBuffRemainingTime("PotionSickness"))
		assert_float(restored).override_failure_message(
			item_id + " unequip should restore PotionSickness duration, got %.2f" % restored
			).is_between(remaining + 10.0, 60.0)
		await _clear_buff_sickness(player)

	# Drink without pStone, then equip CatalystBand: remaining duration x0.75.
	_clear_accessories(player)
	player.Health = 100
	player.HealthMax = 1000
	await _drink_potion(player)
	var before_equip := float(player.GetBuffRemainingTime("PotionSickness"))
	_equip(player, "CatalystBand")
	await get_tree().process_frame
	await get_tree().process_frame
	var after_equip := float(player.GetBuffRemainingTime("PotionSickness"))
	assert_float(after_equip).override_failure_message(
		"Equipping pStone should multiply remaining PotionSickness by 0.75 (%.2f -> %.2f)" % [
			before_equip, after_equip]).is_between(before_equip * 0.70, before_equip * 0.80)
	assert_int(int(player.PotionSicknessAdjustments)).is_greater_equal(1)
	_clear_accessories(player)
	await get_tree().process_frame
	await get_tree().process_frame
	var after_remove := float(player.GetBuffRemainingTime("PotionSickness"))
	assert_float(after_remove).is_greater(after_equip + 10.0)

	await _clear_buff_sickness(player)
	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_catalyst_band_accelerate_poisons_and_dot_doubling() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "CatalystBand")
	assert_bool(player.HasCatalystBandEffect).is_true()
	var dummy = _spawn_dummy(world, cam.global_position + forward * 1.8 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame

	# Catalyst Band inherits accPoisonBarb and applies AcceleratePoisons on player hits.
	player.ClearMainInventory()
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)
	player.GiveItem("WoodenBow", 1)
	player.GiveItem("WoodenArrow", 30)
	assert_bool(player.SelectItemById("WoodenBow")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var applied := false
	for _i in range(120):
		await get_tree().physics_frame
		if bool(dummy.HasDebuff("Poisoned")) and bool(dummy.HasDebuff("AcceleratePoisons")):
			applied = true
			break
	assert_bool(applied).override_failure_message(
		"CatalystBand arrow hit must apply Poisoned + AcceleratePoisons").is_true()
	var accel_remaining := float(dummy.GetDebuffRemaining("AcceleratePoisons"))
	assert_float(accel_remaining).override_failure_message(
		"AcceleratePoisons duration should be 300 ticks (5s), got %.2f" % accel_remaining
		).is_between(4.0, 5.0)
	assert_float(float(dummy.GetDebuffRemaining("Poisoned"))).is_between(1.0, 1.5)

	# Vanilla DOTTally: boostable afflictions double while AcceleratePoisons is active.
	var cases := [["Poisoned", 6, 12], ["OnFire", 4, 8], ["Venom", 30, 60]]
	for entry in cases:
		var buff_id := str(entry[0])
		var base_dps := int(entry[1])
		var boosted_dps := int(entry[2])
		dummy.ClearEntityDebuffsForTest()
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = 500000
		dummy.Health.CurrentHealth = 500000
		dummy.ApplyEntityDebuff(buff_id, 10.0)
		dummy.AdvanceDebuffsForTest(1.0)
		assert_int(500000 - int(dummy.Health.CurrentHealth)).override_failure_message(
			"%s base DoT should be %d DPS" % [buff_id, base_dps]).is_equal(base_dps)

		dummy.ClearEntityDebuffsForTest()
		dummy.Health.MaxHealth = 500000
		dummy.Health.CurrentHealth = 500000
		dummy.ApplyEntityDebuff(buff_id, 10.0)
		dummy.ApplyEntityDebuff("AcceleratePoisons", 10.0)
		dummy.AdvanceDebuffsForTest(1.0)
		assert_int(500000 - int(dummy.Health.CurrentHealth)).override_failure_message(
			"%s with AcceleratePoisons should be %d DPS" % [buff_id, boosted_dps]
			).is_equal(boosted_dps)

	# AcceleratePoisons expiry restores normal DoT.
	dummy.ClearEntityDebuffsForTest()
	dummy.Health.MaxHealth = 500000
	dummy.Health.CurrentHealth = 500000
	dummy.ApplyEntityDebuff("Poisoned", 10.0)
	dummy.ApplyEntityDebuff("AcceleratePoisons", 0.5)
	dummy.AdvanceDebuffsForTest(1.0)
	assert_bool(dummy.HasDebuff("AcceleratePoisons")).is_false()
	assert_int(500000 - int(dummy.Health.CurrentHealth)).override_failure_message(
		"Expired AcceleratePoisons should not double Poisoned").is_equal(6)

	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_honey_regen_and_negative_regen_cancellation() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	# Drive BuffManager directly with exact 1s steps (no natural regen interference).
	player.set_process(false)
	player.set_physics_process(false)
	player.HealthMax = 1000000

	# Honey alone: +1 HP/s (vanilla lifeRegen += 2/tick, 120 count per HP).
	player.ClearAllBuffsForTest()
	player.Health = 100000
	player.ApplyBuff("Honey", 10.0)
	player.ProcessBuffsForTest(1.0)
	assert_int(int(player.Health)).override_failure_message(
		"Honey base regen should be +1 HP/s, got %d" % (int(player.Health) - 100000)
		).is_equal(100001)

	# Poisoned alone: 2 HP/s damage.
	player.ClearAllBuffsForTest()
	player.Health = 100000
	player.ApplyBuff("Poisoned", 10.0)
	player.ProcessBuffsForTest(1.0)
	assert_int(int(player.Health)).is_equal(99998)

	# Honey cancels up to 2 HP/s negative regen, then adds its own +1 HP/s:
	# Poisoned (2 DPS) + Honey => 0 damage + 1 heal = +1 HP/s.
	player.ClearAllBuffsForTest()
	player.Health = 100000
	player.ApplyBuff("Poisoned", 10.0)
	player.ApplyBuff("Honey", 10.0)
	player.ProcessBuffsForTest(1.0)
	assert_int(int(player.Health)).override_failure_message(
		"Poisoned + Honey should net +1 HP/s, got %d" % (int(player.Health) - 100000)
		).is_equal(100001)

	# On Fire 4 DPS - 2 canceled = 2 damage, Honey +1 heal => net -1 HP/s.
	player.ClearAllBuffsForTest()
	player.Health = 100000
	player.ApplyBuff("OnFire", 10.0)
	player.ApplyBuff("Honey", 10.0)
	player.ProcessBuffsForTest(1.0)
	assert_int(int(player.Health)).override_failure_message(
		"On Fire + Honey should net -1 HP/s, got %d" % (int(player.Health) - 100000)
		).is_equal(99999)

	# Honey at full health does not overheal; Poisoned + Honey at 1 HP survives.
	player.ClearAllBuffsForTest()
	player.Health = 1000000
	player.ApplyBuff("Honey", 10.0)
	player.ProcessBuffsForTest(1.0)
	assert_int(int(player.Health)).is_equal(1000000)

	player.ClearAllBuffsForTest()
	player.ClearAllBuffsForTest()
	player.Health = 1
	player.ApplyBuff("Poisoned", 10.0)
	player.ApplyBuff("Honey", 10.0)
	player.ProcessBuffsForTest(1.0)
	assert_int(int(player.Health)).is_equal(2)

	player.ClearAllBuffsForTest()
	await Helper.dispose_world(self, world)
