extends SceneTree

# Rendered Vulkan showcase for UI-AUTOFIRE-OPTION (vanilla 1.4.5.8 IngameOptions):
# 01_settings_gameplay_autofire_off: Gameplay settings page with vanilla "Autofire: Off".
# 02_settings_gameplay_autofire_on: toggled row shows "Autofire: On" / "自动开火: 开".
# 03_world_autofire_on_held_magic_missile: real held left-mouse auto-fires Magic Missile
#    only after enabling the option (vanilla autoReuse=false, damage>0).

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var failed := false

func _initialize() -> void:
	call_deferred("run")

func check(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error("Autofire showcase check failed: " + message)

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func click(point: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	root.push_input(motion, true)
	await process_frame
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.global_position = point
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		root.push_input(event, true)
		await process_frame
	await process_frame

func page_scale(page: Control) -> float:
	return page.get_global_transform().get_scale().x

func _count_group(group: String) -> int:
	var count := 0
	for node in get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			count += 1
	return count

func _clear_group(group: String) -> void:
	for node in get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await process_frame

func _hold_left_mouse(seconds: float) -> void:
	var center := root.get_visible_rect().size * 0.5
	Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	var press := InputEventMouseButton.new()
	press.button_index = MOUSE_BUTTON_LEFT
	press.pressed = true
	press.position = center
	press.global_position = center
	Input.parse_input_event(press)
	await create_timer(seconds).timeout
	var release := InputEventMouseButton.new()
	release.button_index = MOUSE_BUTTON_LEFT
	release.pressed = false
	release.position = center
	release.global_position = center
	Input.parse_input_event(release)
	await process_frame

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.Mana = 500
	player.ManaMax = 500
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	player.AutoReuseAllItemsForTest = false
	await process_frame
	await create_timer(0.5).timeout

	# 01/02: Gameplay settings page, vanilla Autofire row off -> on.
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	var settings_button := ui.find_child("VanillaSettingsButton", true, false) as BaseButton
	check(settings_button != null, "VanillaSettingsButton missing")
	if settings_button != null:
		settings_button.emit_signal("pressed")
	await process_frame
	await process_frame
	var page := ui.find_child("OptionsPage", true, false) as Control
	var auto_fire := page.find_child("AutoFire", true, false) as Button if page != null else null
	check(auto_fire != null, "AutoFire row missing from Gameplay page")
	var off_text := str(TranslationServer.translate("Main.UI.AutoReuseAllOff"))
	var on_text := str(TranslationServer.translate("Main.UI.AutoReuseAllOn"))
	if auto_fire != null:
		check(auto_fire.text == off_text, "Expected off label %s, got %s" % [off_text, auto_fire.text])
		var page_rect := page.get_global_rect()
		var row_rect := auto_fire.get_global_rect()
		check(row_rect.position.y >= page_rect.position.y and row_rect.end.y <= page_rect.end.y,
			"AutoFire row outside page vertical bounds")
		check(absf(row_rect.get_center().x - (page_rect.position.x + 147.5 * page_scale(page))) <= 1.0,
			"AutoFire row center must use vanilla right-column anchor 147.5")
	await shot("01_settings_gameplay_autofire_off")
	if auto_fire != null:
		await click(auto_fire.get_global_rect().get_center())
		check(player.AutoReuseAllItemsForTest, "Clicking AutoFire should enable GameSettings.AutoReuseAllItems")
		check(auto_fire.text == on_text, "Expected on label %s, got %s" % [on_text, auto_fire.text])
	await shot("02_settings_gameplay_autofire_on")
	ui.HandleEscape()
	await process_frame
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	await process_frame

	# 03: Held left mouse on Magic Missile (vanilla autoReuse=false, damage 14).
	# With the option on it must repeat while held; cooldown is 22 ticks (~0.37s).
	await _clear_group("magic_projectile")
	player.ClearMainInventory()
	player.GiveItem("MagicMissile", 1)
	check(player.SelectItemById("MagicMissile"), "Could not select MagicMissile")
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3(0.0, 0.05, -1.0).normalized()
	player.ResetUseCooldownForTest()
	check(player.SelectedItemAllowsHeldUse, "Magic Missile should allow held use with Autofire On")
	Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	var center := root.get_visible_rect().size * 0.5
	var press := InputEventMouseButton.new()
	press.button_index = MOUSE_BUTTON_LEFT
	press.pressed = true
	press.position = center
	press.global_position = center
	Input.parse_input_event(press)
	await create_timer(0.86).timeout
	var held_shots := _count_group("magic_projectile")
	check(held_shots >= 2, "Held left mouse with Autofire On should fire >=2 Magic Missiles, got %d" % held_shots)
	await shot("03_world_autofire_on_held_magic_missile")
	var release := InputEventMouseButton.new()
	release.button_index = MOUSE_BUTTON_LEFT
	release.pressed = false
	release.position = center
	release.global_position = center
	Input.parse_input_event(release)
	await process_frame

	# Sanity: with the option Off, the same hold only fires from the initial click.
	player.AutoReuseAllItemsForTest = false
	await _clear_group("magic_projectile")
	player.ResetUseCooldownForTest()
	await _hold_left_mouse(0.86)
	var off_shots := _count_group("magic_projectile")
	check(off_shots <= 1, "Held left mouse with Autofire Off should not repeat, got %d" % off_shots)
	player.UseAimOverrideForTest = false
	player.AutoReuseAllItemsForTest = false
	print("Autofire showcase complete: off_text=%s on_text=%s held_shots=%d off_shots=%d" % [
		off_text, on_text, held_shots, off_shots])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if not failed else 1)
