extends SceneTree

# Rendered Vulkan showcase for MELEE-SWORD-BEAM-FAMILY: the 9 vanilla sword projectile
# sprites (Beam Sword 116, Ice Blade 118, Frostbrand 119, Enchanted Sword 173,
# Ice Sickle 263, Death Sickle 274, Seedler pod 483, Seedler seed 484, Bladetongue 524).
# Run: bash scripts/capture-game.sh sword_beam_showcase tests/sword_beam_showcase.gd 1536x900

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

func add_sprite(sprite_id: int, pixel: float, pos: Vector3, frame_w: int, frame_h: int) -> void:
	var frame_tex: Texture2D = null
	if sprite_id == 524:
		# Vanilla Projectile_524.png is fully transparent and uses runtime particles;
		# present a readable ichor orb for the showcase.
		var img := Image.create(16, 16, false, Image.FORMAT_RGBA8)
		for y in range(16):
			for x in range(16):
				var dx := (x - 7.5) / 7.5
				var dy := (y - 7.5) / 7.5
				if dx * dx + dy * dy <= 1.0:
					img.set_pixel(x, y, Color(1.0, 0.62, 0.22, 1.0))
		frame_tex = ImageTexture.create_from_image(img)
	else:
		frame_tex = load("res://resources/images/Projectile_%d.png" % sprite_id)
	if frame_tex == null:
		return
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
	for _i in range(600):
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
	var center := cam.global_position + fwd * 12.0 - right * 0.7
	# [sprite id, display pixel world size, frame_w, frame_h]
	var entries := [
		[116, 0.085, 38, 38],  # Beam Sword beam
		[118, 0.16, 16, 16],   # Ice Blade bolt
		[119, 0.16, 16, 16],   # Frostbrand bolt
		[173, 0.11, 28, 28],   # Enchanted Sword beam
		[263, 0.085, 34, 34],  # Ice Sickle
		[274, 0.07, 52, 42],   # Death Sickle
		[483, 0.15, 16, 14],   # Seedler pod
		[484, 0.24, 10, 10],   # Seedler seed
		[524, 0.15, 16, 16],   # Bladetongue ichor
	]
	var cols := 3
	for i in range(entries.size()):
		var e = entries[i]
		var col := i % cols
		var row := i / cols
		var pos := center + right * ((col - 1.0) * 4.2) + up * ((1.0 - row) * 3.35)
		add_sprite(int(e[0]), float(e[1]), pos, int(e[2]), int(e[3]))
	await physics_frame
	await physics_frame
	await shot("01_sword_beam_family")
	print("Sword beam showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
