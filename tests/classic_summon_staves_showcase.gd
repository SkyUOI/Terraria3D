extends SceneTree

# Rendered Vulkan showcase for WEAPON-CLASSIC-SUMMON-STAVES-SLIME-IMP-OPTIC:
# 01: Slime Staff, Imp Staff and Optic Staff icons.
# 02: Slime Staff Projectile 266 BabySlime frame.
# 03: Imp Staff Projectile 375 FlyingImp + Projectile 376 ImpFireball.
# 04: Optic Staff Projectile 387 Retanimini + 388 Spazmamini + 389 laser.
# Run: bash scripts/capture-game.sh classic-summon-staves tests/classic_summon_staves_showcase.gd 1280x720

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
	showcase_root.name = "ClassicSummonStavesShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for group_name in ["summon_minion", "magic_projectile", "mini_retina_laser",
			"moon_event_enemy", "enemy"]:
		for node in get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame

func _find_minion(kind: String) -> Node:
	for node in get_nodes_in_group("summon_minion"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.MinionKind) == kind:
			return node
	return null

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
	player.ResetClassicStaffSpawnsForTest()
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
	cam.fov = 44.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 1.4, -9.4)
	cam.look_at(stage + Vector3(0.0, 0.9, 0.0), Vector3.UP)
	await process_frame
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	clear_stage()

	# 01: three staff icons.
	player.SetThirdPersonView(false)
	add_image("Item_1309", 1.4, stage + up * 1.1 - right * 2.0)
	add_image("Item_2365", 1.4, stage + up * 1.1)
	add_image("Item_2535", 1.4, stage + up * 1.1 + right * 2.0)
	await physics_frame
	await physics_frame
	await shot("01_classic_summon_staff_icons")

	# 02: BabySlime Projectile 266 frozen on its airborne frame 1.
	clear_stage()
	player.SetThirdPersonView(true)
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(0.95, 1.0, 0.9)
	stage_light.light_energy = 3.0
	stage_light.omni_range = 12.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(0.0, 2.2, -2.4)
	player.global_position = stage
	var slime = player.SpawnPlayerMinion("SlimeStaff", 8)
	if slime != null:
		slime.set_physics_process(false)
		slime.global_position = stage + Vector3(-1.6, 0.45, 0.1)
		slime.StepTicksForTest(1)
	await process_frame
	await process_frame
	print("Showcase BabySlime=%s sprite=%s frame=%d" % [
		"SummonMinion" if slime != null else "",
		str(slime.ActiveSpriteName) if slime != null else "",
		int(slime.CurrentSpriteFrame) if slime != null else -1])
	await shot("02_slime_staff_babyslime")
	await clear_combat()

	# 03: FlyingImp Projectile 375 (attack frame) + ImpFireball Projectile 376.
	player.global_position = stage
	var imp_dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305,
		stage + Vector3(2.6, 1.5 - 0.6, 0.0))
	if imp_dummy != null:
		imp_dummy.set_physics_process(false)
		imp_dummy.global_position = stage + Vector3(2.6, 0.9, 0.0)
		imp_dummy.Health.Defense = 0
		imp_dummy.Health.MaxHealth = 500000
		imp_dummy.Health.CurrentHealth = 500000
		imp_dummy.visible = false
	var imp = player.SpawnPlayerMinion("ImpStaff", 17)
	var imp_shot = null
	if imp != null:
		imp.set_physics_process(false)
		imp.VanillaRandomRollOverrideForTest = 2
		imp.global_position = stage + Vector3(-1.5, 1.25, 0.0)
		imp.StepTicksForTest(1)
		for node in get_nodes_in_group("magic_projectile"):
			if is_instance_valid(node) and str(node.SourceItemId) == "Minion_Imp":
				imp_shot = node
				break
		if imp_shot != null:
			imp_shot.set_physics_process(false)
			imp_shot.global_position = stage + Vector3(-0.35, 1.3, 0.15)
	await process_frame
	await process_frame
	print("Showcase FlyingImp=%s frame=%d fireball=%s" % [
		"SummonMinion" if imp != null else "",
		int(imp.CurrentSpriteFrame) if imp != null else -1,
		"MagicProjectile" if imp_shot != null else ""])
	await shot("03_imp_staff_flying_imp_fireball")
	await clear_combat()

	# 04: Optic Staff Retanimini + Spazmamini with their Projectile 389 laser.
	player.global_position = stage
	var optic_dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305,
		stage + Vector3(-3.6, 1.7 - 0.6, 0.2))
	if optic_dummy != null:
		optic_dummy.set_physics_process(false)
		optic_dummy.global_position = stage + Vector3(-3.6, 1.1, 0.2)
		optic_dummy.Health.Defense = 0
		optic_dummy.Health.MaxHealth = 500000
		optic_dummy.Health.CurrentHealth = 500000
		optic_dummy.visible = false
	var retina = player.SpawnPlayerMinion("OpticStaff", 24)
	var spazma = _find_minion("Spazmamini")
	var laser = null
	if retina != null:
		retina.set_physics_process(false)
		retina.VanillaRandomRollOverrideForTest = 2
		retina.global_position = stage + Vector3(0.4, 1.55, 0.0)
		if spazma != null:
			spazma.set_physics_process(false)
			spazma.VanillaRandomRollOverrideForTest = 2
			spazma.global_position = stage + Vector3(1.55, 1.35, 0.15)
		retina.StepTicksForTest(1)
		for node in get_nodes_in_group("mini_retina_laser"):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				laser = node
				break
		if laser != null:
			laser.set_physics_process(false)
			laser.StepTicksForTest(2)
			laser.global_position = stage + Vector3(-0.9, 1.55, 0.08)
			laser.StepTicksForTest(0)
	await process_frame
	await process_frame
	print("Showcase Optic retina=%s spazma=%s laser=%s opacity=%.2f" % [
		"SummonMinion" if retina != null else "",
		"SummonMinion" if spazma != null else "",
		"MiniRetinaLaserProjectile" if laser != null else "",
		float(laser.CurrentOpacity) if laser != null else -1.0])
	await shot("04_optic_staff_retinazer_spazmatism_laser")

	print("Classic summon staves showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
