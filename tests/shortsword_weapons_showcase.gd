extends SceneTree

# Rendered Vulkan showcase for WEAPON-SHORTSWORD-STAB-BATCH:
# 01: eight metal shortsword item icons.
# 02: Copper Shortsword Projectile 938 frozen mid-thrust.
# 03: Platinum Shortsword Projectile 945 frozen mid-thrust.
# Run: bash scripts/capture-game.sh shortsword-weapons tests/shortsword_weapons_showcase.gd 1280x720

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
	showcase_root.name = "ShortswordShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for node in get_nodes_in_group("shortsword_stab"):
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
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.ResetShortswordWeaponsForTest()
	player.ResetUseCooldownForTest()
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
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
	# Front-facing camera for the icon sheet.
	cam.global_position = stage + Vector3(0.0, 1.4, -8.5)
	cam.look_at(stage + Vector3(0.0, 0.9, 0.0), Vector3.UP)
	await process_frame
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	clear_stage()

	# 01: eight icons in two rows.
	player.SetThirdPersonView(false)
	var items := ["Item_3507", "Item_6", "Item_3501", "Item_3495",
		"Item_3513", "Item_3489", "Item_3519", "Item_3483"]
	for i in range(items.size()):
		var col := i % 4
		var row := int(i / 4)
		var pos := stage + up * (1.25 - row * 1.0) + right * (-2.4 + col * 1.6)
		add_image(items[i], 1.0, pos)
	await physics_frame
	await physics_frame
	await shot("01_metal_shortsword_icons")

	# Side-view camera so the horizontal stab thrust is readable.
	cam.global_position = stage + Vector3(4.8, 1.5, 0.0)
	cam.look_at(stage + Vector3(0.0, 0.9, -0.5), Vector3.UP)
	await process_frame
	right = cam.global_basis.x.normalized()
	up = cam.global_basis.y.normalized()
	clear_stage()
	player.SetThirdPersonView(true)
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(1.0, 0.88, 0.72)
	stage_light.light_energy = 3.5
	stage_light.omni_range = 12.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(1.6, 2.0, -1.2)

	# 02: Copper Shortsword stab Projectile 938 frozen on tick 4 (update 8).
	player.ClearMainInventory()
	player.GiveItem("CopperShortsword", 1)
	player.SelectItemById("CopperShortsword")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var copper = null
	for node in get_nodes_in_group("shortsword_stab"):
		if is_instance_valid(node) and int(node.ProjectileId) == 938:
			copper = node
			break
	if copper != null:
		copper.set_physics_process(false)
		copper.StepTicksForTest(4)
	await process_frame
	await process_frame
	print("Showcase Copper stab=%s updates=%d opacity=%.3f" % [
		"ShortswordStabProjectile" if copper != null else "",
		int(copper.ElapsedUpdates) if copper != null else -1,
		float(copper.CurrentOpacity) if copper != null else -1.0])
	await shot("02_copper_shortsword_stab")
	await clear_combat()

	# 03: Platinum Shortsword stab Projectile 945 frozen on tick 3 (update 6).
	player.ClearMainInventory()
	player.GiveItem("PlatinumShortsword", 1)
	player.SelectItemById("PlatinumShortsword")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var platinum = null
	for node in get_nodes_in_group("shortsword_stab"):
		if is_instance_valid(node) and int(node.ProjectileId) == 945:
			platinum = node
			break
	if platinum != null:
		platinum.set_physics_process(false)
		platinum.StepTicksForTest(3)
	await process_frame
	await process_frame
	print("Showcase Platinum stab=%s updates=%d opacity=%.3f" % [
		"ShortswordStabProjectile" if platinum != null else "",
		int(platinum.ElapsedUpdates) if platinum != null else -1,
		float(platinum.CurrentOpacity) if platinum != null else -1.0])
	await shot("03_platinum_shortsword_stab")

	print("Shortsword showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
