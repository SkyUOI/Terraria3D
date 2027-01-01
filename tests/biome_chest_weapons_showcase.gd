extends SceneTree

# Rendered Vulkan showcase for WEAPON-BIOME-CHEST-RAINBOW-VAMPIRE-SCOURGE:
# 01: Rainbow Gun (1260), Vampire Knives (1569) and Scourge of the Corruptor (1571) icons.
# 02: Rainbow Gun Projectile 250 controller spawning 251 trail segments.
# 03: Vampire Knives 304 fan + Projectile 305 heal orb.
# 04: Scourge Projectile 306 eater + 307 tiny eaters approaching a target.
# Run: bash scripts/capture-game.sh biome-chest-weapons tests/biome_chest_weapons_showcase.gd 1280x720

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
	showcase_root.name = "BiomeChestWeaponsShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for group_name in [
		"rainbow_gun_projectile", "vampire_knife_projectile", "vampire_heal_orb",
		"scourge_projectile", "scourge_tiny_eater", "magic_projectile",
		"moon_event_enemy", "enemy", "dropped_item", "vanilla_dust",
	]:
		for node in get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame

func add_stage_light(stage: Vector3, color: Color, energy: float) -> void:
	var light := OmniLight3D.new()
	light.light_color = color
	light.light_energy = energy
	light.omni_range = 14.0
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
	player.ResetBiomeChestWeaponsForTest()
	player.ResetUseCooldownForTest()
	player.ClearWeaponHitImmunityForTest()
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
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
	cam.global_position = stage + Vector3(0.0, 1.6, -9.0)
	cam.look_at(stage + Vector3(0.0, 1.1, 0.0), Vector3.UP)
	await process_frame
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var cam_forward := -cam.global_basis.z.normalized()
	clear_stage()
	player.visible = false

	# 01: three biome chest weapon icons.
	add_stage_light(stage, Color(0.95, 0.86, 0.75), 3.0)
	add_image("Item_1260", 1.7, stage + up * 1.15 - right * 2.0)
	add_image("Item_1569", 1.7, stage + up * 1.15)
	add_image("Item_1571", 1.7, stage + up * 1.15 + right * 2.0)
	await physics_frame
	await physics_frame
	await shot("01_biome_chest_weapons_icons")

	# 02: Rainbow Gun Projectile 250 trail field (16 ticks -> 6 segments).
	clear_stage()
	add_stage_light(stage, Color(1.0, 0.8, 0.95), 2.8)
	await clear_combat()
	var RainbowScript = load("res://src/items/RainbowGunProjectile.cs")
	var field = RainbowScript.new()
	field.OwnerPlayer = player
	field.Damage = 45
	field.CritChance = 0
	field.ApplyDamageVariance = false
	field.Knockback = 2.5
	field.InitialDirection = right
	field.InitialSpeedPxPerUpdate = 16.0
	field.VisualScale = 1.25
	world.add_child(field)
	field.global_position = stage - right * 6.0 + up * 1.25
	field.StepTicksForTest(16)
	field.set_physics_process(false)
	add_image("Item_1260", 1.0, stage - right * 4.9 + up * 2.55)
	print("Showcase Rainbow Gun: ticks=%d active_trails=%d spawned=%d quads=%d speed=%.3f" % [
		int(field.TicksProcessed), int(field.ActiveTrailSegments),
		int(field.TrailSegmentsSpawned), int(field.ActiveTrailQuadsForTest),
		float(field.VelocityPxPerUpdate.length())])
	await process_frame
	await process_frame
	await shot("02_rainbow_gun_trail")

	# 03: Vampire Knives 304 fan and Projectile 305 heal orb.
	clear_stage()
	add_stage_light(stage, Color(1.0, 0.72, 0.72), 2.8)
	await clear_combat()
	var KnifeScript = load("res://src/items/VampireKnifeProjectile.cs")
	var OrbScript = load("res://src/items/VampireHealOrb.cs")
	for i in range(6):
		var knife = KnifeScript.new()
		knife.OwnerPlayer = player
		knife.Damage = 29
		knife.CritChance = 0
		knife.ApplyDamageVariance = false
		knife.Knockback = 2.75
		knife.VelocityPxPerUpdate = Vector3.FORWARD * 15.0
		world.add_child(knife)
		knife.global_position = stage + up * 30.0
		knife.StepTicksForTest(1)
		knife.set_physics_process(false)
		knife.global_position = (stage + right * ((i - 2.5) * 1.05)
			+ up * (1.25 + sin(float(i) * 1.15) * 0.28))
	var orb = OrbScript.new()
	orb.OwnerPlayer = player
	orb.HealAmountFloat = 2.175
	world.add_child(orb)
	orb.global_position = stage + right * 2.75 + up * 2.15
	orb.set_physics_process(false)
	var vamp_dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(
		305, stage + right * 3.6 + Vector3.DOWN * 0.65)
	if vamp_dummy != null:
		vamp_dummy.set_physics_process(false)
		vamp_dummy.set_process(false)
	add_image("Item_1569", 1.0, stage - right * 4.9 + up * 2.55)
	print("Showcase Vampire Knives: knives=%d orbs=%d heal=%.3f" % [
		get_nodes_in_group("vampire_knife_projectile").size(),
		get_nodes_in_group("vampire_heal_orb").size(), float(orb.HealAmountFloat)])
	await process_frame
	await process_frame
	await shot("03_vampire_knives_and_heal_orb")

	# 04: Scourge 306 eater with 307 tiny eaters.
	clear_stage()
	add_stage_light(stage, Color(0.72, 1.0, 0.68), 2.8)
	await clear_combat()
	var ScourgeScript = load("res://src/items/ScourgeProjectile.cs")
	var TinyScript = load("res://src/items/ScourgeTinyEaterProjectile.cs")
	var eater = ScourgeScript.new()
	eater.OwnerPlayer = player
	eater.Damage = 70
	eater.CritChance = 0
	eater.ApplyDamageVariance = false
	eater.Knockback = 5.0
	eater.InitialDirection = cam_forward
	eater.InitialSpeedPxPerUpdate = 14.0
	world.add_child(eater)
	eater.global_position = stage + up * 45.0
	eater.StepTicksForTest(3)
	eater.set_physics_process(false)
	eater.global_position = stage - right * 3.7 + up * 1.65
	for i in range(4):
		var tiny = TinyScript.new()
		tiny.OwnerPlayer = player
		tiny.Damage = 52
		tiny.CritChance = 0
		tiny.ApplyDamageVariance = false
		tiny.Knockback = 1.0
		tiny.VelocityPxPerUpdate = Vector3.ZERO
		world.add_child(tiny)
		tiny.global_position = stage + up * 45.0
		tiny.StepTicksForTest(2)
		tiny.set_physics_process(false)
		tiny.global_position = (stage + right * ((i - 1.5) * 0.95)
			+ up * (0.85 + float(i % 2) * 0.55))
	var scourge_dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(
		305, stage + right * 1.4 + Vector3.DOWN * 0.65)
	if scourge_dummy != null:
		scourge_dummy.set_physics_process(false)
		scourge_dummy.set_process(false)
	add_image("Item_1571", 1.0, stage - right * 4.9 + up * 2.55)
	print("Showcase Scourge: eaters=%d tiny_eaters=%d tiny_frame=%d" % [
		get_nodes_in_group("scourge_projectile").size(),
		get_nodes_in_group("scourge_tiny_eater").size(), 1])
	await process_frame
	await process_frame
	await shot("04_scourge_eater_and_tiny_eaters")

	print("Biome chest weapons showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
