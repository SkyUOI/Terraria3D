extends SceneTree

# Rendered Vulkan showcase for WEAPON-SUMMON-STAFFS-SPIDER-FLINX-DEADLY:
# 01: Spider Staff Item_2551, Queen Spider Staff Item_2366, Flinx Staff Item_5069,
#     Deadly Sphere Staff Item_3249.
# 02: player with staged Spider (390), Flinx (951), Deadly Sphere (533) minions and
#     Queen Spider sentry (377).
# Run: bash scripts/capture-game.sh summon-staves-spider-flinx-deadly tests/summon_staves_spider_flinx_deadly_showcase.gd 1280x720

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
	showcase_root.name = "SummonStavesShowcaseRoot"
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
	player.ResetSummonStavesForTest()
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

	# 01: four item icons.
	player.SetThirdPersonView(false)
	var items := ["Item_2551", "Item_2366", "Item_5069", "Item_3249"]
	for i in range(items.size()):
		add_image(str(items[i]), 0.82, center + right * (-2.15 + i * 1.43) + up * 0.05)
	await physics_frame
	await physics_frame
	await shot("01_spider_queen_spider_flinx_deadly_sphere_icons")

	# 02: player with three minions + Queen Spider sentry.
	clear_stage()
	player.SetThirdPersonView(true)
	player.ClearMainInventory()
	player.GiveItem("SpiderStaff", 1)
	player.SelectHotbarSlot(0)
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(0.82, 0.95, 0.78)
	stage_light.light_energy = 4.0
	stage_light.omni_range = 9.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(1.4, 1.8, -2.4)
	for i in range(items.size()):
		add_image(str(items[i]), 0.34,
			stage + right * (-1.75 + i * 0.7) + up * 1.45 + fwd * 0.15)
	var spider = player.SpawnPlayerMinion("SpiderStaff", 26)
	if spider != null:
		spider.set_physics_process(false)
		spider.global_position = stage + right * -1.65 + up * 0.28 + fwd * 0.2
	var flinx = player.SpawnPlayerMinion("FlinxStaff", 8)
	if flinx != null:
		flinx.set_physics_process(false)
		flinx.global_position = stage + right * -0.75 + up * 0.65 + fwd * 0.25
	var sphere = player.SpawnPlayerMinion("DeadlySphereStaff", 55)
	if sphere != null:
		sphere.set_physics_process(false)
		sphere.global_position = stage + right * 1.25 + up * 0.85 + fwd * 0.25
	var sentry = player.SpawnPlayerSentryAt(
		"QueenSpiderStaff", 26, stage + right * 2.15 + up * 0.55 + fwd * 0.3)
	if sentry != null:
		sentry.set_physics_process(false)
	await process_frame
	await process_frame
	print("Summon staves staged Spider=%s Flinx=%s DeadlySphere=%s Sentry=%s" % [
		str(spider.ActiveSpriteName) if spider != null else "",
		str(flinx.ActiveSpriteName) if flinx != null else "",
		str(sphere.ActiveSpriteName) if sphere != null else "",
		str(sentry.SentryKind) if sentry != null else ""])
	await shot("02_spider_flinx_deadly_sphere_minions_and_queen_spider_sentry")

	print("Summon staves showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
