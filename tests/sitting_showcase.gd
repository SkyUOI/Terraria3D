extends SceneTree

# Rendered Vulkan showcase for FURNITURE-CHAIR-SITTING-FISHING-BONUS:
# 01: Third-person player seated on a WoodenChair (lowered sprite seated on seat).
# 02: Smart Interact cyan highlight on the WoodenChair before sitting.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var terrain: Node
var free_cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _ensure_cam() -> void:
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.name = "SittingShowcaseCamera"
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true

func _frame_camera(world_pos: Vector3, look_at: Vector3, fov: float) -> void:
	_ensure_cam()
	free_cam.fov = fov
	free_cam.global_position = world_pos
	free_cam.look_at(look_at, Vector3.UP)
	for _i in range(30):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(20):
		await physics_frame
	await process_frame

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 28
	viewer.view_distance_vertical_ratio = 0.5
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	terrain = world.get_node("Terrarin")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.DayCycleNode.SetMoonPhaseForTest(2)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	ui.visible = true
	await create_timer(0.6).timeout
	await process_frame

	# Find a natural open surface column near the spawn point (no terrain edits,
	# so the already-meshed ground stays visible in the showcase).
	var tool: VoxelTool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var chair_cell := Vector3i.ZERO
	var found_cell := false
	for radius in range(1, 7):
		for dx in range(-radius, radius + 1):
			for dz in range(-radius, radius + 1):
				if found_cell or (abs(dx) != radius and abs(dz) != radius):
					continue
				var cx := base.x + dx
				var cz := base.z + dz
				for y in range(base.y + 3, base.y - 14, -1):
					var cell := Vector3i(cx, y, cz)
					if int(tool.get_voxel(cell)) != 0:
						if int(tool.get_voxel(cell + Vector3i.UP)) == 0 and int(tool.get_voxel(cell + Vector3i.UP * 2)) == 0:
							chair_cell = cell + Vector3i.UP
							found_cell = true
						break
				if found_cell:
					break
			if found_cell:
				break
		if found_cell:
			break
	var chair: Node3D = null
	if found_cell:
		player.ClearMainInventory()
		player.GiveItem("WoodenChair", 1)
		player.SelectItemById("WoodenChair")
		player.PlaceSelectedBlockAt(chair_cell)
		for node in get_nodes_in_group("placed_furniture"):
			if is_instance_valid(node) and str(node.FurnitureId) == "WoodenChair" and node.VoxelPos == chair_cell:
				chair = node
				break
	if chair == null:
		print("Chair sitting showcase complete: ok=false chair missing")
		world.queue_free()
		await create_timer(0.3).timeout
		quit(1)
		return

	# 01: Sit in the chair and show the seated third-person sprite.
	player.SitUp()
	player.global_position = chair.global_position + Vector3(0.7, float(player.FeetOffsetY), 0.0)
	await process_frame
	var sat: bool = bool(player.TrySitOnChair(chair))
	player.SetThirdPersonView(true)
	await process_frame
	var chair_pos: Vector3 = chair.global_position
	await _frame_camera(chair_pos + Vector3(1.9, 1.25, 2.7), chair_pos + Vector3(0.0, 0.62, 0.0), 44.0)
	await shot("01_wooden_chair_seated_player")

	# 02: Stand nearby and highlight the chair via Smart Interact.
	player.SitUp()
	player.SetThirdPersonView(false)
	player.global_position = chair.global_position + Vector3(0.75, float(player.FeetOffsetY), 0.5)
	player.rotation = Vector3.ZERO
	await process_frame
	var seat_center: Vector3 = chair.global_position + Vector3(0.0, 0.5, 0.0)
	var aim_origin: Vector3 = player.global_position + Vector3(0.0, 0.45, 0.0)
	player.SetSmartCursorAimForTest(aim_origin, (seat_center - aim_origin).normalized())
	player.SetSmartCursorWanted(true, false)
	var showing: bool = bool(player.RefreshSmartInteractForTest(false))
	var kind: String = str(player.SmartInteractKindName)
	ui.RefreshMechanicalHudForTest()
	await _frame_camera(chair_pos + Vector3(1.9, 1.25, 2.7), chair_pos + Vector3(0.0, 0.62, 0.0), 44.0)
	await shot("02_wooden_chair_smart_interact_seat")

	player.SetSmartCursorWanted(false, false)
	player.ClearSmartCursorAimForTest()
	var ok: bool = sat and showing and kind == "Seat"
	print("Chair sitting showcase complete: ok=%s sat=%s showing=%s kind=%s" % [
		str(ok), str(sat), str(showing), kind])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
