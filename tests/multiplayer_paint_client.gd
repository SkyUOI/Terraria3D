extends SceneTree

# Multiplayer client half of the WALL-PAINT-MP-SYNC block/wall paint + coating regression.

const PORT := 17827

var world
var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false
var block_cell := Vector3i.ZERO
var wall_cell := Vector3i.ZERO
var bad_cell := Vector3i.ZERO
var offline_block := Vector3i.ZERO
var offline_wall := Vector3i.ZERO
var late_block := Vector3i.ZERO
var late_wall := Vector3i.ZERO

func _initialize():
	start_ms = Time.get_ticks_msec()
	DirAccess.make_dir_recursive_absolute("user://Worlds")
	var f := FileAccess.open("user://Worlds/Test.wld", FileAccess.WRITE)
	f.store_string('{"WorldName":"Test","Seed":2111255746}')
	f.close()
	call_deferred("setup")

func setup():
	world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	net = world.Network
	net.LocalDisplayName = "Client"

func _physics_process(_delta):
	if finished or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finished = true
			call_deferred("run_client")
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for client player to settle.")
	return false

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _select(item_id: String, count: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, count)
	player.SelectHotbarSlot(0)

func _aim_local(terrain, origin_local: Vector3, target_local: Vector3) -> void:
	var origin: Vector3 = terrain.to_global(origin_local)
	var target: Vector3 = terrain.to_global(target_local)
	player.SetSmartCursorAimForTest(origin, (target - origin).normalized())

func _refresh(step_name: String, cell: Vector3i) -> bool:
	player.SetSmartCursorWanted(true, false)
	var showing: bool = player.RefreshSmartCursorForTest(false)
	if not showing:
		fail("Client Smart Cursor expected %s at %s but returned nothing." % [step_name, str(cell)])
		return false
	if str(player.SmartCursorStepName) != step_name or player.SmartCursorTargetVoxel != cell:
		fail("Client Smart Cursor mismatch: got step=%s cell=%s (expected %s at %s)." % [
			str(player.SmartCursorStepName), str(player.SmartCursorTargetVoxel), step_name, str(cell)])
		return false
	return true

func _aim_block(terrain, cell: Vector3i) -> void:
	_aim_local(terrain, Vector3(cell) + Vector3(0.5, 1.4, 2.2), Vector3(cell) + Vector3.ONE * 0.5)

func _initial_ready() -> bool:
	if world.GetVoxelModel(block_cell) == 0:
		return false
	if not world.Walls.HasWall(wall_cell, Vector3i.BACK):
		return false
	if int(player.BlockPaintColorForTest(block_cell)) != 1:
		return false
	if int(player.WallPaintColorForTest(wall_cell, Vector3i.BACK)) != 9:
		return false
	if int(player.PaintOverlayBlockCountForTest) != 1:
		return false
	return int(player.PaintOverlayWallCountForTest) == 1

func _wall_scrape_mirrored() -> bool:
	if int(player.WallPaintColorForTest(wall_cell, Vector3i.BACK)) != 0:
		return false
	if int(player.WallPaintCoatingForTest(wall_cell, Vector3i.BACK)) != 0:
		return false
	return int(player.PaintOverlayWallCountForTest) == 0

func _block_removal_mirrored() -> bool:
	if world.GetVoxelModel(block_cell) != 0:
		return false
	if int(player.BlockPaintColorForTest(block_cell)) != 0:
		return false
	if int(player.BlockPaintCoatingForTest(block_cell)) != 0:
		return false
	return int(player.PaintOverlayBlockCountForTest) == 0

func _wall_removal_mirrored() -> bool:
	if world.Walls.HasWall(wall_cell, Vector3i.BACK):
		return false
	if int(player.WallPaintColorForTest(wall_cell, Vector3i.BACK)) != 0:
		return false
	if int(player.WallPaintCoatingForTest(wall_cell, Vector3i.BACK)) != 0:
		return false
	return int(player.PaintOverlayWallCountForTest) == 0

func _invalid_rejection_refunded(rejections_before: int) -> bool:
	if int(net.PaintBlockRejectionsReceived) < rejections_before + 1:
		return false
	if int(player.CountInventoryItem("RedPaint")) != 1:
		return false
	if int(player.BlockPaintColorForTest(bad_cell)) != 0:
		return false
	return int(player.BlockPaintCoatingForTest(bad_cell)) == 0

func _offline_paint_received() -> bool:
	if int(player.BlockPaintColorForTest(offline_block)) != 5:
		return false
	if int(player.BlockPaintCoatingForTest(offline_block)) != 1:
		return false
	if int(player.WallPaintColorForTest(offline_wall, Vector3i.BACK)) != 8:
		return false
	if int(player.WallPaintCoatingForTest(offline_wall, Vector3i.BACK)) != 2:
		return false
	return world.Walls.HasWall(offline_wall, Vector3i.BACK)

