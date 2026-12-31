extends SceneTree

# Rendered Vulkan showcase for MELEE-SPECIAL-CHAIN-WEAPONS: the 5 vanilla special chain
# weapon projectile sprites (Golem Fist 262, KO Cannon 271, Chain Knife 273, Anchor 383,
# Chain Guillotines 481).
# Run: bash scripts/capture-game.sh chain_weapon_showcase tests/chain_weapon_showcase.gd 1536x900

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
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

func add_sprite(sprite_id: int, pixel: float, pos: Vector3, frame_w: int, frame_h: int) -> void:
	var tex: Texture2D = load("res://resources/images/Projectile_%d.png" % sprite_id)
	if tex == null:
		return
	var mat := StandardMaterial3D.new()
	mat.albedo_texture = tex
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
	mat.alpha_scissor_threshold = 0.5
	mat.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.billboard_mode = BaseMaterial3D.BILLBOARD_FIXED_Y
	var quad := MeshInstance3D.new()
	var mesh := QuadMesh.new()
	mesh.size = Vector2(frame_w * pixel, frame_h * pixel)
	quad.mesh = mesh
	quad.material_override = mat
	quad.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	world.add_child(quad)
	quad.global_position = pos

func run() -> void:
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	player = world.get_node("Player")
	for _i in range(1800):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 55000:
		push_error("Chain weapon showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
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
	player.Mana = 5000
	player.ManaMax = 5000
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3(0.0, 0.0, -1.0)
	player.UseHeldOverrideForTest = false
	player.SetThirdPersonView(true)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await physics_frame
	await physics_frame
	var cam: Camera3D = root.get_camera_3d()
	cam.global_position = player.global_position + Vector3(0.0, 18.0, 2.0)
	cam.look_at(cam.global_position + Vector3(0.0, 6.4, -10.0), Vector3.UP)
	await physics_frame
	var fwd := -cam.global_basis.z.normalized()
	var right := cam.global_basis.x.normalized()
	var up := cam.global_basis.y.normalized()
	var center := cam.global_position + fwd * 12.0 - right * 0.7
	# [sprite id, display pixel world size, frame_w, frame_h]
	var entries := [
		[262, 0.078, 30, 38],  # Golem Fist
		[271, 0.105, 20, 22],  # KO Cannon
		[273, 0.1, 22, 26],    # Chain Knife
		[383, 0.075, 46, 48],  # Anchor
		[481, 0.095, 22, 32],  # Chain Guillotines
	]
	var cols := 3
	for i in range(entries.size()):
		var e = entries[i]
		var col := i % cols
		var row := i / cols
		var pos := center + right * ((col - 1.0) * 4.1) + up * ((0.5 - row) * 3.7)
		add_sprite(int(e[0]), float(e[1]), pos, int(e[2]), int(e[3]))
	await physics_frame
	await physics_frame
	await shot("01_chain_weapons")
	print("Chain weapon showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
