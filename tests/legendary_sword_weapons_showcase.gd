extends SceneTree

# Rendered Vulkan showcase for WEAPON-LEGENDARY-BEAM-SWORDS:
# 01: Starfury Item_65, Terra Blade Item_757, Meowmere Item_3063, Star Wrath Item_3065.
# 02: Starfury Projectile 9 + three Star Wrath Projectile 503 falling stars.
# 03: Terra Blade Projectile 984 spin slash + Projectile 985 Terra Beam.
# 04: Meowmere Projectile 502 cat with rainbow trail (Projectile 250).
# Run: bash scripts/capture-game.sh legendary-beam-swords tests/legendary_sword_weapons_showcase.gd 1280x720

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
	showcase_root.name = "LegendaryBeamSwordsShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for group_name in ["falling_star", "meowmere_projectile", "terra_blade_beam", "true_sword_slash"]:
		for node in get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame

func stage_item(item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectItemById(item_id)
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()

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
	player.ResetLegendarySwordWeaponsForTest()
	player.ResetUseCooldownForTest()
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
	cam.fov = 45.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 2.2, -12.5)
	cam.look_at(stage + Vector3(0.0, 0.9, 0.0), Vector3.UP)
	await process_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	clear_stage()

	# 01: four item icons.
	player.SetThirdPersonView(false)
	var icons := ["Item_65", "Item_757", "Item_3063", "Item_3065"]
	for i in range(icons.size()):
		add_image(icons[i], 1.45, stage + up * 0.85 + right * (-3.0 + i * 2.0))
	await physics_frame
	await physics_frame
	await shot("01_legendary_sword_icons")

	# 02: Starfury Projectile 9 + three Star Wrath Projectile 503 stars.
	clear_stage()
	player.SetThirdPersonView(true)
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(1.0, 0.82, 0.95)
	stage_light.light_energy = 3.2
	stage_light.omni_range = 12.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(0.8, 2.0, -2.6)
	stage_item("Starfury")
	await process_frame
	var starfury_star = null
	for node in get_nodes_in_group("falling_star"):
		if is_instance_valid(node) and int(node.ProjectileId) == 9:
			starfury_star = node
			break
	if starfury_star != null:
		starfury_star.set_physics_process(false)
		starfury_star.SetShowcaseState(
			stage - right * 2.2 + up * 1.45, 0.72, 1.0)
	stage_item("StarWrath")
	await process_frame
	var star_wrath_stars: Array = []
	for node in get_nodes_in_group("falling_star"):
		if is_instance_valid(node) and int(node.ProjectileId) == 503:
			node.set_physics_process(false)
			star_wrath_stars.append(node)
	star_wrath_stars.sort_custom(func(a, b): return a.global_position.y > b.global_position.y)
	for i in range(star_wrath_stars.size()):
		var star = star_wrath_stars[i]
		star.VelocityPxPerTick = (fwd * 0.25 + Vector3.DOWN * 0.95).normalized() * 8.0
		star.SetShowcaseState(
			stage + right * (-0.2 + i * 0.95) + up * (1.65 - i * 0.16) + fwd * 0.25,
			0.0, 1.0)
	await process_frame
	await process_frame
	print("Showcase Starfury/StarWrath stars=%d/%d" % [
		1 if starfury_star != null else 0, star_wrath_stars.size()])
	await shot("02_starfury_and_star_wrath_falling_stars")
	await clear_combat()

	# 03: Terra Blade Projectile 984 slash + Projectile 985 Terra Beam.
	stage_item("TerraBlade")
	await process_frame
	var terra_slash = null
	for node in get_nodes_in_group("true_sword_slash"):
		if is_instance_valid(node) and int(node.ProjectileId) == 984:
			terra_slash = node
			break
	var terra_beam = null
	for node in get_nodes_in_group("terra_blade_beam"):
		if is_instance_valid(node):
			terra_beam = node
			break
	if terra_slash != null:
		terra_slash.set_physics_process(false)
		terra_slash.SetProgressForShowcase(0.42)
	if terra_beam != null:
		terra_beam.set_physics_process(false)
		terra_beam.SetShowcaseState(
			stage + right * 1.65 + up * 0.95 + fwd * 0.1,
			(fwd * 0.25 + right * 0.9 + up * 0.05).normalized(), 10.0, 0.95)
	await process_frame
	await process_frame
	print("Showcase TerraBlade slash=%s beam=%s layers=%d/%d" % [
		"TrueSwordSlashProjectile" if terra_slash != null else "",
		"TerraBladeBeamProjectile" if terra_beam != null else "",
		int(terra_slash.VisualLayerCount) if terra_slash != null else 0,
		int(terra_beam.VisualLayerCount) if terra_beam != null else 0])
	await shot("03_terra_blade_slash_and_beam")
	await clear_combat()

	# 04: Meowmere Projectile 502 cat with rainbow trail.
	stage_item("Meowmere")
	await process_frame
	var cat = null
	for node in get_nodes_in_group("meowmere_projectile"):
		if is_instance_valid(node):
			cat = node
			break
	if cat != null:
		cat.set_physics_process(false)
		cat.SetShowcaseStart(
			stage - right * 3.4 + up * 0.85 + fwd * 0.15,
			right * 11.5 + up * 2.4)
		cat.StepTicksForTest(13)
	await process_frame
	await process_frame
	print("Showcase Meowmere cat=%s trail=%d" % [
		"MeowmereProjectile" if cat != null else "",
		int(cat.TrailPointCount) if cat != null else 0])
	await shot("04_meowmere_cat_rainbow_trail")

	print("Legendary beam swords showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
