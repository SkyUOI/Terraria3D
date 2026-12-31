extends SceneTree

# Rendered Vulkan showcase for WEAPON-SOLAR-ERUPTION-DAYBREAK:
# 01: Solar Eruption Item_3473 and Daybreak Item_3543 icons.
# 02: player with a frozen Solar Eruption Projectile 611 sweep and Daybreak Projectile 636.
# Run: bash scripts/capture-game.sh solar-daybreak tests/solar_daybreak_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var showcase_root: Node3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var size := DisplayServer.window_get_size()
	root.get_texture().get_image().save_png(
		output.path_join("%s_%dx%d.png" % [file_name, size.x, size.y]))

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

func add_image(image_name: String, max_size: float, pos: Vector3) -> void:
	var path := "res://resources/images/%s.png" % image_name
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
	showcase_root.name = "SolarDaybreakShowcaseRoot"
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
	player.Godmode = false
	player.set_physics_process(false)
	player.set_process(false)
	player.ClearAllBuffsForTest()
	player.SetThirdPersonView(true)
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.ResetSolarDaybreakForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	var stage: Vector3 = player.global_position + Vector3(0.0, 42.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	await process_frame
	var cam := Camera3D.new()
	cam.fov = 40.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 1.35, -6.2)
	cam.look_at(stage + Vector3(0.0, 0.75, 0.0), Vector3.UP)
	await process_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var center := cam.global_position + fwd * 8.0
	clear_stage()

	# 01: two item icons.
	player.SetThirdPersonView(false)
	for i in range(2):
		add_image(["Item_3473", "Item_3543"][i], 1.0, center + right * (-1.15 + i * 2.3) + up * 0.05)
	await physics_frame
	await physics_frame
	await shot("01_solar_eruption_and_daybreak_icons")

	# 02: frozen Solar Eruption beam + Daybreak spear.
	clear_stage()
	player.SetThirdPersonView(true)
	player.ClearMainInventory()
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(1.0, 0.72, 0.38)
	stage_light.light_energy = 4.5
	stage_light.omni_range = 11.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(1.0, 2.0, -2.4)

	player.GiveItem("DayBreak", 1)
	player.SelectItemById("DayBreak")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await process_frame
	var spear = null
	for node in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and str(node.SourceItemId) == "DayBreak":
			spear = node
			break
	if spear != null:
		spear.set_physics_process(false)
		spear.global_position = stage + right * -1.7 + up * 1.25 + fwd * 0.35

	player.ClearMainInventory()
	player.GiveItem("SolarEruption", 1)
	player.SelectItemById("SolarEruption")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await process_frame
	var sweep = null
	for node in get_nodes_in_group("solar_eruption"):
		if is_instance_valid(node):
			sweep = node
			break
	if sweep != null:
		sweep.set_physics_process(false)
		sweep.BeamLength = 4.1
		var angle := atan2(right.x, right.z) - 0.32
		sweep.SetSweepAngleForShowcase(angle)
	await process_frame
	await process_frame
	print("Solar/Daybreak staged Sweep=%s BeamLength=%.2f Spear=%s" % [
		"SolarEruptionProjectile" if sweep != null else "",
		float(sweep.BeamLength) if sweep != null else 0.0,
		str(spear.SpriteName) if spear != null else ""])
	await shot("02_solar_eruption_sweep_and_daybreak_spear")

	print("Solar/Daybreak showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
