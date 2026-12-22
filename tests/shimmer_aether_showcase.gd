extends SceneTree

# Rendered Vulkan showcase for WORLD-SHIMMER-AETHER:
# 01: Real generated Aether cavern with Pearlstone shell/floor, recessed Shimmer pool,
#     cave opening and purple Shimmer light + HUD/minimap.
# 02: Dropped items transforming in a Shimmer pool: direct ItemID.Sets.ShimmerTransformToItem
#     upgrades (IronOre->TinOre, GoldOre->TungstenOre, HoneyBlock->Hive, Torch->ShimmerTorch)
#     plus crafting decraft (CopperBar->CopperOre piles), all floating shimmered.
# 03: Shimmered Guide town NPC (vanilla shimmered 3D glow + shimmered portrait dialog).
# Run via scripts/capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func set_camera(pos: Vector3, target: Vector3, fov: float = 54.0) -> void:
	if cam != null and is_instance_valid(cam):
		cam.queue_free()
	cam = Camera3D.new()
	cam.name = "ShimmerAetherShowcaseCamera"
	cam.fov = fov
	cam.far = 360.0
	cam.near = 0.05
	scene.add_child(cam)
	cam.global_position = pos
	cam.look_at(target, Vector3.UP)
	cam.make_current()

func wait_process_frames(count: int) -> void:
	for _i in range(count):
		await process_frame

func wait_physics_frames(count: int) -> void:
	for _i in range(count):
		await physics_frame

func set_block(world: Node, tool, cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, world.GetBlockModel(block_id))

func _find_npc(type_id: String) -> Node:
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _close_ui() -> void:
	if ui == null:
		return
	if ui.IsTalking:
		ui.HandleEscape()
	await process_frame

