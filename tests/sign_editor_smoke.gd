extends SceneTree

# Temporary rendered smoke for the vanilla Sign / Announcement Box multiline prompt.

var output := OS.get_environment("SCREENSHOT_DIR")
var failed := false
var player: CharacterBody3D
var ui: Control

func _initialize() -> void:
	call_deferred("run")

func shot(file: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await create_timer(0.24).timeout
	await RenderingServer.frame_post_draw
	check(root.get_texture().get_image().save_png(output.path_join(file + ".png")) == OK, file)

func check(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error("Sign editor smoke failed: " + message)

func run() -> void:
	var scene = load("res://src/main.tscn").instantiate()
	root.add_child(scene)
	current_scene = scene
	player = scene.get_node("Player")
	ui = scene.get_node("MainGameUI")
	for i in 900:
		await physics_frame
		if player.is_on_floor():
			break
	await create_timer(0.35).timeout
	player.set_physics_process(false)
	var terrain = scene.Terrain
	var tool = terrain.get_voxel_tool()
	var stone: int = int(scene.GetBlockModel("Stone"))
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 3, 0)
	for x in range(base.x - 7, base.x + 8):
		for z in range(base.z - 7, base.z + 8):
			tool.set_voxel(Vector3i(x, base.y, z), stone)
			for y in range(base.y + 1, base.y + 7):
				tool.set_voxel(Vector3i(x, y, z), 0)
	await create_timer(0.5).timeout
	await physics_frame
	await process_frame
	await process_frame
	var sign_cell := base + Vector3i(0, 1, 2)
	player.ClearMainInventory()
	player.GiveItem("Sign", 1)
	check(player.SelectItemById("Sign"), "select sign")
	check(player.PlaceSelectedBlockAt(sign_cell), "place sign")
	var sign: Node3D = null
	for node in get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "Sign" and node.VoxelPos == sign_cell:
			sign = node
			break
	check(sign != null, "sign node")
	if sign == null:
		quit(1)
		return
	player.SitUp()
	player.rotation = Vector3.ZERO
	player.global_position = sign.global_position + Vector3(0.0, float(player.FeetOffsetY), 1.5)
	player.velocity = Vector3.ZERO
	player.SetThirdPersonView(false)
	await create_timer(0.6).timeout
	await process_frame
	await process_frame
	var click_point: Vector2 = root.get_visible_rect().size * 0.5
	check(player.TryUseChairAt(click_point), "click sign")
	check(bool(ui.MultilinePromptOpen), "multiline prompt open")
	var edit := ui.find_child("MultilinePromptEdit", true, false) as TextEdit
	check(edit != null, "multiline edit")
	if edit != null:
		edit.text = "Hello Terraria!\nSecond line\nThird line"
	await process_frame
	await shot("01_sign_editor")
	var submit := ui.find_child("MultilinePromptSubmit", true, false)
	check(submit != null, "submit button")
	if submit != null:
		submit.emit_signal("pressed")
	await process_frame
	check(not ui.MultilinePromptOpen, "prompt closes")
	check(str(sign.SignText) == "Hello Terraria!\nSecond line\nThird line",
		"sign text preserved: " + str(sign.SignText))
	if not failed:
		print("SIGN_EDITOR_SMOKE_PASSED")
	quit(1 if failed else 0)
