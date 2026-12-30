extends SceneTree

# Rendered showcase for MINING-TREE-SHAKE-PROJECTILES:
# TrapBomb 1136, HappyBomb 75 and BeeHive 655 sprites spawned through the
# Tree Shake projectile path and held statically on stone pedestals.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D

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
	var ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = false
	await create_timer(0.5).timeout

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var stage := base + Vector3i(0, 28, 6)
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(stage.x - 10, stage.y - 4, stage.z - 6), Vector3(20, 12, 12))):
			break
		await physics_frame
	var stone := int(world.GetBlockModel("Stone"))
	for x in range(stage.x - 8, stage.x + 9):
		for y in range(stage.y - 2, stage.y + 8):
			for z in range(stage.z - 3, stage.z + 4):
				tool.set_voxel(Vector3i(x, y, z), 0)
	# Three stone pedestals at the same height.
	for x in range(stage.x - 5, stage.x + 6):
		for z in range(stage.z - 1, stage.z + 2):
			tool.set_voxel(Vector3i(x, stage.y - 1, z), stone)
	# Align all three spawn centers on the same row: BeeHive spawns two cells above
	# its topCell, so shift its anchor down one cell to match the bombs.
	var row_y := stage.y
	var specs := [
		[1136, Vector3i(stage.x - 3, row_y, stage.z)],
		[75, Vector3i(stage.x, row_y, stage.z)],
		[655, Vector3i(stage.x + 3, row_y - 1, stage.z)],
	]
	for spec in specs:
		var proj: Variant = player.SpawnTreeShakeProjectileForTest(int(spec[0]), spec[1])
		if proj == null:
			print("Tree Shake projectile showcase failed spawning ", spec[0])
			quit(1)
			return
		proj.set_physics_process(false)
	await process_frame

	var center: Vector3 = world.Terrain.to_global(
		Vector3(stage.x + 0.5, row_y + 1.5, stage.z + 0.5))
	var cam := Camera3D.new()
	cam.fov = 38.0
	cam.keep_aspect = Camera3D.KEEP_WIDTH
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = center + Vector3(0.0, 1.1, 6.2)
	cam.look_at(center + Vector3(0.0, 0.25, 0.0), Vector3.UP)
	var follow_cam := player.get_node_or_null("FollowPlayer") as Camera3D
	if follow_cam != null:
		follow_cam.current = false
	cam.current = true
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 2.2
	fill.omni_range = 10.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = center + Vector3(0.0, 2.0, 3.0)
	await shot("01_tree_shake_projectiles")
	print("Tree Shake projectiles showcase complete")
	quit(0)