func _talk_to(type_id: String) -> Node:
	await _close_ui()
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false
			npc.visible = false
	var npc := _find_npc(type_id)
	if npc == null:
		return null
	npc.visible = true
	npc.velocity = Vector3.ZERO
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await physics_frame
	await physics_frame
	if cam != null and is_instance_valid(cam):
		cam.queue_free()
		cam = null
	player.SetThirdPersonView(false)
	var pcam: Camera3D = player.get_node("FollowPlayer")
	pcam.make_current()
	pcam.look_at(npc.global_position + Vector3.UP * 0.35)
	var camera := root.get_camera_3d()
	await process_frame
	await process_frame
	var center := root.get_visible_rect().size * 0.5
	print("talk_debug enable=", player.Enable, " can=", player.CanTalkTo(npc), " dist=", player.global_position.distance_to(npc.global_position), " vis=", npc.visible, " cam=", camera == pcam, " npc=", player.NpcAtScreenPoint(center))
	if not ui.TryTalkAt(center):
		print("talk_debug trytalk=false talking=", ui.IsTalking, " cursor_empty=", ui.IsCursorEmpty)
		return null
	return npc

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Shimmer Aether showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
	scene.get_node("SpawnManager/SpawnTimer").stop()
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
	player.visible = false
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)
	Engine.time_scale = 1.0
	await process_frame
	await process_frame

	var fluids = scene.FluidSystem
	var progress: Node = scene.get_node("WorldProgress")
	var terrain = scene.Terrain

	# ── Stage a Pearlstone-rimmed Shimmer pool in the sky for item/NPC shots ──
	var stage: Vector3 = player.global_position + Vector3(0.0, 24.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	await wait_physics_frames(30)
	await create_timer(1.4).timeout
	await wait_process_frames(35)
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var y1 := base.y + 2
	var tool = terrain.get_voxel_tool()
	# 21x21x4 Pearlstone floor slab with a 7x7x3 recessed Shimmer basin flush with
	# the floor (vanilla Aether pool analog), and 7 cells of open air above.
	for dx in range(-10, 11):
		for dz in range(-10, 11):
			for depth in range(4):
				set_block(scene, tool, Vector3i(base.x + dx, y1 - 1 - depth, base.z + dz), "Pearlstone")
			for dy in range(0, 7):
				tool.set_voxel(Vector3i(base.x + dx, y1 + dy, base.z + dz), 0)
	for dx in range(-3, 4):
		for dz in range(-3, 4):
			for depth in range(3):
				tool.set_voxel(Vector3i(base.x + dx, y1 - 1 - depth, base.z + dz), 0)
	# Release tool so terrain flushes/remeshes before capture.
	tool = null
	await wait_process_frames(25)
	await wait_physics_frames(10)
	var pool_center_local := Vector3(base.x + 0.5, y1 - 1.5, base.z + 0.5)
	var pool_center_world: Vector3 = terrain.to_global(pool_center_local)
	fluids.AddFluidBox("ShowcaseShimmerPool", 4, pool_center_world,
		Vector3(3.5 - 0.12, 1.5 - 0.06, 3.5 - 0.12))
	await wait_process_frames(10)

	# ── 02. Dropped items transform in Shimmer (upgrade + decraft) ───────────
	# Keep the player outside the drop magnet radius while items soak in Shimmer.
	player.global_position = terrain.to_global(Vector3(base.x + 0.5, y1 + 2.0, base.z + 22.0))
	player.velocity = Vector3.ZERO
	var item_specs := [
		["IronOre", 3, -2.3, -1.2],
		["GoldOre", 5, 0.0, -1.3],
		["HoneyBlock", 4, 2.3, -1.2],
		["Torch", 5, -2.3, 1.3],
		["CopperBar", 4, 2.3, 1.3],
	]
	for spec in item_specs:
		var p: Vector3 = terrain.to_global(Vector3(
			base.x + 0.5 + float(spec[2]), y1 - 1.2, base.z + 0.5 + float(spec[3])))
		world.SpawnManager.SpawnDroppedItem(str(spec[0]), int(spec[1]), p)
	await create_timer(2.4).timeout
	var summaries: Array[String] = []
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			summaries.append("%s x%d shimmered=%s" % [str(node.ItemId), int(node.Amount), str(node.Shimmered)])
	summaries.sort()
	print("sh02 shimmered drops: ", summaries)
	var cam_target: Vector3 = terrain.to_global(Vector3(base.x + 0.5, y1 - 0.6, base.z + 0.5))
	set_camera(cam_target + Vector3(0.0, 3.2, 4.7), cam_target, 46.0)
	await create_timer(0.5).timeout
	await wait_process_frames(20)
	await shot("02_shimmer_item_transforms")
	print("sh02 drops=%d" % summaries.size())

	# ── 03. Shimmered Guide town NPC + shimmered portrait dialog ─────────────
	# Stand the player south of the pool looking north at the Guide; the Shimmer
	# pool stays visible behind the NPC and no floating drops intercept the talk ray.
	var player_local := Vector3(base.x + 0.5, y1 + 2.0, base.z + 13.0)
	player.global_position = terrain.to_global(player_local)
	player.velocity = Vector3.ZERO
	player.Enable = true
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false
			npc.visible = false
	var guide := _find_npc("Guide")
	if guide == null:
		push_error("Shimmer showcase could not find Guide")
	else:
		guide.visible = true
		guide.velocity = Vector3.ZERO
		if guide.has_node("Ai"):
			guide.get_node("Ai").set_physics_process(false)
		guide.set_physics_process(false)
		guide.global_position = terrain.to_global(Vector3(base.x + 0.5, y1 + 2.0, base.z + 5.6))
		if not bool(guide.ShimmerVariant):
			guide.TransformWithShimmer()
		if cam != null and is_instance_valid(cam):
			cam.queue_free()
			cam = null
		await physics_frame
		await physics_frame
		player.SetThirdPersonView(false)
		var pcam: Camera3D = player.get_node("FollowPlayer")
		pcam.make_current()
		pcam.look_at(guide.global_position + Vector3.UP * 0.35)
		await wait_process_frames(10)
		var center: Vector2 = root.get_visible_rect().size * 0.5
		if not ui.TryTalkAt(center):
			push_error("Shimmer showcase failed to talk to Guide")
		await wait_process_frames(6)
		await shot("03_shimmered_guide_dialog")
		var portrait = ui.find_child("Portrait", true, false)
		var tex_path := ""
		if portrait != null and portrait.texture != null:
			tex_path = str(portrait.texture.resource_path)
		print("sh03 guide_shimmer_variant=%s portrait=%s" % [str(guide.ShimmerVariant), tex_path])
		await _close_ui()

	# ── 01. Real generated Aether cavern with Shimmer pool ───────────────────
	var aether: Vector2i = progress.AetherSite
	var cy: int = progress.AetherCenterY
	var floor_y: int = cy - 6
	player.global_position = terrain.to_global(Vector3(aether.x + 4.5, cy + 1.0, aether.y + 4.5))
	player.velocity = Vector3.ZERO
	for _i in range(260):
		await physics_frame
	var pool_world: Vector3 = terrain.to_global(Vector3(aether.x + 0.5, floor_y - 2.0, aether.y + 0.5))
	var cam_pos: Vector3 = terrain.to_global(Vector3(aether.x + 12.0, floor_y + 7.2, aether.y + 14.0))
	var cam_tgt: Vector3 = terrain.to_global(Vector3(aether.x - 4.0, floor_y + 2.0, aether.y - 2.0))
	player.visible = false
	set_camera(cam_pos, cam_tgt, 68.0)
	scene.Lighting.RebuildNow()
	await wait_physics_frames(30)
	await create_timer(0.6).timeout
	await shot("01_aether_cavern_shimmer_pool")
	print("sh01 aether=%s cy=%d pool_type=%d volume=%s" % [
		str(aether), int(cy), int(fluids.GetFluidTypeAt(pool_world)),
		str(fluids.HasFluidVolume("AetherShimmer"))])

	print("Shimmer Aether showcase passed.")
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
