extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-HARPYCHARM-MAGIC710-ARROWS:
# - HarpyCharm / SeraphNecklace / PhoenixQuiver icons + DD2BetsyBow / arrow ammo icons
# - Live Aerial Bane MagicProjectile 710 arrows homing around a Target Dummy
# Run: bash scripts/capture-game.sh harpy_charm_magic710_showcase tests/harpy_charm_magic710_showcase.gd 1280x720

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
	showcase_root.name = "HarpyCharmMagic710ShowcaseRoot"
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

	# 01: HarpyCharm / SeraphNecklace / PhoenixQuiver + DD2BetsyBow + arrows.
	add_item_icon(6166, 2.8, center + right * -5.4 + up * 1.4)
	add_item_icon(6180, 2.8, center + right * -1.8 + up * 1.4)
	add_item_icon(6181, 2.8, center + right * 1.8 + up * 1.4)
	add_item_icon(3859, 3.0, center + right * 5.6 + up * 1.4)
	add_item_icon(40, 1.9, center + right * -3.4 - up * 1.7)
	add_item_icon(41, 1.9, center + right * -0.8 - up * 1.7)
	add_item_icon(51, 1.9, center + right * 1.8 - up * 1.7)
	await physics_frame
	await physics_frame
	await shot("01_harpy_charm_magic710_icons")

	# 02: live MagicProjectile 710 arrows converging on a Target Dummy.
	clear_stage()
	var target_center := center + right * 4.4 + up * 0.2
	add_item_icon(3202, 2.8, target_center)
	var light := OmniLight3D.new()
	light.light_color = Color(1.0, 0.82, 0.55)
	light.light_energy = 2.2
	light.omni_range = 6.0
	light.shadow_enabled = false
	showcase_root.add_child(light)
	light.global_position = target_center
	var starts := [
		Vector3(-7.0, 3.0, 0.9), Vector3(-5.0, 0.4, 0.2), Vector3(-3.0, 4.0, 0.8),
		Vector3(-0.4, -3.0, 0.5), Vector3(0.6, -0.4, 1.2), Vector3(1.0, 0.6, -0.5),
	]
	var node_refs: Array = []
	for i in range(starts.size()):
		var start: Vector3 = center + starts[i]
		var dir: Vector3 = (target_center - start).normalized()
		var arrow = player.SpawnHarpyCharmArrow710ForTest(start, dir * 28.0, 3)
		if is_instance_valid(arrow):
			arrow.set_physics_process(false)
			arrow.global_position = start
			if i < 3:
				var item_id := 6166 if i == 0 else (6180 if i == 1 else 6181)
				arrow.ConfigureHarpyCharmForShowcase(item_id, dir * 28.0)
		node_refs.append(arrow)
	add_item_icon(6166, 2.0, center + right * -9.0 + up * 2.4)
	add_item_icon(6180, 2.0, center + right * -9.0 + up * 0.0)
	add_item_icon(6181, 2.0, center + right * -9.0 + up * -2.4)
	await physics_frame
	await physics_frame
	for i in range(node_refs.size()):
		var arrow = node_refs[i]
		if is_instance_valid(arrow):
			var start: Vector3 = center + starts[i]
			var dir: Vector3 = (target_center - start).normalized()
			arrow.set_physics_process(false)
			arrow.global_position = start
			if i < 3:
				var item_id := 6166 if i == 0 else (6180 if i == 1 else 6181)
				arrow.ConfigureHarpyCharmForShowcase(item_id, dir * 28.0)
	await shot("02_harpy_charm_magic710_homing_cascade")
	print("Harpy Charm MagicProjectile 710 showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
