extends SceneTree

# Verifies the vanilla 1.4.6.2 multiplayer flow:
# Main menu -> Multiplayer -> character select -> UIMultiplayerLobby (Join/Host tabs,
# team icon selector, host/connect options dialogs, saved/favorite/privacy servers).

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
	if node is BaseButton:
		node.emit_signal("pressed")
	await process_frame
	await process_frame

func run() -> void:
	if DisplayServer.get_name() == "headless":
		root.size = Vector2i(1536, 900)
	DirAccess.make_dir_recursive_absolute("user://Players")
	var pf := FileAccess.open("user://Players/Tester.plr", FileAccess.WRITE)
	pf.store_string('{"Name":"Tester","Version":1,"Difficulty":"Classic","MainInventory":[{"Id":"CopperShortsword","Amount":1}]}')
	pf.close()


	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	for _i in range(3):
		await process_frame

	# 1. Main menu Multiplayer -> character select (vanilla flow).
	await press(menu.get_node("MainButtons/MultiPlayer"))
	var player_choose: Control = menu.get_node("PlayerChoose")
	check(player_choose.visible, "Multiplayer button must open character select first.")
	var panel: Control = menu.get_node("MultiplayerPanel")
	check(not panel.visible, "Lobby must not open before a character is chosen.")
	panel.SetServerStorePathForTest(ProjectSettings.globalize_path("user://lobby_test_servers.json"))
	check(panel.SavedServerCount == 0, "Server test store must start empty.")
	await shot("01_multiplayer_character_select")

	# 2. Choosing a character opens the join/host lobby.
	player_choose.SelectPlayerForTest("Tester")
	player_choose.OnPlayPressed()
	await process_frame
	await process_frame
	check(panel.visible, "Lobby did not open after character selection.")
	check(player_choose.visible == false, "Character selection should hide after opening the lobby.")
	var lobby = panel.Lobby
	check(lobby != null, "UIMultiplayerLobby missing.")
	check(panel.MenuFlowIsInLobby, "Menu flow must be in-lobby after character selection.")
	check(lobby.JoinTabActive, "Join tab must be active by default.")
	check(lobby.RenderedWorldCount == 1, "Host tab should list the seeded Test world.")
	await shot("02_multiplayer_lobby_join")

	# 3. Vanilla team icon selector parity (PVP_1 atlas frames + PVP_2 hover border).
	var team_label := panel.find_child("MpTeamLabel", true, false) as Label
	check(team_label != null, "Missing MpTeamLabel")
	for i in range(6):
		var btn := panel.find_child("TeamBtn%d" % i, true, false) as TextureButton
		check(btn != null, "Missing TeamBtn%d" % i)
		if btn == null:
			continue
		check(btn.custom_minimum_size.is_equal_approx(Vector2(18, 18)), "TeamBtn%d size" % i)
		var tex := btn.texture_normal as AtlasTexture
		check(tex != null and str(tex.atlas.resource_path).ends_with("UI/PVP_1.png") and tex.region.is_equal_approx(Rect2(i * 18, 0, 16, 18)), "TeamBtn%d atlas region" % i)
		var hover := btn.find_child("Hover", true, false) as TextureRect
		check(hover != null and hover.texture != null and str(hover.texture.resource_path).ends_with("UI/PVP_2.png") and hover.size.is_equal_approx(Vector2(20, 20)), "TeamBtn%d PVP_2 hover" % i)
		if hover != null:
			btn.emit_signal("mouse_entered")
			check(hover.visible, "TeamBtn%d hover must become visible" % i)
			btn.emit_signal("mouse_exited")
	var blue := panel.find_child("TeamBtn3", true, false) as TextureButton
	blue.emit_signal("pressed")
	await process_frame
	check(panel.PendingTeamValue == 3, "Team selection did not persist (expected Blue=3).")
	check(team_label.text == str(TranslationServer.translate("Main.UI.TeamIconBlue_Active")), "Team label mismatch.")

	# 4. Host tab lists worlds and opens the host options dialog.
	var host_tab := panel.find_child("HostTabBtn", true, false) as Button
	await press(host_tab)
	check(lobby.HostTabActive, "Host tab did not become active.")
	var host_world_btn := panel.find_child("HostWorldBtn", true, false) as Button
	check(host_world_btn != null, "World row host button missing.")
	await press(host_world_btn)
	check(lobby.HostDialogOpen, "Host options dialog did not open.")
	await shot("03_multiplayer_host_options")
	var host_port: LineEdit = panel.find_child("HostPortInput", true, false) as LineEdit
	var host_pass: LineEdit = panel.find_child("HostPasswordInput", true, false) as LineEdit
	var host_max: LineEdit = panel.find_child("HostMaxPlayersInput", true, false) as LineEdit
	check(host_port != null and host_pass != null and host_max != null, "Host option fields missing.")
	host_port.text = "17866"
	host_pass.text = "secret"
	host_max.text = "4"
	# Cancel for the UI smoke; the flow test verifies the actual pending host values.
	var cancel_btn := panel.find_child("HostCancelBtn", true, false) as Button
	await press(cancel_btn)
	check(not lobby.HostDialogOpen, "Host dialog did not close on cancel.")

	# 5. Join tab: direct connect dialog saves favorites/history + privacy, editable.
	await press(panel.find_child("JoinTabBtn", true, false) as Button)
	await press(panel.find_child("DirectConnectBtn", true, false) as Button)
	check(lobby.ConnectDialogOpen, "Connect dialog did not open.")
	var ip_edit: LineEdit = panel.find_child("MpAddressInput", true, false) as LineEdit
	var port_edit: LineEdit = panel.find_child("MpPortInput", true, false) as LineEdit
	var pwd_edit: LineEdit = panel.find_child("MpPasswordInput", true, false) as LineEdit
	var name_edit: LineEdit = panel.find_child("MpServerNameInput", true, false) as LineEdit
	check(ip_edit != null and port_edit != null and pwd_edit != null and name_edit != null, "Connect option fields missing.")
	ip_edit.text = "192.168.1.20"
	port_edit.text = "17888"
	pwd_edit.text = "hunter2"
	name_edit.text = "Friend's World"
	var fav_check := panel.find_child("MpFavoriteCheck", true, false) as CheckBox
	var hide_check := panel.find_child("MpHiddenCheck", true, false) as CheckBox
	fav_check.button_pressed = true
	hide_check.button_pressed = true
	await shot("04_multiplayer_connect_options")
	await press(panel.find_child("SaveServerBtn", true, false) as Button)
	check(not lobby.ConnectDialogOpen, "Save should close connect dialog.")
	check(panel.SavedServerCount == 1 and panel.SavedServerAt(0, "192.168.1.20", 17888, true, true), "Saved server entry mismatch.")
	lobby.RefreshAll()
	await process_frame
	check(lobby.RenderedServerCount == 1, "Saved server row not rendered.")
	await shot("05_multiplayer_lobby_saved_server")
	var privacy_btn := panel.find_child("PrivacyBtn", true, false) as Button
	check(privacy_btn != null, "Privacy toggle button missing.")
	await press(privacy_btn)
	check(not panel.SavedServerHiddenAt(0), "Privacy toggle did not unhide entry.")
	var delete_btn := panel.find_child("DeleteBtn", true, false) as Button
	await press(delete_btn)
	check(panel.SavedServerCount == 0, "Delete did not remove saved server.")

	# 6. Back returns to character select and clears pending state.
	await press(panel.find_child("LobbyBackButton", true, false) as Button)
	check(player_choose.visible, "Back from lobby should return to character selection.")
	check(not panel.PendingSessionActive, "Leaving lobby must clear pending multiplayer intent.")

	if not failed:
		print("Multiplayer lobby UI flow passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(1 if failed else 0)
