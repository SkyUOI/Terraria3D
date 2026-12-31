extends GdUnitTestSuite

# Regression for UI-MULTIPLAYER-TEAM-ICON-SELECTOR-PARITY:
# Vanilla Main.DrawPVPIcons draws six team choice icons from Images/UI/PVP_1.png
# (108x18 = six 18px frames, drawn 16x18) with Images/UI/PVP_2.png (20x20) hover
# border and Main.UI.TeamIcon{None,Red,Green,Blue,Yellow,Pink}_{Active,Inactive}
# tooltips. The multiplayer panel embeds the same selector before team/session start.

const TEAM_NAMES := ["None", "Red", "Green", "Blue", "Yellow", "Pink"]

func _open_multiplayer_panel() -> Array:
	if DisplayServer.get_name() == "headless":
		get_tree().root.size = Vector2i(1536, 900)
	DirAccess.make_dir_recursive_absolute("user://Players")
	var pf := FileAccess.open("user://Players/TeamTester.plr", FileAccess.WRITE)
	pf.store_string('{"Name":"TeamTester","Version":1,"Difficulty":"Classic","MainInventory":[{"Id":"CopperShortsword","Amount":1}]}')
	pf.close()
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	get_tree().root.add_child(menu)
	get_tree().current_scene = menu
	await get_tree().process_frame
	await get_tree().process_frame
	var panel: Control = menu.get_node("MultiplayerPanel")
	panel.ClearPendingMultiplayer()
	menu.get_node("Mask").hide()
	await get_tree().process_frame
	# Vanilla flow: Multiplayer -> character select -> lobby.
	menu.get_node("MainButtons/MultiPlayer").emit_signal("pressed")
	await get_tree().process_frame
	var player_choose: Control = menu.get_node("PlayerChoose")
	player_choose.SelectPlayerForTest("TeamTester")
	player_choose.OnPlayPressed()
	await get_tree().process_frame
	await get_tree().process_frame
	return [menu, panel]

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func test_multiplayer_panel_team_icon_selector_matches_vanilla_assets() -> void:
	var holder: Array = await _open_multiplayer_panel()
	var menu: Node = holder[0]
	var panel: Control = holder[1]
	assert_bool(panel.is_visible_in_tree()).override_failure_message(
		"Multiplayer panel did not open").is_true()
	assert_int(int(panel.PendingTeamValue)).is_equal(0)

	var team_label := panel.find_child("MpTeamLabel", true, false) as Label
	assert_object(team_label).override_failure_message("Missing MpTeamLabel").is_not_null()
	if team_label != null:
		assert_str(team_label.text).is_equal(_tr("Main.UI.TeamIconNone_Active"))

	for i in range(6):
		var btn := panel.find_child("TeamBtn%d" % i, true, false) as TextureButton
		assert_object(btn).override_failure_message("Missing TeamBtn%d" % i).is_not_null()
		if btn == null:
			continue
		assert_bool(btn.custom_minimum_size.is_equal_approx(Vector2(18, 18))).is_true()
		var tex := btn.texture_normal as AtlasTexture
		assert_object(tex).override_failure_message("TeamBtn%d must crop PVP_1 atlas" % i).is_not_null()
		if tex != null:
			assert_str(str(tex.atlas.resource_path)).ends_with("UI/PVP_1.png")
			assert_bool(tex.region.is_equal_approx(Rect2(i * 18, 0, 16, 18))).override_failure_message(
				"TeamBtn%d region %s" % [i, str(tex.region)]).is_true()
		var hover := btn.find_child("Hover", true, false) as TextureRect
		assert_object(hover).override_failure_message("TeamBtn%d missing PVP_2 hover" % i).is_not_null()
		if hover != null:
			assert_str(str(hover.texture.resource_path)).ends_with("UI/PVP_2.png")
			assert_bool(hover.size.is_equal_approx(Vector2(20, 20))).is_true()
			assert_bool(hover.visible).is_false()
			btn.emit_signal("mouse_entered")
			assert_bool(hover.visible).override_failure_message(
				"TeamBtn%d hover border must show").is_true()
			btn.emit_signal("mouse_exited")
			assert_bool(hover.visible).is_false()
		assert_str(btn.tooltip_text).is_equal(_tr("Main.UI.TeamIcon%s_%s" % [TEAM_NAMES[i], "Active" if i == 0 else "Inactive"]))

	# Selecting Blue stores PendingTeam 3, highlights the label/tooltip and dims others.
	var blue := panel.find_child("TeamBtn3", true, false) as TextureButton
	assert_object(blue).is_not_null()
	if blue != null:
		blue.emit_signal("pressed")
		await get_tree().process_frame
		assert_int(int(panel.PendingTeamValue)).is_equal(3)
		if team_label != null:
			assert_str(team_label.text).is_equal(_tr("Main.UI.TeamIconBlue_Active"))
		assert_bool(blue.self_modulate.is_equal_approx(Color.WHITE)).is_true()
		assert_str(blue.tooltip_text).is_equal(_tr("Main.UI.TeamIconBlue_Active"))
		var red := panel.find_child("TeamBtn1", true, false) as TextureButton
		assert_object(red).is_not_null()
		if red != null:
			assert_bool(red.self_modulate.is_equal_approx(Color.WHITE)).is_false()
			assert_str(red.tooltip_text).is_equal(_tr("Main.UI.TeamIconRed_Inactive"))

	# Pending team survives host confirmation, and clears when the flow is cancelled.
	var host_tab := panel.find_child("HostTabBtn", true, false) as Button
	assert_object(host_tab).override_failure_message("Missing HostTabBtn").is_not_null()
	if host_tab != null:
		host_tab.emit_signal("pressed")
		await get_tree().process_frame
		var host_world := panel.find_child("HostWorldBtn", true, false) as Button
		if host_world != null:
			host_world.emit_signal("pressed")
			await get_tree().process_frame
		var host_confirm := panel.find_child("HostConfirmBtn", true, false) as Button
		assert_object(host_confirm).override_failure_message("Missing HostConfirmBtn").is_not_null()
		if host_confirm != null:
			host_confirm.emit_signal("pressed")
		await get_tree().process_frame
		assert_bool(bool(panel.PendingHostActive)).is_true()
		assert_int(int(panel.PendingTeamValue)).is_equal(3)
		panel.ClearPendingMultiplayer()
		await get_tree().process_frame
		assert_int(int(panel.PendingTeamValue)).override_failure_message(
			"Cancel must reset pending team").is_equal(0)

	panel.ClearPendingMultiplayer()
	menu.queue_free()
	await get_tree().process_frame
