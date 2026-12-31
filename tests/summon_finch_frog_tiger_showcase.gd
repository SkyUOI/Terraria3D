extends SceneTree

# Rendered Vulkan showcase for WEAPON-SUMMON-FINCH-FROG-TIGER:
# 01: Finch Staff Item_4281, Vampire Frog Staff Item_4273, Desert Tiger Staff Item_4607.
# 02: player with Finch (759), Vampire Frog (758) and rank-3 Desert Tiger (835).
# Run: bash scripts/capture-game.sh summon-finch-frog-tiger tests/summon_finch_frog_tiger_showcase.gd 1280x720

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
	showcase_root.name = "FinchFrogTigerShowcaseRoot"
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
	var items := ["Item_4281", "Item_4273", "Item_4607"]
	for i in range(items.size()):
		add_image(str(items[i]), 0.95, center + right * (-1.75 + i * 1.75) + up * 0.05)
	await physics_frame
	await physics_frame
	await shot("01_finch_vampire_frog_desert_tiger_icons")

	# 02: staged Finch, Vampire Frog and rank-3 Desert Tiger.
	clear_stage()
	player.SetThirdPersonView(true)
	player.ClearMainInventory()
	player.GiveItem("StormTigerStaff", 1)
	player.SelectHotbarSlot(0)
	var stage_light := OmniLight3D.new()
	stage_light.light_color = Color(0.85, 0.93, 1.0)
	stage_light.light_energy = 4.2
	stage_light.omni_range = 10.0
	stage_light.shadow_enabled = false
	showcase_root.add_child(stage_light)
	stage_light.global_position = stage + Vector3(0.8, 2.0, -2.4)

	var finch = player.SpawnPlayerMinion("BabyBirdStaff", 7)
	if finch != null:
		finch.set_physics_process(false)
		finch.global_position = stage + right * -2.3 + up * 1.25 + fwd * 0.25
	var frog = player.SpawnPlayerMinion("VampireFrogStaff", 11)
	if frog != null:
		frog.set_physics_process(false)
		frog.global_position = stage + right * -1.15 + up * 0.72 + fwd * 0.3
	var tiger = player.SpawnPlayerMinion("StormTigerStaff", 41)
	if tiger != null:
		for _i in range(6):
			tiger.AddStormTigerStack(41)
		tiger.set_physics_process(false)
		tiger.global_position = stage + right * 1.65 + up * 0.85 + fwd * 0.25
	await process_frame
	await process_frame
	print("Finch/Frog/Tiger staged Finch=%s Frog=%s Tiger=%s Rank=%d Stacks=%d" % [
		str(finch.ActiveSpriteName) if finch != null else "",
		str(frog.ActiveSpriteName) if frog != null else "",
		str(tiger.ActiveSpriteName) if tiger != null else "",
		int(tiger.StormTigerRank) if tiger != null else 0,
		int(tiger.StormTigerStacks) if tiger != null else 0])
	await shot("02_finch_vampire_frog_and_rank3_desert_tiger")

	print("Finch/Frog/Tiger showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
