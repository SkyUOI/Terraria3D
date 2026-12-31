extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-WALL-CLIMBING-GEAR:
# 01: ClimbingClaws Item_953, ShoeSpikes Item_975, TigerClimbingGear Item_976,
#     FrogWebbing Item_3996, FrogGear Item_3995.
# 02: player wearing FrogGear with a stone wall pillar, printing spikedBoots/jump stats.
# Run: bash scripts/capture-game.sh accessory-wall-climbing-gear tests/wall_climb_accessories_showcase.gd 1280x720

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
	showcase_root.name = "WallClimbShowcaseRoot"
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

	# 01: five climbing accessory icons.
	player.SetThirdPersonView(false)
	var items := ["Item_953", "Item_975", "Item_976", "Item_3996", "Item_3995"]
	for i in range(items.size()):
		add_image(str(items[i]), 0.9, center + right * (-2.4 + i * 1.2) + up * 0.05)
	await physics_frame
	await physics_frame
	await shot("01_wall_climb_accessory_icons")

	# 02: player wearing FrogGear with a stone wall pillar and stats.
	clear_stage()
	player.SetThirdPersonView(true)
	equip("FrogGear")
	player.RefreshAppearance()
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(0.86, 0.95, 0.86)
	stage_light.light_energy = 4.0
	stage_light.omni_range = 9.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(1.4, 1.8, -2.4)
	# Visual stone wall pillar beside the player on +X (matching the physics wall test).
	var wall_body := StaticBody3D.new()
	var wall_shape := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(0.5, 3.0, 2.5)
	wall_shape.shape = box
	wall_body.add_child(wall_shape)
	var wall_mesh := MeshInstance3D.new()
	var box_mesh := BoxMesh.new()
	box_mesh.size = box.size
	wall_mesh.mesh = box_mesh
	var wall_mat := StandardMaterial3D.new()
	wall_mat.albedo_color = Color(0.35, 0.38, 0.45)
	wall_mesh.material_override = wall_mat
	wall_body.add_child(wall_mesh)
	showcase_root.add_child(wall_body)
	wall_body.global_position = stage + Vector3(1.05, 1.2, 0.0)
	for i in range(items.size()):
		add_image(str(items[i]), 0.4,
			stage + right * (-1.6 + i * 0.8) + up * 1.45 + Vector3(0, 0, -0.2))
	await process_frame
	await process_frame
	print("SpikedBoots=%d AutoJump=%s JumpSpeedBoost=%.1f ExtraFall=%d FlipperSwim=%s" % [
		int(player.SpikedBootsCount), str(player.ClimbingAutoJumpActive),
		float(player.ClimbingJumpSpeedBoostPx), int(player.ClimbingExtraFallBlocks),
		str(player.HasFlipperSwim)])
	await shot("02_frog_gear_wall_and_stats")

	print("Wall climb accessories showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
