extends SceneTree

# Rendered showcase for MINING-MINECART-SLOPE-VISUAL:
# Mounted Minecart on a frame 6 rail ramp; wheel-sampled TrackSlopeRadians is
# applied as a screen-space roll to the visible cart sprite.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	var ui = world.get_node("MainGameUI")
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 32
	viewer.view_distance_vertical_ratio = 0.8
	var grounded := 0
	for _i in range(1200):
		await physics_frame
		grounded = grounded + 1 if player.is_on_floor() else 0
		if grounded >= 20:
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
	ui.visible = false
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	for _i in range(30):
		await physics_frame

	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(0, 18, 0)
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(base.x - 12, base.y - 4, base.z - 8), Vector3(24, 12, 16))):
			break
		await physics_frame
	for x in range(base.x - 10, base.x + 11):
		for y in range(base.y - 3, base.y + 8):
			for z in range(base.z - 6, base.z + 7):
				tool.set_voxel(Vector3i(x, y, z), 0)
	var stone := int(world.GetBlockModel("Stone"))
	for x in range(base.x - 10, base.x + 11):
		for z in range(base.z - 6, base.z + 7):
			tool.set_voxel(Vector3i(x, base.y - 3, z), stone)
	for x in range(base.x - 6, base.x + 7):
		for y in range(base.y, base.y + 5):
			tool.set_voxel(Vector3i(x, y, base.z - 3), stone)
	var spec = player.SpecialEquip
	var slope := base
	tool.set_voxel(slope + Vector3i.LEFT, int(spec.TrackFrameModelForTest("MinecartTrack", false, 1)))
	tool.set_voxel(slope, int(spec.TrackFrameModelForTest("MinecartTrack", false, 6)))
	tool = null
	await create_timer(4.5).timeout
	for _i in range(30):
		await physics_frame

	player.ClearMainInventory()
	player.GiveItem("Minecart", 1)
	if not player.SelectItemById("Minecart"):
		print("Minecart slope showcase failed: select")
		quit(1)
		return
	player.UseSelectedItem()
	await physics_frame
	var feet_off: float = float(player.FeetOffsetY) / 0.5
	player.global_position = world.Terrain.to_global(Vector3(
		float(slope.x) + 0.5, float(slope.y) + 0.2025 + feet_off, float(slope.z) + 0.5))
	player.velocity = Vector3.ZERO
	for _i in range(36):
		await physics_frame
	player.set_physics_process(false)
	player.set_process(false)
	for _i in range(12):
		await physics_frame

	var center: Vector3 = player.global_position + Vector3(0.0, -0.15, 0.0)
	cam = Camera3D.new()
	cam.fov = 40.0
	cam.keep_aspect = Camera3D.KEEP_WIDTH
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = center + Vector3(0.6, 1.1, 4.4)
	cam.look_at(center, Vector3.UP)
	cam.make_current()
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 2.6
	fill.omni_range = 18.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = center + Vector3(0.0, 2.5, 3.0)
	world.Lighting.RebuildNow()
	for _i in range(30):
		await physics_frame
	await create_timer(0.7).timeout
	await shot("01_minecart_slope_pitch")
	print("Minecart slope showcase complete slope=%.4f roll=%.4f active=%s billboard=%s" % [
		float(spec.TrackSlopeRadians), float(spec.MinecartVisualRollRadians),
		str(spec.MinecartVisualSlopeActive), str(spec.MinecartVisualBillboardEnabled)])
	quit(0)
