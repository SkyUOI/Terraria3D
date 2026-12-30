extends SceneTree

# Rendered Vulkan showcase for VISUAL-LOSTGIRL-NYMPH-3RES:
# 01_lostgirl: Lost Girl (NPC 195, NPC_195.png / LostGirl model) standing still.
# 02_nymph_after_transform: same spot after vanilla AI_042 21-tick transform
#    into Nymph (NPC 196, NPC_196.png / Nymph model) with real HUD.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var floor_top := Vector3.ZERO
var fill: OmniLight3D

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

func _find_enemy(type_id: String) -> Node:
	for node in get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func setup_world() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 100
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true

	cam = Camera3D.new()
	cam.fov = 58.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	var terrain = world.Terrain
	var p_local: Vector3 = terrain.to_local(player.global_position)
	var floor_x := int(floor(p_local.x))
	var floor_y := int(floor(p_local.y)) + 40
	var floor_z := int(floor(p_local.z)) - 6
	player.global_position = terrain.to_global(Vector3(floor_x, floor_y + 2.85, floor_z + 3))
	await create_timer(4.0).timeout
	for _i in range(20):
		await process_frame
	var tool = terrain.get_voxel_tool()
	tool.value = int(scene.GetBlockModel("Snow"))
	tool.do_box(Vector3i(floor_x - 42, floor_y - 3, floor_z - 28), Vector3i(floor_x + 42, floor_y, floor_z + 28))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 42, floor_y + 1, floor_z - 28), Vector3i(floor_x + 42, floor_y + 24, floor_z + 28))
	await create_timer(2.5).timeout
	for _i in range(24):
		await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(0.0, 0.93, 24.0)
	player.velocity = Vector3.ZERO
	player.visible = false

	fill = OmniLight3D.new()
	fill.light_color = Color(0.92, 0.9, 1.0)
	fill.light_energy = 4.0
	fill.omni_range = 34.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 5.5, -3.0)
	cam.global_position = floor_top + Vector3(0.0, 2.75, -4.0)
	cam.look_at(floor_top + Vector3(0.0, 1.95, 0.0), Vector3.UP)

	await create_timer(2.5).timeout
	for _i in range(20):
		await process_frame

func run() -> void:
	await setup_world()
	var tex195 := load("res://resources/images/NPC_195.png") as Texture2D
	var tex196 := load("res://resources/images/NPC_196.png") as Texture2D
	var dims_ok := tex195 != null and tex195.get_size() == Vector2(20, 322) \
		and tex196 != null and tex196.get_size() == Vector2(38, 784)
	var spawn_pos: Vector3 = floor_top + Vector3(0.0, 2.15, 0.0)
	scene.SpawnManager.SpawnMinion("LostGirl", spawn_pos)
	var girl: Node = _find_enemy("LostGirl")
	if girl == null:
		await process_frame
		girl = _find_enemy("LostGirl")
	var spawned_ok := girl != null
	if girl != null:
		girl.set_physics_process(false)
		if girl.has_node("Ai"):
			girl.get_node("Ai").set_physics_process(false)
		girl.ResetLostGirlStateForTest()
		girl.rotation_degrees = Vector3.ZERO
	player.global_position = floor_top + Vector3(24.0, 0.93, 0.0)
	await create_timer(0.3).timeout
	var lost_ok := girl != null and bool(girl.IsLostGirl) and float(girl.LostGirlAi0) == 0.0
	await shot("01_lostgirl")

	# Trigger AI_042 via nearby player (<=200 px) and run the 21-tick transform.
	var transformed_ok := false
	var nymph: Node = null
	if girl != null:
		player.global_position = girl.global_position + Vector3(4.0, -0.85, 0.0)
		girl.AdvanceLostGirlForTest(21)
		transformed_ok = bool(girl.LostGirlTransformed) and int(girl.LostGirlTransformCount) == 1
		nymph = _find_enemy("Nymph")
		if nymph != null:
			nymph.set_physics_process(false)
			if nymph.has_node("Ai"):
				nymph.get_node("Ai").set_physics_process(false)
			nymph.rotation_degrees = Vector3.ZERO
	player.global_position = floor_top + Vector3(24.0, 0.93, 0.0)
	await create_timer(0.4).timeout
	await shot("02_nymph_after_transform")

	var nymph_ok := nymph != null and int(nymph.Health.MaxHealth) == 300 \
		and int(nymph.Health.CurrentHealth) == 300
	var res := DisplayServer.window_get_size()
	print("LostGirl/Nymph showcase complete: resolution=%dx%d dims_ok=%s spawned_ok=%s lost_ok=%s transformed_ok=%s nymph_ok=%s" % [
		res.x, res.y, str(dims_ok), str(spawned_ok), str(lost_ok), str(transformed_ok), str(nymph_ok)])
	var ok := dims_ok and spawned_ok and lost_ok and transformed_ok and nymph_ok
	if scene != null and is_instance_valid(scene):
		scene.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
