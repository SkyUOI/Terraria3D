extends SceneTree

# Rendered Vulkan showcase for RANGED-SPECIAL-AMMO-BULLETS:
# - 16 Bullet ammo item icons (MusketBall/Tungsten/Endless + 13 special bullets)
# - 13 new special bullet projectile sprites + live 3D bullet render/effects preview.
# Run: bash scripts/capture-game.sh special_ammo_bullets_showcase tests/special_ammo_bullets_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var showcase_root: Node3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, delay: float = 0.3) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	if delay > 0.0:
		await create_timer(delay).timeout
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
	var scale := minf(max_size / float(tex.get_width()), max_size / float(tex.get_height()))
	add_billboard(tex, Vector2(tex.get_width(), tex.get_height()) * scale, pos)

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
	showcase_root.name = "SpecialAmmoBulletsShowcaseRoot"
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

	# 01: 16 Bullet ammo item icons in a 4x4 grid.
	var ammo_ids := [97, 234, 278, 515, 546, 1179, 1302, 1335,
		1342, 1349, 1350, 1351, 1352, 3104, 3567, 4915]
	for i in range(ammo_ids.size()):
		var col := i % 4
		var row := int(i / 4)
		var pos := center + right * ((col - 1.5) * 3.1) + up * ((1.5 - row) * 3.0)
		add_item_icon(int(ammo_ids[i]), 2.5, pos)
	await physics_frame
	await physics_frame
	await shot("01_special_ammo_bullet_icons")

	# 02: 13 new special bullet projectile sprites (two rows).
	clear_stage()
	var row_one := [36, 981, 89, 90, 104, 207, 279]
	var row_two := [283, 284, 285, 286, 287, 638]
	for i in range(row_one.size()):
		var pos := center + right * ((i - 3.0) * 3.5) + up * 1.8
		add_projectile_sprite(int(row_one[i]), 2.6 if int(row_one[i]) != 90 else 1.5, pos)
	for i in range(row_two.size()):
		var pos := center + right * ((i - 2.5) * 3.5) - up * 1.8
		add_projectile_sprite(int(row_two[i]), 2.6, pos)
	await physics_frame
	await physics_frame
	await shot("02_special_ammo_bullet_projectiles")

	# 03: live SpecialAmmoProjectile rendering: frozen bullets in flight, crystal shards,
	# and an Exploding Bullet detonation preview.
	clear_stage()
	var live_ids := [36, 981, 89, 104, 207, 242, 279, 283, 284, 285, 287, 638]
	var live_nodes: Array = []
	for i in range(live_ids.size()):
		var col := i % 4
		var row := int(i / 4)
		var target := center + right * ((col - 1.5) * 5.2) + up * ((1.2 - row) * 3.0) + fwd * 1.0
		var node = player.SpawnSpecialAmmoProjectileForShowcase(
			int(live_ids[i]), target, Vector3(35.0, 10.0, -20.0), 80)
		live_nodes.append(node)
	await physics_frame
	for i in range(live_nodes.size()):
		var node = live_nodes[i]
		if is_instance_valid(node):
			node.set_physics_process(false)
			var col := i % 4
			var row := int(i / 4)
			node.global_position = center + right * ((col - 1.5) * 5.2) + up * ((1.2 - row) * 3.0) + fwd * 1.0
	# Crystal shards from a shatter preview.
	for i in range(3):
		var shard_pos := center + right * (-6.5 + i * 0.8) - up * 1.2
		var shard = player.SpawnSpecialAmmoProjectileForShowcase(
			90, shard_pos, Vector3(30.0, 5.0, -20.0), 40)
		if is_instance_valid(shard):
			shard.set_physics_process(false)
			shard.global_position = shard_pos
	# Exploding bullet detonation preview above the bullet formation.
	# Warm up rendering first, then detonate immediately before the capture frames so
	# the 0.28s explosion visual is still alive in the screenshot.
	var blast_pos := center - fwd * 2.0 + up * 2.9
	var blast = player.SpawnSpecialAmmoProjectileForShowcase(
		286, blast_pos, Vector3.ZERO, 80)
	if not output.is_empty() and DisplayServer.get_name() != "headless":
		for _i in range(4):
			await process_frame
		if is_instance_valid(blast):
			blast.DetonateAt(blast_pos)
		await RenderingServer.frame_post_draw
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(output.path_join("03_special_ammo_live_effects.png"))
	else:
		await shot("03_special_ammo_live_effects", 0.0)
	print("Special ammo bullets showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
