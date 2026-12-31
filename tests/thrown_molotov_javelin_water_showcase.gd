extends SceneTree

# Rendered Vulkan showcase for WEAPON-THROWN-MOLOTOV-JAVELIN-HOLYWATER:
# 01: Molotov Cocktail Item_2590, Javelin Item_3094, Bone Javelin Item_3378,
#     Holy Water Item_422, Unholy Water Item_423, Blood Water Item_3477.
# 02: player with staged Projectiles 399/507/598/69/70/621 and Molotov fire flakes 400-402.
# Run: bash scripts/capture-game.sh thrown-molotov-javelin-water tests/thrown_molotov_javelin_water_showcase.gd 1280x720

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
	showcase_root.name = "ThrownFollowupShowcaseRoot"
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
	player.ResetThrownConsumablesForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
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

	# 01: six item icons.
	player.SetThirdPersonView(false)
	var items := ["Item_2590", "Item_3094", "Item_3378", "Item_422", "Item_423", "Item_3477"]
	for i in range(items.size()):
		add_image(str(items[i]), 0.68, center + right * (-2.35 + i * 0.94) + up * 0.05)
	await physics_frame
	await physics_frame
	await shot("01_molotov_javelin_bone_javelin_water_icons")

	# 02: player with staged projectiles 399/507/598/69/70/621 and fire flakes.
	clear_stage()
	player.SetThirdPersonView(true)
	player.ClearMainInventory()
	player.GiveItem("MolotovCocktail", 5)
	player.SelectHotbarSlot(0)
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(1.0, 0.86, 0.68)
	stage_light.light_energy = 4.0
	stage_light.omni_range = 9.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(1.4, 1.8, -2.4)
	for i in range(items.size()):
		add_image(str(items[i]), 0.34,
			stage + right * (-1.75 + i * 0.7) + up * 1.45 + fwd * 0.15)
	var projectile_items := [
		"MolotovCocktail", "Javelin", "BoneJavelin",
		"HolyWater", "UnholyWater", "BloodWater",
	]
	for i in range(projectile_items.size()):
		var item_id := str(projectile_items[i])
		var pos := stage + right * (-1.85 + i * 0.74) \
			+ up * (0.35 + sin(float(i) * 1.2) * 0.42) + fwd * 0.3
		var projectile = player.ThrowThrownConsumableForTest(item_id, pos, right, 20, 0)
		if projectile != null:
			projectile.set_physics_process(false)
			projectile.global_position = pos
	# Stage Molotov fire flakes 400-402 from a burst at the right side.
	var burst_origin := stage + right * 1.5 + up * 0.25 + fwd * 0.45
	var burst_source = player.ThrowThrownConsumableForTest(
		"MolotovCocktail", burst_origin, right, 23, 0)
	if burst_source != null:
		burst_source.FinishProjectile()
	var fire_flakes: Array = []
	for node in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and str(node.SourceItemId) == "MolotovFire":
			fire_flakes.append(node)
	for i in range(fire_flakes.size()):
		var flake = fire_flakes[i]
		flake.set_physics_process(false)
		flake.global_position = burst_origin + right * ((i - 2.5) * 0.24) \
			+ up * (0.15 + absf(i - 2.5) * -0.08) + fwd * 0.1
	await process_frame
	await process_frame
	print("Thrown follow-up staged=%d FireFlakes=%d" % [
		int(get_nodes_in_group("magic_projectile").size()), fire_flakes.size()])
	await shot("02_molotov_javelins_water_flasks_and_fire")

	print("Thrown follow-up showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
