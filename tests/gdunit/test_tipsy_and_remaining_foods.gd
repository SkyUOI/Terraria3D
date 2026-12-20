extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-FOOD-TIPSY-AND-REMAINING-FOODS-BATCH:
# - Ale/Sake apply vanilla buff 25 Tipsy (defense -4, melee damage/crit/speed up only),
#   use Buff_25 HUD icon/timer/tooltip, refresh duration, and never affect ranged/magic/summon.
# - Ale Tosser (AleThrowingGlove) held with Tipsy gets vanilla rangedDamage +10%, rangedCrit +5.
# - Eggnog heals 80 life with 40s Potion Sickness (2400 ticks); cooldown blocks reuse;
#   LesserHealingPotion heals 50 with 60s Potion Sickness (3600 ticks). Tooltips expand
#   vanilla common tooltip references and RestoresLife.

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

func _hover_inventory_tooltip(ui: Control, slot_index: int) -> String:
	var slot := ui.find_child("InvSlot_%d" % slot_index, true, false) as Control
	assert_object(slot).override_failure_message("Missing InvSlot_%d" % slot_index).is_not_null()
	if slot == null:
		return ""
	_push_motion(slot.get_global_rect().get_center())
	await get_tree().process_frame
	await get_tree().process_frame
	var tooltip := ui.find_child("Tooltip", true, false) as Control
	assert_object(tooltip).is_not_null()
	assert_bool(tooltip.is_visible_in_tree()).override_failure_message(
		"Inventory tooltip should be visible on hover").is_true()
	return str((ui.find_child("TooltipText", true, false) as Label).text)

func _assert_tipsy(player: CharacterBody3D, ui: Control, baseline: Dictionary) -> void:
	assert_bool(player.HasBuff("Tipsy")).override_failure_message(
		"Expected Tipsy buff active").is_true()
	var remaining := float(player.GetBuffRemainingTime("Tipsy"))
	assert_bool(remaining > 115.0 and remaining <= 240.0).override_failure_message(
		"Tipsy duration out of range: %.2f" % remaining).is_true()
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"Tipsy defense should be max(0, baseline - 4)").is_equal(maxi(int(baseline["def"]) - 4, 0))
	assert_bool(absf(float(player.MeleeDamageMultiplier) - (float(baseline["melee_dmg"]) + 0.10)) < 0.0001).override_failure_message(
		"Tipsy melee damage should be +10%% got %f" % float(player.MeleeDamageMultiplier)).is_true()
	assert_int(int(player.MeleeCritChance)).override_failure_message(
		"Tipsy melee crit should be +2").is_equal(int(baseline["melee_crit"]) + 2)
	assert_bool(absf(float(player.MeleeSpeedMultiplier) - (float(baseline["melee_speed"]) + 0.10)) < 0.0001).override_failure_message(
		"Tipsy melee speed should be +10%% got %f" % float(player.MeleeSpeedMultiplier)).is_true()
	assert_bool(absf(float(player.RangedDamageMultiplier) - float(baseline["ranged_dmg"])) < 0.0001).is_true()
	assert_bool(absf(float(player.MagicDamageMultiplier) - float(baseline["magic_dmg"])) < 0.0001).is_true()
	assert_bool(absf(float(player.SummonDamageMultiplier) - float(baseline["summon_dmg"])) < 0.0001).is_true()
	assert_int(int(player.RangedCritChance)).is_equal(int(baseline["ranged_crit"]))
	assert_int(int(player.MagicCritChance)).is_equal(int(baseline["magic_crit"]))
	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).override_failure_message("Missing Tipsy buff icon").is_not_null()
	if icon != null:
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		assert_object(icon_tex).is_not_null()
		if icon_tex != null and icon_tex.texture != null:
			assert_str(str(icon_tex.texture.resource_path)).ends_with("Buff_25.png")
		var time_label := icon.find_child("Time", true, false) as Label
		assert_object(time_label).is_not_null()
		if time_label != null:
			assert_bool(not str(time_label.text).is_empty()).is_true()
		_push_motion(icon.get_global_rect().get_center())
		await get_tree().process_frame
		await get_tree().process_frame
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		assert_bool(buff_tip.is_visible_in_tree()).override_failure_message(
			"Tipsy buff tooltip should be visible").is_true()
		var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		assert_bool(buff_tip_text.contains(_tr("Game.BuffName.Tipsy")) and buff_tip_text.contains(_tr("Game.BuffDescription.Tipsy"))).override_failure_message(
			"Tipsy buff tooltip mismatch: " + buff_tip_text).is_true()

