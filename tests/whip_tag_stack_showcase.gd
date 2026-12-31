extends SceneTree

# Rendered Vulkan showcase for WHIP-TAG-STACK-FOLLOWUP:
# - Icons: LeatherWhip, MaceWhip, BoneWhip + SilverBracer, SnakeBand, MobiusStrip,
#   WickedArmlet, TwilightGrasp, CharmofMyths.
# - Live stage: SnakeBand + SilverBracer equipped, two whip tags applied to a dummy.
# Run: bash scripts/capture-game.sh whip-tag-stack-followup tests/whip_tag_stack_showcase.gd 1280x720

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

func clear_stage() -> void:
	if showcase_root != null and is_instance_valid(showcase_root):
		showcase_root.queue_free()
	showcase_root = Node3D.new()
	showcase_root.name = "WhipTagStackShowcaseRoot"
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
	player.ResetSnakeBandStateForTest()
	player.ResetAccessoryTagStackForTest()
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

	# 01: whip + tag stack accessory icons.
	var images := [
		"Item_4672", "Item_4679", "Item_5074", "Item_6156", "Item_6157",
		"Item_6158", "Item_6159", "Item_6163", "Item_860",
	]
	for i in range(images.size()):
		var col := i % 5
		var row := i / 5
		add_image(str(images[i]), 2.3,
			center + right * (-5.2 + col * 2.6) + up * (1.2 - row * 2.5))
	await physics_frame
	await physics_frame
	await shot("01_whip_tag_stack_icons")

	# 02: live stage: SnakeBand + SilverBracer applies two stacked whip tags.
	clear_stage()
	for item_id in ["SnakeBand", "SilverBracer", "CharmofMyths"]:
		player.GiveItem(str(item_id), 1)
		player.EquipAccessory(str(item_id))
	player.ClearMainInventory()
	player.SetMainSlotForTest(0, "MaceWhip", 1, 0)
	player.SetMainSlotForTest(1, "LeatherWhip", 1, 0)
	player.SelectHotbarSlot(0)
	player.ResetUseCooldownForTest()
	var target_center := center + right * 4.2 + up * 0.1
	player.UseSelectedItem()
	await process_frame
	await process_frame
	add_image("Item_3202", 2.8, target_center)
	add_image("Item_4679", 1.8, center + right * -6.2 + up * 1.8)
	add_image("Item_4672", 1.8, center + right * -6.2 + up * 0.0)
	add_image("Item_6157", 1.8, center + right * -6.2 + up * -1.8)
	add_image("Item_6156", 1.8, center + right * -8.0 + up * 0.9)
	add_image("Item_860", 1.8, center + right * -8.0 + up * -0.9)
	var light := OmniLight3D.new()
	light.light_color = Color(1.0, 0.8, 0.45)
	light.light_energy = 2.0
	light.omni_range = 6.0
	light.shadow_enabled = false
	showcase_root.add_child(light)
	light.global_position = target_center
	await physics_frame
	await physics_frame
	await shot("02_whip_tag_stack_stage")
	print("Whip tag stack showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
