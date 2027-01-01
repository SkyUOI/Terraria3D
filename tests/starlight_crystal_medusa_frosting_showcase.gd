extends SceneTree

# Rendered Vulkan showcase for WEAPON-STARLIGHT-CRYSTAL-SERPENT-MEDUSA-FROSTING:
# 01: Starlight (4923), Crystal Serpent (3209), Medusa Head (3269), Wand of Frosting (5147) icons.
# 02: Starlight held Projectile 927 sweep / sparkles on a target.
# 03: Medusa Head held Projectile 535 firing yellow rays at two targets.
# 04: Crystal Serpent Projectile 521 impact bursting 4 shards with frost/crystal dust.
# 05: Wand of Frosting Projectile 979 frost dust trail and Frostburn on a target.
# Run: bash scripts/capture-game.sh starlight-crystal-medusa-frosting tests/starlight_crystal_medusa_frosting_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var showcase_root: Node3D

const FORWARD := Vector3.FORWARD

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
	showcase_root.name = "StarlightCrystalMedusaShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for group_name in [
		"starlight_held", "medusa_head_held", "crystal_serpent_projectile",
		"wand_of_frosting_projectile", "crystal_shard_dust",
		"wand_of_frosting_dust", "magic_projectile", "moon_event_enemy",
		"enemy", "dropped_item", "vanilla_dust",
	]:
		for node in get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame

func add_stage_light(pos: Vector3, color: Color, energy: float) -> void:
	var light := OmniLight3D.new()
	light.light_color = color
	light.light_energy = energy
	light.omni_range = 14.0
	light.shadow_enabled = false
	showcase_root.add_child(light)
	light.global_position = pos