func run_client():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	block_cell = base + Vector3i(4, 1, 0)
	wall_cell = base + Vector3i(6, 1, 0)
	bad_cell = base + Vector3i(10, 12, 0)
	offline_block = base + Vector3i(12, 12, 0)
	offline_wall = base + Vector3i(14, 12, 0)
	late_block = base + Vector3i(16, 12, 0)
	late_wall = base + Vector3i(18, 12, 0)

	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return
	if not await _wait_until(_initial_ready, 120.0,
			"Client never received initial mirrored block/wall and host Red/Blue paint."):
		return
	if int(net.PaintBlockStatePacketsReceived) < 1 or int(net.PaintWallStatePacketsReceived) < 1:
		return fail("Client did not receive initial paint state packets.")

	var terrain = world.Terrain

	# 1. Client Player Paintbrush applies GlowPaint coating over host RedPaint.
	var block_states_before := int(net.PaintBlockStatePacketsReceived)
	_select("Paintbrush")
	player.GiveItem("GlowPaint", 1)
	player.SelectHotbarSlot(0)
	_aim_block(terrain, block_cell)
	if not _refresh("Step_PaintBrush", block_cell):
		return
	player.UseSelectedItem()
	if (
		int(player.BlockPaintColorForTest(block_cell)) != 1 or
		int(player.BlockPaintCoatingForTest(block_cell)) != 1):
		return fail("Client GlowPaint did not preserve color 1 + coating 1.")
	if int(player.CountInventoryItem("GlowPaint")) != 0:
		return fail("Client GlowPaint was not consumed.")
	if int(net.PaintBlockRequestsSent) < 1:
		return fail("Client GlowPaint did not send ServerRequestPaintBlock.")
	if not await _wait_until(func(): return int(net.PaintBlockStatePacketsReceived) >= block_states_before + 1, 120.0,
			"Client did not receive host confirmation for GlowPaint coating."):
		return

	# 2. Client PaintScraper clears block paint and requests host clear.
	block_states_before = int(net.PaintBlockStatePacketsReceived)
	_select("PaintScraper")
	_aim_block(terrain, block_cell)
	if not _refresh("Step_PaintScrapper", block_cell):
		return
	player.UseSelectedItem()
	if (
		int(player.BlockPaintColorForTest(block_cell)) != 0 or
		int(player.BlockPaintCoatingForTest(block_cell)) != 0):
		return fail("Client PaintScraper did not clear block paint.")
	if int(player.PaintOverlayBlockCountForTest) != 0:
		return fail("Client block paint overlay remained after scraper.")
	if int(net.PaintBlockRequestsSent) < 2:
		return fail("Client PaintScraper did not send ServerRequestPaintBlock.")
	if not await _wait_until(func(): return int(net.PaintBlockStatePacketsReceived) >= block_states_before + 1, 120.0,
			"Client did not receive host confirmation for block scrape clear."):
		return

	# 3. Host PaintScraper clears the wall paint; client mirror updates.
	if not await _wait_until(_wall_scrape_mirrored, 120.0,
			"Client did not mirror host wall scraper clear (wallColor=%d coat=%d overlay=%d statesRecv=%d cell=%s)." % [
				int(player.WallPaintColorForTest(wall_cell, Vector3i.BACK)),
				int(player.WallPaintCoatingForTest(wall_cell, Vector3i.BACK)),
				int(player.PaintOverlayWallCountForTest),
				int(net.PaintWallStatePacketsReceived), str(wall_cell)]):
		return

	# 4. Host breaks painted block (after repaint): client mirror clears block paint/overlay.
	if not await _wait_until(_block_removal_mirrored, 120.0,
			"Client did not mirror painted block removal clear."):
		return

	# 5. Host hammers painted wall (after repaint): client mirror clears wall/wall paint/overlay.
	if not await _wait_until(_wall_removal_mirrored, 120.0,
			"Client did not mirror painted wall hammer removal clear."):
		return
	await create_timer(0.2).timeout

	# 6. Invalid block paint request (air cell) is rejected; host state restores and RedPaint refunds.
	player.ClearMainInventory()
	var rejections_before := int(net.PaintBlockRejectionsReceived)
	if not net.RequestPaintBlockChange(bad_cell, 1, 0, "RedPaint"):
		return fail("Client could not submit invalid paint request.")
	if not await _wait_until(func(): return _invalid_rejection_refunded(rejections_before), 120.0,
			"Client invalid block paint rejection/refund did not complete."):
		return

	# 7. Wait for host offline paint state, disconnect, rejoin and verify snapshot restores only late paints.
	if not await _wait_until(_offline_paint_received, 120.0,
			"Client never received offline paint state before disconnect."):
		return
	await create_timer(0.25).timeout
	net.Disconnect()
	await create_timer(0.8).timeout

	var err2 = net.JoinServer("127.0.0.1", PORT)
	if err2 != OK:
		return fail("RejoinServer failed: %s" % str(err2))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client rejoin handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return int(net.PaintSnapshotPacketsReceived) >= 1, 120.0,
			"Client did not receive rejoin paint snapshot."):
		return
	if not await _wait_until(_rejoin_ready, 120.0,
			"Rejoin paint snapshot did not restore the surviving late paints/overlays."):
		return

	print("MP_PAINT_CLIENT_OK")
	await create_timer(0.6).timeout
	if is_instance_valid(net):
		net.Disconnect()
	await create_timer(0.4).timeout
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	quit(0)

func _rejoin_ready() -> bool:
	if (
		int(player.BlockPaintColorForTest(offline_block)) != 0 or
		int(player.BlockPaintCoatingForTest(offline_block)) != 0):
		return false
	if (
		int(player.WallPaintColorForTest(offline_wall, Vector3i.BACK)) != 0 or
		int(player.WallPaintCoatingForTest(offline_wall, Vector3i.BACK)) != 0):
		return false
	if (
		int(player.BlockPaintColorForTest(late_block)) != 3 or
		int(player.BlockPaintCoatingForTest(late_block)) != 2):
		return false
	if (
		int(player.WallPaintColorForTest(late_wall, Vector3i.BACK)) != 7 or
		int(player.WallPaintCoatingForTest(late_wall, Vector3i.BACK)) != 1):
		return false
	if int(player.PaintOverlayBlockCountForTest) != 1:
		return false
	if int(player.PaintOverlayWallCountForTest) != 1:
		return false
	return true

func fail(reason: String) -> bool:
	push_error("MP_PAINT_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
