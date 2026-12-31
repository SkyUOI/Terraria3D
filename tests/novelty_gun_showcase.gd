extends SceneTree

# Rendered Vulkan showcase for RANGED-NOVELTY-GUNS:
# - 5 weapon icons: Flare Gun 930, Celebration 3546, Painter Paintball Gun 3350,
#   Water Gun 2272, Shimmer Gun 5495
# - 13 projectile visuals: flares 163/310/1008/1009/1010/1011, fireworks 167/168/169/170,
#   paintball 587, plus runtime fallback orbs for transparent Projectiles 358 (water) and 1042 (shimmer).
# Run: bash scripts/capture-game.sh novelty_gun_showcase tests/novelty_gun_showcase.gd 1280x720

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

func add_projectile_sprite(sprite_id: int, target_height: float, pos: Vector3) -> void:
	var tex: Texture2D = load("res://resources/images/Projectile_%d.png" % sprite_id)
	if tex == null:
		return
	var scale := target_height / float(tex.get_height())
	add_billboard(tex, Vector2(tex.get_width(), tex.get_height()) * scale, pos)

func add_stream_orb(kind: int, pos: Vector3) -> void:
	var img := Image.create(24, 24, false, Image.FORMAT_RGBA8)
	for y in range(24):
		for x in range(24):
			var dx := (x - 11.5) / 11.5
			var dy := (y - 11.5) / 11.5
			var r := sqrt(dx * dx + dy * dy)
			if r <= 1.0:
				var glow := 1.0 - r
				if kind == 358:
					img.set_pixel(x, y, Color(0.15 + 0.3 * glow, 0.58 + 0.25 * glow, 0.88 + 0.12 * glow, 1.0))
				else:
					img.set_pixel(x, y, Color(0.82 + 0.18 * glow, 0.35 + 0.25 * glow, 0.82 + 0.15 * glow, 1.0))
	var tex := ImageTexture.create_from_image(img)
	add_billboard(tex, Vector2(24, 24) * 0.095, pos)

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
	player.set_physics_process(false)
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
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await physics_frame
	await physics_frame
	var cam: Camera3D = root.get_camera_3d()
	cam.global_position = player.global_position + Vector3(0.0, 90.0, 2.5)
	cam.look_at(cam.global_position + Vector3(0.0, 0.0, -10.0), Vector3.UP)
	await physics_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var center := cam.global_position + fwd * 12.0
	showcase_root = Node3D.new()
	showcase_root.name = "NoveltyGunShowcaseRoot"
	world.add_child(showcase_root)

	# 01: row of the 5 novelty weapon icons.
	var weapon_ids := [930, 3546, 3350, 2272, 5495]
	for i in range(weapon_ids.size()):
		var pos := center + right * ((i - 2.0) * 4.3)
		add_item_icon(int(weapon_ids[i]), 2.8, pos)
	await physics_frame
	await physics_frame
	await shot("01_novelty_gun_weapon_icons")

	# 02: 5x3 grid of flare/firework/paintball sprites + water/shimmer fallback orbs.
	showcase_root.queue_free()
	showcase_root = Node3D.new()
	showcase_root.name = "NoveltyGunShowcaseRoot"
	world.add_child(showcase_root)
	# [kind, id, target height]: kind 0 = vanilla sprite, kind 1 = transparent-stream orb.
	var entries := [
		[0, 163, 1.8], [0, 310, 1.8], [0, 1008, 1.8], [0, 1009, 1.8], [0, 1010, 1.8],
		[0, 1011, 1.8], [0, 167, 2.2], [0, 168, 2.2], [0, 169, 2.2], [0, 170, 2.2],
		[0, 587, 2.4], [1, 358, 2.0], [1, 1042, 2.0],
	]
	var cols := 5
	for i in range(entries.size()):
		var e = entries[i]
		var col2 := i % cols
		var row2 := i / cols
		var pos := center + right * ((col2 - 2.0) * 3.25) + up * ((1.0 - row2) * 2.85)
		if int(e[0]) == 1:
			add_stream_orb(int(e[1]), pos)
		else:
			add_projectile_sprite(int(e[1]), float(e[2]), pos)
	await physics_frame
	await physics_frame
	await shot("02_novelty_gun_projectiles")
	print("Novelty gun showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
