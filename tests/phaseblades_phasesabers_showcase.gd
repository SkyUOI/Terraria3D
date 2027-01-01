extends SceneTree

# Rendered Vulkan showcase for WEAPON-PHASEBLADES-PHASESABERS:
# 01: all 18 Phaseblade (top) and Phasesaber (bottom) item icons.
# 02: Blue Phaseblade Projectile 1059 spinning near a target with hit dust.
# 03: Five colored phaseblade/phasesaber projectiles (1060/1061/1068/1072/1075).
# 04: Pink Phasesaber Projectile 1076 embedded on terrain with pink dust.
# 05: Rainbow Phasesaber Projectile 1102 with Glow_373 rainbow mask overlay.
# Run: bash scripts/capture-game.sh phaseblades-phasesabers \
#   tests/phaseblades_phasesabers_showcase.gd 1280x720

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
	showcase_root.name = "PhasebladesPhasesabersShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for group_name in [
		"phaseblade_projectile", "keybrand_projectile", "phaseblade_dust",
		"phaseblade_hit_dust", "keybrand_dust", "keybrand_hit_dust",
		"ranged_projectile", "magic_projectile", "moon_event_enemy", "enemy",
		"dropped_item", "vanilla_dust",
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

func _find_projectile(projectile_id: int) -> Node:
	for node in get_nodes_in_group("phaseblade_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			if node.get("Finished") != null and bool(node.get("Finished")):
				continue
			if node.get("ProjectileId") != null and int(node.ProjectileId) == projectile_id:
				return node
	return null

func spawn_phaseblade(item_id: String, projectile_id: int) -> Node:
	player.UseHeldOverrideForTest = true
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectItemById(item_id)
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	player.ProcessPhasebladeReleaseForTest()
	var node = _find_projectile(projectile_id)
	if node != null:
		node.set_physics_process(false)
	return node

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
	player.ResetFlyingKnifeKeybrandHarpoonForTest()
	player.ResetPhasebladesForTest()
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

	# 01: 18 icons, phaseblades top row and phasesabers bottom row.
	add_stage_light(aim_origin, Color(0.92, 0.94, 1.0), 3.2)
	var blade_icons := ["Item_198", "Item_199", "Item_200", "Item_201", "Item_202",
		"Item_203", "Item_4258", "Item_5535", "Item_5670"]
	var saber_icons := ["Item_3764", "Item_3765", "Item_3766", "Item_3767", "Item_3768",
		"Item_3769", "Item_4259", "Item_5536", "Item_5671"]
	for i in range(9):
		var x := (float(i) - 4.0) * 0.80 - 0.35
		add_image(blade_icons[i], 0.68,
			aim_origin + FORWARD * 1.4 + up * 1.12 + right * x)
		add_image(saber_icons[i], 0.68,
			aim_origin + FORWARD * 1.4 + up * 0.18 + right * x)
	await physics_frame
	await physics_frame
	await shot("01_phaseblades_phasesabers_18_icons")

	# 02: Blue Phaseblade Projectile 1059 spin + hit dust.
	clear_stage()
	add_stage_light(aim_origin, Color(0.35, 0.62, 1.0), 3.0)
	await clear_combat()
	var blade = spawn_phaseblade("BluePhaseblade", 1059)
	if blade != null:
		blade.global_position = aim_origin + FORWARD * 2.35 + Vector3.UP * 0.15
		blade.VelocityPxPerUpdate = Vector3.ZERO
		blade.StepTicksForTest(2)
	var d1 = spawn_dummy(aim_origin + FORWARD * 2.55 - Vector3.UP * 0.6)
	await physics_frame
	await physics_frame
	if blade != null:
		blade.StepTicksForTest(1)
	add_image("Item_198", 0.9, aim_origin + FORWARD * 2.0 + up * 2.2 - right * 3.2)
	print("Showcase Blue Phaseblade: spawned=%s hits=%s spin=%.2f dust=%s dummy_hp=%s" % [
		str(player.PhasebladeProjectilesSpawnedForTest),
		str(blade.HitsRegistered) if blade != null else "none",
		float(blade.SpinRadians) if blade != null else 0.0,
		str(blade.DustBurstsSpawned) if blade != null else "none",
		str(d1.Health.CurrentHealth) if d1 != null else "none"])
	await process_frame
	await process_frame
	await shot("02_blue_phaseblade_projectile_1059")

	# 03: five colored projectiles.
	clear_stage()
	add_stage_light(aim_origin, Color(0.9, 0.85, 1.0), 3.0)
	await clear_combat()
	var pairs := [
		["RedPhaseblade", 1060, -2.8, Color(1.0, 0.3, 0.2)],
		["GreenPhaseblade", 1061, -1.4, Color(0.3, 1.0, 0.4)],
		["PurplePhasesaber", 1068, 0.0, Color(0.7, 0.3, 1.0)],
		["OrangePhasesaber", 1072, 1.4, Color(1.0, 0.6, 0.2)],
		["PinkPhaseblade", 1075, 2.8, Color(1.0, 0.35, 0.75)],
	]
	var spawned_ids: Array = []
	for pair in pairs:
		var node = spawn_phaseblade(str(pair[0]), int(pair[1]))
		if node != null:
			node.global_position = aim_origin + FORWARD * 2.2 + Vector3.UP * 0.35 + right * float(pair[2])
			node.VelocityPxPerUpdate = Vector3.ZERO
			node.StepTicksForTest(2)
			spawned_ids.append(int(node.ProjectileId))
		add_stage_light(aim_origin + FORWARD * 2.2 + right * float(pair[2]),
			pair[3], 1.6)
	add_image("Item_3767", 0.9, aim_origin + FORWARD * 2.0 + up * 2.2 - right * 3.2)
	print("Showcase multi color: ids=%s" % [str(spawned_ids)])
	await process_frame
	await process_frame
	await shot("03_phaseblade_phasesaber_color_row")

	# 04: Pink Phasesaber 1076 embedded with pink dust + hit.
	clear_stage()
	add_stage_light(aim_origin, Color(1.0, 0.35, 0.8), 3.0)
	await clear_combat()
	player.UseHeldOverrideForTest = true
	player.AimOverrideForTest = Vector3.DOWN
	player.ClearMainInventory()
	player.GiveItem("PinkPhasesaber", 1)
	player.SelectItemById("PinkPhasesaber")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	player.ProcessPhasebladeReleaseForTest()
	var pink = _find_projectile(1076)
	if pink != null:
		pink.set_physics_process(false)
		pink.StepTicksForTest(120)
		var embedded_ok := bool(pink.Embedded)
		pink.global_position = aim_origin + FORWARD * 2.35 + Vector3.UP * 0.22
		var d4 = spawn_dummy(pink.global_position + FORWARD * 0.15 - Vector3.UP * 0.6)
		await physics_frame
		await physics_frame
		pink.StepTicksForTest(24)
		pink.MiscCounterForPhaseColorForTest = -1
		add_image("Item_5536", 0.9, aim_origin + FORWARD * 2.0 + up * 2.2 - right * 3.2)
		print("Showcase embedded Pink Phasesaber: embedded=%s hits=%s dust=%s dummy_hp=%s" % [
			str(embedded_ok), str(pink.HitsRegistered),
			str(pink.DustBurstsSpawned),
			str(d4.Health.CurrentHealth) if d4 != null else "none"])
	player.AimOverrideForTest = FORWARD
	await process_frame
	await process_frame
	await shot("04_pink_phasesaber_1076_embedded")

	# 05: Rainbow Phasesaber 1102 with Glow_373 overlay.
	clear_stage()
	add_stage_light(aim_origin, Color(1.0, 0.68, 0.35), 3.2)
	await clear_combat()
	await physics_frame
	var rainbow = spawn_phaseblade("RainbowPhasesaber", 1102)
	if rainbow != null:
		rainbow.MiscCounterForPhaseColorForTest = 210
		rainbow.global_position = aim_origin + FORWARD * 2.2 + Vector3.UP * 0.35
		rainbow.VelocityPxPerUpdate = Vector3.ZERO
		rainbow.StepTicksForTest(3)
		add_image("Item_5671", 0.9, aim_origin + FORWARD * 2.0 + up * 2.2 - right * 3.2)
		print("Showcase Rainbow Phasesaber: proj=%s glow=%s color=%s rainbow=%s" % [
			str(rainbow.ProjectileId), str(rainbow.GlowMaskSpriteName),
			str(rainbow.CurrentPhaseColor), str(rainbow.UsesRainbowGlowMask)])
	await process_frame
	await process_frame
	await shot("05_rainbow_phasesaber_1102_glowmask")

	print("Phaseblades/Phasesabers showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
