extends SceneTree

# Rendered Vulkan showcase for MINING-HAMMER-WALLS-SPEED-AND-REACH:
# 01: Four wall faces showing all four vanilla TileCracks wall stages
#     (WoodenHammer 37 -> stage0, CopperHammer 52 -> stage1, IronHammer 60 -> stage2,
#      GoldHammer 82 -> stage3).
# 02: Wall break with vanilla KillWall 10-puff wall dust burst.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, settle_seconds: float = 0.35) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(settle_seconds).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _select(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectItemById(item_id)

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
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
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := Vector3i(base.x - 4, base.y + 2, base.z - 5)
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(origin.x - 4, origin.y - 3, origin.z - 3), Vector3(22, 9, 8))):
			break
		await physics_frame
	for x in range(origin.x - 4, origin.x + 19):
		for y in range(origin.y - 3, origin.y + 5):
			for z in range(origin.z - 3, origin.z + 3):
				tool.set_voxel(Vector3i(x, y, z), 0)
	var cells := [
		origin,
		origin + Vector3i(4, 0, 0),
		origin + Vector3i(8, 0, 0),
		origin + Vector3i(12, 0, 0),
	]
	var stone_model := int(world.GetBlockModel("Stone"))
	for cell in cells:
		tool.set_voxel(cell, stone_model)
		tool.set_voxel(cell + Vector3i(0, 0, 1), 0)
	tool = null
	for cell in cells:
		if not world.Walls.PlaceWall(cell, Vector3i(0, 0, 1), "WoodWall"):
			world.Walls.PlaceWall(cell, Vector3i(0, 0, 1), "StoneWall")

	var cam := Camera3D.new()
	cam.fov = 44.0
	cam.near = 0.05
	world.add_child(cam)
	var row_center: Vector3 = world.Terrain.to_global(Vector3(origin.x + 6.0, origin.y + 0.5, origin.z + 0.8))
	# Keep all four wall faces in frame for 16:9 and 4:3 (1024x768) viewports.
	var aspect := float(root.size.x) / float(maxi(1, root.size.y))
	var cam_distance := 5.8 * maxf(1.0, (16.0 / 9.0) / aspect)
	cam.global_position = row_center + Vector3(0.0, 0.25, cam_distance)
	cam.look_at(row_center, Vector3.UP)
	var follow_cam := player.get_node_or_null("FollowPlayer") as Camera3D
	if follow_cam != null:
		follow_cam.current = false
	cam.current = true
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 2.4
	fill.omni_range = 10.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = row_center + Vector3(0.0, 0.8, 2.2)
	player.visible = false
	ui.visible = false

	await create_timer(1.8).timeout
	for _i in range(20):
		await process_frame
	for _i in range(500):
		await physics_frame

	# Stage 0/1/2/3 via one hammer hit each (37/52/60/82 PickWall damage).
	var hammers := ["WoodenHammer", "CopperHammer", "IronHammer", "GoldHammer"]
	for i in range(cells.size()):
		_select(player, hammers[i])
		player.RemoveWallWithHammer(cells[i], Vector3i(0, 0, 1))
	var stages := []
	for cell in cells:
		stages.append(int(world.MiningSystem.GetWallCrackStage(cell, Vector3i(0, 0, 1))))
	var overlay_ok: bool = int(world.MiningSystem.WallCrackOverlayCount) == 4
	await shot("01_wall_crack_stages")

	# Break the stage 3 wall: 82 + 82 = 164 >= 100 -> vanilla 10-puff wall dust burst.
	_select(player, "GoldHammer")
	var broke: bool = bool(player.RemoveWallWithHammer(cells[3], Vector3i(0, 0, 1)))
	var dust_nodes := get_nodes_in_group("mining_dust")
	var latest = dust_nodes[dust_nodes.size() - 1] if dust_nodes.size() > 0 else null
	var dust_ok: bool = latest != null and int(latest.PuffCount) == 10
	await shot("02_wall_break_dust", 0.06)

	var stages_ok: bool = stages == [0, 1, 2, 3]
	var ok: bool = stages_ok and overlay_ok and broke and dust_ok
	print("MINING_WALLS_SPEED_SHOWCASE=%s stages=%s overlays=%d broke=%s dust=%s" % [
		str(ok), str(stages), int(world.MiningSystem.WallCrackOverlayCount), str(broke), str(dust_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
