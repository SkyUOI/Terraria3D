extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-RETALIATION-CLOAK-NECKLACE:
# - Accessory icons (StarCloak/CrossNecklace/StarVeil/HoneyComb/BeeCloak/
#   PanicNecklace/SweetheartNecklace/ManaCloak/StingerNecklace/SweetBarb/
#   DruidicSerpentCloak/CrossedHeartNecklace) + Buff_48/Buff_63 + star sprites.
# - Live damage-trigger staging: StarCloak 726 falling stars, HoneyComb bees,
#   Panic + Honey buff HUD around a Target Dummy.
# Run: bash scripts/capture-game.sh accessory-retaliation-cloak-necklace tests/retaliation_necklaces_showcase.gd 1280x720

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
	showcase_root.name = "RetaliationNecklacesShowcaseRoot"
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
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3(0.0, 0.0, -1.0)
	player.UseHeldOverrideForTest = false
	player.SetThirdPersonView(true)
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearAllBuffsForTest()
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

	# 01: accessory icons + buff icons + falling star sprites.
	var accessories := [532, 554, 862, 1132, 1247, 1290, 1578, 4001, 4007, 6184, 6186, 6187]
	for i in range(accessories.size()):
		var col := i % 6
		var row := i / 6
		add_item_icon(int(accessories[i]), 2.2,
			center + right * (-8.4 + col * 2.65) + up * (1.7 - row * 2.3))
	var star_ids := [723, 724, 725, 726, 1133]
	for i in range(star_ids.size()):
		add_image("Projectile_%d" % int(star_ids[i]), 1.5,
			center + right * (-4.5 + i * 1.5) - up * 2.9)
	add_image("Buff_48", 1.5, center + right * 4.8 - up * 2.9)
	add_image("Buff_63", 1.5, center + right * 6.2 - up * 2.9)
	await physics_frame
	await physics_frame
	await shot("01_retaliation_accessory_icons")

	# 02: live trigger: StarCloak stars + HoneyComb bees + Panic/Honey buff HUD.
	clear_stage()
	for item_id in ["StarCloak", "HoneyComb", "PanicNecklace", "CrossNecklace"]:
		player.GiveItem(str(item_id), 1)
		player.EquipAccessory(str(item_id))
	player.RetaliationBeeCountOverrideForTest = 3
	player.ResetDamageInvincibilityForTest()
	player.Health = 1000000
	player.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	await process_frame
	await process_frame
	var target_center := center + right * 4.2 + up * 0.1
	add_item_icon(3202, 2.8, target_center)
	var light := OmniLight3D.new()
	light.light_color = Color(1.0, 0.86, 0.5)
	light.light_energy = 2.3
	light.omni_range = 7.0
	light.shadow_enabled = false
	showcase_root.add_child(light)
	light.global_position = target_center
	var stars: Array = []
	for node in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and str(node.SourceItemId) == "StarCloak":
			stars.append(node)
	var star_starts := [
		Vector3(-8.0, 3.4, 0.8), Vector3(-6.0, 5.0, 0.3), Vector3(-3.7, 2.2, 1.1),
	]
	for i in range(stars.size()):
		var star = stars[i]
		if is_instance_valid(star):
			star.set_physics_process(false)
			var start: Vector3 = center + star_starts[i % star_starts.size()]
			star.global_position = start
			star.Velocity = (target_center - start).normalized() * 43.0
	var bees: Array = []
	for node in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and str(node.SourceItemId) == "HoneyComb":
			bees.append(node)
	var bee_starts := [
		Vector3(-1.0, -2.2, 0.7), Vector3(-2.3, -0.9, 0.1), Vector3(-0.8, 1.6, 0.6),
	]
	for i in range(bees.size()):
		var bee = bees[i]
		if is_instance_valid(bee):
			bee.set_physics_process(false)
			bee.global_position = center + bee_starts[i % bee_starts.size()]
	add_item_icon(532, 1.8, center + right * -9.0 + up * 2.2)
	add_item_icon(1132, 1.8, center + right * -9.0 + up * 0.2)
	add_item_icon(1290, 1.8, center + right * -9.0 + up * -1.8)
	await physics_frame
	await physics_frame
	for i in range(stars.size()):
		var star = stars[i]
		if is_instance_valid(star):
			star.set_physics_process(false)
			var start: Vector3 = center + star_starts[i % star_starts.size()]
			star.global_position = start
			star.Velocity = (target_center - start).normalized() * 43.0
	for i in range(bees.size()):
		var bee = bees[i]
		if is_instance_valid(bee):
			bee.set_physics_process(false)
			bee.global_position = center + bee_starts[i % bee_starts.size()]
	await shot("02_retaliation_stars_bees_hud")
	print("Retaliation necklaces showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
