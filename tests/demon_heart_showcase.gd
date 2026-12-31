extends SceneTree

# Rendered Vulkan showcase for CONSUMABLE-DEMON-HEART-EXTRA-SLOTS:
# 01: Demon Heart Item_3335 icon.
# 02: Classic inventory equipment panel (5 accessory rows; rows 8/9 hidden).
# 03: Expert + Demon Heart (6 accessory rows; row 8 visible).
# 04: Master without Demon Heart (6 rows; Master slot row 9 packed below row 7).
# 05: Master + Demon Heart (7 accessory rows; rows 8 and 9 visible).
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var showcase_root: Node3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var win := DisplayServer.window_get_size()
	var suffix := "%dx%d" % [win.x, win.y]
	root.get_texture().get_image().save_png(output.path_join(file_name + "_" + suffix + ".png"))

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
	showcase_root.name = "DemonHeartShowcaseRoot"
	world.add_child(showcase_root)

func equip_list(ids: Array) -> void:
	player.ClearMainInventory()
	player.ClearEquippedGear()
	for item_id in ids:
		player.GiveItem(str(item_id), 1)
		if not player.EquipAccessory(str(item_id)):
			push_error("EquipAccessory failed: " + str(item_id))
		player.ClearMainInventory()
	player.RefreshAppearance()

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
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
	player.Health = 400
	player.HealthMax = 400
	player.set_physics_process(false)
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.ResetDemonHeartForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.SetThirdPersonView(true)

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
	clear_stage()

	# 01: Demon Heart icon in front of the player.
	add_image("Item_3335", 1.0, stage + Vector3(0.0, 0.8, -2.0))
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(0.95, 0.82, 0.85)
	stage_light.light_energy = 4.0
	stage_light.omni_range = 9.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(1.4, 1.8, -2.4)
	await shot("01_demon_heart_icon")

	# 02: Classic 5 accessory rows.
	clear_stage()
	ui.visible = true
	await create_timer(1.0).timeout
	equip_list(["HermesBoots", "CloudInABottle", "BandOfRegeneration", "FeralClaws", "TitanGlove"])
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	print("Classic: extraRows=%d usable=%d defense=%d" % [
		int(player.ExtraAccessoryRowsVisible), int(player.UsableAccessorySlotCountForTest),
		int(player.EffectiveDefense)])
	await shot("02_classic_5_accessories")

	# 03: Expert + Demon Heart adds row 8 (6 accessories).
	world.SetWorldDifficulty("Expert")
	player.RestoreExtraAccessory(true)
	equip_list(["HermesBoots", "CloudInABottle", "BandOfRegeneration", "FeralClaws", "TitanGlove",
		"FleshKnuckles"])
	ui.RefreshAllHud()
	await process_frame
	print("Expert+DemonHeart: extraRows=%d usable=%d slot5=%s defense=%d" % [
		int(player.ExtraAccessoryRowsVisible), int(player.UsableAccessorySlotCountForTest),
		str(player.EquippedAccessoryItemForTest(5, false)), int(player.EffectiveDefense)])
	await shot("03_expert_demon_heart_6_accessories")

	# 04: Master without Demon Heart: row 9 packs below row 7.
	player.ResetDemonHeartForTest()
	world.SetWorldDifficulty("Master")
	equip_list(["HermesBoots", "CloudInABottle", "BandOfRegeneration", "FeralClaws", "TitanGlove",
		"FleshKnuckles"])
	ui.RefreshAllHud()
	await process_frame
	print("Master: extraRows=%d usable=%d slot5='%s' slot6=%s defense=%d" % [
		int(player.ExtraAccessoryRowsVisible), int(player.UsableAccessorySlotCountForTest),
		str(player.EquippedAccessoryItemForTest(5, false)),
		str(player.EquippedAccessoryItemForTest(6, false)), int(player.EffectiveDefense)])
	await shot("04_master_master_slot_6_accessories")

	# 05: Master + Demon Heart: both extra rows visible (7 accessories).
	player.RestoreExtraAccessory(true)
	equip_list(["HermesBoots", "CloudInABottle", "BandOfRegeneration", "FeralClaws", "TitanGlove",
		"FleshKnuckles", "MagicCuffs"])
	ui.RefreshAllHud()
	await process_frame
	print("Master+DemonHeart: extraRows=%d usable=%d slot5=%s slot6=%s defense=%d" % [
		int(player.ExtraAccessoryRowsVisible), int(player.UsableAccessorySlotCountForTest),
		str(player.EquippedAccessoryItemForTest(5, false)),
		str(player.EquippedAccessoryItemForTest(6, false)), int(player.EffectiveDefense)])
	await shot("05_master_demon_heart_7_accessories")

	print("Demon Heart extra slots showcase complete.")
	ui.SetPlayerInventoryOpen(false)
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
