extends SceneTree

# End-to-end smoke test verifying authentic vanilla Terraria UI flow:
# StartGame -> Character Select -> Character Creation -> Character Card Play ->
# World Select -> World Creation (Size/Difficulty/Evil + Live Preview) -> World Card Play -> 3D World.

var screenshot_dir := ""
var finishing := false
var start_ms := 0
var player: CharacterBody3D
var frames_on_floor := 0

func _initialize():
	screenshot_dir = OS.get_environment("SCREENSHOT_DIR")
	start_ms = Time.get_ticks_msec()
	call_deferred("run_flow")

func capture(filename: String) -> void:
	if screenshot_dir.is_empty() or DisplayServer.get_name() == "headless":
		return
	await process_frame
	await process_frame
	await RenderingServer.frame_post_draw
	var img := root.get_texture().get_image()
	if img != null:
		img.save_png(screenshot_dir.path_join(filename))

func run_flow() -> void:
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	if not screenshot_dir.is_empty():
		var mask = menu.find_child("Mask", true, false)
		if mask != null:
			mask.visible = false
	await process_frame
	await process_frame

	await capture("00_menu.png")
	# 1. Click SinglePlayer -> opens authentic UICharacterSelect
	var single_btn: Button = menu.get_node("MainButtons/SinglePlayer")
	single_btn.emit_signal("pressed")
	await process_frame
	await process_frame

	var player_choose: Control = menu.get_node("PlayerChoose")
	if not player_choose.visible:
		return fail("PlayerChoose panel did not become visible.")

	# 2. Click NewButton -> opens authentic UICharacterCreation
	var new_btn: Button = player_choose.find_child("NewButton", true, false)
	if new_btn == null:
		return fail("PlayerChoose NewButton not found.")
	new_btn.emit_signal("pressed")
	await process_frame

	var name_input: LineEdit = player_choose.NameInput
	if name_input == null or not name_input.is_visible_in_tree():
		return fail("Character NameInput is not visible.")
	name_input.text = "SmokeHero"
	await capture("01_character_creation.png")

	var create_btn: Button = player_choose.get_node("AuthenticCreateView/Buttons/CreateButton")
	create_btn.emit_signal("pressed")
	await process_frame
	await process_frame

	await capture("02_character_select.png")

	# 3. Click CardPlay on the created character card -> transitions to UIWorldSelect
	var char_play: Button = player_choose.find_child("CardPlay", true, false)
	if char_play == null:
		return fail("Character card Play button not found.")
	char_play.emit_signal("pressed")
	await process_frame
	await process_frame

	var world_choose: Control = menu.get_node_or_null("WorldChoose")
	if world_choose == null or not world_choose.visible:
		return fail("WorldChoose panel did not become visible.")

	# 4. Click NewButton -> opens authentic UIWorldCreation with live preview
	var w_new_btn: Button = world_choose.find_child("NewButton", true, false)
	w_new_btn.emit_signal("pressed")
	await process_frame

	var w_name: LineEdit = world_choose.find_child("NameInput", true, false)
	var w_seed: LineEdit = world_choose.find_child("SeedInput", true, false)
	w_name.text = "TerraWorld"
	w_seed.text = "20261214"

	# Toggle Expert + Crimson + Large to exercise live 4-layer UIWorldCreationPreview!
	var diff_expert: Button = world_choose.find_child("Diff_Expert", true, false)
	var evil_crimson: Button = world_choose.find_child("Evil_Crimson", true, false)
	var size_large: Button = world_choose.find_child("Size_Large", true, false)
	if diff_expert != null: diff_expert.emit_signal("pressed")
	if evil_crimson != null: evil_crimson.emit_signal("pressed")
	if size_large != null: size_large.emit_signal("pressed")
	await capture("03_world_creation.png")

	var w_create_btn: Button = world_choose.get_node("CreateDialog/Buttons/CreateButton")
	w_create_btn.emit_signal("pressed")
	await process_frame
	await process_frame
	await capture("04_world_select.png")

	# 5. Click CardPlay on the created world card -> enters 3D world
	var world_play: Button = world_choose.find_child("CardPlay", true, false)
	if world_play == null:
		return fail("World card Play button not found.")
	world_play.emit_signal("pressed")

	var wait_frames := 0
	while wait_frames < 120:
		await process_frame
		if current_scene != null and current_scene.scene_file_path == "res://src/main.tscn":
			break
		wait_frames += 1

	if current_scene == null or current_scene.scene_file_path != "res://src/main.tscn":
		return fail("Failed to transition to res://src/main.tscn.")

	if DisplayServer.get_name() == "headless":
		var viewer = current_scene.get_node_or_null("Player/VoxelViewer")
		if viewer != null:
			viewer.requires_visuals = false

	player = current_scene.get_node_or_null("Player")
	if player == null:
		return fail("Player node not found in main.tscn.")

	print("Authentic UI flow transitioned to main.tscn; waiting for player to settle...")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.global_position.y < -20.0:
		fail("Player fell through the world after entering from menu.")
	elif player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 30:
			finishing = true
			call_deferred("finish_ok")
	elif Time.get_ticks_msec() - start_ms > 20000:
		fail("Timed out waiting for player to settle on floor (y=%.2f)." % player.global_position.y)
	return false

func finish_ok() -> void:
	player.SetThirdPersonView(true)
	player.GiveItem("Wood", 30)
	player.GiveItem("Gel", 6)
	var ui = current_scene.get_node_or_null("MainGameUI")
	if ui != null:
		ui.ToggleCraftingPanel()
	await capture("05_in_game_crafting_ui.png")
	print("Menu-to-world flow passed! Player settled at ", player.global_position)
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> void:
	if finishing:
		return
	finishing = true
	push_error("MENU_FLOW_FAIL: " + reason)
	quit(1)
