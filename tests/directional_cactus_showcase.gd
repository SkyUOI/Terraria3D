extends SceneTree

# Rendered showcase for MINING-DIRECTIONAL-TREE-CACTUS-FRAMES:
# Shows a naturally generated desert cactus whose side arms use directional
# CactusArm frame aliases anchored to the central stalk.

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
	player.set_physics_process(false)

	var cactus_model := int(world.GetBlockModel("CactusBlock"))
	var arm_kinds := {}
	for kind in [11, 12, 13, 14]:
		var model := int(world.GetBlockFrameVariantModel("CactusBlock", kind))
		if model > 0:
			arm_kinds[model] = kind
	var progress = world.get_node("WorldProgress")
	var site: Vector2i = progress.DesertSectorSite
	var gen_origin := Vector3i(site.x - 24, 20, site.y - 24)
	var gen_size := Vector3i(48, 48, 48)
	var buf := VoxelBuffer.new()
	buf.create(gen_size.x, gen_size.y, gen_size.z)
	world.Terrain.generator.generate_block(buf, gen_origin, 0)
	var found := false
	var base := Vector3i.ZERO
	var arm := Vector3i.ZERO
	var arm_kind := 0
	for z in gen_size.z:
		for x in gen_size.x:
			for y in gen_size.y:
				var model := int(buf.get_voxel(x, y, z, 0))
				if not arm_kinds.has(model):
					continue
				var kind: int = int(arm_kinds[model])
				var center := Vector3i.ZERO
				match kind:
					11:
						center = Vector3i(x - 1, y, z)
					12:
						center = Vector3i(x + 1, y, z)
					13:
						center = Vector3i(x, y, z - 1)
					_:
						center = Vector3i(x, y, z + 1)
				if center.x < 0 or center.x >= gen_size.x or center.z < 0 or center.z >= gen_size.z:
					continue
				if int(buf.get_voxel(center.x, center.y, center.z, 0)) != cactus_model:
					continue
				base = gen_origin + center
				arm = gen_origin + Vector3i(x, y, z)
				arm_kind = kind
				found = true
				break
			if found:
				break
		if found:
			break
	if not found:
		print("DIRECTIONAL_CACTUS_SHOWCASE found=false")
		quit(0)
		return
	player.global_position = world.Terrain.to_global(Vector3(base.x + 0.5, base.y + 1.0, base.z + 0.5))
	await create_timer(8.0).timeout
	for _i in range(60):
		await physics_frame

	var cam := Camera3D.new()
	cam.fov = 46.0
	cam.near = 0.05
	world.add_child(cam)
	var center: Vector3 = world.Terrain.to_global(Vector3(base.x + 0.5, base.y + 0.5, base.z + 0.5))
	cam.global_position = center + Vector3(2.2, 1.2, 3.8)
	cam.look_at(center, Vector3.UP)
	var follow_cam := player.get_node_or_null("FollowPlayer") as Camera3D
	if follow_cam != null:
		follow_cam.current = false
	cam.current = true
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 2.4
	fill.omni_range = 10.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = center + Vector3(2.0, 1.5, 2.5)
	await create_timer(1.0).timeout
	for _i in range(10):
		await process_frame
	await shot("01_directional_cactus")
	print("DIRECTIONAL_CACTUS_SHOWCASE found=%s base=%s arm=%s arm_kind=%d current_cam=%s" % [
		str(found), str(base), str(arm), arm_kind, str(root.get_camera_3d() == cam)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
