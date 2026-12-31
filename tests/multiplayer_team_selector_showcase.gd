extends SceneTree

# Rendered Vulkan showcase for UI-MULTIPLAYER-TEAM-ICON-SELECTOR-PARITY:
# 01: Multiplayer panel with vanilla PVP_1 six-team icon row (None active).
# 02: Blue team selected and Red icon hovered showing PVP_2 hover border.

var output := OS.get_environment("SCREENSHOT_DIR")
var menu: Node
var panel: Control

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.3).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func run() -> void:
	menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	await process_frame
	await process_frame
	menu.get_node("Mask").hide()
	panel = menu.get_node("MultiplayerPanel")
	panel.ClearPendingMultiplayer()
	await process_frame
	DirAccess.make_dir_recursive_absolute("user://Players")
	var pf := FileAccess.open("user://Players/ShowcaseTeam.plr", FileAccess.WRITE)
	pf.store_string('{"Name":"ShowcaseTeam","Version":1,"Difficulty":"Classic","MainInventory":[{"Id":"CopperShortsword","Amount":1}]}')
	pf.close()
	menu.get_node("MainButtons/MultiPlayer").emit_signal("pressed")
	await process_frame
	var pchoose: Control = menu.get_node("PlayerChoose")
	pchoose.SelectPlayerForTest("ShowcaseTeam")
	pchoose.OnPlayPressed()
	await process_frame
	await process_frame
	await create_timer(0.4).timeout
	var icons_ok: bool = panel.is_visible_in_tree() and int(panel.PendingTeamValue) == 0
	for i in range(6):
		var btn := panel.find_child("TeamBtn%d" % i, true, false) as TextureButton
		var tex: AtlasTexture = (btn.texture_normal as AtlasTexture) if btn != null else null
		if btn == null or tex == null or tex.atlas == null \
			or not str(tex.atlas.resource_path).ends_with("UI/PVP_1.png") \
			or not tex.region.is_equal_approx(Rect2(i * 18, 0, 16, 18)):
			icons_ok = false
	await shot("01_multiplayer_team_icons_none")
	var blue := panel.find_child("TeamBtn3", true, false) as TextureButton
	if blue != null:
		blue.emit_signal("pressed")
		await process_frame
	var red := panel.find_child("TeamBtn1", true, false) as TextureButton
	if red != null:
		red.emit_signal("mouse_entered")
		await process_frame
	var hover := red.find_child("Hover", true, false) as TextureRect if red != null else null
	var label := panel.find_child("MpTeamLabel", true, false) as Label
	var select_ok: bool = int(panel.PendingTeamValue) == 3 and blue != null \
		and blue.self_modulate.is_equal_approx(Color.WHITE) \
		and red != null and not red.self_modulate.is_equal_approx(Color.WHITE) \
		and hover != null and hover.visible and hover.texture != null \
		and str(hover.texture.resource_path).ends_with("UI/PVP_2.png") \
		and label != null and label.text == str(TranslationServer.translate("Main.UI.TeamIconBlue_Active"))
	await shot("02_multiplayer_team_blue_hover")
	print("Multiplayer team selector showcase complete: open=%s icons=%s select=%s" % [
		str(panel.is_visible_in_tree()), str(icons_ok), str(select_ok)])
	panel.ClearPendingMultiplayer()
	menu.queue_free()
	await create_timer(0.25).timeout
	quit(0 if icons_ok and select_ok else 1)
