extends SceneTree

# Rendered Vulkan showcase for ITEM-BOOK-OF-SKULLS-STAFF-OF-EARTH-BONE-GLOVE:
# 01: Book of Skulls, Staff of Earth and Bone Glove item icons.
# 02: Book of Skulls Projectile 837 three-frame animation (26x30 x 3).
# 03: Staff of Earth boulder Projectile 261.
# 04: Bone Glove crossbone Projectile 532.
# Run: bash scripts/capture-game.sh book-skulls-earth-boneglove tests/book_skulls_earth_boneglove_showcase.gd 1280x720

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
	showcase_root.name = "BookEarthBoneGloveShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for group_name in [
		"book_of_skulls_projectile", "staff_of_earth_boulder",
		"bone_glove_crossbone", "magic_projectile", "vanilla_dust",
	]:
		for node in get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame

func add_stage_light(stage: Vector3, color: Color, energy: float) -> void:
	var light := OmniLight3D.new()
	light.light_color = color
	light.light_energy = energy
	light.omni_range = 12.0
	light.shadow_enabled = false
	showcase_root.add_child(light)
	light.global_position = stage + Vector3(1.2, 2.2, -2.0)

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
	player.ResetBoneGloveForTest()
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
	cam.global_position = stage + Vector3(0.0, 1.4, -8.5)
	cam.look_at(stage + Vector3(0.0, 0.9, 0.0), Vector3.UP)
	await process_frame
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	clear_stage()
	player.visible = false

	# 01: three item icons.
	add_image("Item_1313", 1.3, stage + up * 1.0 - right * 2.1)
	add_image("Item_1296", 1.3, stage + up * 1.0)
	add_image("Item_3245", 1.3, stage + up * 1.0 + right * 2.1)
	await physics_frame
	await physics_frame
	await shot("01_book_skulls_staff_earth_boneglove_icons")

	# Closer camera for projectile displays.
	cam.global_position = stage + Vector3(0.0, 1.35, -6.5)
	cam.look_at(stage + Vector3(0.0, 0.9, 0.0), Vector3.UP)
	await process_frame
	right = cam.global_basis.x.normalized()
	up = cam.global_basis.y.normalized()

	# 02: Book of Skulls Projectile 837 frames 0, 1, 2.
	clear_stage()
	add_stage_light(stage, Color(0.72, 0.62, 1.0), 3.2)
	var BookScript = load("res://src/items/BookOfSkullsProjectile.cs")
	for frame in range(3):
		var skull = BookScript.new()
		skull.OwnerPlayer = player
		skull.InitialDirection = Vector3.RIGHT
		skull.Damage = 29
		skull.CritChance = 0
		world.add_child(skull)
		skull.set_physics_process(false)
		skull.StepTicksForTest(frame)
		skull.global_position = stage + up * 0.9 + right * (-1.8 + frame * 1.8)
		skull.set_physics_process(false)
		print("Showcase Book of Skulls frame=%d opacity=%.3f" % [
			int(skull.CurrentFrame), float(skull.CurrentOpacity)])
	await process_frame
	await process_frame
	await shot("02_book_of_skulls_projectile_837")
	await clear_combat()

	# 03: Staff of Earth Projectile 261.
	clear_stage()
	add_stage_light(stage, Color(0.95, 0.82, 0.58), 3.5)
	var BoulderScript = load("res://src/items/StaffOfEarthBoulderProjectile.cs")
	var boulder = BoulderScript.new()
	boulder.OwnerPlayer = player
	boulder.InitialDirection = Vector3.RIGHT
	boulder.InitialSpeedPxPerUpdate = 12.0
	boulder.Damage = 125
	boulder.CritChance = 0
	world.add_child(boulder)
	boulder.set_physics_process(false)
	boulder.global_position = stage + up * 0.9
	print("Showcase Staff of Earth projectile=%d speed=%.2f" % [
		int(boulder.ProjectileId), float(boulder.CurrentSpeedPxPerUpdate)])
	await process_frame
	await process_frame
	await shot("03_staff_of_earth_projectile_261")
	await clear_combat()

	# 04: Bone Glove Projectile 532.
	clear_stage()
	add_stage_light(stage, Color(0.96, 0.94, 0.86), 3.4)
	var CrossboneScript = load("res://src/items/BoneGloveCrossboneProjectile.cs")
	var crossbone = CrossboneScript.new()
	crossbone.OwnerPlayer = player
	crossbone.InitialDirection = Vector3.RIGHT
	crossbone.Damage = 25
	crossbone.Knockback = 5.0
	world.add_child(crossbone)
	crossbone.set_physics_process(false)
	crossbone.global_position = stage + up * 0.9
	print("Showcase Bone Glove projectile=%d speed=%.2f" % [
		int(crossbone.ProjectileId), float(crossbone.CurrentSpeedPxPerUpdate)])
	await process_frame
	await process_frame
	await shot("04_bone_glove_projectile_532")

	print("Book of Skulls / Staff of Earth / Bone Glove showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
