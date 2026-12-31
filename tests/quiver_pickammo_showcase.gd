extends SceneTree

# Rendered Vulkan showcase for RANGED-ACCESSORY-QUIVER-PICKAMMO-LEGACY-ECHOES:
# - MagicQuiver/StalkersQuiver/MoltenQuiver/PhoenixQuiver/SharpBarb icons + arrow ammo icons
# - Live Wooden/Flaming/Venom arrows + 631 echo + PulseBolt / Stake sprites
# - Legacy Eventide/Aerial-Bane style echo cascade toward a Target Dummy
# Run: bash scripts/capture-game.sh quiver_pickammo_showcase tests/quiver_pickammo_showcase.gd 1280x720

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
	showcase_root.name = "QuiverPickAmmoShowcaseRoot"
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

	# 01: quiver accessories + SharpBarb + arrow ammo icons.
	var quivers := [1321, 4002, 4006, 6181]
	for i in range(quivers.size()):
		add_item_icon(int(quivers[i]), 2.8, center + right * (-4.8 + i * 2.8) + up * 1.6)
	add_item_icon(6160, 2.2, center + right * 6.4 + up * 1.6)
	var ammo := [40, 41, 47, 51, 282]
	for i in range(ammo.size()):
		add_item_icon(int(ammo[i]), 1.9, center + right * (-4.8 + i * 2.3) - up * 1.6)
	await physics_frame
	await physics_frame
	await shot("01_quiver_accessories_and_ammo")

	# 02: live special arrow projectiles + 631 echo + sprites of PulseBolt/Stake/710.
	clear_stage()
	var live_arrows: Array = []
	var arrow_ids := [1, 2, 282, 639]
	for i in range(arrow_ids.size()):
		var pos := center + right * (-5.0 + i * 2.6) + up * 0.8 + fwd * 0.6
		var node = player.SpawnSpecialArrowProjectileForShowcase(
			int(arrow_ids[i]), pos, Vector3(28.0, -6.0, -26.0), 45)
		if is_instance_valid(node):
			node.set_physics_process(false)
			node.global_position = pos
		live_arrows.append(node)
	var echoes: Array = []
	for i in range(3):
		var pos := center + right * (4.8 + i * 1.0) + up * (1.3 - i * 1.25) + fwd * 0.8
		var node = player.SpawnPhantasmEchoForShowcase(pos, Vector3(-18.0, -4.0, -24.0), 0)
		if is_instance_valid(node):
			node.set_physics_process(false)
			node.global_position = pos
			node.ConfigureForShowcase(Vector3(-18.0, -4.0, -24.0), 0)
		echoes.append(node)
	await physics_frame
	await physics_frame
	for i in range(live_arrows.size()):
		var node = live_arrows[i]
		if is_instance_valid(node):
			node.set_physics_process(false)
			node.global_position = center + right * (-5.0 + i * 2.6) + up * 0.8 + fwd * 0.6
	for i in range(echoes.size()):
		var node = echoes[i]
		if is_instance_valid(node):
			node.set_physics_process(false)
			node.global_position = center + right * (4.8 + i * 1.0) + up * (1.3 - i * 1.25) + fwd * 0.8
			node.ConfigureForShowcase(Vector3(-18.0, -4.0, -24.0), 0)
	add_projectile_sprite(357, 1.9, center + right * -5.4 - up * 2.7)
	add_projectile_sprite(323, 1.9, center + right * -2.8 - up * 2.7)
	add_projectile_sprite(710, 1.9, center + right * -0.2 - up * 2.7)
	await physics_frame
	await physics_frame
	await shot("02_quiver_projectile_lineup")
	for node in live_arrows:
		if is_instance_valid(node):
			node.queue_free()
	for node in echoes:
		if is_instance_valid(node):
			node.queue_free()
	await process_frame

	# 03: legacy Eventide/Aerial Bane style echo cascade around a Target Dummy.
	clear_stage()
	var target_center := center + right * 4.6 + up * 0.2
	add_item_icon(3202, 2.8, target_center)
	var target_light := OmniLight3D.new()
	target_light.light_color = Color(0.35, 0.95, 0.72)
	target_light.light_energy = 2.0
	target_light.omni_range = 5.0
	target_light.shadow_enabled = false
	showcase_root.add_child(target_light)
	target_light.global_position = target_center
	var starts := [
		Vector3(-7.2, 2.8, 0.9), Vector3(-5.6, 0.3, 0.2), Vector3(-3.8, 4.0, 0.8),
		Vector3(0.0, -3.0, 0.5), Vector3(0.8, -0.4, 1.2), Vector3(1.2, 0.4, -0.5),
	]
	var cascade: Array = []
	for i in range(starts.size()):
		var start: Vector3 = center + starts[i]
		var dir: Vector3 = (target_center - start).normalized()
		var node = player.SpawnPhantasmEchoForShowcase(start, dir, 0 if i % 3 != 2 else 90)
		cascade.append(node)
	add_item_icon(1321, 2.0, center + right * -8.6 + up * 2.4)
	add_item_icon(4002, 2.0, center + right * -8.6 + up * -2.2)
	await physics_frame
	await physics_frame
	for i in range(cascade.size()):
		var node = cascade[i]
		if is_instance_valid(node):
			var start: Vector3 = center + starts[i]
			var dir: Vector3 = (target_center - start).normalized()
			node.set_physics_process(false)
			node.global_position = start
			node.ConfigureForShowcase(dir, 0 if i % 3 != 2 else 90)
	await shot("03_quiver_legacy_echo_cascade")
	print("Quiver PickAmmo showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
