extends SceneTree

# Rendered Vulkan showcase for WORLD-ROPE-CLIMBING:
# 01: all 8 vanilla climbable rope-family voxel columns (Rope/Chain/VineRope/SilkRope/
#     WebRope/SillyStreamerBlue/Green/Pink) hanging from a support beam.
# 02: the player hanging mid-rope on the main Rope column.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

const BLOCKS := [
	"Rope", "Chain", "VineRope", "SilkRope", "WebRope",
	"SillyStreamerBlue", "SillyStreamerGreen", "SillyStreamerPink",
]

const ROPE_RESOURCE_NAMES := [
	"rope", "chain", "vinerope", "silkrope", "webrope",
	"sillystreamerblue", "sillystreamergreen", "sillystreamerpink",
]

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

func _release_movement() -> void:
	for action in ["move_forward", "move_back", "move_left", "move_right", "jump"]:
		Input.action_release(action)

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	var viewer: VoxelViewer = player.get_node("VoxelViewer")
	viewer.view_distance = 32
	for _i in range(900):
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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0

	var terrain = world.Terrain
	var lib = terrain.mesher.library
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var cx: int = base.x
	var y_floor: int = base.y
	var rope_z: int = base.z - 5
	var x_lo: int = cx - 11
	var x_hi: int = cx + 11
	var z_lo: int = rope_z - 4
	var z_hi: int = rope_z + 16
	var tool: VoxelTool = terrain.get_voxel_tool()
	tool.channel = VoxelBuffer.CHANNEL_TYPE
	var box := AABB(Vector3(x_lo, y_floor - 3, z_lo), Vector3(x_hi - x_lo + 1, 18, z_hi - z_lo + 1))
	for _i in range(240):
		if tool.is_area_editable(box):
			break
		await physics_frame
	var grass_id: int = lib.get_model_index_from_resource_name("grass")
	var stone_id: int = lib.get_model_index_from_resource_name("stone")
	var dirt_id: int = lib.get_model_index_from_resource_name("dirt")
	var wood_id: int = lib.get_model_index_from_resource_name("wood")
	var rope_models: Array[int] = []
	for i in range(ROPE_RESOURCE_NAMES.size()):
		var rid: int = lib.get_model_index_from_resource_name(ROPE_RESOURCE_NAMES[i])
		assert(rid > 0, "Missing rope model: " + str(ROPE_RESOURCE_NAMES[i]))
		rope_models.append(rid)

	# Clear a sunlit stage + viewing corridor around spawn, then build the rope gallery
	# with per-cell VoxelTool writes (known-good rendered diorama pattern).
	for x in range(x_lo, x_hi + 1):
		for z in range(z_lo, z_hi + 1):
			for y in range(y_floor, y_floor + 15):
				tool.set_voxel(Vector3i(x, y, z), 0)
			tool.set_voxel(Vector3i(x, y_floor - 1, z), grass_id)
			tool.set_voxel(Vector3i(x, y_floor - 2, z), dirt_id)
			tool.set_voxel(Vector3i(x, y_floor - 3, z), stone_id)
	for x in range(x_lo, x_hi + 1):
		for y in range(y_floor, y_floor + 16):
			tool.set_voxel(Vector3i(x, y, z_lo), stone_id)
	for z in range(z_lo + 1, z_hi + 1):
		for y in range(y_floor, y_floor + 16):
			tool.set_voxel(Vector3i(x_lo, y, z), stone_id)
			tool.set_voxel(Vector3i(x_hi, y, z), stone_id)
	for x in range(x_lo, x_hi + 1):
		tool.set_voxel(Vector3i(x, y_floor + 10, rope_z), wood_id)
		tool.set_voxel(Vector3i(x, y_floor + 10, rope_z + 1), wood_id)
	var x_offsets := [-1, 1, 3, 5, 7, -3, -5, -7]
	for i in range(BLOCKS.size()):
		var rx: int = cx + int(x_offsets[i])
		for dy in range(1, 10):
			tool.set_voxel(Vector3i(rx, y_floor + dy, rope_z), rope_models[i])
	tool = null

	var cam := Camera3D.new()
	cam.fov = 55.0
	cam.near = 0.05
	cam.far = 300.0
	world.add_child(cam)
	cam.current = true
	var look_center: Vector3 = terrain.to_global(Vector3(cx, y_floor + 5.3, rope_z + 0.5))
	cam.global_position = look_center + Vector3(0.0, 0.9, 5.9)
	cam.look_at(look_center, Vector3.UP)
	var fill := OmniLight3D.new()
	fill.light_color = Color(1.0, 0.98, 0.92)
	fill.light_energy = 2.4
	fill.omni_range = 22.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = look_center + Vector3(0.0, 2.2, 3.0)
	var front_fill := OmniLight3D.new()
	front_fill.light_color = Color(1.0, 0.97, 0.9)
	front_fill.light_energy = 1.2
	front_fill.omni_range = 16.0
	front_fill.shadow_enabled = false
	world.add_child(front_fill)
	front_fill.global_position = look_center + Vector3(0.0, 1.4, 6.5)
	player.visible = false
	ui.visible = false
	await create_timer(1.8).timeout
	for _i in range(20):
		await process_frame
	for _i in range(300):
		await physics_frame
	await create_timer(1.2).timeout
	await shot("01_rope_gallery")

	# Climb the central Rope column and capture the player hanging mid-rope.
	var rope_floor: Vector3 = terrain.to_global(Vector3(cx - 1 + 0.5, y_floor, rope_z + 0.5))
	player.set_physics_process(true)
	player.Enable = true
	player.ResetRopeClimbForTest()
	player.global_position = rope_floor + Vector3.UP * (player.FeetOffsetY + 0.05)
	player.velocity = Vector3.ZERO
	for _i in range(180):
		await physics_frame
		if player.is_on_floor():
			break
	_release_movement()
	Input.action_press("move_forward")
	for _i in range(50):
		await physics_frame
	Input.action_release("move_forward")
	player.set_physics_process(false)
	player.visible = true
	player.SetThirdPersonView(true)
	await process_frame
	var player_pos: Vector3 = player.global_position
	# Visual posing side-step so the rope reads beside the hanging character.
	player.global_position += Vector3(0.811, 0.0, -0.584) * 0.38
	player_pos = player.global_position
	cam.global_position = player_pos + Vector3(2.6, 0.5, 3.9)
	cam.look_at(player_pos + Vector3(-0.2, 0.15, 0.0), Vector3.UP)
	await shot("02_rope_climb_player")
	_release_movement()
	print("Rope climbing showcase complete: climbing=%s blocks=%d" % [str(player.IsClimbingRope), BLOCKS.size()])
	world.queue_free()
	await process_frame
	await process_frame
	quit(0)
