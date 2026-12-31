extends SceneTree

# Rendered showcase for the 1.4.6.2-style multiplayer lobby (join/host tabs + dialogs).
var output := OS.get_environment("SCREENSHOT_DIR")
var failed := false

func _initialize():
	call_deferred("run")

func check(cond: bool, msg: String) -> void:
	if not cond:
		failed = true
		push_error("LOBBY_SHOWCASE_FAIL: " + msg)

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(3):
		await process_frame
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func press(node: Node) -> void:
	await process_frame
	if node is BaseButton:
		node.emit_signal("pressed")
	await process_frame
	await process_frame

func run() -> void:
	if DisplayServer.get_name() == "headless":
		root.size = Vector2i(1536, 900)
	DirAccess.make_dir_recursive_absolute("user://Players")
	var pf := FileAccess.open("user://Players/Showcase.plr", FileAccess.WRITE)
	pf.store_string('{"Name":"Showcase","Version":1,"Difficulty":"Classic","MainInventory":[{"Id":"CopperShortsword","Amount":1}]}')
	pf.close()
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	menu.get_node("Mask").hide()
	for _i in range(3):
		await process_frame
	var panel: Control = menu.get_node("MultiplayerPanel")
	panel.SetServerStorePathForTest(ProjectSettings.globalize_path("user://lobby_showcase_servers.json"))
	panel.ClearSavedServersForTest()

	menu.get_node("MainButtons/MultiPlayer").emit_signal("pressed")
	await process_frame
	var player_choose: Control = menu.get_node("PlayerChoose")
	check(player_choose.visible, "Character select did not open.")
	player_choose.SelectPlayerForTest("Showcase")
	player_choose.OnPlayPressed()
	await process_frame
	await process_frame
	check(panel.visible, "Lobby did not open.")
	panel.AddSavedServerForTest("192.168.1.20", 17888, "Alice's World", "secret", true, false)
	panel.AddSavedServerForTest("play.example.net", 7777, "Dedicated Server", "", false, true)
	panel.AddSavedServerForTest("10.0.0.8", 7777, "LAN Party", "pw", false, false)
	await create_timer(0.2).timeout
	await shot("01_lobby_join")

	# Host tab.
	await press(panel.find_child("HostTabBtn", true, false) as Button)
	await shot("02_lobby_host_tab")
	await press(panel.find_child("HostWorldBtn", true, false) as Button)
	check(panel.find_child("UIMultiplayerHostOptions", true, false) != null, "Host options dialog missing.")
	await shot("03_host_options")
	await press(panel.find_child("HostCancelBtn", true, false) as Button)

	# Connect options dialog.
	await press(panel.find_child("JoinTabBtn", true, false) as Button)
	await press(panel.find_child("DirectConnectBtn", true, false) as Button)
	var ip: LineEdit = panel.find_child("MpAddressInput", true, false) as LineEdit
	var port: LineEdit = panel.find_child("MpPortInput", true, false) as LineEdit
	var name_edit: LineEdit = panel.find_child("MpServerNameInput", true, false) as LineEdit
	if ip != null: ip.text = "203.0.113.7"
	if port != null: port.text = "7777"
	if name_edit != null: name_edit.text = "Friend's Server"
	await shot("04_connect_options")

	if not failed:
		print("Multiplayer lobby showcase complete!")
	panel.ClearSavedServersForTest()
	menu.queue_free()
	await create_timer(0.2).timeout
	quit(1 if failed else 0)
