extends SceneTree

# Rendered Vulkan showcase for RANGED-LAUNCHERS-SNOWMAN-CELEBRATION:
# - 2 weapon icons: Snowman Cannon 1946, Celebration Mk2 3930
# - 19 projectile sprites: Snowman 338-341, 803-810, fragments 862/863;
#   Celebration held 714 and rockets 715-718.
# Run: bash scripts/capture-game.sh festive_launcher_weapons_showcase tests/festive_launcher_weapons_showcase.gd 1280x720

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
	showcase_root.name = "FestiveLauncherShowcaseRoot"
	world.add_child(showcase_root)

	# 01: Snowman Cannon and Celebration Mk2 icons.
	var weapon_ids := [1946, 3930]
	for i in range(weapon_ids.size()):
		var pos := center + right * ((i - 0.5) * 7.5)
		add_item_icon(int(weapon_ids[i]), 3.4, pos)
	await physics_frame
	await physics_frame
	await shot("01_festive_launcher_weapon_icons")

	# 02: 7x3 grid of all 19 projectile sprites.
	showcase_root.queue_free()
	showcase_root = Node3D.new()
	showcase_root.name = "FestiveLauncherShowcaseRoot"
	world.add_child(showcase_root)
	var entries := [
		[338, 1.7], [339, 1.7], [340, 1.7], [341, 1.7], [803, 1.7], [804, 1.7], [805, 1.7],
		[806, 1.7], [807, 1.7], [808, 1.7], [809, 1.7], [810, 1.7], [862, 2.0], [863, 2.0],
		[714, 4.4], [715, 1.5], [716, 1.5], [717, 1.5], [718, 1.5],
	]
	var cols := 7
	for i in range(entries.size()):
		var e = entries[i]
		var col := i % cols
		var row := i / cols
		var pos := center + right * ((col - 3.0) * 3.6) + up * ((1.0 - row) * 3.2)
		add_projectile_sprite(int(e[0]), float(e[1]), pos)
	await physics_frame
	await physics_frame
	await shot("02_festive_launcher_projectiles")
	print("Festive launcher showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
