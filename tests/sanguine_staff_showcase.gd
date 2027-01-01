extends SceneTree

# Rendered Vulkan showcase for WEAPON-SANGUINE-STAFF-BAT-OF-LIGHT:
# 01: Sanguine Staff item icon and Buff 213 BatOfLight icon.
# 02: Summoned Sanguine Bat Projectile 755 idle arc above owner + Buff 213 HUD icon.
# 03: Sanguine Bat mid-swoop toward a target dummy.
# Run: bash scripts/capture-game.sh sanguine-staff tests/sanguine_staff_showcase.gd 1280x720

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
	showcase_root.name = "SanguineStaffShowcaseRoot"
	world.add_child(showcase_root)

func add_stage_light(stage: Vector3) -> void:
	var light := OmniLight3D.new()
	light.light_color = Color(0.95, 0.35, 0.36)
	light.light_energy = 3.4
	light.omni_range = 12.0
	light.shadow_enabled = false
	showcase_root.add_child(light)
	light.global_position = stage + Vector3(1.2, 2.4, -2.4)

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
	cam.global_position = stage + Vector3(0.0, 2.15, -7.0)
	cam.look_at(stage + Vector3(0.0, 1.95, 0.0), Vector3.UP)
	await process_frame
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	clear_stage()
	player.visible = false

	# 01: Sanguine Staff icon and Buff 213 icon.
	add_image("Item_4269", 1.5, stage + up * 2.0 - right * 1.2)
	add_image("Buff_213", 1.2, stage + up * 2.0 + right * 1.2)
	await physics_frame
	await physics_frame
	await shot("01_sanguine_staff_item_and_bat_of_light_buff")

	# Summon one Sanguine Bat and freeze it on a deterministic idle frame.
	player.GiveItem("SanguineStaff", 1)
	player.SelectItemById("SanguineStaff")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var bat = player.FindActiveMinionByKindForTest("SanguineBat")
	if bat != null:
		bat.set_physics_process(false)
		bat.VanillaRandomRollOverrideForTest = 1
		bat.StepTicksForTest(24)

	# 02: Idle arc + permanent Buff 213 HUD icon.
	clear_stage()
	add_stage_light(stage)
	await process_frame
	await process_frame
	print("Showcase Sanguine idle bat=%s visible=%s frame=%d pos=%s buff=%s" % [
		str(bat.ActiveSpriteName) if bat != null else "",
		str(bat.visible) if bat != null else "false",
		int(bat.SanguineBatFrame) if bat != null else -1,
		str(bat.global_position) if bat != null else "",
		str(player.HasBuff("BatOfLight"))])
	await shot("02_sanguine_bat_idle_projectile_755")

	# 03: Swoop attack toward a target dummy 8 blocks ahead.
	if bat != null:
		var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(
			305, player.global_position + Vector3(0.0, 0.0, 3.0))
		if dummy != null:
			dummy.set_physics_process(false)
			dummy.global_position = player.global_position + Vector3(0.0, 0.0, 3.0)
			dummy.Health.MaxHealth = 5000
			dummy.Health.CurrentHealth = 5000
			bat.VanillaRandomRollOverrideForTest = 0
			bat.StepTicksForTest(1)
			bat.StepTicksForTest(18)
			print("Showcase Sanguine attack ai0=%d attacks=%d hits=%d target=%s pos=%s" % [
				int(bat.SanguineBatAi0), int(bat.SanguineBatAttackCount),
				int(bat.SanguineBatHitsLanded), str(bat.SanguineBatTargetTypeId),
				str(bat.global_position)])
	await process_frame
	await process_frame
	await shot("03_sanguine_bat_swoop_projectile_755")

	print("Sanguine Staff showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
