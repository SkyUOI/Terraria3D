extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-MANA-FLOWER-CUFFS-MAGNET:
# 01: Mana Flower Item_555, Magnet Flower Item_4000, Arcane Flower Item_3991,
#     Celestial Magnet Item_2219, Celestial Emblem Item_2220, Magic Cuffs Item_1595,
#     Celestial Cuffs Item_2221.
# 02: player wearing Arcane Flower + Celestial Cuffs with live mana stats.
# Run: bash scripts/capture-game.sh accessory-mana-flower-cuffs tests/mana_accessories_showcase.gd 1280x720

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
	showcase_root.name = "ManaAccessoriesShowcaseRoot"
	world.add_child(showcase_root)

func equip(item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.EquipAccessory(item_id):
		push_error("EquipAccessory failed: " + item_id)
	player.ClearMainInventory()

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
	player.ResetManaAccessoriesTestState()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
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

	# 01: seven mana accessory icons in two rows (4 + 3).
	player.SetThirdPersonView(false)
	var items := ["Item_555", "Item_4000", "Item_3991", "Item_2219", "Item_2220", "Item_1595", "Item_2221"]
	for i in range(items.size()):
		if i < 4:
			add_image(str(items[i]), 0.8, center + right * (-2.25 + i * 1.5) + up * 0.55)
		else:
			add_image(str(items[i]), 0.8, center + right * (-1.5 + (i - 4) * 1.5) + up * (-0.62))
	await physics_frame
	await physics_frame
	await shot("01_mana_accessory_icons")

	# 02: player wearing Arcane Flower + Celestial Cuffs with stats and icon rows.
	clear_stage()
	player.SetThirdPersonView(true)
	equip("ArcaneFlower")
	equip("CelestialCuffs")
	player.RefreshAppearance()
	player.ClearMainInventory()
	player.GiveItem("DiamondStaff", 1)
	player.SelectHotbarSlot(0)
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(0.82, 0.88, 1.0)
	stage_light.light_energy = 4.0
	stage_light.omni_range = 9.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(1.4, 1.8, -2.4)
	for i in range(items.size()):
		if i < 4:
			add_image(str(items[i]), 0.32, stage + right * (-1.65 + i * 1.1) + up * 1.7 + Vector3(0, 0, -0.2))
		else:
			add_image(str(items[i]), 0.32, stage + right * (-1.1 + (i - 4) * 1.1) + up * 1.3 + Vector3(0, 0, -0.2))
	await process_frame
	await process_frame
	print("ManaFlower=%s ManaMagnet=%s MagicCuffs=%s MaxMana=%d ManaCostMult=%.2f MagicDmg=%.2f MagicCrit=%d AggroReduction=%d" % [
		str(player.HasManaFlowerAccessory), str(player.HasManaMagnetAccessory),
		str(player.HasMagicCuffsAccessory), int(player.EffectiveMaxMana),
		float(player.ManaCostMultiplier), float(player.MagicDamageMultiplier),
		int(player.MagicCritChance), int(player.AggroReduction)])
	await shot("02_arcane_flower_celestial_cuffs_player_and_stats")

	print("Mana accessories showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
