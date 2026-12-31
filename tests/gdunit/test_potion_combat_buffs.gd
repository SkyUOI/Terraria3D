extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-POTION-COMBAT-BUFFS-BATCH:
# - MagicPowerPotion +20% magic damage only; RagePotion +10 all crits; WrathPotion +10% all damage.
# - SummoningPotion +1 max minion; AmmoReservationPotion +20% ammo save chance.
# - LifeforcePotion +20% base max life rounded to 20; EndurancePotion -10% damage taken.
# - MiningPotion pickSpeed -25% (PickSpeedMultiplier 0.75); Buff icons/tooltips/QuickBuff.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	get_tree().root.push_input(motion, true)

func _use_potion(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame

func _assert_active_icon(ui: Control, icon_name: String, buff_key: String, desc_key: String) -> void:
	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).is_not_null()
	if icon != null:
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		assert_object(icon_tex).is_not_null()
		if icon_tex != null and icon_tex.texture != null:
			assert_str(str(icon_tex.texture.resource_path)).ends_with(icon_name)
		_push_motion(icon.get_global_rect().get_center())
		await get_tree().process_frame
		await get_tree().process_frame
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		assert_bool(buff_tip.is_visible_in_tree()).is_true()
		var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		assert_bool(buff_tip_text.contains(_tr(buff_key))).override_failure_message(
			"Buff tooltip missing name %s: %s" % [buff_key, buff_tip_text]).is_true()
		assert_bool(buff_tip_text.contains(_tr(desc_key))).override_failure_message(
			"Buff tooltip missing description %s: %s" % [desc_key, buff_tip_text]).is_true()

