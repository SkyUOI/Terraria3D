extends SceneTree

# Rendered Vulkan showcase for WEAPON-THROWN-POISONED-BONE-SHADOWFLAME:
# 01: Poisoned Knife Item_287, Bone Throwing Knife Item_3379, Shadowflame Knife Item_3054.
# 02: staged Projectile 54 (Poisoned Knife), Projectile 599 (Bone Throwing Knife) and
#     Projectile 497 (Shadowflame Knife) around the player.
# Run: bash scripts/capture-game.sh thrown-knives-poisoned-bone-shadowflame tests/thrown_knives_poisoned_bone_shadowflame_showcase.gd 1280x720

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
	showcase_root.name = "ThrownKnivesShowcaseRoot"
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
	player.ResetThrownConsumablesForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	var stage: Vector3 = player.global_position + Vector3(0.0, 42.0, -8.0)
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

	# 01: three item icons.
	player.SetThirdPersonView(false)
	var items := ["Item_287", "Item_3379", "Item_3054"]
	for i in range(items.size()):
		add_image(str(items[i]), 0.85, center + right * (-1.75 + i * 1.75) + up * 0.05)
	await physics_frame
	await physics_frame
	await shot("01_poisoned_bone_shadowflame_knife_icons")

	# 02: staged thrown knife projectiles.
	clear_stage()
	player.SetThirdPersonView(true)
	player.ClearMainInventory()
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(0.82, 0.88, 0.92)
	stage_light.light_energy = 3.8
	stage_light.omni_range = 9.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(0.4, 2.0, -2.4)

	var pk = player.ThrowThrownConsumableForTest(
		"PoisonedKnife", stage + right * -1.85 + up * 1.48 + fwd * 0.35, Vector3.RIGHT, 14, 0)
	if pk != null:
		pk.set_physics_process(false)
		pk.global_position = stage + right * -1.85 + up * 1.48 + fwd * 0.35
	var bd = player.ThrowThrownConsumableForTest(
		"BoneDagger", stage + right * 1.85 + up * 1.48 + fwd * 0.35, Vector3.LEFT, 14, 0)
	if bd != null:
		bd.set_physics_process(false)
		bd.global_position = stage + right * 1.85 + up * 1.48 + fwd * 0.35

	player.GiveItem("ShadowFlameKnife", 1)
	player.SelectItemById("ShadowFlameKnife")
	player.UseSelectedItem()
	await process_frame
	for node in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and str(node.SourceItemId) == "ShadowFlameKnife":
			node.set_physics_process(false)
			node.global_position = stage + right * 0.15 + up * 1.55 + fwd * 0.45
	await process_frame
	await process_frame
	print("Thrown knives staged Poisoned=%s Bone=%s Shadowflame=%s" % [
		str(pk.SpriteName) if pk != null else "",
		str(bd.SpriteName) if bd != null else "",
		"Projectile_497"])
	await shot("02_poisoned_bone_shadowflame_knives_projectiles")

	print("Thrown knives showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