func spawn_dummy(pos: Vector3, hp: int = 100000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.set_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.DefensePenalty = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func select_item(item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectItemById(item_id)
	player.ResetUseCooldownForTest()
	player.Mana = 500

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
	player.ResetStarlightCrystalMedusaFrostingForTest()
	player.ResetUseCooldownForTest()
	player.ClearWeaponHitImmunityForTest()
	player.UseHeldOverrideForTest = false
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = FORWARD
	player.SetThirdPersonView(false)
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
	await process_frame
	var aim_origin: Vector3 = player.AimOrigin
	cam.global_position = aim_origin + Vector3(-0.3, 1.6, -8.0)
	cam.look_at(aim_origin + FORWARD * 1.8 + Vector3.UP * 0.5, Vector3.UP)
	await process_frame
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	clear_stage()
	player.visible = false
	print("Showcase stage player=%s aim_origin=%s cam=%s" % [
		str(stage), str(aim_origin), str(cam.global_position)])

	# 01: four weapon icons.
	add_stage_light(aim_origin, Color(0.92, 0.88, 1.0), 3.0)
	add_image("Item_4923", 1.35, aim_origin + FORWARD * 1.4 + up * 1.2 - right * 3.1)
	add_image("Item_3209", 1.35, aim_origin + FORWARD * 1.4 + up * 1.2 - right * 1.05)
	add_image("Item_3269", 1.35, aim_origin + FORWARD * 1.4 + up * 1.2 + right * 1.05)
	add_image("Item_5147", 1.35, aim_origin + FORWARD * 1.4 + up * 1.2 + right * 3.1)
	await physics_frame
	await physics_frame
	await shot("01_starlight_crystal_serpent_medusa_wand_icons")

	# 02: Starlight held Projectile 927 sweeping a target.
	clear_stage()
	add_stage_light(stage, Color(0.55, 0.82, 1.0), 3.0)
	await clear_combat()
	player.UseHeldOverrideForTest = true
	select_item("PiercingStarlight")
	var starlight_dummy = spawn_dummy(
		player.global_position + Vector3.UP * 0.6 + FORWARD * 2.4, 100000)
	player.UseSelectedItem()
	var held = player.ActiveStarlightHeldForTest()
	if held != null:
		held.set_physics_process(false)
		held.StepTicksForTest(5)
	add_image("Item_4923", 1.0, aim_origin + FORWARD * 2.0 + up * 2.5 - right * 3.6)
	print("Showcase Starlight: hits=%s scale=%.3f anim=%s dummy_hp=%s" % [
		str(held.HitsRegistered) if held != null else "none",
		float(held.Ai1Scale) if held != null else 0.0,
		str(held.CurrentItemAnimation) if held != null else "none",
		str(starlight_dummy.Health.CurrentHealth) if starlight_dummy != null else "none"])
	await process_frame
	await process_frame
	await shot("02_starlight_held_projectile_927")

	# 03: Medusa Head firing rays at two targets.
	clear_stage()
	add_stage_light(stage, Color(1.0, 0.86, 0.35), 3.0)
	await clear_combat()
	player.UseHeldOverrideForTest = true
	select_item("MedusaHead")
	var medusa_d1 = spawn_dummy(player.global_position + Vector3.UP * 0.6 + FORWARD * 2.8 + Vector3.RIGHT * 0.6)
	var medusa_d2 = spawn_dummy(player.global_position + Vector3.UP * 0.6 + FORWARD * 3.8 - Vector3.RIGHT * 0.7)
	player.UseSelectedItem()
	await physics_frame
	await physics_frame
	var medusa = player.ActiveMedusaHeadHeldForTest()
	if medusa != null:
		medusa.set_physics_process(false)
		medusa.StepTicksForTest(2)
	if medusa != null:
		# Freeze ray visuals on the volley frame for the screenshot (rays live 20 ticks).
		for _i in range(3):
			medusa.StepTicksForTest(1)
	add_image("Item_3269", 1.0, aim_origin + FORWARD * 2.0 + up * 2.5 - right * 3.6)
	print("Showcase Medusa: volleys=%s targeted=%s deco=%s rays=%s d1=%s d2=%s" % [
		str(medusa.VolleysFired) if medusa != null else "none",
		str(medusa.TargetedRaysSpawned) if medusa != null else "none",
		str(medusa.DecorativeRaysSpawned) if medusa != null else "none",
		str(medusa.ActiveRayCount) if medusa != null else "none",
		str(medusa_d1.Health.CurrentHealth) if medusa_d1 != null else "none",
		str(medusa_d2.Health.CurrentHealth) if medusa_d2 != null else "none"])
	await process_frame
	await process_frame
	await shot("03_medusa_head_535_rays")

	# 04: Crystal Serpent pulse impact + shards pink dust trail.
	clear_stage()
	add_stage_light(aim_origin, Color(0.72, 0.82, 1.0), 3.0)
	add_stage_light(aim_origin + FORWARD * 2.6 + Vector3.UP * 0.5, Color(0.72, 0.82, 1.0), 2.6)
	await clear_combat()
	player.UseHeldOverrideForTest = false
	player.ResetStarlightCrystalMedusaFrostingForTest()
	player.CrystalSerpentShardCountOverrideForTest = 4
	player.CrystalSerpentShardSpeedOverrideForTest = 9.0
	select_item("CrystalSerpent")
	var crystal_dummy = spawn_dummy(aim_origin + FORWARD * 2.8 - Vector3.UP * 0.6)
	player.UseSelectedItem()
	for node in get_nodes_in_group("crystal_serpent_projectile"):
		if is_instance_valid(node) and int(node.ProjectileId) == 521:
			node.set_physics_process(false)
			node.StepTicksForTest(4)
	for node in get_nodes_in_group("crystal_serpent_projectile"):
		if is_instance_valid(node) and int(node.ProjectileId) == 522:
			node.set_physics_process(false)
			node.StepTicksForTest(12)
	add_image("Item_3209", 1.0, aim_origin + FORWARD * 2.0 + up * 2.5 - right * 3.6)
	print("Showcase Crystal Serpent: shots=%s shards=%s dummy_hp=%s dust=%s" % [
		str(player.CrystalSerpentShotsFiredForTest),
		str(player.CrystalSerpentShardsSpawnedForTest),
		str(crystal_dummy.Health.CurrentHealth) if crystal_dummy != null else "none",
		str(get_nodes_in_group("crystal_shard_dust").size())])
	await process_frame
	await process_frame
	await shot("04_crystal_serpent_pulse_521_shards_522")

	# 05: Wand of Frosting frost dust trail + Frostburn.
	clear_stage()
	add_stage_light(aim_origin, Color(0.62, 0.86, 1.0), 3.0)
	add_stage_light(aim_origin + FORWARD * 2.6 + Vector3.UP * 0.5, Color(0.62, 0.86, 1.0), 2.6)
	await clear_combat()
	player.ResetStarlightCrystalMedusaFrostingForTest()
	select_item("WandofFrosting")
	var wand_dummy = spawn_dummy(aim_origin + FORWARD * 3.2 - Vector3.UP * 0.6)
	player.UseSelectedItem()
	for node in get_nodes_in_group("wand_of_frosting_projectile"):
		if is_instance_valid(node):
			node.set_physics_process(false)
			node.FrostburnChanceRollOverrideForTest = 0
			node.FrostburnLongRollOverrideForTest = 0
			node.FrostburnDurationRollOverrideForTest = 180
			node.StepTicksForTest(12)
	add_image("Item_5147", 1.0, aim_origin + FORWARD * 2.0 + up * 2.5 - right * 3.6)
	print("Showcase Wand of Frosting: shots=%s dummy_hp=%s frostburn=%s dust=%s" % [
		str(player.WandOfFrostingShotsFiredForTest),
		str(wand_dummy.Health.CurrentHealth) if wand_dummy != null else "none",
		str(wand_dummy.HasDebuff("Frostburn")) if wand_dummy != null else "none",
		str(get_nodes_in_group("wand_of_frosting_dust").size())])
	await process_frame
	await process_frame
	await shot("05_wand_of_frosting_dust_trail")

	print("Starlight/Crystal Serpent/Medusa/Wand showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
