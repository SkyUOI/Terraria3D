extends SceneTree

# Rendered Vulkan showcase for NPC-BOUND-RESCUE-CHAIN:
# 01: All six authentic bound town NPC sprites (105 Bound Goblin, 106 Bound Wizard,
#     123 Bound Mechanic, 354 Webbed Stylist, 376 Sleeping Angler, 589 Golfer Rescue)
#     on the ground near world spawn.
# 02: Right-click rescuing Webbed Stylist -> Stylist with vanilla rescue dialogue line
#     (Legacy.LegacyDialog.315-318), Portrait_Stylist and Shop/HairStyle actions.
# 03: All six rescued town NPCs (GoblinTinkerer/Wizard/Mechanic/Stylist/Angler/Golfer)
#     in their articulated 3D models after the bound chain is completed.
# Run via scripts/capture-game.sh at 1536x900, 1280x720 and 1024x768.

const BOUND_IDS := ["BoundGoblin", "BoundWizard", "BoundMechanic", "WebbedStylist", "SleepingAngler", "GolferRescue"]
const ROW_X := [-4.65, -2.78, -0.92, 0.92, 2.78, 4.65]
const ROW_Z := -3.2

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var base_pos := Vector3.ZERO
var row_positions: Array = []
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func hide_default_npcs_and_enemies() -> void:
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.visible = false
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.global_position = player.global_position + Vector3(200.0, 0.0, 200.0)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()

func setup_world() -> bool:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var loaded = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		loaded.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(loaded)
	current_scene = loaded
	scene = loaded
	player = loaded.get_node("Player")
	ui = loaded.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Bound NPC showcase timed out waiting for player.")
		return false
	scene.get_node("SpawnManager/SpawnTimer").stop()
	hide_default_npcs_and_enemies()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)
	await process_frame
	await process_frame
	base_pos = player.global_position

	cam = Camera3D.new()
	cam.fov = 44.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	return true

func place_bound(type_id: String, index: int, settle: bool = true) -> Node:
	var target: Vector3 = base_pos + Vector3(ROW_X[index], 1.4, ROW_Z)
	var npc = scene.SpawnBoundTownNpcAt(type_id, target, true)
	if npc == null:
		push_error("Could not spawn " + type_id)
		return null
	npc.get_node("Ai").set_physics_process(false)
	npc.rotation = Vector3.ZERO
	if settle:
		for _i in range(35):
			await physics_frame
	npc.set_physics_process(false)
	npc.velocity = Vector3.ZERO
	while row_positions.size() <= index:
		row_positions.append(null)
	row_positions[index] = npc.global_position
	return npc

func frame_row() -> void:
	cam.current = true
	cam.fov = 46.0
	cam.global_position = base_pos + Vector3(0.0, 3.2, ROW_Z + 11.0)
	cam.look_at(base_pos + Vector3(0.0, 1.35, ROW_Z), Vector3.UP)

func run() -> void:
	if not await setup_world():
		scene.queue_free()
		quit(1)
		return
	ui.visible = true
	player.PlayerModel.visible = false

	# 01. All six authentic bound sprites lined up on the ground near spawn.
	row_positions.clear()
	var npcs := []
	for i in range(BOUND_IDS.size()):
		npcs.append(await place_bound(str(BOUND_IDS[i]), i))
	frame_row()
	await shot("01_bound_npcs_lineup")

	# 02. Right-click rescue Webbed Stylist -> Stylist dialogue with vanilla rescue line.
	for i in range(npcs.size()):
		if i != 3 and npcs[i] != null and is_instance_valid(npcs[i]):
			npcs[i].queue_free()
	await process_frame
	var stylist_bound = npcs[3]
	if stylist_bound != null and is_instance_valid(stylist_bound):
		cam.current = false
		player.SetThirdPersonView(false)
		stylist_bound.set_physics_process(false)
		stylist_bound.get_node("Ai").set_physics_process(false)
		var ground_y: float = float(row_positions[3].y)
		stylist_bound.global_position = base_pos + Vector3(0.0, ground_y - base_pos.y, ROW_Z)
		stylist_bound.rotation = Vector3.ZERO
		player.global_position = base_pos + Vector3(-1.8, 0.0, ROW_Z + 2.4)
		await physics_frame
		await physics_frame
		var player_cam := root.get_camera_3d()
		player_cam.current = true
		player_cam.look_at(stylist_bound.global_position + Vector3.UP * 0.35)
		await process_frame
		await process_frame
		var center := root.get_visible_rect().size * 0.5
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_RIGHT
		click.pressed = true
		click.position = center
		click.global_position = center
		Input.parse_input_event(click)
		await process_frame
		await process_frame
		if not ui.IsTalking:
			push_error("Right-click did not rescue Webbed Stylist.")
		await shot("02_webbed_stylist_right_click_rescue")
		if ui.IsTalking:
			ui.HandleEscape()
		await process_frame
		if is_instance_valid(stylist_bound):
			stylist_bound.set_physics_process(false)
			stylist_bound.get_node("Ai").set_physics_process(false)

	# 03. Complete the chain: all six rescued town NPCs in their 3D models.
	var rescued: Array = []
	rescued.resize(BOUND_IDS.size())
	for i in range(BOUND_IDS.size()):
		if i == 3:
			if stylist_bound != null and is_instance_valid(stylist_bound):
				rescued[3] = stylist_bound
				stylist_bound.global_position = row_positions[3]
				stylist_bound.rotation = Vector3.ZERO
			continue
		var bound = await place_bound(str(BOUND_IDS[i]), i, true)
		if bound == null:
			continue
		scene.RescueBoundTownNpc(bound)
		bound.set_physics_process(false)
		bound.get_node("Ai").set_physics_process(false)
		bound.global_position = row_positions[i]
		bound.rotation = Vector3.ZERO
		rescued[i] = bound
	for i in range(rescued.size()):
		if rescued[i] == null or not is_instance_valid(rescued[i]):
			continue
		var npc: Node3D = rescued[i]
		npc.global_position = row_positions[i]
		npc.rotation = Vector3.ZERO
		var sprite = npc.get_node_or_null("Hd2dSprite")
		if sprite != null:
			sprite.visible = false
		npc.set_physics_process(false)
		npc.get_node("Ai").set_physics_process(false)
	frame_row()
	await create_timer(0.6).timeout
	await shot("03_rescued_town_npcs_3d_lineup")

	print("Bound NPC rescue showcase complete.")
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
