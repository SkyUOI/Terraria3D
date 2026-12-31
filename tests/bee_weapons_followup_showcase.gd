extends SceneTree

# Rendered Vulkan showcase for WEAPON-BEES-KNEES-BEENADE-HORNET-STAFF:
# 01: Bee's Knees Item_2888, Beenade Item_1130, Hornet Staff Item_2364, Hive Pack Item_3333.
# 02: player wearing Hive Pack with Hornet minion (Projectile 373), Bee's Knees arrow 469,
#     Beenade 183, Hornet stinger 374 and Projectile 181/566/189 bees.
# Run: bash scripts/capture-game.sh bee-weapons-followup tests/bee_weapons_followup_showcase.gd 1280x720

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
	showcase_root.name = "BeeFollowupShowcaseRoot"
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
	player.ResetBeeWeaponsForTest()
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

	# 01: four item icons.
	player.SetThirdPersonView(false)
	var items := ["Item_2888", "Item_1130", "Item_2364", "Item_3333"]
	for i in range(items.size()):
		add_image(str(items[i]), 0.82, center + right * (-2.15 + i * 1.43) + up * 0.05)
	await physics_frame
	await physics_frame
	await shot("01_bees_knees_beenade_hornet_staff_icons")

	# 02: player wearing Hive Pack with hornet minion and all bee projectiles.
	clear_stage()
	player.SetThirdPersonView(true)
	equip("HiveBackpack")
	player.RefreshAppearance()
	player.ClearMainInventory()
	player.GiveItem("HornetStaff", 1)
	player.SelectHotbarSlot(0)
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(1.0, 0.9, 0.68)
	stage_light.light_energy = 4.0
	stage_light.omni_range = 9.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(1.4, 1.8, -2.4)
	for i in range(items.size()):
		add_image(str(items[i]), 0.34,
			stage + right * (-1.65 + i * 1.1) + up * 1.48 + fwd * 0.15)

	var hornet = player.SpawnPlayerMinion("HornetStaff", 12)
	if hornet != null:
		hornet.set_physics_process(false)
		hornet.global_position = stage + right * 1.25 + up * 1.05 + fwd * 0.25

	# Bee's Knees arrow 469 pointed to the right.
	var arrow = player.SpawnSpecialArrowProjectileForShowcase(
		469, stage + right * -1.75 + up * 0.55 + fwd * 0.2, right * 20.625, 28)
	if arrow != null:
		await physics_frame
		arrow.set_physics_process(false)
		arrow.global_position = stage + right * -1.75 + up * 0.55 + fwd * 0.2

	# Projectiles 183 Beenade, 374 Hornet stinger, 181/566/189 bees.
	var beenade = player.SpawnBeenadeForShowcase(
		stage + right * 1.9 + up * 0.15 + fwd * 0.2, right)
	if beenade != null:
		_stage_node(beenade, stage + right * 1.9 + up * 0.15 + fwd * 0.2)
	var stinger = player.SpawnHornetStingerForShowcase(
		stage + right * 0.85 + up * 0.2 + fwd * 0.45, right)
	if stinger != null:
		_stage_node(stinger, stage + right * 0.85 + up * 0.2 + fwd * 0.45)
	var weak_bee = player.SpawnBeeProjectileForTest(
		181, stage, right, 6.0, 15, 0.25, "BeesKnees")
	if weak_bee != null:
		_stage_node(weak_bee, stage + right * -0.65 + up * 0.25 + fwd * 0.35)
	var strong_bee = player.SpawnBeeProjectileForTest(
		566, stage, right, 6.8, 17, 0.775, "Beenade")
	if strong_bee != null:
		_stage_node(strong_bee, stage + right * -1.25 + up * 0.95 + fwd * 0.42)
	var wasp = player.SpawnBeeProjectileForTest(
		189, stage, right, 9.0, 36, 0.25, "WaspGun")
	if wasp != null:
		_stage_node(wasp, stage + right * 0.1 + up * 0.95 + fwd * 0.55)
	await process_frame
	await process_frame
	print("StrongBees=%s HornetKind=%s BeeShots=%d" % [
		str(player.StrongBeesActive), str(hornet.MinionKind) if hornet != null else "",
		int(player.BeeProjectilesSpawnedForTest)])
	await shot("02_bees_knees_beenade_hornet_minion_projectiles")

	print("Bee weapons follow-up showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)

func _stage_node(node: Node3D, pos: Vector3) -> void:
	node.set_physics_process(false)
	node.global_position = pos
