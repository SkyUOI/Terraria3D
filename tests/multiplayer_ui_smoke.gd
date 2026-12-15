extends SceneTree

# Verifies the main-menu multiplayer panel flow (host/join launch character+world selection)
# and provides a rendered UI screenshot when SCREENSHOT_DIR is set.

var output := OS.get_environment("SCREENSHOT_DIR")
var failed := false

func _initialize():
	call_deferred("run")

func check(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error("MP_UI_FAIL: " + message)

func shot(file: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file + ".png"))

func press(node: Node) -> void:
	await process_frame
	if node is Button:
		node.emit_signal("pressed")
	await process_frame
	await process_frame

func run() -> void:
	if DisplayServer.get_name() == "headless":
		root.size = Vector2i(1536, 900)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	for _i in range(3):
		await process_frame

	var mp_button: Button = menu.get_node("MainButtons/MultiPlayer")
	await press(mp_button)
	var panel: Control = menu.get_node("MultiplayerPanel")
	check(panel.visible, "Multiplayer panel did not open from main menu.")
	await shot("01_multiplayer_panel")

	var host_btn: Button = panel.find_child("HostServerBtn", true, false)
	check(host_btn != null, "HostServerBtn missing.")
	await press(host_btn)
	check(panel.PendingHostActive, "Host flow did not store pending host intent.")
	var player_choose: Control = menu.get_node("PlayerChoose")
	check(player_choose.visible, "Host flow should open character selection.")
	await shot("02_multiplayer_host_character_select")
	player_choose.OnBackPressed()
	await process_frame
	await process_frame
	check(not panel.PendingHostActive and not panel.PendingSessionActive, "Back from character select must clear pending multiplayer.")

	await press(mp_button)
	var join_btn: Button = panel.find_child("JoinServerBtn", true, false)
	var ip_edit: LineEdit = panel.find_child("MpAddressInput", true, false)
	var port_edit: LineEdit = panel.find_child("MpPortInput", true, false)
	check(join_btn != null and ip_edit != null and port_edit != null, "Join controls missing.")
	ip_edit.text = "192.168.1.20"
	port_edit.text = "17888"
	await press(join_btn)
	check(panel.PendingJoinAddressValue == "192.168.1.20" and panel.PendingJoinPortValue == 17888, "Join flow did not store pending address/port.")
	check(player_choose.visible, "Join flow should open character selection.")
	panel.ClearPendingMultiplayer()
	if not player_choose.visible:
		check(false, "Character selection hidden unexpectedly.")

	if not failed:
		print("Multiplayer menu flow passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(1 if failed else 0)
