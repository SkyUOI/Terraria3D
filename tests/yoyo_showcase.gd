extends SceneTree

# Rendered Vulkan showcase for MELEE-YOYO-FAMILY: the 17 vanilla yoyo projectile
# sprites (534,541-549,552,553,555,562,563,564,999) plus the yoyo special-effect
# sprites (Cascade fireball 1125, Chik shard 1134, Kraken 1135, Hive bee 566).
# Run: bash scripts/capture-game.sh yoyo_showcase tests/yoyo_showcase.gd 1536x900

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.3).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func add_sprite(sprite_id: int, pixel: float, pos: Vector3, frame_w: int, frame_h: int, frame_index: int = 0) -> void:
	var tex: Texture2D = load("res://resources/images/Projectile_%d.png" % sprite_id)
	if tex == null:
		return
	var frame_tex: Texture2D = tex
	if frame_index > 0 or frame_w < tex.get_width() or frame_h < tex.get_height():
		var img := tex.get_image()
		if img != null:
			img = img.get_region(Rect2i(0, frame_index * frame_h, frame_w, frame_h))
			frame_tex = ImageTexture.create_from_image(img)
	var mat := StandardMaterial3D.new()
	mat.albedo_texture = frame_tex
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
	mat.alpha_scissor_threshold = 0.5
	mat.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.billboard_mode = BaseMaterial3D.BILLBOARD_FIXED_Y
	var quad := MeshInstance3D.new()
	var mesh := QuadMesh.new()
	mesh.size = Vector2(frame_w * pixel, frame_h * pixel)
	quad.mesh = mesh
	quad.material_override = mat
	quad.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	world.add_child(quad)
	quad.global_position = pos

func run() -> void:
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	player = world.get_node("Player")
	for _i in range(1800):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 55000:
		push_error("Yoyo showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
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
	player.Health = 1000000
	player.HealthMax = 1000000
	player.Mana = 5000
	player.ManaMax = 5000
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3(0.0, 0.0, -1.0)
	player.UseHeldOverrideForTest = false
	player.SetThirdPersonView(true)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await physics_frame
	await physics_frame
	var cam: Camera3D = root.get_camera_3d()
	cam.global_position = player.global_position + Vector3(0.0, 18.0, 2.0)
	cam.look_at(cam.global_position + Vector3(0.0, 6.4, -10.0), Vector3.UP)
	await physics_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var center := cam.global_position + fwd * 10.5 - right * 1.0
	# [sprite id, display pixel world size, frame_w, frame_h, frame_index]
	var entries := [
		[534, 0.13, 16, 16, 0],   # Code1
		[541, 0.13, 16, 16, 0],   # WoodYoyo
		[542, 0.13, 16, 16, 0],   # CorruptYoyo
		[543, 0.13, 16, 16, 0],   # CrimsonYoyo
		[544, 0.13, 16, 16, 0],   # JungleYoyo
		[545, 0.13, 16, 16, 0],   # Cascade
		[546, 0.13, 16, 16, 0],   # Chik
		[547, 0.13, 16, 16, 0],   # Code2
		[548, 0.13, 16, 16, 0],   # Rally
		[549, 0.13, 16, 16, 0],   # Yelets
		[552, 0.13, 16, 16, 0],   # Amarok
		[553, 0.13, 16, 16, 0],   # HelFire
		[555, 0.13, 16, 16, 0],   # TheEyeOfCthulhu
		[562, 0.13, 16, 16, 0],   # FormatC
		[563, 0.13, 16, 16, 0],   # Gradient
		[564, 0.13, 16, 16, 0],   # Valor
		[999, 0.13, 16, 16, 0],   # HiveFive
		[1125, 0.032, 72, 72, 0], # Cascade fireball
		[1134, 0.32, 6, 6, 0],    # Chik shard
		[1135, 0.025, 44, 88, 0], # Kraken effect
		[566, 0.08, 28, 24, 0],   # Hive bee frame
	]
	var cols := 5
	for i in range(entries.size()):
		var e = entries[i]
		var col := i % cols
		var row := i / cols
		var pos := center + right * ((col - 2.0) * 2.72) + up * ((2.0 - row) * 1.82)
		add_sprite(int(e[0]), float(e[1]), pos, int(e[2]), int(e[3]), int(e[4]))
	await physics_frame
	await physics_frame
	await shot("01_yoyo_family")
	print("Yoyo showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