func test_combat_utility_potion_buffs_and_quickbuff() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()

	# 1) Magic Power: +20% magic damage only, Buff_7 icon/tooltip.
	var base_melee := float(player.MeleeDamageMultiplier)
	var base_ranged := float(player.RangedDamageMultiplier)
	var base_magic := float(player.MagicDamageMultiplier)
	var base_summon := float(player.SummonDamageMultiplier)
	await _use_potion(player, "MagicPowerPotion")
	assert_int(int(player.CountInventoryItem("MagicPowerPotion"))).is_equal(0)
	assert_bool(player.HasBuff("MagicPower")).is_true()
	assert_bool(absf(float(player.MagicDamageMultiplier) - (base_magic + 0.20)) < 0.0001).is_true()
	assert_bool(absf(float(player.RangedDamageMultiplier) - base_ranged) < 0.0001).is_true()
	assert_bool(absf(float(player.MeleeDamageMultiplier) - base_melee) < 0.0001).is_true()
	assert_bool(absf(float(player.SummonDamageMultiplier) - base_summon) < 0.0001).is_true()
	var remaining := float(player.GetBuffRemainingTime("MagicPower"))
	assert_bool(remaining > 238.0 and remaining <= 240.0).is_true()
	await _assert_active_icon(ui, "Buff_7.png", "Game.BuffName.MagicPower", "Game.BuffDescription.MagicPower")
	player.RemoveBuff("MagicPower")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(absf(float(player.MagicDamageMultiplier) - base_magic) < 0.0001).is_true()

	# 2) Rage: +10 all crits, Buff_115 icon/tooltip.
	var base_mc := int(player.MeleeCritChance)
	var base_rc := int(player.RangedCritChance)
	var base_gc := int(player.MagicCritChance)
	await _use_potion(player, "RagePotion")
	assert_int(int(player.MeleeCritChance)).is_equal(base_mc + 10)
	assert_int(int(player.RangedCritChance)).is_equal(base_rc + 10)
	assert_int(int(player.MagicCritChance)).is_equal(base_gc + 10)
	await _assert_active_icon(ui, "Buff_115.png", "Game.BuffName.Rage", "Game.BuffDescription.Rage")
	player.RemoveBuff("Rage")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.MeleeCritChance)).is_equal(base_mc)

	# 3) Wrath: +10% all damage, Buff_117 icon/tooltip.
	await _use_potion(player, "WrathPotion")
	assert_bool(absf(float(player.MeleeDamageMultiplier) - (base_melee + 0.10)) < 0.0001).is_true()
	assert_bool(absf(float(player.RangedDamageMultiplier) - (base_ranged + 0.10)) < 0.0001).is_true()
	assert_bool(absf(float(player.MagicDamageMultiplier) - (base_magic + 0.10)) < 0.0001).is_true()
	assert_bool(absf(float(player.SummonDamageMultiplier) - (base_summon + 0.10)) < 0.0001).is_true()
	await _assert_active_icon(ui, "Buff_117.png", "Game.BuffName.Wrath", "Game.BuffDescription.Wrath")
	player.RemoveBuff("Wrath")
	await get_tree().process_frame
	await get_tree().process_frame

	# 4) Summoning: +1 max minion, Buff_110 icon/tooltip.
	var base_minions := int(player.MaxMinionCount)
	await _use_potion(player, "SummoningPotion")
	assert_int(int(player.MaxMinionCount)).is_equal(base_minions + 1)
	await _assert_active_icon(ui, "Buff_110.png", "Game.BuffName.Summoning", "Game.BuffDescription.Summoning")
	player.RemoveBuff("Summoning")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.MaxMinionCount)).is_equal(base_minions)

	# 5) Ammo Reservation: +20% ammo save chance, Buff_112 icon/tooltip.
	var base_ammo := float(player.AmmoSaveChance)
	await _use_potion(player, "AmmoReservationPotion")
	assert_bool(absf(float(player.AmmoSaveChance) - (base_ammo + 0.20)) < 0.0001).is_true()
	await _assert_active_icon(ui, "Buff_112.png", "Game.BuffName.AmmoReservation", "Game.BuffDescription.AmmoReservation")
	player.RemoveBuff("AmmoReservation")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(absf(float(player.AmmoSaveChance) - base_ammo) < 0.0001).is_true()

	# 6) Lifeforce: +20% base max life rounded to 20, Buff_113 icon/tooltip.
	player.HealthMax = 1000
	await get_tree().process_frame
	var base_max_hp := int(player.EffectiveMaxHealth)
	assert_int(base_max_hp).is_equal(1000)
	await _use_potion(player, "LifeforcePotion")
	assert_int(int(player.EffectiveMaxHealth)).is_equal(base_max_hp + 200)
	await _assert_active_icon(ui, "Buff_113.png", "Game.BuffName.Lifeforce", "Game.BuffDescription.Lifeforce")
	player.RemoveBuff("Lifeforce")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.EffectiveMaxHealth)).is_equal(1000)
	player.HealthMax = 100000

	# 7) Mining: pickSpeed -25% -> PickSpeedMultiplier 0.75, Buff_104 icon/tooltip.
	var base_pick := float(player.PickSpeedMultiplier)
	await _use_potion(player, "MiningPotion")
	assert_bool(absf(base_pick - 1.0) < 0.0001).is_true()
	assert_bool(absf(float(player.PickSpeedMultiplier) - 0.75) < 0.0001).is_true()
	await _assert_active_icon(ui, "Buff_104.png", "Game.BuffName.Mining", "Game.BuffDescription.Mining")
	player.RemoveBuff("Mining")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(absf(float(player.PickSpeedMultiplier) - 1.0) < 0.0001).is_true()

	# 8) Endurance: -10% damage taken after defense, Buff_114 icon/tooltip.
	# Neutralize incoming DamageVar so the defense/endurance formula is deterministic.
	player.IncomingDamageVarianceRollOverrideForTest = 0
	player.Health = 100000
	player.TakeDamage(100, Vector3.ZERO, 0.0, 0)
	var baseline_loss := 100000 - int(player.Health)
	assert_int(baseline_loss).is_equal(100)
	await get_tree().create_timer(0.8).timeout
	await _use_potion(player, "EndurancePotion")
	await _assert_active_icon(ui, "Buff_114.png", "Game.BuffName.Endurance", "Game.BuffDescription.Endurance")
	player.Health = 100000
	player.TakeDamage(100, Vector3.ZERO, 0.0, 0)
	# Vanilla Player.Hurt: (int)((1f - 0.1f) * 100) truncates float 89.99999 to 89.
	assert_int(int(player.Health)).override_failure_message(
		"Endurance should reduce 100 damage to vanilla (int)(0.9f * 100) = 89").is_equal(99911)
	player.RemoveBuff("Endurance")
	player.IncomingDamageVarianceRollOverrideForTest = -2147483648
	await get_tree().process_frame
	await get_tree().process_frame

	# QuickBuff consumes combat potions and applies their buffs.
	player.RemoveBuff("Wrath")
	player.RemoveBuff("MagicPower")
	player.ClearMainInventory()
	player.GiveItem("WrathPotion", 1)
	player.GiveItem("MagicPowerPotion", 1)
	await get_tree().process_frame
	assert_bool(player.QuickBuff()).is_true()
	assert_int(int(player.CountInventoryItem("WrathPotion"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("MagicPowerPotion"))).is_equal(0)
	assert_bool(player.HasBuff("Wrath")).is_true()
	assert_bool(player.HasBuff("MagicPower")).is_true()

	player.RemoveBuff("Wrath")
	player.RemoveBuff("MagicPower")
	player.ClearMainInventory()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
