extends SceneTree

# Rendered Vulkan showcase for RANGED-SPECIAL-AMMO-ARROWS:
# - 15 Arrow ammo item icons
# - 15 new special arrow projectile sprites + WoodenArrow baseline
# - live 3D SpecialArrowProjectile rendering with Hellfire Arrow explosion preview
# Run: bash scripts/capture-game.sh special_ammo_arrows_showcase tests/special_ammo_arrows_showcase.gd 1280x720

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
	var icon_size := Vector2(tex.get_width(), tex.get_height())
	var scale := minf(max_size / maxf(1.0, icon_size.x), max_size / maxf(1.0, icon_size.y))
	if tex.get_width() <= 2 or tex.get_height() <= 2:
		scale = max_size / 16.0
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
	showcase_root.name = "SpecialAmmoArrowsShowcaseRoot"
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

	# 01: 15 Arrow ammo item icons in a 5x3 grid.
	var ammo_ids := [40, 41, 47, 51, 265, 516, 545, 988, 1235,
		1334, 1341, 3003, 3103, 3568, 5348]
	for i in range(ammo_ids.size()):
		var col := i % 5
		var row := int(i / 5)
		var pos := center + right * ((col - 2.0) * 2.9) + up * ((1.0 - row) * 2.9)
		add_item_icon(int(ammo_ids[i]), 2.3, pos)
	await physics_frame
	await physics_frame
	await shot("01_special_ammo_arrow_icons")

	# 02: 15 new special arrow projectile sprites + HallowStar.
	clear_stage()
	var arrow_ids := [2, 4, 5, 41, 91, 92, 103, 172, 225, 278, 282, 474, 639, 640, 1006]
	for i in range(arrow_ids.size()):
		var col := i % 5
		var row := int(i / 5)
		var pos := center + right * ((col - 2.0) * 3.3) + up * ((0.9 - row) * 2.9)
		var id := int(arrow_ids[i])
		add_projectile_sprite(id, 1.5 if id == 92 else 2.5, pos)
	await physics_frame
	await physics_frame
	await shot("02_special_ammo_arrow_projectiles")

	# 03: live SpecialArrowProjectile rendering: frozen arrows in flight, a HallowStar,
	# Moonlord echo framing, and a Hellfire Arrow explosion preview.
	clear_stage()
	var live_ids := [1, 2, 4, 5, 41, 91, 103, 172, 225, 278, 282, 474, 639, 640, 1006, 92]
	var live_nodes: Array = []
	for i in range(live_ids.size()):
		var id := int(live_ids[i])
		var col := i % 4
		var row := int(i / 4)
		var target := center + right * ((col - 1.5) * 5.2) + up * ((1.4 - row) * 2.5) + fwd * 1.0
		var node = player.SpawnSpecialArrowProjectileForShowcase(
			id, target, Vector3(40.0, 10.0, -20.0), 40)
		if id == 640:
			node.EchoDelayUpdates = 0
		live_nodes.append(node)
	await physics_frame
	for i in range(live_nodes.size()):
		var node = live_nodes[i]
		if is_instance_valid(node):
			node.set_physics_process(false)
			var col := i % 4
			var row := int(i / 4)
			node.global_position = center + right * ((col - 1.5) * 5.2) + up * ((1.4 - row) * 2.5) + fwd * 1.0
	var blast_pos := center - fwd * 2.2 + up * 1.2
	var blast = player.SpawnSpecialArrowProjectileForShowcase(
		41, blast_pos, Vector3.ZERO, 50)
	if not output.is_empty() and DisplayServer.get_name() != "headless":
		for _i in range(4):
			await process_frame
		if is_instance_valid(blast):
			blast.DetonateAt(blast_pos)
		await RenderingServer.frame_post_draw
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(output.path_join("03_special_ammo_arrow_live_effects.png"))
	else:
		if is_instance_valid(blast):
			blast.DetonateAt(blast_pos)
		await shot("03_special_ammo_arrow_live_effects", 0.0)
	print("Special ammo arrows showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
