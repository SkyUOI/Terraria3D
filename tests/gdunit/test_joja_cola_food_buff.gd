extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-FOOD-JOJACOLA-WELLFED-BATCH:
# - Joja Cola is a vanilla Consumable food: tooltip shows ItemName + Consumable + vanilla
#   ItemTooltip.JojaCola (CommonItemTooltip.MinorStats expanded); UseSelectedItem consumes
#   one cola and applies Well Fed1 for 7200 ticks = 120 s (+2 defense, +20% move speed).
# - Buff bar renders Buff_26 icon, timer and hover tooltip; using another cola refreshes
#   instead of stacking a second Well Fed; QuickBuff consumes it when no Well Fed group buff
#   is active and skips it when WellFed2 is active.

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

func test_joja_cola_food_tooltip_consumption_buff_ui_and_quickbuff() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]

	var item_name := _tr("Items.ItemName.JojaCola")
	var minor_stats := _tr("Items.CommonItemTooltip.MinorStats")
	var consume_line := _tr("Legacy.LegacyTooltip.35")
	var raw_tip := _tr("Items.ItemTooltip.JojaCola")
	var buff_name := _tr("Game.BuffName.WellFed")
	var buff_desc := _tr("Game.BuffDescription.WellFed")
	assert_bool(item_name != "Items.ItemName.JojaCola" and minor_stats != "Items.CommonItemTooltip.MinorStats").override_failure_message(
		"Missing Joja Cola / MinorStats localization keys").is_true()
	assert_bool(raw_tip != "Items.ItemTooltip.JojaCola" and raw_tip.contains("{$CommonItemTooltip.MinorStats}")).override_failure_message(
		"Joja Cola tooltip must use vanilla CommonItemTooltip.MinorStats reference").is_true()
	assert_bool(buff_name != "Game.BuffName.WellFed" and buff_desc != "Game.BuffDescription.WellFed").override_failure_message(
		"Missing Well Fed localization keys").is_true()
	var raw_lines := raw_tip.split("\n")
	assert_bool(raw_lines.size() >= 2).is_true()
	var quote_line := str(raw_lines[raw_lines.size() - 1])

	player.ClearMainInventory()
	player.GiveItem("JojaCola", 2)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame

	# Real inventory hover tooltip: localized name + Consumable + vanilla MinorStats/quote.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	ui.RefreshAllHud()
	await get_tree().process_frame
	var slot := ui.find_child("InvSlot_0", true, false) as Control
	assert_object(slot).override_failure_message("Missing InvSlot_0").is_not_null()
	if slot != null:
		_push_motion(slot.get_global_rect().get_center())
		await get_tree().process_frame
		await get_tree().process_frame
		var tooltip := ui.find_child("Tooltip", true, false) as Control
		assert_object(tooltip).is_not_null()
		assert_bool(tooltip.is_visible_in_tree()).override_failure_message(
			"Joja Cola inventory tooltip should be visible on hover").is_true()
		var tip_text := str((ui.find_child("TooltipText", true, false) as Label).text)
		assert_bool(tip_text.contains(item_name)).override_failure_message(
			"Tooltip missing item name: " + tip_text).is_true()
		assert_bool(tip_text.contains(consume_line)).override_failure_message(
			"Tooltip missing Consumable line: " + tip_text).is_true()
		assert_bool(tip_text.contains(minor_stats)).override_failure_message(
			"Tooltip missing expanded MinorStats line: " + tip_text).is_true()
		assert_bool(tip_text.contains(quote_line)).override_failure_message(
			"Tooltip missing vanilla Joja Cola quote: " + tip_text).is_true()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame

	var base_defense := int(player.EffectiveDefense)
	var base_speed := float(player.EffectiveSpeed)
	var base_move := float(player.Speed)

	# Use one Joja Cola from the selected hotbar slot.
	player.SelectHotbarSlot(0)
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("JojaCola"))).is_equal(1)
	assert_bool(player.HasBuff("WellFed1")).override_failure_message(
		"Using Joja Cola must apply Well Fed1").is_true()
	var remaining := float(player.GetBuffRemainingTime("WellFed1"))
	assert_bool(remaining > 118.0 and remaining <= 120.0).override_failure_message(
		"Well Fed should last 7200 ticks = 120 s, got %.2f" % remaining).is_true()
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"Well Fed must grant +2 defense").is_equal(base_defense + 2)
	assert_bool(absf((float(player.EffectiveSpeed) - base_speed) - base_move * 0.20) < 0.01).override_failure_message(
		"Well Fed must grant +20% movement speed").is_true()

	# Buff bar renders vanilla Buff_26.png with a live timer and hover tooltip.
	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).override_failure_message("Missing Well Fed buff icon").is_not_null()
	if icon != null:
		assert_bool(icon.is_visible_in_tree()).is_true()
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		assert_object(icon_tex).is_not_null()
		if icon_tex != null and icon_tex.texture != null:
			assert_str(str(icon_tex.texture.resource_path)).ends_with("Buff_26.png")
		var time_label := icon.find_child("Time", true, false) as Label
		assert_object(time_label).is_not_null()
		if time_label != null:
			assert_bool(not str(time_label.text).is_empty()).is_true()
		_push_motion(icon.get_global_rect().get_center())
		await get_tree().process_frame
		await get_tree().process_frame
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		assert_bool(buff_tip.is_visible_in_tree()).override_failure_message(
			"Buff hover tooltip should be visible").is_true()
		var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		assert_bool(buff_tip_text.contains(buff_name) and buff_tip_text.contains(buff_desc)).override_failure_message(
			"Buff tooltip missing Well Fed name/description: " + buff_tip_text).is_true()

	# Consuming a second cola refreshes Well Fed instead of stacking another icon/bonus.
	var before_refresh := float(player.GetBuffRemainingTime("WellFed1"))
	await get_tree().create_timer(0.3).timeout
	var aged := float(player.GetBuffRemainingTime("WellFed1"))
	assert_bool(aged < before_refresh).override_failure_message(
		"Well Fed duration should tick down with time").is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("JojaCola"))).is_equal(0)
	assert_bool(player.HasBuff("WellFed1")).is_true()
	var refreshed := float(player.GetBuffRemainingTime("WellFed1"))
	assert_bool(refreshed > aged + 0.1).override_failure_message(
		"Second cola should refresh Well Fed duration (aged %.2f -> refreshed %.2f)" % [aged, refreshed]).is_true()
	assert_int(int(player.EffectiveDefense)).is_equal(base_defense + 2)
	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)

	# QuickBuff also consumes Joja Cola, skips while another Well Fed group buff is active.
	player.RemoveBuff("WellFed1")
	await get_tree().process_frame
	player.GiveItem("JojaCola", 1)
	assert_bool(player.QuickBuff()).override_failure_message(
		"QuickBuff should consume Joja Cola when Well Fed is absent").is_true()
	assert_int(int(player.CountInventoryItem("JojaCola"))).is_equal(0)
	assert_bool(player.HasBuff("WellFed1")).is_true()

	player.RemoveBuff("WellFed1")
	player.ApplyBuff("WellFed2", 30.0)
	player.GiveItem("JojaCola", 1)
	assert_bool(player.QuickBuff()).override_failure_message(
		"QuickBuff must skip Joja Cola while Well Fed2 same-group buff is active").is_false()
	assert_int(int(player.CountInventoryItem("JojaCola"))).is_equal(1)
	assert_bool(player.HasBuff("WellFed2")).is_true()
	assert_bool(player.HasBuff("WellFed1")).is_false()
	assert_int(int(player.EffectiveDefense)).override_failure_message(
		"Well Fed2 must grant +3 defense").is_equal(base_defense + 3)

	player.RemoveBuff("WellFed2")
	player.ClearMainInventory()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
