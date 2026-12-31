extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-HORSESHOE-BALLOON-DOUBLEJUMP:
# 01: LuckyHorseshoe Item_158, ObsidianHorseshoe Item_396, CloudinaBalloon Item_399,
#     BlizzardinaBottle Item_987, BlizzardinaBalloon Item_1163, SandstorminaBottle Item_857,
#     SandstorminaBalloon Item_983, FartinaJar Item_1724, FartInABalloon Item_1863,
#     TsunamiInABottle Item_3201, SharkronBalloon Item_3241, BundleofBalloons Item_1164,
#     Blue/White/Yellow Horseshoe Balloons Item_1250/1251/1252, Green/Pink Horseshoe Balloons
#     Item_3250/3252, HorseshoeBundle Item_5331.
# 02: player wearing HorseshoeBundle with live noFall/luck/jump/double-jump stats.
# Run: bash scripts/capture-game.sh accessory-horseshoe-balloon-doublejump tests/double_jump_accessories_showcase.gd 1280x720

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
	showcase_root.name = "DoubleJumpShowcaseRoot"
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
	player.ClearDoubleJumpOptionsForTest()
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

	# 01: 18 horseshoe/balloon icons in 6x3 grid.
	player.SetThirdPersonView(false)
	var items := [
		"Item_158", "Item_396", "Item_399", "Item_987", "Item_1163", "Item_857",
		"Item_983", "Item_1724", "Item_1863", "Item_3201", "Item_3241", "Item_1164",
		"Item_1250", "Item_1251", "Item_1252", "Item_3250", "Item_3252", "Item_5331"
	]
	for i in range(items.size()):
		var col := i % 6
		var row := i / 6
		add_image(str(items[i]), 0.58,
			center + right * (-2.75 + col * 1.1) + up * (1.05 - row * 1.05))
	await physics_frame
	await physics_frame
	await shot("01_double_jump_icons")

	# 02: player wearing HorseshoeBundle + gallery and stats.
	clear_stage()
	player.SetThirdPersonView(true)
	equip("HorseshoeBundle")
	player.RefreshDoubleJumpOptionsForTest()
	player.RefreshAppearance()
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(0.86, 0.93, 1.0)
	stage_light.light_energy = 4.0
	stage_light.omni_range = 9.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(1.4, 1.8, -2.4)
	for i in range(items.size()):
		var col := i % 6
		var row := i / 6
		add_image(str(items[i]), 0.28,
			stage + right * (-1.65 + col * 0.66) + up * (1.7 - row * 0.48) + Vector3(0, 0, -0.2))
	await process_frame
	await process_frame
	print("NoFall=%s LuckyHorseshoe=%s JumpBoost=%s Cloud=%s Sandstorm=%s Blizzard=%s Options=%d" % [
		str(player.NoFallDamageActive), str(player.HasLuckyHorseshoeEffect),
		str(player.BootJumpBoostActive), str(player.HasCloudDoubleJumpOption),
		str(player.HasSandstormDoubleJumpOption), str(player.HasBlizzardDoubleJumpOption),
		int(player.RemainingDoubleJumpOptionsForTest)])
	await shot("02_horseshoe_bundle_player_and_stats")

	print("Double jump accessories showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
