extends SceneTree

# Rendered showcase for MINING-TREE-BRANCH-ROOT-FRAMES:
# Shows generated forest trees whose branch cells now use the non-blocking
# TreeBranchOrRoot frame alias mesh (thinner branch cubes attached to normal trunks).

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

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

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	await create_timer(1.5).timeout
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = false
	player.visible = false

	var branch := int(world.GetBlockFrameVariantModel("Trunk", 1))
	var trunk := int(world.GetBlockModel("Trunk"))
	var progress = world.get_node("WorldProgress")
	var surface_y := int(progress.GetSurfaceHeightAt(0, 0))
	var cam_pos: Vector3 = world.Terrain.to_global(Vector3(0.5, surface_y + 4.0, 6.5))
	var cam_target: Vector3 = world.Terrain.to_global(Vector3(0.5, surface_y + 4.2, -5.0))
	var cam := Camera3D.new()
	cam.fov = 55.0
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = cam_pos
	cam.look_at(cam_target, Vector3.UP)
	var follow_cam := player.get_node_or_null("FollowPlayer") as Camera3D
	if follow_cam != null:
		follow_cam.current = false
	cam.current = true
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 1.6
	fill.omni_range = 10.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = cam_pos + Vector3(0.0, 1.0, -1.5)
	await create_timer(0.8).timeout
	for _i in range(10):
		await process_frame
	await shot("01_tree_branch_frames")
	print("TREE_BRANCH_FRAME_SHOWCASE branch_model=%d trunk_model=%d surface=%d current_cam=%s" % [
		branch, trunk, surface_y, str(root.get_camera_3d() == cam)])
	quit(0 if branch > 0 and branch != trunk and root.get_camera_3d() == cam else 1)
