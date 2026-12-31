extends SceneTree

# Rendered Vulkan showcase for RANGED-SPECIAL-AMMO-LEGACY-GUNS:
# - 4 legacy bullet-consumer weapon icons (SDMG, Chain Gun, Xenopopper, Pew-matic Horn)
# - special bullet / bubble / horn projectile sprites
# - live 3D SpecialAmmoProjectile grid, Xenopopper Projectile 444 bubbles and Pew-matic 968 shot
# Run: bash scripts/capture-game.sh legacy_bullet_guns_showcase tests/legacy_bullet_guns_showcase.gd 1280x720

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
	var path := "res://resources/images/Item_%d.png" % item_id
	if not ResourceLoader.exists(path):
		return
	var tex: Texture2D = load(path)
	if tex == null:
		return
	var icon_size := Vector2(tex.get_width(), tex.get_height())
	var scale := minf(max_size / maxf(1.0, icon_size.x), max_size / maxf(1.0, icon_size.y))
	add_billboard(tex, icon_size * scale, pos)

func add_projectile_sprite(sprite_id: int, target_height: float, pos: Vector3) -> void:
	var path := "res://resources/images/Projectile_%d.png" % sprite_id
	if not ResourceLoader.exists(path):
		return
	var tex: Texture2D = load(path)
	if tex == null:
		return
	var scale := target_height / float(tex.get_height())
	add_billboard(tex, Vector2(tex.get_width(), tex.get_height()) * scale, pos)

func clear_stage() -> void:
	if showcase_root != null and is_instance_valid(showcase_root):
		showcase_root.queue_free()
	showcase_root = Node3D.new()
	showcase_root.name = "LegacyBulletGunsShowcaseRoot"
	world.add_child(showcase_root)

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
	clear_stage()

	# 01: 4 weapon icons plus 7 special bullet ammo icons.
	var weapon_ids := [1553, 1929, 2797, 5117]
	var ammo_ids := [515, 546, 283, 285, 3567, 1335, 278]
	for i in range(weapon_ids.size()):
		add_item_icon(int(weapon_ids[i]), 2.8, center + right * ((i - 1.5) * 4.2) + up * 1.3)
	for i in range(ammo_ids.size()):
		add_item_icon(int(ammo_ids[i]), 1.9, center + right * ((i - 3.0) * 3.0) - up * 1.5)
	await physics_frame
	await physics_frame
	await shot("01_legacy_bullet_gun_icons")

	# 02: projectile sprites: bullets 14/89/981/104/283/285/638 + 444 + 968 sheet.
	clear_stage()
	var sprite_ids := [14, 89, 981, 104, 283, 285, 638, 444]
	for i in range(sprite_ids.size()):
		var pos := center + right * ((i - 3.5) * 3.2) + up * 1.4
		add_projectile_sprite(int(sprite_ids[i]), 2.4, pos)
	var horn_tex: Texture2D = load("res://resources/images/Projectile_968.png")
	if horn_tex != null:
		var scale := 3.6 / float(horn_tex.get_height())
		add_billboard(horn_tex, Vector2(horn_tex.get_width(), horn_tex.get_height()) * scale,
			center - up * 1.5)
	await physics_frame
	await physics_frame
	await shot("02_legacy_bullet_projectiles")

	# 03: live 3D rendering: special bullet projectiles frozen in flight, Xenopopper
	# Projectile 444 bubbles and a Pew-matic Horn Projectile 968 shot.
	clear_stage()
	var live_ids := [14, 89, 981, 104, 279, 283, 285, 638]
	var live_nodes: Array = []
	for i in range(live_ids.size()):
		var col := i % 4
		var row := int(i / 4)
		var target := center + right * ((col - 1.5) * 5.0) + up * ((0.8 - row) * 3.4) + fwd * 1.0
		var node = player.SpawnSpecialAmmoProjectileForShowcase(
			int(live_ids[i]), target, Vector3(40.0, 10.0, -20.0), 60)
		live_nodes.append(node)
	var bubble_script = load("res://src/items/XenopopperBubble.cs")
	if bubble_script != null:
		for i in range(3):
			var bubble = bubble_script.new()
			showcase_root.add_child(bubble)
			bubble.set_physics_process(false)
			bubble.global_position = center + right * (4.6 + i * 1.2) + up * (1.8 - i * 0.9)
	var gun_script = load("res://src/items/GunProjectile.cs")
	if gun_script != null:
		var horn = gun_script.new()
		horn.SpriteName = "Projectile_968"
		horn.SpriteFrames = 24
		horn.SpritePixelWorldSize = 0.03125
		horn.SpriteFps = 0.0
		showcase_root.add_child(horn)
		horn.set_physics_process(false)
		horn.global_position = center + right * 0.0 - up * 3.0
	await physics_frame
	await physics_frame
	for i in range(live_nodes.size()):
		var node = live_nodes[i]
		if is_instance_valid(node):
			node.set_physics_process(false)
			var col := i % 4
			var row := int(i / 4)
			node.global_position = center + right * ((col - 1.5) * 5.0) + up * ((0.8 - row) * 3.4) + fwd * 1.0
	await shot("03_legacy_bullet_gun_live_effects")
	print("Legacy bullet guns showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
