extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-BRAIN-SPORESAC-SHIELD-KNOCKBACK:
# 01: Brain of Confusion 3223, Spore Sac 3336, noKnockback shields (Cobalt 156,
#     Obsidian 397, Paladin 938, Frozen 3997, Hero 3998, Ankh 1613) + Buff_321.
# 02: Brain of Confusion dodge -> Buff 321 HUD + Projectile 565 cloud + Frozen Shield.
# 03: Spore Sac spawning Projectile 567/568 spores around the player.
# Run: bash scripts/capture-game.sh accessory-brain-sporesac-shield-knockback tests/brain_spore_shield_showcase.gd 1280x720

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
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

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
	showcase_root.name = "BrainSporeShieldShowcaseRoot"
	world.add_child(showcase_root)

func _equip_list(item_ids: Array) -> void:
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearAllBuffsForTest()
	for item_id in item_ids:
		player.GiveItem(str(item_id), 1)
		if not player.EquipAccessory(str(item_id)):
			push_error("Equip accessory failed: " + str(item_id))
	player.RefreshIceBarrierStateForTest()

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
	player.Health = 1000000
	player.HealthMax = 1000000
	player.Godmode = false
	player.IncomingDamageVarianceRollOverrideForTest = 0
	player.set_physics_process(false)
	player.SetThirdPersonView(true)
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearAllBuffsForTest()
	player.ResetBrainOfConfusionStateForTest()
	player.ResetSporeSacStateForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	player.RefreshIceBarrierStateForTest()
	player.RefreshAppearance()
	await process_frame
	var cam := Camera3D.new()
	cam.fov = 40.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 1.35, -6.2)
	cam.look_at(stage + Vector3(0.0, 0.75, 0.0), Vector3.UP)
	await process_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var center := cam.global_position + fwd * 8.0
	clear_stage()

	# 01: icons + Buff_321.
	player.SetThirdPersonView(false)
	var items := ["Item_3223", "Item_3336", "Item_156", "Item_397",
		"Item_938", "Item_3997", "Item_3998", "Item_1613"]
	for i in range(items.size()):
		var col := i % 4
		var row := i / 4
		add_image(str(items[i]), 0.95,
			center + right * (-2.1 + col * 1.4) + up * (0.75 - row * 1.5))
	add_image("Buff_321", 0.7, center + up * -2.25)
	await physics_frame
	await physics_frame
	await shot("01_brain_spore_shield_icons")

	# 02: Brain of Confusion dodge -> Buff 321 + Projectile 565 cloud + Frozen Shield.
	clear_stage()
	player.SetThirdPersonView(true)
	_equip_list(["BrainOfConfusion", "FrozenShield"])
	player.Health = 1000000
	player.BrainOfConfusionDodgeRollOverrideForTest = 0
	player.ResetDamageInvincibilityForTest()
	player.TakeDamage(100, Vector3.ZERO, 0.0, 0)
	player.ProcessBuffsForTest(0.0)
	player.RefreshAppearance()
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(0.86, 0.9, 1.0)
	stage_light.light_energy = 4.0
	stage_light.omni_range = 9.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(1.4, 1.8, -2.4)
	await process_frame
	await process_frame
	print("Brain dodges=%d buff=%s crit=%d summon=%.1f clouds=%d" % [
		int(player.BrainOfConfusionDodges), str(player.BrainOfConfusionBuffActive),
		int(player.MeleeCritChance), float(player.SummonDamageMultiplier),
		int(player.BrainOfConfusionCloudsSpawned)])
	await shot("02_brain_confusion_dodge_hud")

	# 03: Spore Sac spores around the player.
	_equip_list(["SporeSac"])
	player.ResetSporeSacStateForTest()
	player.ForceSporeSacSpawnAtForTest(stage + right * 1.8 + up * 0.6, 567)
	player.ForceSporeSacSpawnAtForTest(stage + right * -1.6 + up * 1.0, 568)
	player.ForceSporeSacSpawnAtForTest(stage + right * 0.2 + up * 2.1, 567)
	stage_light.light_color = Color(0.85, 1.0, 0.78)
	stage_light.light_energy = 3.4
	await process_frame
	await process_frame
	print("SporeSac active=%d spawned=%d" % [
		int(player.SporeSacActiveSporeCount), int(player.SporeSacSporesSpawned)])
	await shot("03_spore_sac_spores_stage")

	print("Brain spore shield showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
