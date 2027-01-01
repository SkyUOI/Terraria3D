extends SceneTree

# Rendered Vulkan showcase for ITEM-BONE-RATTLE-EATERS-BONE-PETS:
# 01: Eater's Bone / Bone Rattle item icons.
# 02: Eater's Bone -> Baby Eater Projectile 175 + Buff 45 HUD icon.
# 03: Bone Rattle -> Baby Face Monster Projectile 499 + Buff 154 HUD icon.
# Run: bash scripts/capture-game.sh bone-pets tests/bone_pets_showcase.gd 1280x720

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
	showcase_root.name = "BonePetsShowcaseRoot"
	world.add_child(showcase_root)

func add_stage_light(stage: Vector3, color: Color) -> void:
	var light := OmniLight3D.new()
	light.light_color = color
	light.light_energy = 3.2
	light.omni_range = 12.0
	light.shadow_enabled = false
	showcase_root.add_child(light)
	light.global_position = stage + Vector3(1.0, 2.2, -2.0)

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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.ClearEquippedGear()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	var spec = player.SpecialEquip
	spec.set_physics_process(false)

	var stage: Vector3 = player.global_position
	player.velocity = Vector3.ZERO
	await process_frame
	var cam := Camera3D.new()
	cam.fov = 45.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 1.35, -6.5)
	cam.look_at(stage + Vector3(0.0, 1.05, 0.0), Vector3.UP)
	await process_frame
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	clear_stage()
	player.visible = false

	# 01: Eater's Bone and Bone Rattle icons.
	add_image("Item_994", 1.3, stage + up * 1.0 - right * 1.2)
	add_image("Item_3060", 1.3, stage + up * 1.0 + right * 1.2)
	await physics_frame
	await physics_frame
	await shot("01_eaters_bone_bone_rattle_icons")

	# 02: Eater's Bone -> Baby Eater Projectile 175 + Buff 45.
	player.visible = true
	clear_stage()
	add_stage_light(stage, Color(0.82, 0.95, 0.72))
	player.GiveItem("EatersBone", 1)
	spec.AdvanceBossPetsForTest(0)
	spec.AdvanceBossPetsForTest(38)
	await process_frame
	await process_frame
	print("Showcase stage=%s player=%s Eater's Bone pet=%s visible=%s frame=%d pos=%s buff=%s" % [
		str(stage), str(player.global_position), str(spec.BabyEaterPetSpriteName),
		str(spec.BabyEaterPetVisible), int(spec.BabyEaterPetFrame),
		str(spec.BabyEaterPetPosition), str(player.HasBuff("BabyEater"))])
	await shot("02_eaters_bone_baby_eater_projectile_175")
	player.ClearMainInventory()
	spec.AdvanceBossPetsForTest(0)
	await process_frame

	# 03: Bone Rattle -> Baby Face Monster Projectile 499 + Buff 154.
	clear_stage()
	add_stage_light(stage, Color(0.96, 0.86, 0.72))
	player.GiveItem("BoneRattle", 1)
	spec.AdvanceBossPetsForTest(0)
	spec.AdvanceBossPetsForTest(5)
	await process_frame
	await process_frame
	print("Showcase Bone Rattle pet=%s visible=%s frame=%d grounded=%s pos=%s buff=%s" % [
		str(spec.BabyFaceMonsterPetSpriteName), str(spec.BabyFaceMonsterPetVisible),
		int(spec.BabyFaceMonsterPetFrame), str(spec.BabyFaceMonsterPetGrounded),
		str(spec.BabyFaceMonsterPetPosition), str(player.HasBuff("BabyFaceMonster"))])
	await shot("03_bone_rattle_baby_face_monster_projectile_499")

	print("Bone Rattle / Eater's Bone pet showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
