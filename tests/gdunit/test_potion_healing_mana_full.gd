extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-POTION-HEALING-MANA-FULL-BATCH:
# - Healing potions (Healing/Greater/Super/Restoration/BottledWater/Mushroom/JungleJuice)
#   restore exact Item.cs healLife values and apply Potion Sickness durations
#   (60s default, 45s Restoration/BottledWater, 30s Mushroom).
# - Mana potions restore exact healMana values and apply 5s Mana Sickness (buff 94),
#   reducing magic damage by up to 25% decaying with remaining time; Buff_94 icon/tooltip.
# - QuickHeal picks the best overheal-minimizing potion; QuickMana uses the first mana potion.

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
	player.set_process(false)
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
	assert_bool(tooltip.is_visible_in_tree()).is_true()
	return str((ui.find_child("TooltipText", true, false) as Label).text)

func test_healing_mana_potions_tooltips_buffs_and_quick_use() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]

	# Localization keys used by tooltips/status HUD.
	for key in [
		"Items.CommonItemTooltip.RestoresLife", "Items.CommonItemTooltip.RestoresMana",
		"Items.ItemTooltip.RestorationPotion", "Items.ItemTooltip.LifeFruitHealingPotion",
		"Game.BuffName.PotionSickness", "Game.BuffDescription.PotionSickness",
		"Game.BuffName.ManaSickness", "Game.BuffDescription.ManaSickness",
	]:
		var tr_text := _tr(key)
		assert_bool(tr_text != key and not tr_text.is_empty()).override_failure_message(
			"Missing localization: " + key).is_true()

	var max_hp := int(player.EffectiveMaxHealth)
	player.ClearMainInventory()
	player.GiveItem("RestorationPotion", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	ui.RefreshAllHud()
	await get_tree().process_frame
	var restoration_tip := await _hover_inventory_tooltip(ui, 0)
	assert_bool(restoration_tip.contains(_tr("Items.ItemName.RestorationPotion"))).override_failure_message(
		"Restoration tooltip name: " + restoration_tip).is_true()
	assert_bool(restoration_tip.contains(_tr("Legacy.LegacyTooltip.35"))).override_failure_message(
		"Restoration tooltip Consumable line: " + restoration_tip).is_true()
	var heal90_line := _tr("Items.CommonItemTooltip.RestoresLife").replace("{0}", "90")
	assert_bool(restoration_tip.contains(heal90_line)).override_failure_message(
		"Restoration tooltip Restores 90 life: " + restoration_tip).is_true()
	assert_bool(restoration_tip.contains(_tr("Items.ItemTooltip.RestorationPotion"))).override_failure_message(
		"Restoration tooltip reduced cooldown text: " + restoration_tip).is_true()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame

	# Healing potions: exact heal values and Potion Sickness durations.
	var heal_rows := [
		{"id": "LesserHealingPotion", "heal": 50, "dur": 60.0},
		{"id": "HealingPotion", "heal": 100, "dur": 60.0},
		{"id": "GreaterHealingPotion", "heal": 150, "dur": 60.0},
		{"id": "SuperHealingPotion", "heal": 200, "dur": 60.0},
		{"id": "BottledWater", "heal": 30, "dur": 45.0},
		{"id": "Mushroom", "heal": 15, "dur": 30.0},
		{"id": "RestorationPotion", "heal": 90, "dur": 45.0},
		{"id": "LifeFruitHealingPotion", "heal": 180, "dur": 60.0},
	]
	for row in heal_rows:
		player.RemoveBuff("PotionSickness")
		player.ClearMainInventory()
		player.GiveItem(str(row["id"]), 1)
		player.SelectHotbarSlot(0)
		await get_tree().process_frame
		await get_tree().process_frame
		player.Health = max_hp - 400
		player.UseSelectedItem()
		await get_tree().process_frame
		await get_tree().process_frame
		assert_int(int(player.CountInventoryItem(str(row["id"])))).override_failure_message(
			str(row["id"]) + " should be consumed").is_equal(0)
		assert_int(int(player.Health)).override_failure_message(
			str(row["id"]) + " heal mismatch").is_equal(max_hp - 400 + int(row["heal"]))
		assert_bool(player.HasBuff("PotionSickness")).override_failure_message(
			str(row["id"]) + " should apply Potion Sickness").is_true()
		var remaining := float(player.GetBuffRemainingTime("PotionSickness"))
		assert_bool(remaining > float(row["dur"]) - 2.0 and remaining <= float(row["dur"])).override_failure_message(
			"%s Potion Sickness expected %.1fs got %.2f" % [str(row["id"]), float(row["dur"]), remaining]).is_true()
		assert_bool(player.HasBuff("ManaSickness")).is_false()

	# Potion Sickness blocks another healing potion without consuming it.
	player.ClearMainInventory()
	player.GiveItem("HealingPotion", 1)
	player.SelectHotbarSlot(0)
	player.Health = max_hp - 400
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("HealingPotion"))).is_equal(1)
	assert_int(int(player.Health)).is_equal(max_hp - 400)
	player.RemoveBuff("PotionSickness")

	# Mana potions: exact mana restore, 5s Mana Sickness, decaying 25% magic damage reduction.
	var base_magic := float(player.MagicDamageMultiplier)
	player.ManaMax = 1000
	var mana_rows := [
		{"id": "LesserManaPotion", "mana": 50},
		{"id": "ManaPotion", "mana": 100},
		{"id": "GreaterManaPotion", "mana": 200},
		{"id": "SuperManaPotion", "mana": 400},
	]
	for row in mana_rows:
		player.ClearMainInventory()
		player.GiveItem(str(row["id"]), 1)
		player.SelectHotbarSlot(0)
		player.RemoveBuff("ManaSickness")
		player.RemoveBuff("PotionSickness")
		player.Mana = 0
		await get_tree().process_frame
		await get_tree().process_frame
		player.UseSelectedItem()
		await get_tree().process_frame
		await get_tree().process_frame
		assert_int(int(player.CountInventoryItem(str(row["id"])))).is_equal(0)
		assert_int(int(player.Mana)).override_failure_message(
			str(row["id"]) + " mana restore").is_equal(int(row["mana"]))
		assert_bool(player.HasBuff("ManaSickness")).override_failure_message(
			str(row["id"]) + " should apply Mana Sickness").is_true()
		assert_bool(player.HasBuff("PotionSickness")).override_failure_message(
			"Mana potions must not apply Potion Sickness").is_false()
		var remaining := float(player.GetBuffRemainingTime("ManaSickness"))
		assert_bool(remaining > 4.4 and remaining <= 5.0).override_failure_message(
			"Mana Sickness should be 5s, got %.2f" % remaining).is_true()
		var expected_magic := base_magic * (1.0 - 0.25 * (remaining / 5.0))
		assert_bool(absf(float(player.MagicDamageMultiplier) - expected_magic) < 0.005).override_failure_message(
			"Mana Sickness magic multiplier expected %.4f got %.4f" % [expected_magic, float(player.MagicDamageMultiplier)]).is_true()

	# Buff_94 icon and tooltip with decaying percentage.
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).is_not_null()
	if icon != null:
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		assert_object(icon_tex).is_not_null()
		if icon_tex != null and icon_tex.texture != null:
			assert_str(str(icon_tex.texture.resource_path)).ends_with("Buff_94.png")
		_push_motion(icon.get_global_rect().get_center())
		await get_tree().process_frame
		await get_tree().process_frame
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		assert_bool(buff_tip.is_visible_in_tree()).is_true()
		var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		var remaining := float(player.GetBuffRemainingTime("ManaSickness"))
		var pct := int(round(25.0 * clampf(remaining / 5.0, 0.0, 1.0)))
		assert_bool(buff_tip_text.contains(_tr("Game.BuffName.ManaSickness"))).override_failure_message(
			"Mana Sickness tooltip missing name: " + buff_tip_text).is_true()
		assert_bool(buff_tip_text.contains(_tr("Game.BuffDescription.ManaSickness"))).override_failure_message(
			"Mana Sickness tooltip missing description: " + buff_tip_text).is_true()
		assert_bool(buff_tip_text.contains(str(pct) + "%")).override_failure_message(
			"Mana Sickness tooltip missing percent %d%%: %s" % [pct, buff_tip_text]).is_true()

	# Mana Sickness decays and clears cleanly.
	player.RemoveBuff("ManaSickness")
	await get_tree().process_frame
	assert_bool(absf(float(player.MagicDamageMultiplier) - base_magic) < 0.0001).is_true()

	# QuickHeal picks the least-overheal potion (missing 40 -> Lesser 50 over Healing 100).
	player.ClearMainInventory()
	player.RemoveBuff("PotionSickness")
	player.GiveItem("HealingPotion", 1)
	player.GiveItem("LesserHealingPotion", 1)
	player.Health = max_hp - 40
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.QuickHeal()).is_true()
	assert_int(int(player.CountInventoryItem("HealingPotion"))).override_failure_message(
		"QuickHeal should preserve the larger potion when Lesser heals enough").is_equal(1)
	assert_int(int(player.CountInventoryItem("LesserHealingPotion"))).is_equal(0)
	assert_int(int(player.Health)).is_equal(max_hp)
	assert_bool(player.HasBuff("PotionSickness")).is_true()

	# QuickHeal handles RestorationPotion and applies its vanilla 45s delay.
	player.ClearMainInventory()
	player.RemoveBuff("PotionSickness")
	player.GiveItem("RestorationPotion", 1)
	player.GiveItem("HealingPotion", 1)
	player.Health = max_hp - 50
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.QuickHeal()).is_true()
	assert_int(int(player.CountInventoryItem("RestorationPotion"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("HealingPotion"))).is_equal(1)
	var restoration_remaining := float(player.GetBuffRemainingTime("PotionSickness"))
	assert_bool(restoration_remaining > 43.0 and restoration_remaining <= 45.0).override_failure_message(
		"Restoration Potion QuickHeal should use 45s Potion Sickness, got %.2f" % restoration_remaining).is_true()

	# QuickMana consumes the first mana potion and applies Mana Sickness.
	player.ClearMainInventory()
	player.RemoveBuff("PotionSickness")
	player.RemoveBuff("ManaSickness")
	player.Mana = 0
	player.GiveItem("ManaPotion", 1)
	player.GiveItem("GreaterManaPotion", 1)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.QuickMana()).is_true()
	assert_int(int(player.Mana)).is_equal(100)
	assert_int(int(player.CountInventoryItem("ManaPotion"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("GreaterManaPotion"))).is_equal(1)
	assert_bool(player.HasBuff("ManaSickness")).is_true()

	player.RemoveBuff("PotionSickness")
	player.RemoveBuff("ManaSickness")
	player.ClearMainInventory()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
