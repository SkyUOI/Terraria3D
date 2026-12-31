extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-JUNIMO-BUFF-WARMTH-POTION-BATCH:
# - Item 2359 Warmth Potion consumes to apply buff 124 Warmth (900s), Buff_124 icon/tooltip.
# - Warmth halves Frozen duration (20 ticks -> 10 ticks), quarters Chilled, and reduces Cold damage 30%.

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

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	get_tree().root.push_input(motion, true)

func test_warmth_potion_buff_icon_frozen_and_cold_damage() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()
	player.GiveItem("WarmthPotion", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("WarmthPotion"))).is_equal(0)
	assert_bool(player.HasBuff("Warmth")).is_true()
	assert_bool(bool(player.ResistColdActive)).is_true()
	var remaining := float(player.GetBuffRemainingTime("Warmth"))
	assert_bool(remaining > 898.0 and remaining <= 900.0).is_true()

	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).is_not_null()
	if icon != null:
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		assert_object(icon_tex).is_not_null()
		if icon_tex != null and icon_tex.texture != null:
			assert_str(str(icon_tex.texture.resource_path)).ends_with("Buff_124.png")
		_push_motion(icon.get_global_rect().get_center())
		await get_tree().process_frame
		await get_tree().process_frame
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		assert_bool(buff_tip.is_visible_in_tree()).is_true()
		var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		assert_bool(buff_tip_text.contains(str(TranslationServer.translate("Game.BuffName.Warmth")))).is_true()
		assert_bool(buff_tip_text.contains(str(TranslationServer.translate("Game.BuffDescription.Warmth")))).is_true()

	# Warmth halves Frozen duration (20 ticks -> 10 ticks); baseline without Warmth stays 1.0s.
	player.ApplyBuff("Frozen", 1.0)
	assert_bool(absf(float(player.GetBuffRemainingTime("Frozen")) - 0.5) < 0.01).is_true()
	player.RemoveBuff("Frozen")
	player.RemoveBuff("Warmth")
	await get_tree().process_frame
	assert_bool(player.HasBuff("Warmth")).is_false()
	assert_bool(bool(player.ResistColdActive)).is_false()
	player.ApplyBuff("Frozen", 1.0)
	assert_bool(absf(float(player.GetBuffRemainingTime("Frozen")) - 1.0) < 0.01).is_true()
	player.RemoveBuff("Frozen")

	# Cold damage is reduced 30% by Warmth (DamageType.Cold = 7); baseline cold loss is 100.
	# Incoming DamageVar is neutralized with the deterministic roll override.
	player.IncomingDamageVarianceRollOverrideForTest = 0
	player.Health = 100000
	player.TakeDamage(100, Vector3.ZERO, 0.0, 7)
	var base_cold_loss := 100000 - int(player.Health)
	assert_int(base_cold_loss).is_equal(100)
	await get_tree().create_timer(0.8).timeout
	player.ApplyBuff("Warmth", 900.0)
	player.Health = 100000
	player.TakeDamage(100, Vector3.ZERO, 0.0, 7)
	assert_int(100000 - int(player.Health)).override_failure_message(
		"Warmth should reduce 100 cold damage to 70").is_equal(70)
	player.RemoveBuff("Warmth")
	player.IncomingDamageVarianceRollOverrideForTest = -2147483648
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
