extends SceneTree

# Rendered showcase for multiplayer client HUD: boss bar proxy, team/PvP map markers,
# PvP/team sidebar icons (DrawPVPIcons), online players panel and disconnect overlay.
var output := OS.get_environment("SCREENSHOT_DIR")
var failed := false
var world
var player
var ui
var frames_on_floor := 0
var settled := false
var start_ms := 0

func _initialize():
	start_ms = Time.get_ticks_msec()
	DirAccess.make_dir_recursive_absolute("user://Worlds")
	var f := FileAccess.open("user://Worlds/Test.wld", FileAccess.WRITE)
	f.store_string('{"WorldName":"Test","Seed":2111255746}')
	f.close()
	call_deferred("setup")

func setup():
	world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.MainGameUi

func check(cond: bool, msg: String) -> void:
	if not cond:
		failed = true
		push_error("HUD_SHOWCASE_FAIL: " + msg)

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func _physics_process(_delta):
	if settled:
		return false
	if player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 12:
			settled = true
			call_deferred("run")
	elif Time.get_ticks_msec() - start_ms > 30000:
		settled = true
		push_error("HUD_SHOWCASE_FAIL: player settle timeout")
		quit(1)
	return false

func run() -> void:
	world.get_node("SpawnManager/SpawnTimer").stop()
	player.Health = 100000
	player.HealthMax = 100000
	ui.StageMultiplayerHudShowcaseForTest()
	await create_timer(0.6).timeout
	check(bool(ui.BossBarShowsNetworkProxyForTest), "Boss bar did not show client network boss proxy.")
	check(ui.MinimapForTest.TeammateMarkerCount >= 2, "Minimap teammate markers missing.")
	check(ui.MinimapForTest.BossProxyMarkerCount >= 1, "Minimap network boss marker missing.")
	check(ui.PvpTeamIconsForTest != null and ui.PvpTeamIconsForTest.visible, "PVP/team icons not visible in inventory.")
	await shot("01_hud_bossbar_map_pvp")

	ui.OpenFullscreenMapForTest()
	await create_timer(0.4).timeout
	check(ui.MinimapForTest.FullscreenOpen, "Fullscreen map did not open.")
	check(ui.MinimapForTest.TeammateMarkerCount >= 2, "Fullscreen map teammate markers missing.")
	await shot("02_fullscreen_map_teammates_boss")
	ui.CloseFullscreenMapForTest()
	await process_frame

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	ui.ShowOnlinePanelForTest()
	await create_timer(0.4).timeout
	check(ui.MultiplayerOverlayForTest.OnlinePanelVisible, "Online players panel did not open.")
	check(ui.MultiplayerOverlayForTest.RenderedPlayerCount >= 3, "Online roster missing staged players.")
	await shot("03_online_players_panel")
	ui.MultiplayerOverlayForTest.HideOnlinePanelForTest()

	ui.ShowFailureOverlayForTest("WrongPassword")
	await create_timer(0.3).timeout
	check(ui.MultiplayerOverlayForTest.FailureOverlayVisible, "Disconnect/failure overlay did not show.")
	check(ui.MultiplayerOverlayForTest.PasswordInputVisible, "Password input missing on password failure.")
	await shot("04_disconnect_password_overlay")

	if not failed:
		print("Multiplayer HUD showcase complete!")
	quit(1 if failed else 0)
