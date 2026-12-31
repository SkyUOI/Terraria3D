extends SceneTree

# Rendered Vulkan showcase for RANGED-VORTEX-BEATER:
# - Vortex Beater icon + Bullet ammo icons
# - Held Projectile 615, Projectile 616 homing shots and special bullet projectiles in 3D
# Run: bash scripts/capture-game.sh vortex_beater_showcase tests/vortex_beater_showcase.gd 1280x720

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

func clear_stage() -> void:
	if showcase_root != null and is_instance_valid(showcase_root):
		showcase_root.queue_free()
	showcase_root = Node3D.new()
	showcase_root.name = "VortexBeaterShowcaseRoot"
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

	# 01: Vortex Beater icon plus six special bullet ammo icons.
	add_item_icon(3475, 3.2, center + right * -4.0 + up * 0.8)
	var ammo_ids := [515, 546, 283, 285, 3567, 1334]
	for i in range(ammo_ids.size()):
		add_item_icon(int(ammo_ids[i]), 1.9, center + right * (0.0 + i * 2.6) + up * 0.8)
	await physics_frame
	await physics_frame
	await shot("01_vortex_beater_icons")

	# 02: live 3D rendering: held Projectile 615, Projectile 616 homing bursts and
	# main special bullet shots frozen in flight.
	clear_stage()
	var held = player.SpawnVortexBeaterHeldForShowcase(center + right * -4.8 + up * 0.6)
	if is_instance_valid(held):
		held.global_position = center + right * -4.8 + up * 0.6
	var live_bullet_ids := [14, 89, 103, 283, 285, 638]
	var bullet_nodes: Array = []
	for i in range(live_bullet_ids.size()):
		var col := i % 3
		var row := int(i / 3)
		var pos := center + right * (-1.2 + col * 1.8) + up * (1.4 - row * 2.4) + fwd * 0.6
		var node = player.SpawnSpecialAmmoProjectileForShowcase(
			int(live_bullet_ids[i]), pos, Vector3(40.0, 10.0, -20.0), 65)
		if is_instance_valid(node):
			node.set_physics_process(false)
			node.global_position = pos
		bullet_nodes.append(node)
	var shot616_nodes: Array = []
	for i in range(3):
		var pos := center + right * (4.0 + i * 1.7) + up * (1.5 - i * 1.5) + fwd * 0.6
		var node = player.SpawnVortexBeaterShot616ForShowcase(
			pos, Vector3(45.0, 5.0, -20.0), 78)
		if is_instance_valid(node):
			node.global_position = pos
		shot616_nodes.append(node)
	await physics_frame
	await physics_frame
	if is_instance_valid(held):
		held.global_position = center + right * -4.8 + up * 0.6
	for i in range(bullet_nodes.size()):
		var node = bullet_nodes[i]
		if is_instance_valid(node):
			node.set_physics_process(false)
			var col := i % 3
			var row := int(i / 3)
			node.global_position = center + right * (-1.2 + col * 1.8) + up * (1.4 - row * 2.4) + fwd * 0.6
	for i in range(shot616_nodes.size()):
		var node = shot616_nodes[i]
		if is_instance_valid(node):
			node.set_physics_process(false)
			node.global_position = center + right * (4.0 + i * 1.7) + up * (1.5 - i * 1.5) + fwd * 0.6
	await shot("02_vortex_beater_live_projectiles")
	print("Vortex Beater showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