func test_tipsy_foods_ale_tosser_and_healing_potions() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]

	# Localization keys used by the UI (vanilla packs).
	for key in [
		"Items.ItemName.Ale", "Items.ItemName.Sake", "Items.ItemName.Eggnog",
		"Items.ItemTooltip.Ale", "Items.ItemTooltip.Sake",
		"Items.CommonItemTooltip.TipsyStats", "Items.CommonItemTooltip.RestoresLife",
		"Game.BuffName.Tipsy", "Game.BuffDescription.Tipsy",
	]:
		var trans := _tr(key)
		assert_bool(trans != key and not trans.is_empty()).override_failure_message(
			"Missing localization: " + key).is_true()

	# Vanilla statDefense clamp: Tipsy at 0 armor defense stays at 0 (never negative).
	assert_int(int(player.EffectiveDefense)).is_equal(0)
	player.ApplyBuff("Tipsy", 60.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"Tipsy must clamp EffectiveDefense to 0 when base defense is 0").is_equal(0)
	player.RemoveBuff("Tipsy")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("Tipsy")).is_false()

	# Equip Iron armor (defense 9) so Tipsy's -4 defense is observable (9 -> 5).
	for piece in ["IronHelmet", "IronChainmail", "IronGreaves"]:
		player.GiveItem(str(piece), 1)
		assert_bool(player.EquipSelectedArmor(str(piece))).override_failure_message(
			"Failed to equip " + str(piece)).is_true()
	assert_int(int(player.EffectiveDefense)).is_equal(9)

	player.ClearMainInventory()
	player.GiveItem("Ale", 2)
	player.GiveItem("Sake", 1)
	player.GiveItem("Eggnog", 2)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame

	# 1) Inventory tooltip for Ale: name + Consumable + expanded TipsyStats + quote.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	ui.RefreshAllHud()
	await get_tree().process_frame
	var tip_text := await _hover_inventory_tooltip(ui, 0)
	assert_bool(tip_text.contains(_tr("Items.ItemName.Ale"))).override_failure_message(
		"Ale tooltip missing name: " + tip_text).is_true()
	assert_bool(tip_text.contains(_tr("Legacy.LegacyTooltip.35"))).override_failure_message(
		"Ale tooltip missing Consumable line: " + tip_text).is_true()
	assert_bool(tip_text.contains(_tr("Items.CommonItemTooltip.TipsyStats"))).override_failure_message(
		"Ale tooltip missing expanded TipsyStats: " + tip_text).is_true()
	var raw_ale := _tr("Items.ItemTooltip.Ale")
	var ale_lines := raw_ale.split("\n")
	assert_bool(tip_text.contains(str(ale_lines[ale_lines.size() - 1]))).override_failure_message(
		"Ale tooltip missing quote line: " + tip_text).is_true()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame

	var baseline := {
		"def": float(player.EffectiveDefense),
		"melee_dmg": float(player.MeleeDamageMultiplier),
		"ranged_dmg": float(player.RangedDamageMultiplier),
		"magic_dmg": float(player.MagicDamageMultiplier),
		"summon_dmg": float(player.SummonDamageMultiplier),
		"melee_crit": float(player.MeleeCritChance),
		"ranged_crit": float(player.RangedCritChance),
		"magic_crit": float(player.MagicCritChance),
		"melee_speed": float(player.MeleeSpeedMultiplier),
	}

	# 2) Use Ale: consumes 1, applies Tipsy 7200 ticks = 120s, Buff_25 HUD icon/tooltip.
	player.SelectHotbarSlot(0)
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("Ale"))).is_equal(1)
	var ale_remaining := float(player.GetBuffRemainingTime("Tipsy"))
	assert_bool(ale_remaining > 118.0 and ale_remaining <= 120.0).override_failure_message(
		"Ale Tipsy duration should be 120s, got %.2f" % ale_remaining).is_true()
	await _assert_tipsy(player, ui, baseline)

	# 3) Use Sake while Tipsy is active: duration refreshes to 240s, no second icon.
	var before_sake := float(player.GetBuffRemainingTime("Tipsy"))
	await get_tree().create_timer(0.25).timeout
	player.SelectHotbarSlot(1)
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("Sake"))).is_equal(0)
	var after_sake := float(player.GetBuffRemainingTime("Tipsy"))
	assert_bool(after_sake > 236.0 and after_sake > before_sake).override_failure_message(
		"Sake should refresh Tipsy to 240s (before %.2f after %.2f)" % [before_sake, after_sake]).is_true()
	await _assert_tipsy(player, ui, baseline)

	# QuickBuff never consumes alcohol debuffs while Tipsy is active.
	player.GiveItem("Ale", 1)
	var ale_before_quick := int(player.CountInventoryItem("Ale"))
	assert_bool(player.QuickBuff()).override_failure_message(
		"QuickBuff should skip Tipsy debuff items").is_false()
	assert_int(int(player.CountInventoryItem("Ale"))).is_equal(ale_before_quick)
	assert_bool(player.HasBuff("Tipsy")).is_true()

	# 4) Ale Tosser (AleThrowingGlove) held with Tipsy gets vanilla ranged +10% / crit +5.
	player.ClearMainInventory()
	player.GiveItem("AleThrowingGlove", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(player.TipsyAleTosserBonus)).override_failure_message(
		"Ale Tosser should trigger Tipsy held bonus").is_true()
	assert_bool(absf(float(player.RangedDamageMultiplier) - (float(baseline["ranged_dmg"]) + 0.10)) < 0.0001).override_failure_message(
		"Ale Tosser Tipsy ranged damage should be +10%%").is_true()
	assert_int(int(player.RangedCritChance)).override_failure_message(
		"Ale Tosser Tipsy ranged crit should be +5").is_equal(int(baseline["ranged_crit"]) + 5)
	player.SelectHotbarSlot(1)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(player.TipsyAleTosserBonus)).is_false()
	assert_bool(absf(float(player.RangedDamageMultiplier) - float(baseline["ranged_dmg"])) < 0.0001).is_true()
	assert_int(int(player.RangedCritChance)).is_equal(int(baseline["ranged_crit"]))

	player.RemoveBuff("Tipsy")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("Tipsy")).is_false()
	assert_int(int(player.EffectiveDefense)).is_equal(int(baseline["def"]))
	assert_bool(absf(float(player.MeleeDamageMultiplier) - float(baseline["melee_dmg"])) < 0.0001).is_true()
	assert_int(int(player.MeleeCritChance)).is_equal(int(baseline["melee_crit"]))
	assert_bool(absf(float(player.MeleeSpeedMultiplier) - float(baseline["melee_speed"])) < 0.0001).is_true()

	# 5) Eggnog tooltip and heal 80 with 40s Potion Sickness (Item.eggnogDelay 2400 ticks).
	player.ClearMainInventory()
	player.GiveItem("Eggnog", 2)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	ui.RefreshAllHud()
	await get_tree().process_frame
	var eggnog_tip := await _hover_inventory_tooltip(ui, 0)
	assert_bool(eggnog_tip.contains(_tr("Items.ItemName.Eggnog"))).override_failure_message(
		"Eggnog tooltip missing name: " + eggnog_tip).is_true()
	assert_bool(eggnog_tip.contains(_tr("Legacy.LegacyTooltip.35"))).override_failure_message(
		"Eggnog tooltip missing Consumable line: " + eggnog_tip).is_true()
	var heal_line := _tr("Items.CommonItemTooltip.RestoresLife").replace("{0}", "80")
	assert_bool(eggnog_tip.contains(heal_line)).override_failure_message(
		"Eggnog tooltip missing 'Restores 80 life': " + eggnog_tip).is_true()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame

	player.RemoveBuff("PotionSickness")
	var max_hp := int(player.EffectiveMaxHealth)
	player.Health = max_hp - 200
	player.SelectHotbarSlot(0)
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("Eggnog"))).is_equal(1)
	assert_int(int(player.Health)).override_failure_message(
		"Eggnog should restore 80 life").is_equal(max_hp - 120)
	assert_bool(player.HasBuff("PotionSickness")).override_failure_message(
		"Eggnog must apply Potion Sickness").is_true()
	var sickness := float(player.GetBuffRemainingTime("PotionSickness"))
	assert_bool(sickness > 38.0 and sickness <= 40.0).override_failure_message(
		"Eggnog Potion Sickness should be 2400 ticks = 40s, got %.2f" % sickness).is_true()
	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)
	var potion_icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(potion_icon).is_not_null()
	if potion_icon != null:
		var potion_tex := potion_icon.find_child("Icon", true, false) as TextureRect
		if potion_tex != null and potion_tex.texture != null:
			assert_str(str(potion_tex.texture.resource_path)).ends_with("Buff_21.png")

	# Potion Sickness blocks further healing consumables without consuming them.
	player.Health = max_hp - 400
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("Eggnog"))).is_equal(1)
	assert_int(int(player.Health)).is_equal(max_hp - 400)

	# Removing Potion Sickness allows another Eggnog; heal clamps at max HP.
	player.RemoveBuff("PotionSickness")
	await get_tree().process_frame
	player.Health = max_hp - 50
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("Eggnog"))).is_equal(0)
	assert_int(int(player.Health)).is_equal(max_hp)
	assert_bool(player.HasBuff("PotionSickness")).is_true()

	# 6) Regression: LesserHealingPotion heals 50 and applies 60s Potion Sickness.
	player.RemoveBuff("PotionSickness")
	player.ClearMainInventory()
	player.GiveItem("LesserHealingPotion", 1)
	player.SelectHotbarSlot(0)
	player.Health = max_hp - 200
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("LesserHealingPotion"))).is_equal(0)
	assert_int(int(player.Health)).is_equal(max_hp - 150)
	assert_bool(player.HasBuff("PotionSickness")).is_true()
	var lesser_sickness := float(player.GetBuffRemainingTime("PotionSickness"))
	assert_bool(lesser_sickness > 58.0 and lesser_sickness <= 60.0).override_failure_message(
		"Lesser Healing Potion Potion Sickness should be 60s, got %.2f" % lesser_sickness).is_true()

	player.RemoveBuff("PotionSickness")
	player.ClearMainInventory()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
