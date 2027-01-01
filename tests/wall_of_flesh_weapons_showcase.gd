extends SceneTree

# Rendered Vulkan showcase for WEAPON-BREAKER-BLADE-CLOCKWORK-RIFLE:
# 01: Breaker Blade (Item 426) and Clockwork Assault Rifle (Item 434) item icons.
# 02: Breaker Blade full-health target hit (2.5x damage threshold).
# 03: Clockwork Assault Rifle 3-round burst (Projectile 14 bullets with spread).
# Run: bash scripts/capture-game.sh wall-of-flesh-weapons tests/wall_of_flesh_weapons_showcase.gd 1280x720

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
	showcase_root.name = "WallOfFleshWeaponsShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for group_name in [
		"special_ammo_projectile", "special_gun_projectile", "special_ranged_projectile",
		"ranged_projectile", "moon_event_enemy", "enemy", "dropped_item", "vanilla_dust",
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
	player.ResetClockworkAssaultRifleForTest()
	player.ResetUseCooldownForTest()
	player.ClearWeaponHitImmunityForTest()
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
	var player_camera: Camera3D = player.get_node_or_null("FollowPlayer") as Camera3D
	if player_camera == null:
		player_camera = root.get_camera_3d()
	var cam := Camera3D.new()
	cam.fov = 45.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 1.6, -9.0)
	cam.look_at(stage + Vector3(0.0, 1.1, 0.0), Vector3.UP)
	await process_frame
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	clear_stage()
	player.visible = false

	# 01: both Wall of Flesh item icons.
	add_image("Item_426", 1.5, stage + up * 1.1 - right * 1.6)
	add_image("Item_434", 1.5, stage + up * 1.1 + right * 1.6)
	await physics_frame
	await physics_frame
	await shot("01_breaker_blade_clockwork_rifle_icons")

	# 02: Breaker Blade full-health target (2.5x damage -> 175 * DamageVar).
	clear_stage()
	add_stage_light(stage, Color(0.95, 0.72, 0.58), 3.2)
	clear_combat()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.GiveItem("BreakerBlade", 1)
	player.SelectItemById("BreakerBlade")
	player.ResetUseCooldownForTest()
	var player_forward: Vector3 = -player_camera.global_basis.z.normalized()
	var dummy_pos: Vector3 = player_camera.global_position + player_forward * 2.4 - Vector3.UP * 0.8
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, dummy_pos)
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = dummy_pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.DefensePenalty = 0
		dummy.Health.MaxHealth = 1000
		dummy.Health.CurrentHealth = 1000
		dummy.ClearEntityDebuffsForTest()
		await physics_frame
		await physics_frame
		var hp_before := int(dummy.Health.CurrentHealth)
		player.UseSelectedItem()
		var dealt := hp_before - int(dummy.Health.CurrentHealth)
		print("Showcase Breaker Blade full-health hit dealt=%d cooldown=%.3f swing=%.3f" % [
			dealt, float(player.GetUseCooldownForTest()), float(player.LastSwingDuration)])
		add_image("Item_426", 1.1, stage + up * 1.9 - right * 2.2)
	await process_frame
	await process_frame
	await shot("02_breaker_blade_full_health_hit")

	# 03: Clockwork Assault Rifle 3-round burst in flight.
	clear_stage()
	add_stage_light(stage, Color(1.0, 0.86, 0.45), 3.6)
	await clear_combat()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.GiveItem("ClockworkAssaultRifle", 1)
	player.GiveItem("MusketBall", 10)
	player.SelectItemById("ClockworkAssaultRifle")
	player.ResetUseCooldownForTest()
	player.ResetClockworkAssaultRifleForTest()
	player.ClockworkSpreadRollOverrideForTest = 40
	await physics_frame
	player.UseSelectedItem()
	player.AdvanceClockworkAssaultRifleForTest(8)
	var burst: Array = []
	for node in get_nodes_in_group("special_gun_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.SourceItemId) == "ClockworkAssaultRifle":
			burst.append(node)
	burst.sort_custom(func(a, b): return float(a.Velocity.dot(player_forward)) < float(b.Velocity.dot(player_forward)))
	var base_origin: Vector3 = player_camera.global_position + player_forward * 2.6
	for i in range(burst.size()):
		var proj = burst[i]
		proj.set_physics_process(false)
		proj.global_position = base_origin + right * ((i - 1) * 1.15) + up * ((i - 1) * 0.65) - player_forward * (i * 1.2)
	await physics_frame
	await physics_frame
	await physics_frame
	print("Showcase Clockwork burst shots=%d followups=%d active=%s ammo_left=%d projectiles=%d" % [
		int(player.ClockworkAssaultRifleShotsFired),
		int(player.ClockworkAssaultRifleFollowUpShotsFired),
		str(player.ClockworkAssaultRifleBurstActive),
		int(player.CountInventoryItem("MusketBall")),
		burst.size()])
	for proj in burst:
		print("  Projectile %d speed=%.3f damage=%d" % [
			int(proj.ProjectileId), float(proj.Velocity.length()), int(proj.Damage)])
	await shot("03_clockwork_rifle_three_round_burst")

	print("Breaker Blade / Clockwork Assault Rifle showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
