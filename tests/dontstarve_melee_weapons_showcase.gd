extends SceneTree

# Rendered Vulkan showcase for WEAPON-DONTSTARVE-MELEE-SLAPHAND-TENTACLE-HAMBAT-BATBAT:
# 01: Slap Hand (3258), Tentacle Spike (5094), Ham Bat (5096), Bat Bat (5097) icons.
# 02: Tentacle Spike attached Projectile 971 spikes on a target.
# 03: Slap Hand / Ham Bat / Bat Bat icons with HeartyMeal buff HUD.
# Run: bash scripts/capture-game.sh dontstarve-melee-weapons tests/dontstarve_melee_weapons_showcase.gd 1280x720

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
	showcase_root.name = "DontStarveMeleeShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for group_name in [
		"tentacle_spike_projectile", "magic_projectile", "moon_event_enemy",
		"enemy", "dropped_item", "vanilla_dust",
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
	player.ResetDontStarveMeleeWeaponsForTest()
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
	clear_stage()
	player.visible = false

	# 01: four Don't Starve / Blood Moon weapon icons.
	add_stage_light(stage, Color(0.95, 0.86, 0.75), 3.0)
	add_image("Item_3258", 1.3, stage + up * 1.2 - right * 3.0)
	add_image("Item_5094", 1.3, stage + up * 1.2 - right * 1.0)
	add_image("Item_5096", 1.3, stage + up * 1.2 + right * 1.0)
	add_image("Item_5097", 1.3, stage + up * 1.2 + right * 3.0)
	await physics_frame
	await physics_frame
	await shot("01_dontstarve_melee_weapon_icons")

	# 02: Tentacle Spike attached Projectile 971 spikes on a dummy target.
	clear_stage()
	add_stage_light(stage, Color(0.8, 0.95, 0.72), 2.8)
	await clear_combat()
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(
		305, stage + right * 1.0 + Vector3.DOWN * 0.65)
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.set_process(false)
	var SpikeScript = load("res://src/items/TentacleSpikeProjectile.cs")
	var offsets := [
		Vector3(-0.55, 0.18, 0.0),
		Vector3(-0.45, 0.05, 0.2),
		Vector3(-0.35, -0.1, 0.0),
		Vector3(0.45, 0.15, 0.0),
	]
	for offset in offsets:
		var spike = SpikeScript.new()
		spike.OwnerPlayer = player
		spike.Target = dummy
		spike.AttachOffset = offset
		world.add_child(spike)
		spike.set_physics_process(false)
	add_image("Item_5094", 1.0, stage - right * 4.7 + up * 2.35)
	print("Showcase Tentacle Spike: spikes=%d debuff=%s target=%s" % [
		get_nodes_in_group("tentacle_spike_projectile").size(),
		str(dummy.HasDebuff("TentacleSpike")) if dummy != null else "none",
		str(dummy.GetDebuffRemaining("TentacleSpike")) if dummy != null else "none"])
	await process_frame
	await process_frame
	await shot("02_tentacle_spike_attached_spikes")

	# 03: Slap Hand / Ham Bat / Bat Bat icons with HeartyMeal buff HUD.
	clear_stage()
	add_stage_light(stage, Color(1.0, 0.82, 0.72), 2.8)
	await clear_combat()
	add_image("Item_3258", 1.2, stage + up * 1.3 - right * 2.3)
	add_image("Item_5096", 1.2, stage + up * 1.3)
	add_image("Item_5097", 1.2, stage + up * 1.3 + right * 2.3)
	player.ApplyBuff("HeartyMeal", 7.0)
	var ui = world.get_node_or_null("MainGameUI")
	if ui != null and ui.has_method("RefreshAllHud"):
		ui.RefreshAllHud()
	print("Showcase Ham Bat / Bat Bat / Slap Hand: hearty_meal=%s remaining=%.2f" % [
		str(player.HasBuff("HeartyMeal")), float(player.GetBuffRemainingTime("HeartyMeal"))])
	await process_frame
	await process_frame
	await shot("03_slaphand_hambat_batbat_hearty_meal")

	print("Don't Starve melee weapons showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
