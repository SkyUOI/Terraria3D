extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-AUTOFIRE-OPTION (vanilla 1.4.6.2 IngameOptions):
# - Gameplay category exposes the vanilla "Autofire: Off/On" toggle
#   (Main.UI.AutoReuseAllOff / Main.UI.AutoReuseAllOn) wired to
#   GameSettings.AutoReuseAllItems and persisted on close.
# - Held left-click repeats AttackUse when the selected item has Item.autoReuse or,
#   with Autofire On, when ItemType.Damage > 0; cooldowns still gate each repeat.

func _spawn_world() -> Array:
	get_tree().root.size = Vector2i(1536, 900)
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.Mana = 500
	player.ManaMax = 500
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

func _stage(player: CharacterBody3D) -> void:
	player.global_position = player.global_position + Vector3(0.0, 27.0, -10.0)
	for _i in range(4):
		await get_tree().physics_frame
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	player.SetThirdPersonView(false)

func _count_group(group: String) -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			count += 1
	return count

func _clear_projectiles() -> void:
	for group in ["arrow_projectile", "ranged_projectile", "magic_projectile", "summon_minion", "dd2_sentry"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame

func test_ingame_settings_autofire_toggle_matches_vanilla_text_and_persists() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var original: bool = bool(player.AutoReuseAllItemsForTest)
	player.AutoReuseAllItemsForTest = false

	# All 12 baked packs resolve the vanilla autofire strings.
	var previous_locale := TranslationServer.get_locale()
	TranslationServer.set_locale("en-US")
	assert_str(TranslationServer.translate("Main.UI.AutoReuseAllOff")).is_equal("Autofire: Off")
	assert_str(TranslationServer.translate("Main.UI.AutoReuseAllOn")).is_equal("Autofire: On")
	TranslationServer.set_locale("zh-Hans")
	assert_str(TranslationServer.translate("Main.UI.AutoReuseAllOff")).is_equal("自动开火: 关")
	assert_str(TranslationServer.translate("Main.UI.AutoReuseAllOn")).is_equal("自动开火: 开")
	TranslationServer.set_locale(previous_locale)

	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	var settings_button := ui.find_child("VanillaSettingsButton", true, false) as BaseButton
	assert_object(settings_button).override_failure_message("Missing Settings button").is_not_null()
	if settings_button == null:
		await Helper.dispose_world(self, world)
		return
	settings_button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame

	var page := ui.find_child("OptionsPage", true, false) as Control
	assert_object(page).is_not_null()
	var auto_fire := page.find_child("AutoFire", true, false) as Button
	assert_object(auto_fire).override_failure_message("Gameplay page must expose the AutoFire row").is_not_null()
	if auto_fire != null:
		var off_text := str(TranslationServer.translate("Main.UI.AutoReuseAllOff"))
		var on_text := str(TranslationServer.translate("Main.UI.AutoReuseAllOn"))
		assert_str(auto_fire.text).is_equal(off_text)
		assert_bool(auto_fire.text != "Main.UI.AutoReuseAllOff").is_true()
		autofire_row_geometry_check(auto_fire)
		auto_fire.emit_signal("pressed")
		await get_tree().process_frame
		assert_bool(bool(player.AutoReuseAllItemsForTest)).is_true()
		assert_str(auto_fire.text).is_equal(on_text)
		auto_fire.emit_signal("pressed")
		await get_tree().process_frame
		assert_bool(bool(player.AutoReuseAllItemsForTest)).is_false()
		assert_str(auto_fire.text).is_equal(off_text)
		# Leave it On and close the modal; CloseSettings saves settings.cfg.
		auto_fire.emit_signal("pressed")
		await get_tree().process_frame
		ui.HandleEscape()
		await get_tree().process_frame
		var config := ConfigFile.new()
		assert_int(config.load("user://settings.cfg")).is_equal(OK)
		assert_bool(bool(config.get_value("controls", "auto_reuse_all_items", false))).is_true()

	player.AutoReuseAllItemsForTest = original
	await Helper.dispose_world(self, world)

func autofire_row_geometry_check(button: Button) -> void:
	# Vanilla right-column rows are centered at outer x=522.5 => page-local x 147.5.
	assert_bool(absf(button.position.x + button.size.x * 0.5 - 147.5) <= 0.05).is_true()
	assert_bool(button.size.x > 8.0).is_true()
	assert_bool(button.position.x >= -0.05 and button.position.x + button.size.x <= 305.05).is_true()

func test_held_use_option_and_intrinsic_autoreuse_gate_repeats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var original: bool = bool(player.AutoReuseAllItemsForTest)
	await _stage(player)
	await _clear_projectiles()
	player.AutoReuseAllItemsForTest = false

	# WoodenBow: vanilla autoReuse=false, damage 4. Off -> held use does nothing.
	player.ClearMainInventory()
	player.GiveItem("WoodenBow", 1)
	player.GiveItem("WoodenArrow", 50)
	assert_bool(player.SelectItemById("WoodenBow")).is_true()
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
		"WoodenBow must not auto-reuse while Autofire is Off").is_false()
	player.ResetUseCooldownForTest()
	assert_bool(bool(player.ProcessHeldUseForTest())).override_failure_message(
		"Held use should be rejected with Autofire Off for WoodenBow").is_false()
	assert_int(_count_group("arrow_projectile")).is_equal(0)

	# Autofire On -> damage > 0 allows held repeat, still gated by the use cooldown.
	player.AutoReuseAllItemsForTest = true
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
		"WoodenBow must auto-reuse while Autofire is On").is_true()
	player.ResetUseCooldownForTest()
	assert_bool(bool(player.ProcessHeldUseForTest())).is_true()
	assert_int(_count_group("arrow_projectile")).is_equal(1)
	assert_bool(float(player.UseCooldownRemaining) > 0.0).is_true()
	assert_bool(bool(player.ProcessHeldUseForTest())).override_failure_message(
		"Held use must respect the active use cooldown").is_false()
	assert_int(_count_group("arrow_projectile")).is_equal(1)
	player.ResetUseCooldownForTest()
	assert_bool(bool(player.ProcessHeldUseForTest())).is_true()
	assert_int(_count_group("arrow_projectile")).is_equal(2)
	assert_int(int(player.CountInventoryItem("WoodenArrow"))).is_equal(48)
	await _clear_projectiles()

	# Intrinsic vanilla autoReuse (SDMG) repeats with the option Off.
	player.AutoReuseAllItemsForTest = false
	player.ClearMainInventory()
	player.GiveItem("SDMG", 1)
	player.GiveItem("MusketBall", 100)
	assert_bool(player.SelectItemById("SDMG")).is_true()
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
		"SDMG has vanilla Item.autoReuse=true").is_true()
	player.ResetUseCooldownForTest()
	assert_bool(bool(player.ProcessHeldUseForTest())).is_true()
	assert_int(_count_group("ranged_projectile")).is_equal(1)
	player.ResetUseCooldownForTest()
	assert_bool(bool(player.ProcessHeldUseForTest())).is_true()
	assert_int(_count_group("ranged_projectile")).is_equal(2)

	# AutoReuse block placement items (DirtBlock) are held-repeatable with the option Off.
	player.ClearMainInventory()
	player.GiveItem("DirtBlock", 10)
	assert_bool(player.SelectItemById("DirtBlock")).is_true()
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
		"DirtBlock has vanilla Item.autoReuse=true").is_true()

	# Summon staff now applies vanilla useTime cooldown while held (SlimeStaff 28 ticks).
	await _clear_projectiles()
	player.AutoReuseAllItemsForTest = true
	player.ClearMainInventory()
	player.GiveItem("SlimeStaff", 1)
	assert_bool(player.SelectItemById("SlimeStaff")).is_true()
	player.ResetUseCooldownForTest()
	assert_bool(bool(player.ProcessHeldUseForTest())).is_true()
	assert_bool(absf(float(player.UseCooldownRemaining) - 28.0 / 60.0) < 0.02).override_failure_message(
		"SlimeStaff held repeat should use vanilla 28-tick useTime, got %.3f" % float(player.UseCooldownRemaining)).is_true()
	assert_bool(bool(player.ProcessHeldUseForTest())).is_false()

	player.AutoReuseAllItemsForTest = original
	player.UseAimOverrideForTest = false
	await _clear_projectiles()
	await Helper.dispose_world(self, world)
