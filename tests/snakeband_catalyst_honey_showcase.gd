extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-SNAKEBAND-CATALYST-HONEY:
# - Icons: SnakeBand 6157, OuroborosRing 6162, DruidicSerpentCloak 6186,
#   CatalystBand 6185, PhilosophersStone 535, CharmofMyths 860, SilverBracer 6156,
#   MobiusStrip 6158, WickedArmlet 6159, TwilightGrasp 6163.
# - Live HUD stage: CatalystBand/Philosopher's Stone 45s Potion Sickness + Honey buff.
# Run: bash scripts/capture-game.sh accessory-snakeband-catalyst-honey tests/snakeband_catalyst_honey_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var showcase_root: Node3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.3).timeout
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

func add_item_icon(item_id: int, max_size: float, pos: Vector3) -> void:
	add_image("Item_%d" % item_id, max_size, pos)

func clear_stage() -> void:
	if showcase_root != null and is_instance_valid(showcase_root):
		showcase_root.queue_free()
	showcase_root = Node3D.new()
	showcase_root.name = "SnakeBandCatalystHoneyShowcaseRoot"
	world.add_child(showcase_root)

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
	player.set_physics_process(false)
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
	player.Mana = 500
	player.ManaMax = 500
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3(0.0, 0.0, -1.0)
	player.UseHeldOverrideForTest = false
	player.SetThirdPersonView(true)
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearAllBuffsForTest()
	player.ResetSnakeBandStateForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await physics_frame
	await physics_frame
	var cam: Camera3D = root.get_camera_3d()
	cam.global_position = player.global_position + Vector3(0.0, 90.0, 2.5)
	cam.look_at(cam.global_position + Vector3(0.0, 0.0, -10.0), Vector3.UP)
	await physics_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var center := cam.global_position + fwd * 12.0
	clear_stage()

	# 01: accessory icons + related buff icons.
	var accessories := [6157, 6162, 6186, 6185, 535, 860, 6156, 6158, 6159, 6163]
	for i in range(accessories.size()):
		var col := i % 5
		var row := i / 5
		add_item_icon(int(accessories[i]), 2.3,
			center + right * (-5.2 + col * 2.6) + up * (1.4 - row * 2.5))
	add_image("Buff_48", 1.5, center + right * -2.4 - up * 2.9)
	add_image("Buff_21", 1.5, center + right * -0.6 - up * 2.9)
	add_image("Buff_20", 1.5, center + right * 1.2 - up * 2.9)
	await physics_frame
	await physics_frame
	await shot("01_snakeband_catalyst_honey_icons")

	# 02: live HUD with CatalystBand Potion Sickness (45s) + Honey buff.
	clear_stage()
	for item_id in ["CatalystBand", "HoneyComb", "SnakeBand", "SilverBracer"]:
		player.GiveItem(str(item_id), 1)
		player.EquipAccessory(str(item_id))
	player.Health = 500
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("HealingPotion", 1)
	player.SelectItemById("HealingPotion")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await process_frame
	await process_frame
	# Trigger Honey buff/bees via damage without killing player.
	player.ResetDamageInvincibilityForTest()
	player.Health = 500
	player.TakeDamage(10, Vector3.ZERO, 0.0, 0)
	await process_frame
	await process_frame
	var target_center := center + right * 4.2 + up * 0.0
	add_item_icon(3202, 2.8, target_center)
	add_item_icon(6185, 1.9, center + right * -6.0 + up * 1.7)
	add_item_icon(535, 1.9, center + right * -6.0 + up * -0.2)
	add_item_icon(6157, 1.9, center + right * -6.0 + up * -2.1)
	var light := OmniLight3D.new()
	light.light_color = Color(0.9, 0.82, 0.55)
	light.light_energy = 2.0
	light.omni_range = 6.0
	light.shadow_enabled = false
	showcase_root.add_child(light)
	light.global_position = target_center
	await physics_frame
	await physics_frame
	await shot("02_catalyst_honey_hud_stage")
	print("Snake Band catalyst honey showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
