extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-FIRE-LAVA-PROTECTION:
# 01: Obsidian Skull 193, Obsidian Shield 397, Ankh Shield 1613, Lava Charm 906,
#     Obsidian Rose 1323, Magma Skull 3999, Molten Skull Rose 4003, Obsidian Skull Rose 4004,
#     Molten Charm 4038, Lava Waders 908, Terraspark Boots 5000, Water Walking Boots 863,
#     Obsidian Water Walking Boots 907 + Burning Buff_67.
# 02: Lava Waders + Ankh Shield stage (lavaMax 420, lavaRose, fireWalk, all-liquid walking).
# 03: Burning debuff HUD stage (Buff_67 icon).
# Run: bash scripts/capture-game.sh accessory-fire-lava-protection tests/fire_lava_protection_showcase.gd 1280x720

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
	showcase_root.name = "FireLavaProtectionShowcaseRoot"
	world.add_child(showcase_root)

func _equip_list(item_ids: Array) -> void:
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearAllBuffsForTest()
	for item_id in item_ids:
		player.GiveItem(str(item_id), 1)
		if not player.EquipAccessory(str(item_id)):
			push_error("Equip accessory failed: " + str(item_id))
	player.ResetLavaProtectionForTest()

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
	player.set_physics_process(false)
	player.SetThirdPersonView(true)
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearAllBuffsForTest()
	player.ResetLavaProtectionForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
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

	# 01: icons + Burning buff icon.
	player.SetThirdPersonView(false)
	var items := ["Item_193", "Item_397", "Item_1613", "Item_906", "Item_1323",
		"Item_3999", "Item_4003", "Item_4004", "Item_4038", "Item_908",
		"Item_5000", "Item_863", "Item_907"]
	for i in range(items.size()):
		var col := i % 5
		var row := i / 5
		add_image(str(items[i]), 0.78,
			center + right * (-2.5 + col * 1.25) + up * (1.25 - row * 1.35))
	add_image("Buff_67", 0.65, center + up * -2.55)
	await physics_frame
	await physics_frame
	await shot("01_fire_lava_protection_icons")

	# 02: Lava Waders + Ankh Shield stage.
	clear_stage()
	player.SetThirdPersonView(true)
	_equip_list(["LavaWaders", "AnkhShield"])
	player.RefreshAppearance()
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(1.0, 0.72, 0.45)
	stage_light.light_energy = 4.2
	stage_light.omni_range = 9.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(1.4, 1.8, -2.4)
	await process_frame
	await process_frame
	print("LavaWaders lavaMax=%d fireWalk=%s lavaRose=%s waterWalk=%s lavaWalk=%s" % [
		int(player.LavaMaxTicks), str(player.FireWalkActive), str(player.LavaRoseActive),
		str(player.WaterWalkingActive), str(player.SupportsLavaWalkingSurface)])
	await shot("02_lava_waders_ankh_shield_stage")

	# 03: Burning debuff HUD (Buff_67).
	_equip_list(["ObsidianShield"])
	player.RefreshAppearance()
	player.ApplyBuff("Burning", 0.33333334)
	stage_light.light_color = Color(1.0, 0.5, 0.25)
	stage_light.light_energy = 3.4
	await process_frame
	await process_frame
	print("Burning active=%s hotTileFireWalk=%s" % [
		str(player.HasBuff("Burning")), str(player.FireWalkActive)])
	await shot("03_burning_buff_hud_stage")

	print("Fire lava protection showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
