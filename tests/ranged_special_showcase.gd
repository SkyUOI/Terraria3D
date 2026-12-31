extends SceneTree

# Rendered Vulkan showcase for RANGED-SPECIAL-WEAPONS-BATCH:
# - 9 weapon icons: Shotgun 534, Tactical Shotgun 679, Quad-Barrel Shotgun 4703,
#   Onyx Blaster 3788, Minishark 98, Megashark 533, Sniper Rifle 1254, Uzi 1265, Pulse Bow 2223
# - 4 vanilla projectile sprites/visuals: Bullet 14, BulletHighVelocity 242, PulseBolt 357
#   (runtime orb fallback: vanilla Projectile_357.png is 1x1 transparent), BlackBolt 661.
# Run: bash scripts/capture-game.sh ranged_special_showcase tests/ranged_special_showcase.gd 1536x900

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var showcase_root: Node3D

func _initialize() -> void:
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

func add_billboard(texture: Texture2D, world_size: Vector2, pos: Vector3) -> void:
	if texture == null:
		return
	var mat := StandardMaterial3D.new()
	mat.albedo_texture = texture
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
	mat.alpha_scissor_threshold = 0.5
	mat.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.billboard_mode = BaseMaterial3D.BILLBOARD_FIXED_Y
	var quad := MeshInstance3D.new()
	var mesh := QuadMesh.new()
	mesh.size = world_size
	quad.mesh = mesh
	quad.material_override = mat
	quad.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	showcase_root.add_child(quad)
	quad.global_position = pos

func add_item_icon(item_id: int, max_size: float, pos: Vector3) -> void:
	var tex: Texture2D = load("res://resources/images/Item_%d.png" % item_id)
	if tex == null:
		return
	var scale := minf(max_size / float(tex.get_width()), max_size / float(tex.get_height()))
	add_billboard(tex, Vector2(tex.get_width(), tex.get_height()) * scale, pos)

func add_projectile_sprite(sprite_id: int, pixel: float, pos: Vector3) -> void:
	if sprite_id == 357:
		# Vanilla Projectile_357.png is 1x1 fully transparent; present a readable cyan orb.
		var img := Image.create(24, 24, false, Image.FORMAT_RGBA8)
		for y in range(24):
			for x in range(24):
				var dx := (x - 11.5) / 11.5
				var dy := (y - 11.5) / 11.5
				var r := sqrt(dx * dx + dy * dy)
				if r <= 1.0:
					var glow := 1.0 - r
					img.set_pixel(x, y, Color(0.12 + 0.35 * glow, 0.72 + 0.25 * glow, 0.92 + 0.08 * glow, 1.0))
		var tex := ImageTexture.create_from_image(img)
		add_billboard(tex, Vector2(24, 24) * pixel, pos)
		return
	var frame_tex: Texture2D = load("res://resources/images/Projectile_%d.png" % sprite_id)
	if frame_tex == null:
		return
	add_billboard(frame_tex, Vector2(frame_tex.get_width(), frame_tex.get_height()) * pixel, pos)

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
	cam.global_position = player.global_position + Vector3(0.0, 7.5, 2.5)
	cam.look_at(cam.global_position + Vector3(0.0, 1.0, -10.0), Vector3.UP)
	await physics_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var center := cam.global_position + fwd * 12.0
	showcase_root = Node3D.new()
	showcase_root.name = "RangedSpecialShowcaseRoot"
	world.add_child(showcase_root)

	# 01: 3x3 grid of the 9 weapon icons.
	var weapon_ids := [534, 679, 4703, 3788, 98, 533, 1254, 1265, 2223]
	for i in range(weapon_ids.size()):
		var col := i % 3
		var row := i / 3
		var pos := center + right * ((col - 1.0) * 4.2) + up * ((1.0 - row) * 3.1)
		add_item_icon(int(weapon_ids[i]), 2.7, pos)
	await physics_frame
	await physics_frame
	await shot("01_ranged_special_weapon_icons")

	# 02: Vanilla projectile sprites/visuals (14, 242, 357 fallback orb, 661).
	showcase_root.queue_free()
	showcase_root = Node3D.new()
	showcase_root.name = "RangedSpecialShowcaseRoot"
	world.add_child(showcase_root)
	var entries := [
		[14, 0.14, 3.0],
		[242, 0.04, 5.44],
		[357, 0.075, 1.8],
		[661, 0.08, 3.36],
	]
	for i in range(entries.size()):
		var e = entries[i]
		var pos := center + right * ((i - 1.5) * 1.9)
		add_projectile_sprite(int(e[0]), float(e[1]), pos)
	await physics_frame
	await physics_frame
	await shot("02_ranged_special_projectiles")
	print("Ranged special showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
