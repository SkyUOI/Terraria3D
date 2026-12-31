extends SceneTree

# Rendered Vulkan showcase for the dedicated Dungeon Guardian (NPC 68) 3D model.
# 01: live vanilla charging roll (model holder rotating around Z, boss bar visible).
# 02: gameplay camera composition against the blue-brick showcase backdrop.
# 03: closer three-quarter view proving real mesh depth and carved sockets (not a billboard).
# 04: rear three-quarter view showing the clean bone cranium (no mirrored face).
# Run via: bash scripts/capture-game.sh dg_3d tests/dungeon_guardian_showcase.gd 1536x900

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func set_camera(pos: Vector3, target: Vector3, fov: float = 58.0) -> void:
	if cam != null and is_instance_valid(cam):
		cam.queue_free()
	cam = Camera3D.new()
	cam.name = "DungeonGuardianShowcaseCamera"
	cam.fov = fov
	scene.add_child(cam)
	cam.global_position = pos
	cam.look_at(target)
	cam.make_current()

func freeze_entities() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "summon_minion", "enemy"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.set_physics_process(false)

func brick_material(sheet: Texture2D, u: float, v: float) -> StandardMaterial3D:
	var img := sheet.get_image()
	if img.is_compressed():
		img.decompress()
	var tile_tex := ImageTexture.create_from_image(img.get_region(Rect2i(0, 0, 16, 16)))
	var mat := StandardMaterial3D.new()
	mat.albedo_texture = tile_tex
	mat.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST
	mat.texture_repeat = true
	mat.uv1_scale = Vector3(u, v, 1.0)
	mat.roughness = 0.92
	mat.specular_mode = BaseMaterial3D.SPECULAR_DISABLED
	return mat

func build_backdrop(stage: Vector3) -> Node3D:
	# Static showcase-only blue-brick shell matching the classic dungeon screenshot framing.
	var sheet := load("res://resources/images/Tiles_41.png") as Texture2D
	var root := Node3D.new()
	root.name = "DungeonShowcaseBackdrop"
	var wall := MeshInstance3D.new()
	wall.name = "BlueBrickWall"
	var wall_mesh := BoxMesh.new()
	wall_mesh.size = Vector3(12.0, 8.0, 0.4)
	wall.mesh = wall_mesh
	wall.material_override = brick_material(sheet, 24.0, 16.0)
	wall.position = stage + Vector3(0.0, 1.8, 7.3)
	root.add_child(wall)
	var floor_mesh_instance := MeshInstance3D.new()
	floor_mesh_instance.name = "BlueBrickFloor"
	var floor_mesh := BoxMesh.new()
	floor_mesh.size = Vector3(12.0, 0.4, 12.0)
	floor_mesh_instance.mesh = floor_mesh
	floor_mesh_instance.material_override = brick_material(sheet, 24.0, 24.0)
	floor_mesh_instance.position = stage + Vector3(0.0, -2.55, 1.25)
	root.add_child(floor_mesh_instance)
	return root

func clear_boss_stuff() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "summon_minion",
			"dropped_item", "enemy", "worm_segment"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.visible = false
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)
	player.visible = false
	await process_frame
	await process_frame

	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	await process_frame

	var backdrop := build_backdrop(stage)
	scene.add_child(backdrop)
	set_camera(stage + Vector3(0.0, 2.4, -5.4), stage + Vector3(0.0, 2.0, 2.5), 58.0)
	for _i in range(4):
		await process_frame

	var guardian = scene.SpawnManager.SpawnBossAt("DungeonGuardian", stage + Vector3(0.0, 2.3, 3.5))
	if guardian == null:
		push_error("Dungeon Guardian did not spawn")
		quit(1)
		return
	for _i in range(4):
		await physics_frame
	freeze_entities()
	var model: Node3D = guardian.get_node("Model")
	var holder = guardian.get_node_or_null("Model/Model3D")
	var quad = guardian.MainSprite.get_node_or_null("Hd2dQuad") if guardian.MainSprite != null else null
	var model_attached: bool = holder != null and holder.get_child_count() > 0
	var sprite_hidden: bool = quad != null and not quad.visible
	print("dg3d guardian=%s model=%s sprite_hidden=%s hp=%d def=%d roll=%f" % [
		str(guardian != null), str(model_attached), str(sprite_hidden),
		int(guardian.Health.MaxHealth), int(guardian.Health.Defense), model.rotation.z])

	# 01: live vanilla roll (UpdateSkeletronVisual rotates the model holder around Z while charging).
	set_camera(stage + Vector3(0.0, 2.4, -5.4), stage + Vector3(0.0, 2.0, 2.5), 58.0)
	await shot("01_dungeon_guardian_live_roll")

	# Undo the few opening frames of roll so the beauty shots show the sculpted face upright.
	model.rotation.z = 0.0
	# 02: full gameplay composition with boss bar.
	await shot("02_dungeon_guardian_dungeon_front")

	# 03: closer three-quarter view showing mesh thickness, curvature, and carved sockets.
	set_camera(stage + Vector3(4.6, 3.4, -2.0), stage + Vector3(0.0, 2.1, 3.5), 46.0)
	await shot("03_dungeon_guardian_three_quarter")

	# 04: rear three-quarter view from behind the boss, showing the clean bone cranium.
	# Hide the showcase-only backdrop wall so it does not occlude the rear camera.
	backdrop.visible = false
	set_camera(stage + Vector3(-3.2, 3.1, 8.6), stage + Vector3(0.0, 2.1, 3.5), 46.0)
	await shot("04_dungeon_guardian_rear_three_quarter")

	if not model_attached or not sprite_hidden:
		push_error("Dungeon Guardian 3D model was not attached or sprite billboard is still visible")
		quit(1)
		return
	print("Dungeon Guardian 3D showcase passed: model_attached=%s sprite_hidden=%s" % [str(model_attached), str(sprite_hidden)])
	await clear_boss_stuff()
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
