extends SceneTree

# Rendered Vulkan showcase for RANGED-PHANTASM-CHANNEL-BOW:
# - Phantasm icon (3540) + all 15 arrow ammo icons + Projectile 630/631 sprites
# - Live held Projectile 630 + 4-arrow volley + three 631 echo arrows frozen mid-flight
# - Echo cascade staging with 631 arrows fanning toward a target
# Run: bash scripts/capture-game.sh phantasm_bow_showcase tests/phantasm_bow_showcase.gd 1280x720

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
	showcase_root.name = "PhantasmShowcaseRoot"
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

	# 01: Phantasm icon, all 15 Arrow ammo item icons, and both projectile sprites.
	add_item_icon(3540, 3.4, center + right * -7.2 + up * 0.4)
	var arrow_items := [40, 41, 47, 51, 265, 516, 545, 988, 1235, 1334, 1341, 3003, 3103, 3568, 5348]
	for i in range(arrow_items.size()):
		var col := i % 5
		var row := int(i / 5)
		add_item_icon(int(arrow_items[i]), 1.5,
			center + right * (-2.6 + col * 1.65) + up * (2.5 - row * 1.75))
	add_projectile_sprite(630, 2.6, center + right * 4.4 + up * -3.0)
	add_projectile_sprite(631, 2.4, center + right * 6.2 + up * -3.0)
	await physics_frame
	await physics_frame
	await shot("01_phantasm_icons")

	# 02: Held Projectile 630 + a four-arrow VenomArrow volley + three 631 echoes.
	clear_stage()
	var held = player.SpawnPhantasmHeldForShowcase(center + right * -5.2 + up * 0.2)
	if is_instance_valid(held):
		held.global_position = center + right * -5.2 + up * 0.2
	var volley: Array = []
	for i in range(4):
		var pos := center + right * (-2.4 + i * 1.15) + up * (1.2 - i * 0.55) + fwd * 0.6
		var node = player.SpawnSpecialArrowProjectileForShowcase(
			282, pos, Vector3(28.0, -7.0, -30.0), 69)
		volley.append(node)
	var echoes: Array = []
	for i in range(3):
		var pos := center + right * (3.2 + i * 1.15) + up * (1.5 - i * 0.75) + fwd * 0.8
		var node = player.SpawnPhantasmEchoForShowcase(
			pos, Vector3(-22.0, -5.0, -26.0), 0)
		echoes.append(node)
	await physics_frame
	await physics_frame
	for i in range(volley.size()):
		var node = volley[i]
		if is_instance_valid(node):
			node.set_physics_process(false)
			node.global_position = center + right * (-2.4 + i * 1.15) + up * (1.2 - i * 0.55) + fwd * 0.6
	for i in range(echoes.size()):
		var node = echoes[i]
		if is_instance_valid(node):
			node.set_physics_process(false)
			node.global_position = center + right * (3.2 + i * 1.15) + up * (1.5 - i * 0.75) + fwd * 0.8
			node.ConfigureForShowcase(Vector3(-22.0, -5.0, -26.0), 0)
	await shot("02_phantasm_channel_and_volley")

	# 03: Echo cascade close-up: six 631 arrows converging on a Target Dummy.
	clear_stage()
	var target_center := center + right * 4.2 + up * 0.2
	add_item_icon(3202, 2.8, target_center)
	var target_light := OmniLight3D.new()
	target_light.light_color = Color(0.35, 0.95, 0.72)
	target_light.light_energy = 2.2
	target_light.omni_range = 5.0
	target_light.shadow_enabled = false
	showcase_root.add_child(target_light)
	target_light.global_position = target_center
	var echo_centers := [
		Vector3(-7.0, 3.0, 1.2), Vector3(-5.0, 0.4, 0.2), Vector3(-3.2, 4.2, 0.9),
		Vector3(0.3, -3.0, 0.6), Vector3(0.5, -0.6, 1.4), Vector3(1.4, -0.2, -0.5),
	]
	var plumes: Array = []
	for i in range(echo_centers.size()):
		var start: Vector3 = center + echo_centers[i]
		var dir: Vector3 = (target_center - start).normalized()
		var alpha := 0 if i % 3 != 2 else 90
		var node = player.SpawnPhantasmEchoForShowcase(start, dir, alpha)
		plumes.append(node)
	var held_big = player.SpawnPhantasmHeldForShowcase(center + right * -9.0 + up * 0.3)
	if is_instance_valid(held_big):
		held_big.global_position = center + right * -9.0 + up * 0.3
	await physics_frame
	await physics_frame
	for i in range(plumes.size()):
		var node = plumes[i]
		if is_instance_valid(node):
			var start: Vector3 = center + echo_centers[i]
			var dir: Vector3 = (target_center - start).normalized()
			var alpha := 0 if i % 3 != 2 else 90
			node.set_physics_process(false)
			node.global_position = start
			node.ConfigureForShowcase(dir, alpha)
	await shot("03_phantasm_echo_cascade")
	print("Phantasm bow showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
