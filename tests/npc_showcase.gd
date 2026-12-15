extends SceneTree

# Rendered showcase for NPC-02: new town NPC sprites, Demolitionist shop + happiness rate,
# housed Merchant pricing, Pylon network panel and 3D Pylon models.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var custom_cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(6):
		await process_frame
	await create_timer(0.5).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func ground_y(x: float, z: float, fallback: float) -> float:
	var space := player.get_world_3d().direct_space_state
	var q := PhysicsRayQueryParameters3D.create(Vector3(x, fallback + 8.0, z), Vector3(x, fallback - 12.0, z))
	q.exclude = [player.get_rid()]
	var hit := space.intersect_ray(q)
	return hit.position.y if hit.has("position") else fallback

func find_npc(type_id: String) -> CharacterBody3D:
	for npc in get_nodes_in_group("npc"):
		if npc.TypeId == type_id:
			return npc
	return null

func park_all_far() -> void:
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.velocity = Vector3.ZERO
		npc.global_position = far
		npc.HomePosition = far
		npc.HasMovedIn = false

func close_ui() -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	await process_frame

func talk_to(type_id: String) -> CharacterBody3D:
	var npc := find_npc(type_id)
	if npc == null:
		return null
	for other in get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 10.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.velocity = Vector3.ZERO
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await physics_frame
	await physics_frame
	player.SetThirdPersonView(false)
	var camera := root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await process_frame
	await process_frame
	if not ui.TryTalkAt(root.get_visible_rect().size * 0.5):
		return null
	return npc

func emit_named(node_name: String) -> bool:
	var button = ui.find_child(node_name, true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await process_frame
	await process_frame
	return true

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("NPC showcase: timed out waiting for player settle.")
		world.queue_free()
		quit(1)
		return
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	park_all_far()
	var spawn_pos := player.global_position
	var player_camera := root.get_camera_3d()
	await process_frame

	# 1. New town NPC row portrait (3D HD-2D vanilla sprites).
	var ground := ground_y(player.global_position.x, player.global_position.z - 2.4, player.global_position.y)
	var types := ["ArmsDealer", "Dryad", "Demolitionist", "DyeTrader"]
	for i in types.size():
		var npc := find_npc(types[i])
		if npc == null:
			continue
		npc.global_position = Vector3(-1.95 + i * 1.30, ground + 1.05, player.global_position.z - 2.4)
		npc.HomePosition = npc.global_position
		npc.visible = true
	custom_cam = Camera3D.new()
	custom_cam.fov = 56.0
	custom_cam.near = 0.05
	root.add_child(custom_cam)
	custom_cam.current = true
	custom_cam.global_position = Vector3(player.global_position.x, ground + 1.55, player.global_position.z + 2.1)
	custom_cam.look_at(Vector3(player.global_position.x, ground + 1.15, player.global_position.z - 2.4), Vector3.UP)
	for _i in range(25):
		await physics_frame
	await shot("01_new_town_npcs")

	# 2. Demolitionist dialog + shop (150% homeless pricing, Bomb/Dynamite stock).
	custom_cam.current = false
	player_camera.current = true
	await process_frame
	park_all_far()
	var demo := await talk_to("Demolitionist")
	if demo != null:
		await shot("02a_demolitionist_dialog")
		if await emit_named("Shop"):
			await create_timer(0.15).timeout
			await shot("02b_demolitionist_shop")
	await close_ui()

	# 3. Housed Merchant in Forest alone: 89% price rate and Good mood.
	park_all_far()
	await close_ui()
	var merchant := find_npc("Merchant")
	merchant.HomePosition = player.global_position + Vector3(1.7, 0.0, -2.0)
	merchant.HasMovedIn = true
	if await talk_to("Merchant") != null:
		if await emit_named("Shop"):
			await create_timer(0.15).timeout
			await shot("03_housed_merchant_shop")
	await close_ui()

	# 4. Pylon network panel with Purity + Hallow pylons and housed residents.
	park_all_far()
	await close_ui()
	var base := Vector3i((player.global_position / 0.5).floor())
	player.GiveItem("TeleportationPylonPurity", 1)
	player.SelectItemById("TeleportationPylonPurity")
	var purity_cell := base + Vector3i(4, 0, -5)
	for dy in range(0, 8):
		if scene.GetVoxelModel(purity_cell) == 0:
			break
		purity_cell.y += 1
	player.PlaceSelectedBlockAt(purity_cell)
	player.GiveItem("TeleportationPylonHallow", 1)
	player.SelectItemById("TeleportationPylonHallow")
	var hallow_cell := base + Vector3i(28, 2, -5)
	for dy in range(0, 12):
		if scene.GetVoxelModel(hallow_cell) == 0:
			break
		hallow_cell.y += 1
	player.PlaceSelectedBlockAt(hallow_cell)
	var purity = null
	var hallow = null
	for pylon in get_nodes_in_group("placed_pylon"):
		if pylon.PylonType == "Purity":
			purity = pylon
		elif pylon.PylonType == "Hallow":
			hallow = pylon
	if purity != null and hallow != null:
		# Hallow biome patch around the second pylon.
		var tool: VoxelTool = scene.Terrain.get_voxel_tool()
		var pearl: int = scene.GetBlockModel("Pearlstone")
		var patch_center := hallow_cell + Vector3i(4, 0, 0)
		for dx in range(-2, 3):
			for dy in range(-2, 3):
				for dz in range(-2, 3):
					tool.set_voxel(patch_center + Vector3i(dx, dy, dz), pearl)
		var residents := [["Guide", purity, -1.0], ["Nurse", purity, 1.0], ["Dryad", hallow, -1.0], ["DyeTrader", hallow, 1.0]]
		for entry in residents:
			var npc := find_npc(entry[0])
			if npc == null:
				continue
			npc.global_position = entry[1].global_position + Vector3(entry[2], 0.0, 0.4)
			npc.HomePosition = npc.global_position
			npc.HasMovedIn = true
		player.global_position = spawn_pos
		player.SetThirdPersonView(true)
		await physics_frame
		await physics_frame
		ui.OpenPylonPanel(purity)
		await create_timer(0.2).timeout
		await shot("04_pylon_network")
		ui.ClosePylonPanel()

		# 5. Close-up of the 3D Pylon models (positioned side by side for framing).
		player.set_physics_process(false)
		var row_y := ground_y(player.global_position.x, player.global_position.z - 2.5, ground) + 0.02
		purity.global_position = Vector3(player.global_position.x - 1.35, row_y, player.global_position.z - 2.5)
		hallow.global_position = Vector3(player.global_position.x + 1.35, row_y, player.global_position.z - 2.5)
		player.PlayerModel.visible = false
		for npc in get_nodes_in_group("npc"):
			npc.visible = false
		custom_cam.global_position = player.global_position + Vector3(0.0, 1.0, 2.2)
		custom_cam.current = true
		custom_cam.look_at((purity.global_position + hallow.global_position) * 0.5 + Vector3.UP * 0.95, Vector3.UP)
		for _i in range(18):
			await physics_frame
		await shot("05_pylon_models")

	print("NPC showcase complete.")
	if scene != null:
		scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
