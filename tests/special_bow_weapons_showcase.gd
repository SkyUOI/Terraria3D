extends SceneTree

# Rendered Vulkan showcase for RANGED-GENERIC-BOWS-VANILLA-STATS:
# - special bow icons + standard bow icons
# - Projectile 485 (Hellwing), 495 (ShadowFlameArrow), 819 (BloodRainArrow) sprites
# - live SpecialArrowProjectile rendering frozen in flight
# Run: bash scripts/capture-game.sh special_bow_weapons_showcase tests/special_bow_weapons_showcase.gd 1280x720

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
	showcase_root.name = "SpecialBowWeaponsShowcaseRoot"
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

	# 01: five special bow icons + six representative standard bow icons.
	var special_bows := [3019, 3052, 3029, 1229, 4381]
	for i in range(special_bows.size()):
		add_item_icon(int(special_bows[i]), 2.6, center + right * ((i - 2.0) * 3.2) + up * 1.5)
	var standard_bows := [39, 44, 725, 661, 3480, 796]
	for i in range(standard_bows.size()):
		add_item_icon(int(standard_bows[i]), 2.2, center + right * ((i - 2.5) * 2.7) - up * 1.4)
	await physics_frame
	await physics_frame
	await shot("01_special_bow_icons")

	# 02: Projectile 485 Hellwing (5-frame sheet), 495 ShadowFlameArrow, 819 BloodRainArrow.
	clear_stage()
	add_projectile_sprite(485, 3.0, center + right * -4.0 + up * 0.4)
	add_projectile_sprite(495, 2.8, center + right * 0.0 + up * 0.4)
	add_projectile_sprite(819, 2.8, center + right * 3.6 + up * 0.4)
	await physics_frame
	await physics_frame
	await shot("02_special_bow_projectiles")

	# 03: live SpecialArrowProjectile grid: 485, 495, 819 plus special ammo arrows.
	clear_stage()
	var live_ids := [485, 495, 819, 1, 91, 225, 639, 1006]
	var live_nodes: Array = []
	for i in range(live_ids.size()):
		var col := i % 4
		var row := int(i / 4)
		var pos := center + right * ((col - 1.5) * 5.0) + up * ((0.9 - row) * 3.0) + fwd * 1.0
		var node = player.SpawnSpecialArrowProjectileForShowcase(
			int(live_ids[i]), pos, Vector3(45.0, -12.0, -20.0), 50)
		if is_instance_valid(node):
			node.set_physics_process(false)
			node.global_position = pos
		live_nodes.append(node)
	# A few frozen sky arrows to suggest Stormbow / BloodRainBow volleys.
	for i in range(4):
		var pos := center + right * (5.0 + i * 1.1) + up * (2.8 - i * 0.5) + fwd * 1.0
		var node = player.SpawnSpecialArrowProjectileForShowcase(
			819, pos, Vector3(-6.0, -38.0, -22.0), 40)
		if is_instance_valid(node):
			node.set_physics_process(false)
			node.global_position = pos
	await physics_frame
	await physics_frame
	for i in range(live_ids.size()):
		var node = live_nodes[i]
		if is_instance_valid(node):
			node.set_physics_process(false)
			var col := i % 4
			var row := int(i / 4)
			node.global_position = center + right * ((col - 1.5) * 5.0) + up * ((0.9 - row) * 3.0) + fwd * 1.0
	await shot("03_special_bow_live_projectiles")
	print("Special bow weapons showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
