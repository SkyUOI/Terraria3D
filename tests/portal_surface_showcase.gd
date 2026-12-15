extends SceneTree

# Rendered Vulkan showcase for COM-13 Portal Gun shaped-surface placement:
# 01: orange portal flush on a hammered stone half-block top (normal Up)
# 02: blue portal flush on a hammered stone slope1 face with diagonal normal (1,1,0)/sqrt(2)
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.42).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func build_pedestal(base_cell: Vector3i, hammers: int) -> Vector3i:
	var tool = scene.Terrain.get_voxel_tool()
	var stone: int = int(scene.GetBlockModel("Stone"))
	# Wide base row with one isolated top block so the hammered shape's face is fully visible.
	for dx in range(-1, 2):
		tool.set_voxel(base_cell + Vector3i(dx, 0, 0), stone)
	var top_cell := base_cell + Vector3i(0, 1, 0)
	tool.set_voxel(top_cell, stone)
	if hammers > 0:
		player.GiveItem("WoodenHammer", 1)
		player.SelectItemById("WoodenHammer")
		for _i in range(hammers):
			player.HammerVoxelAt(top_cell)
	return top_cell

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Portal surface showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.set_physics_process(false)
	scene.SetWorldDifficulty("Classic")

	for piece in ["VortexHelmet", "VortexBreastplate", "VortexLeggings"]:
		player.GiveItem(piece, 1)
		player.EquipSelectedArmor(piece)
	player.ClearMainInventory()
	player.GiveItem("PortalGun", 1)
	player.SelectItemById("PortalGun")
	player.RefreshAppearance()
	player.SetThirdPersonView(true)
	await process_frame

	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	for _i in range(20):
		await physics_frame
	await process_frame

	var terrain = scene.Terrain
	var terrain_basis: Basis = terrain.global_transform.basis
	var base_half: Vector3i = Vector3i(terrain.to_local(stage + Vector3(-2.8, 0.0, -1.5)).floor())
	var base_slope: Vector3i = Vector3i(terrain.to_local(stage + Vector3(2.8, 0.0, -1.5)).floor())
	var half_cell: Vector3i = build_pedestal(base_half, 1)
	var slope_cell: Vector3i = build_pedestal(base_slope, 2)
	for _i in range(30):
		await physics_frame
		await process_frame
	# Reselect Portal Gun so the hotbar shows the tool used for shaped placement.
	player.ClearMainInventory()
	player.GiveItem("PortalGun", 1)
	player.SelectItemById("PortalGun")

	# Orange portal on the half block's front (+Z) vertical face: lower half-height face.
	var half_local := Vector3(0.5, 0.25, 1.0)
	var half_normal: Vector3 = (terrain_basis * Vector3(0.0, 0.0, 1.0)).normalized()
	var slope_local := Vector3(0.25, 0.75, 0.5)
	var slope_normal: Vector3 = (terrain_basis * Vector3(1.0, 1.0, 0.0).normalized()).normalized()
	scene.Network.RequestPortalPlacement(half_cell, half_normal, 0, half_local)
	scene.Network.RequestPortalPlacement(slope_cell, slope_normal, 1, slope_local)
	for _i in range(80):
		await physics_frame
		await process_frame

	var orange = null
	var blue = null
	for node in get_nodes_in_group("portal_gate"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if int(node.Form) == 0:
			orange = node
		elif int(node.Form) == 1:
			blue = node
	if orange == null or blue == null:
		push_error("Portal surface showcase failed to place shaped portals.")
		world.queue_free()
		quit(1)
		return

	cam = Camera3D.new()
	cam.fov = 48.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	# 1. Half-block vertical face portal (upright oval flush on the lower half-block face).
	var orange_focus: Vector3 = orange.global_position
	cam.global_position = orange_focus + Vector3(0.9, 0.8, 4.4)
	cam.look_at(orange_focus + Vector3(0.0, 0.25, 0.0), Vector3.UP)
	await process_frame
	await shot("01_half_block_portal")

	# 2. Slope face portal with diagonal normal, viewed from the slope's outward normal side.
	var blue_focus: Vector3 = blue.global_position
	cam.global_position = blue_focus + slope_normal * 1.9 + Vector3(1.4, 0.7, 4.0)
	cam.look_at(blue_focus + Vector3(0.0, 0.3, 0.0), Vector3.UP)
	await process_frame
	await shot("02_slope_face_portal")

	print("Portal surface showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
