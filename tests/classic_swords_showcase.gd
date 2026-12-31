extends SceneTree

# Rendered Vulkan showcase for WEAPON-NIGHTS-EDGE-EXCALIBUR-BROADSWORDS:
# 01: Night's Edge, Excalibur and classic broadsword icons.
# 02: Excalibur Projectile 982 gold crescent.
# 03: Night's Edge two Projectile 972 purple crescents (full spin + forward ramp).
# Run: bash scripts/capture-game.sh classic-swords tests/classic_swords_showcase.gd 1280x720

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
	showcase_root.name = "ClassicSwordsShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for node in get_nodes_in_group("true_sword_slash"):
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
	player.ResetClassicSwordWeaponsForTest()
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
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	clear_stage()

	# 01: icons (Night's Edge, Excalibur, then six classic broadswords).
	player.SetThirdPersonView(false)
	add_image("Item_273", 1.25, stage + up * 1.55 - right * 1.4)
	add_image("Item_368", 1.25, stage + up * 1.55 + right * 1.4)
	var generic := ["Item_4", "Item_24", "Item_672", "Item_3508", "Item_3514", "Item_3520"]
	for i in range(generic.size()):
		add_image(generic[i], 0.9, stage + up * 0.25 + right * (-2.6 + i * 1.04))
	await physics_frame
	await physics_frame
	await shot("01_classic_sword_icons")

	# 02: Excalibur 982 gold crescent.
	clear_stage()
	player.SetThirdPersonView(true)
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(1.0, 0.92, 0.6)
	stage_light.light_energy = 3.5
	stage_light.omni_range = 12.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(0.8, 2.2, -2.6)
	player.ClearMainInventory()
	player.GiveItem("Excalibur", 1)
	player.SelectItemById("Excalibur")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await process_frame
	var excalibur = null
	for node in get_nodes_in_group("true_sword_slash"):
		if is_instance_valid(node) and int(node.ProjectileId) == 982:
			excalibur = node
			break
	if excalibur != null:
		excalibur.set_physics_process(false)
		excalibur.SetProgressForShowcase(0.45)
	await process_frame
	await process_frame
	print("Showcase Excalibur slash=%s layers=%d" % [
		"TrueSwordSlashProjectile" if excalibur != null else "",
		int(excalibur.VisualLayerCount) if excalibur != null else 0])
	await shot("02_excalibur_gold_slash")
	await clear_combat()

	# 03: Night's Edge two 972 purple slashes.
	player.ClearMainInventory()
	player.GiveItem("NightsEdge", 1)
	player.SelectItemById("NightsEdge")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await process_frame
	var night_slashes: Array = []
	for node in get_nodes_in_group("true_sword_slash"):
		if is_instance_valid(node) and int(node.ProjectileId) == 972:
			node.set_physics_process(false)
			night_slashes.append(node)
	for s in night_slashes:
		if float(s.DurationSeconds) > 0.45:
			s.SetProgressForShowcase(0.7)
		else:
			s.SetProgressForShowcase(0.42)
	await process_frame
	await process_frame
	print("Showcase Night's Edge slashes=%d" % night_slashes.size())
	await shot("03_nights_edge_double_slash")

	print("Classic swords showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
