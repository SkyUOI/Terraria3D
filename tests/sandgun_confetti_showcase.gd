extends SceneTree

# Rendered Vulkan showcase for RANGED-SANDGUN-CONFETTI:
# - 2 weapon icons: Sandgun 266, Confetti Gun 1000
# - projectile sprites 42/65/68/354 + staged legendary Confetti Gun 178 burst preview.
# Run: bash scripts/capture-game.sh sandgun_confetti_showcase tests/sandgun_confetti_showcase.gd 1280x720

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

func add_confetti_preview(center: Vector3, right: Vector3, up: Vector3) -> void:
	var colors := [
		Color(1.0, 0.35, 0.75), Color(1.0, 0.85, 0.25), Color(0.45, 0.95, 0.4),
		Color(0.35, 0.65, 1.0), Color(1.0, 0.55, 0.25), Color(0.75, 0.45, 1.0),
		Color(0.95, 0.95, 0.95),
	]
	var quad := QuadMesh.new()
	quad.size = Vector2(0.28, 0.10)
	for i in range(40):
		var mat := StandardMaterial3D.new()
		mat.albedo_color = colors[i % colors.size()]
		mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		mat.emission_enabled = true
		mat.emission = mat.albedo_color * 0.25
		mat.cull_mode = BaseMaterial3D.CULL_DISABLED
		var node := MeshInstance3D.new()
		node.mesh = quad
		node.material_override = mat
		node.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		showcase_root.add_child(node)
		var angle := i * 2.39996
		var radius := 0.5 + fmod(float(i) * 0.37, 2.4)
		var p := center + right * cos(angle) * radius + up * sin(angle) * radius
		node.global_position = p
		node.rotation = Vector3(angle * 1.7, angle * 2.1, angle * 0.9)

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
	showcase_root.name = "SandgunConfettiShowcaseRoot"
	world.add_child(showcase_root)

	# 01: Sandgun 266 and Confetti Gun 1000 icons.
	var weapon_ids := [266, 1000]
	for i in range(weapon_ids.size()):
		var pos := center + right * ((i - 0.5) * 7.5)
		add_item_icon(int(weapon_ids[i]), 3.4, pos)
	await physics_frame
	await physics_frame
	await shot("01_sandgun_confetti_weapon_icons")

	# 02: 4 sand variant projectile sprites plus Confetti Gun 178 burst preview (sprite is blank).
	showcase_root.queue_free()
	showcase_root = Node3D.new()
	showcase_root.name = "SandgunConfettiShowcaseRoot"
	world.add_child(showcase_root)
	var sand_ids := [42, 65, 68, 354]
	for i in range(sand_ids.size()):
		var pos := center + right * ((i - 2.5) * 4.0)
		add_projectile_sprite(int(sand_ids[i]), 2.2, pos)
	add_confetti_preview(center + right * 4.5, right, up)
	await physics_frame
	await physics_frame
	await shot("02_sandgun_confetti_projectiles")
	print("Sandgun/Confetti Gun showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
