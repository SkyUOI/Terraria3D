extends SceneTree

# Rendered Vulkan showcase for WEAPON-FETID-PSYCHO-TRUE-SWORDS:
# 01: Fetid Baghnakhs Item_3013, Psycho Knife Item_3106, True Excalibur Item_674,
#     True Night's Edge Item_675 icons.
# 02: player with a frozen True Excalibur Projectile 983 spinning slash arc.
# 03: player with a frozen True Night's Edge Projectile 972 slash and Projectile 973 blade.
# Run: bash scripts/capture-game.sh psycho-fetid-true-swords tests/psycho_fetid_true_swords_showcase.gd 1280x720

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
	showcase_root.name = "PsychoFetidTrueSwordsShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for group_name in ["true_sword_slash", "true_nights_edge_blade"]:
		for node in get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame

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
	player.ResetTrueSwordWeaponsForTest()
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
	var icons := ["Item_3013", "Item_3106", "Item_674", "Item_675"]
	for i in range(icons.size()):
		add_image(icons[i], 1.45, stage + up * 0.85 + right * (-3.0 + i * 2.0))
	await physics_frame
	await physics_frame
	await shot("01_fetid_psycho_true_swords_icons")

	# 02: frozen True Excalibur Projectile 983 spin slash.
	clear_stage()
	player.SetThirdPersonView(true)
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(1.0, 0.78, 0.85)
	stage_light.light_energy = 3.5
	stage_light.omni_range = 12.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(0.8, 2.2, -2.6)
	player.ClearMainInventory()
	player.GiveItem("TrueExcalibur", 1)
	player.SelectItemById("TrueExcalibur")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await process_frame
	var slash = null
	for node in get_nodes_in_group("true_sword_slash"):
		if is_instance_valid(node):
			slash = node
			break
	if slash != null:
		slash.set_physics_process(false)
		slash.SetProgressForShowcase(0.35)
	await process_frame
	await process_frame
	print("Showcase TrueExcalibur slash=%s layers=%d" % [
		"TrueSwordSlashProjectile" if slash != null else "",
		int(slash.VisualLayerCount) if slash != null else 0])
	await shot("02_true_excalibur_spin_slash")
	await clear_combat()

	# 03: frozen True Night's Edge Projectile 972 slash + Projectile 973 blade.
	player.ClearMainInventory()
	player.GiveItem("TrueNightsEdge", 1)
	player.SelectItemById("TrueNightsEdge")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await process_frame
	var night_slash = null
	for node in get_nodes_in_group("true_sword_slash"):
		if is_instance_valid(node):
			night_slash = node
			break
	var blade = null
	for node in get_nodes_in_group("true_nights_edge_blade"):
		if is_instance_valid(node):
			blade = node
			break
	if night_slash != null:
		night_slash.set_physics_process(false)
		night_slash.SetProgressForShowcase(0.5)
	if blade != null:
		blade.set_physics_process(false)
		blade.AimDirection = (fwd * 0.3 + right * 0.95 + up * 0.02).normalized()
		blade.SetProgressForShowcase(0.5)
	await process_frame
	await process_frame
	print("Showcase TrueNightsEdge slash=%s blade=%s layers=%d/%d" % [
		"TrueSwordSlashProjectile" if night_slash != null else "",
		"TrueNightsEdgeBladeProjectile" if blade != null else "",
		int(night_slash.VisualLayerCount) if night_slash != null else 0,
		int(blade.VisualLayerCount) if blade != null else 0])
	await shot("03_true_nights_edge_slash_and_blade")

	print("Psycho/Fetid/True Swords showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
