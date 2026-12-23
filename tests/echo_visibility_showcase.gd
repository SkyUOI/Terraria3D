extends SceneTree

# Rendered Vulkan showcase for ECHO-VISIBILITY:
# 01 Without sight: EchoBlock/EchoWall/EchoCoated wall/overlay hidden.
# 02 Spectre Goggles equipped: echo block/wall/coated wall visible.
# 03 Echo Monolith active (no goggles): sight restored through placed monolith.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D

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

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	var ui = world.get_node("MainGameUI")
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
	var cycle = world.DayCycleNode
	cycle.TimeFrozen = true
	cycle.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = false
	await create_timer(0.6).timeout

	var terrain: VoxelTerrain = world.Terrain
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 14, -8)
	# Stream the voxel band around the showcase stage so individual voxel edits render.
	player.global_position = terrain.to_global(Vector3(base.x + 8, base.y + 3, base.z + 4))
	await create_timer(2.8).timeout
	for _i in range(20):
		await process_frame
	var tool: VoxelTool = terrain.get_voxel_tool()
	var stone := int(world.GetBlockModel("Stone"))
	var echo_model := int(world.GetBlockModel("EchoBlock"))
	# Bulk edits first (same pattern as hammer showcase) so the streamed chunk mesh refreshes.
	tool.value = 0
	tool.do_box(base + Vector3i(-8, 0, -4), base + Vector3i(22, 9, 16))
	tool.value = stone
	tool.do_box(base + Vector3i(-8, -1, -4), base + Vector3i(22, -1, 16))
	tool.do_box(base + Vector3i(0, 0, 0), base + Vector3i(4, 2, 0))
	tool.do_box(base + Vector3i(10, 0, 1), base + Vector3i(11, 0, 1))
	tool.value = echo_model
	tool.do_box(base + Vector3i(7, 0, 1), base + Vector3i(9, 1, 1))
	await create_timer(2.2).timeout
	for _i in range(20):
		await process_frame

	# Left wall panel: EchoWall, EchoCoated WoodWall, and a normal WoodWall control.
	for x in range(0, 5):
		for y in range(0, 3):
			var cell := base + Vector3i(x, y, 0)
			if x < 2:
				world.Walls.PlaceWall(cell, Vector3i.BACK, "EchoWall")
			elif x < 4:
				world.Walls.PlaceWall(cell, Vector3i.BACK, "WoodWall")
				player.SetWallPaintColorForTest(cell, Vector3i.BACK, 12, 2)
			else:
				world.Walls.PlaceWall(cell, Vector3i.BACK, "WoodWall")
	player.SetBlockPaintColorForTest(base + Vector3i(11, 0, 1), 12, 2)

	# Echo Monolith at the right, inactive initially.
	var monolith_cell := base + Vector3i(14, 0, 0)
	player.ClearMainInventory()
	player.GiveItem("EchoMonolith", 1)
	player.SelectItemById("EchoMonolith")
	player.PlaceSelectedBlockAt(monolith_cell)
	var monolith = null
	for node in get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and node.FurnitureId == "EchoMonolith":
			monolith = node
			break
	await create_timer(0.3).timeout

	await create_timer(1.2).timeout
	var center: Vector3 = terrain.to_global(Vector3(base) + Vector3(7.5, 1.4, 1.0))
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = terrain.to_global(Vector3(base) + Vector3(7.5, 3.4, 13.0))
	camera.look_at(center + Vector3(0.0, 0.0, 0.0), Vector3.UP)
	camera.fov = 55.0
	camera.make_current()
	# Allow the edited chunk meshes to finish their asynchronous rebuild before shot 1.
	await create_timer(2.4).timeout
	for _i in range(20):
		await process_frame
	print("EchoVisibilityShowcase hidden sight=%s echoBlocks=%s" % [
		str(player.EchoSightActiveForTest), str(player.EchoBlocksShaderVisibleForTest)])
	await create_timer(0.8).timeout
	await shot("01_echo_hidden")

	player.ClearMainInventory()
	player.GiveItem("SpectreGoggles", 1)
	player.EquipAccessory("SpectreGoggles")
	print("EchoVisibilityShowcase goggles sight=%s echoBlocks=%s" % [
		str(player.EchoSightActiveForTest), str(player.EchoBlocksShaderVisibleForTest)])
	await create_timer(0.6).timeout
	await shot("02_echo_spectre_goggles")

	player.ClearEquippedGear()
	await create_timer(0.2).timeout
	if monolith != null:
		monolith.ToggleFixture()
	print("EchoVisibilityShowcase monolith sight=%s echoBlocks=%s active=%s" % [
		str(player.EchoSightActiveForTest), str(player.EchoBlocksShaderVisibleForTest),
		str(monolith.EchoMonolithActive if monolith != null else false)])
	await create_timer(0.7).timeout
	await shot("03_echo_monolith_active")

	# Close oblique view: verify Glow_330 emission hugs the monolith's 3D surfaces.
	var mono_center: Vector3 = terrain.to_global(Vector3(base) + Vector3(14.0, 0.0, 0.0)) + Vector3(0.0, 0.70, 0.0)
	var close_camera := Camera3D.new()
	world.add_child(close_camera)
	close_camera.global_position = mono_center + Vector3(1.70, 0.45, 2.70)
	close_camera.look_at(mono_center + Vector3(0.0, -0.08, 0.0), Vector3.UP)
	close_camera.fov = 38.0
	close_camera.make_current()
	await create_timer(0.35).timeout
	for _i in range(6):
		await process_frame
	await shot("04_echo_monolith_glow_closeup")
	quit(0)
