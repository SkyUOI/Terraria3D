extends SceneTree

# Rendered Vulkan showcase for RANGED-CLASSIC-GUNS-BLOWPIPE-SNOWBALL:
# - 11 weapon icons: Blowpipe 281, Blowgun 986, Snowball Cannon 1319, Flintlock Pistol 95,
#   Musket 96, Handgun 164, Phoenix Blaster 219, Boomstick 964, RedRyder 1870,
#   Revolver 2269, Gatligator 2270
# - Projectile sprites: Bullet 14, BulletHighVelocity 242, Seed 51, Snowball 166.
# Run: bash scripts/capture-game.sh classic_gun_showcase tests/classic_gun_showcase.gd 1280x720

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
	showcase_root.name = "ClassicGunShowcaseRoot"
	world.add_child(showcase_root)

	# 01: 4x3 grid of the 11 weapon icons.
	var weapon_ids := [281, 986, 1319, 95, 96, 164, 219, 964, 1870, 2269, 2270]
	for i in range(weapon_ids.size()):
		var col := i % 4
		var row := i / 4
		var x_offset := (col - 1.5) * 3.9
		if row == 2:
			x_offset = (col - 1.0) * 3.9
		var pos := center + right * x_offset + up * ((1.0 - row) * 2.9)
		add_item_icon(int(weapon_ids[i]), 2.5, pos)
	await physics_frame
	await physics_frame
	await shot("01_classic_gun_weapon_icons")

	# 02: bullet 14, high velocity 242, seed 51, snowball 166.
	showcase_root.queue_free()
	showcase_root = Node3D.new()
	showcase_root.name = "ClassicGunShowcaseRoot"
	world.add_child(showcase_root)
	var entries := [
		[14, 2.20], [242, 4.80], [51, 2.20], [166, 2.60],
	]
	for i in range(entries.size()):
		var e = entries[i]
		var pos := center + right * ((i - 1.5) * 3.4)
		add_projectile_sprite(int(e[0]), float(e[1]), pos)
	await physics_frame
	await physics_frame
	await shot("02_classic_gun_projectiles")
	print("Classic gun showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
