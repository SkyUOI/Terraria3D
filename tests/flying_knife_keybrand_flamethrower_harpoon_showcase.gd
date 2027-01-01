extends SceneTree

# Rendered Vulkan showcase for WEAPON-FLYING-KNIFE-KEYBRAND-FLAMETHROWER-HARPOON:
# 01: Flying Knife (3030), Keybrand (671), Flamethrower (506), Harpoon (160) icons.
# 02: Flying Knife Projectile 491 spinning near a target with blue dust trail.
# 03: Keybrand Projectile 1074 thrown spin + hit dust.
# 04: Flamethrower Projectile 85 ribbon with fire dust on an OnFire3 target.
# 05: Harpoon Projectile 23 spear oriented toward a Bleeding target.
# Run: bash scripts/capture-game.sh flying-knife-keybrand-flamethrower-harpoon \
#   tests/flying_knife_keybrand_flamethrower_harpoon_showcase.gd 1280x720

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
	showcase_root.name = "FlyingKnifeKeybrandFlamethrowerHarpoonShowcaseRoot"
	world.add_child(showcase_root)

func clear_combat() -> void:
	for group_name in [
		"flying_knife_projectile", "keybrand_projectile", "flamethrower_flame",
		"harpoon_projectile", "flying_knife_dust", "keybrand_dust",
		"keybrand_hit_dust", "flamethrower_dust", "flamethrower_smoke",
		"ranged_projectile", "moon_event_enemy", "enemy", "dropped_item",
		"vanilla_dust",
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
	player.ResetFlyingKnifeKeybrandHarpoonForTest()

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
	add_stage_light(aim_origin, Color(0.95, 0.9, 0.82), 3.0)
	add_image("Item_3030", 1.35, aim_origin + FORWARD * 1.4 + up * 1.2 - right * 3.1)
	add_image("Item_671", 1.35, aim_origin + FORWARD * 1.4 + up * 1.2 - right * 1.05)
	add_image("Item_506", 1.35, aim_origin + FORWARD * 1.4 + up * 1.2 + right * 1.05)
	add_image("Item_160", 1.35, aim_origin + FORWARD * 1.4 + up * 1.2 + right * 3.1)
	await physics_frame
	await physics_frame
	await shot("01_flying_knife_keybrand_flamethrower_harpoon_icons")

	# 02: Flying Knife Projectile 491 steering with dust near a target.
	clear_stage()
	add_stage_light(aim_origin, Color(0.55, 0.82, 1.0), 3.0)
	add_stage_light(aim_origin + FORWARD * 2.4, Color(0.55, 0.82, 1.0), 1.8)
	await clear_combat()
	player.UseHeldOverrideForTest = true
	select_item("FlyingKnife")
	player.UseSelectedItem()
	var knife = player.ActiveFlyingKnifeForTest()
	if knife != null:
		knife.set_physics_process(false)
		knife.global_position = aim_origin + FORWARD * 2.1 + Vector3.UP * 0.15
		knife.VelocityPxPerUpdate = FORWARD * 17.0
		knife.StepTicksForTest(2)
	var knife_dummy = spawn_dummy(aim_origin + FORWARD * 2.85 - Vector3.UP * 0.6)
	add_image("Item_3030", 1.0, aim_origin + FORWARD * 2.0 + up * 2.5 - right * 3.6)
	print("Showcase Flying Knife: spawned=%s dust=%s hits=%s dummy_hp=%s" % [
		str(player.FlyingKnifeSpawnedForTest),
		str(knife.DustPuffsSpawned) if knife != null else "none",
		str(knife.HitsRegistered) if knife != null else "none",
		str(knife_dummy.Health.CurrentHealth) if knife_dummy != null else "none"])
	await process_frame
	await process_frame
	await shot("02_flying_knife_projectile_491")

	# 03: Keybrand Projectile 1074 spin + hit dust.
	clear_stage()
	add_stage_light(aim_origin, Color(1.0, 0.84, 0.42), 3.0)
	add_stage_light(aim_origin + FORWARD * 2.2, Color(1.0, 0.84, 0.42), 2.2)
	await clear_combat()
	player.UseHeldOverrideForTest = true
	select_item("Keybrand")
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	player.ProcessKeybrandReleaseForTest()
	var keybrand = player.ActiveKeybrandProjectileForTest()
	if keybrand != null:
		keybrand.set_physics_process(false)
		keybrand.global_position = aim_origin + FORWARD * 1.9 + Vector3.UP * 0.25
		keybrand.VelocityPxPerUpdate = FORWARD * 15.9
		keybrand.StepTicksForTest(3)
		keybrand.global_position = aim_origin + FORWARD * 2.0 + Vector3.UP * 0.2
	var keybrand_dummy = spawn_dummy(aim_origin + FORWARD * 2.35 - Vector3.UP * 0.6)
	if keybrand != null:
		keybrand.StepTicksForTest(1)
	add_image("Item_671", 1.0, aim_origin + FORWARD * 2.0 + up * 2.5 - right * 3.6)
	print("Showcase Keybrand: throws=%s hits=%s spin=%.2f dummy_hp=%s" % [
		str(player.KeybrandProjectilesSpawnedForTest),
		str(keybrand.HitsRegistered) if keybrand != null else "none",
		float(keybrand.SpinRadians) if keybrand != null else 0.0,
		str(keybrand_dummy.Health.CurrentHealth) if keybrand_dummy != null else "none"])
	await process_frame
	await process_frame
	await shot("03_keybrand_projectile_1074")

	# 04: Flamethrower Projectile 85 ribbon with fire dust and OnFire3.
	clear_stage()
	add_stage_light(aim_origin, Color(1.0, 0.55, 0.2), 3.0)
	add_stage_light(aim_origin + FORWARD * 2.6, Color(1.0, 0.55, 0.2), 2.6)
	await clear_combat()
	player.UseHeldOverrideForTest = false
	player.ClearMainInventory()
	player.GiveItem("Gel", 5)
	player.GiveItem("Flamethrower", 1)
	player.SelectItemById("Flamethrower")
	player.ResetUseCooldownForTest()
	player.ResetFlyingKnifeKeybrandHarpoonForTest()
	var flame_dummy = spawn_dummy(aim_origin + FORWARD * 2.3 - Vector3.UP * 0.6)
	player.UseSelectedItem()
	var flames: Array = get_nodes_in_group("flamethrower_flame")
	var flame = flames[0] if flames.size() > 0 else null
	if flame != null:
		flame.set_physics_process(false)
		flame.StepTicksForTest(6)
	add_image("Item_506", 1.0, aim_origin + FORWARD * 2.0 + up * 2.5 - right * 3.6)
	print("Showcase Flamethrower: shots=%s hits=%s localAi0=%s dummy_hp=%s buff=%s dust=%s" % [
		str(player.FlamethrowerShotsFiredForTest),
		str(flame.HitsRegistered) if flame != null else "none",
		str(flame.LocalAi0) if flame != null else "none",
		str(flame_dummy.Health.CurrentHealth) if flame_dummy != null else "none",
		str(flame_dummy.HasDebuff("OnFire3")) if flame_dummy != null else "none",
		str(get_nodes_in_group("flamethrower_dust").size())])
	await process_frame
	await process_frame
	await shot("04_flamethrower_projectile_85")

	# 05: Harpoon Projectile 23 oriented toward a Bleeding target.
	clear_stage()
	add_stage_light(aim_origin, Color(0.65, 0.82, 1.0), 3.0)
	add_stage_light(aim_origin + FORWARD * 2.4, Color(0.65, 0.82, 1.0), 2.0)
	await clear_combat()
	player.UseHeldOverrideForTest = true
	select_item("Harpoon")
	player.UseSelectedItem()
	var harpoon_flags: Array = players_active_harpoons()
	var spear = harpoon_flags[0] if harpoon_flags.size() > 0 else null
	if spear != null:
		spear.set_physics_process(false)
		spear.StepTicksForTest(6)
		spear.VelocityPxPerUpdate = Vector3.ZERO
		spear.global_position = aim_origin + FORWARD * 2.25 + Vector3.UP * 0.25
	var harpoon_dummy = spawn_dummy(aim_origin + FORWARD * 2.55 - Vector3.UP * 0.6)
	if spear != null:
		spear.StepTicksForTest(1)
	add_image("Item_160", 1.0, aim_origin + FORWARD * 2.0 + up * 2.5 - right * 3.6)
	print("Showcase Harpoon: shots=%s hits=%s piercing=%s dummy_hp=%s bleeding=%s" % [
		str(player.HarpoonShotsFiredForTest),
		str(spear.HitsRegistered) if spear != null else "none",
		str(spear.PierceRemaining) if spear != null else "none",
		str(harpoon_dummy.Health.CurrentHealth) if harpoon_dummy != null else "none",
		str(harpoon_dummy.HasDebuff("Bleeding")) if harpoon_dummy != null else "none"])
	await process_frame
	await process_frame
	await shot("05_harpoon_projectile_23")

	print("Flying Knife/Keybrand/Flamethrower/Harpoon showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)

func players_active_harpoons() -> Array:
	var out: Array = []
	for node in get_nodes_in_group("harpoon_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out
