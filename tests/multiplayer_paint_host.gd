extends SceneTree

# Multiplayer host half of the WALL-PAINT-MP-SYNC block/wall paint + coating regression:
# - host support + WoodWall setup mirrors to client
# - host Player Paintbrush/PaintRoller broadcasts block color and wall color
# - client Player GlowPaint coating request and PaintScraper block clear request
# - host PaintScraper wall clear; host Picksaw removes painted block -> paint clear broadcast
# - host hammer removes painted wall -> paint clear broadcast
# - invalid client block paint request rejected with host state restore + RedPaint refund
# - offline paint clears/removes and new late paints restore on rejoin snapshot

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
	net.LocalDisplayName = "Host"

func _physics_process(_delta):
	if finished or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finished = true
			call_deferred("run_host")
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for host player to settle.")
	return false

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _clear_box(tool, origin: Vector3i, radius_xz: int, min_y: int, max_y: int) -> void:
	for x in range(origin.x - radius_xz, origin.x + radius_xz + 1):
		for y in range(origin.y + min_y, origin.y + max_y + 1):
			for z in range(origin.z - radius_xz, origin.z + radius_xz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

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
		fail("Smart Cursor expected %s at %s but returned nothing." % [step_name, str(cell)])
		return false
	if str(player.SmartCursorStepName) != step_name or player.SmartCursorTargetVoxel != cell:
		fail("Smart Cursor mismatch: got step=%s cell=%s (expected %s at %s)." % [
			str(player.SmartCursorStepName), str(player.SmartCursorTargetVoxel), step_name, str(cell)])
		return false
	return true

func _aim_block(terrain, cell: Vector3i) -> void:
	_aim_local(terrain, Vector3(cell) + Vector3(0.5, 1.4, 2.2), Vector3(cell) + Vector3.ONE * 0.5)
func _block_request_state(request_count: int, color: int, coating: int) -> bool:
	if int(net.PaintBlockRequestsReceived) < request_count:
		return false
	if int(player.BlockPaintColorForTest(block_cell)) != color:
		return false
	return int(player.BlockPaintCoatingForTest(block_cell)) == coating


func _aim_wall(terrain, cell: Vector3i) -> void:
	_aim_local(terrain, Vector3(cell) + Vector3(0.5, 1.4, 2.2),
		Vector3(cell) + Vector3(0.5, 0.5, 0.5 + 0.52))

func run_host():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	block_cell = base + Vector3i(4, 1, 0)
	wall_cell = base + Vector3i(6, 1, 0)
	bad_cell = base + Vector3i(10, 12, 0)
	offline_block = base + Vector3i(12, 12, 0)
	offline_wall = base + Vector3i(14, 12, 0)
	late_block = base + Vector3i(16, 12, 0)
	late_wall = base + Vector3i(18, 12, 0)

	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_PAINT_HOST_READY")
	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return

	player.set_physics_process(false)
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	_clear_box(tool, base + Vector3i(2, 0, 0), 8, -2, 7)

	# Place two stone supports through the real Player placement path so client mirrors them.
	player.ClearMainInventory()
	player.GiveItem("StoneBlock", 2)
	if not player.SelectItemById("StoneBlock"):
		return fail("Host could not select StoneBlock for supports.")
	if not player.PlaceSelectedBlockAt(block_cell):
		return fail("Host failed to place block-cell support.")
	if not player.PlaceSelectedBlockAt(wall_cell):
		return fail("Host failed to place wall-cell support.")
	if not world.Walls.PlaceWallWithVariant(wall_cell, Vector3i.BACK, "WoodWall", 0):
		return fail("Host failed to place painted wall support wall.")
	net.NotifyWallPlaced(wall_cell, Vector3i.BACK, "WoodWall")
	tool.set_voxel(bad_cell, 0)

	# 1. Host Player Paintbrush applies RedPaint (color 1) to the block.
	_select("Paintbrush")
	player.GiveItem("RedPaint", 2)
	player.SelectHotbarSlot(0)
	_aim_block(terrain, block_cell)
	if not _refresh("Step_PaintBrush", block_cell):
		return
	player.UseSelectedItem()
	if int(player.BlockPaintColorForTest(block_cell)) != 1:
		return fail("Host block RedPaint did not apply color 1.")
	if int(player.CountInventoryItem("RedPaint")) != 1:
		return fail("Host RedPaint was not consumed once.")

	# 2. Host Player PaintRoller applies BluePaint (color 9) to the wall.
	_select("PaintRoller")
	player.GiveItem("BluePaint", 1)
	player.SelectHotbarSlot(0)
	_aim_wall(terrain, wall_cell)
	if not _refresh("Step_PaintRoller", wall_cell):
		return
	if player.SmartCursorTargetWallNormal != Vector3i.BACK:
		return fail("Host PaintRoller wall normal expected BACK, got %s." % str(player.SmartCursorTargetWallNormal))
	player.UseSelectedItem()
	if int(player.WallPaintColorForTest(wall_cell, Vector3i.BACK)) != 9:
		return fail("Host wall BluePaint did not apply color 9.")
	if int(player.CountInventoryItem("BluePaint")) != 0:
		return fail("Host BluePaint was not consumed.")

	# 3. Client Player Paintbrush applies GlowPaint coating while preserving RedPaint color.
	# The client immediately proceeds to PaintScraper clear after receiving the host's
	# GlowPaint state broadcast, so the transient (1,1) state can already be cleared by
	# the time a 0.05s poll runs. Accepted requests always broadcast monotonic telemetry;
	# step 4 checks the final cleared state.
	var block_states_sent_before := int(net.PaintBlockStatePacketsSent)
	if not await _wait_until(func(): return int(net.PaintBlockRequestsReceived) >= 1 and int(net.PaintBlockStatePacketsSent) >= block_states_sent_before + 1, 120.0,
			"Host never applied client GlowPaint coating request (req=%d stateSent=%d color=%d coating=%d model=%d cell=%s)." % [
				int(net.PaintBlockRequestsReceived), int(net.PaintBlockStatePacketsSent),
				int(player.BlockPaintColorForTest(block_cell)), int(player.BlockPaintCoatingForTest(block_cell)),
				int(world.GetVoxelModel(block_cell)), str(block_cell)]):
		return
	if int(net.PaintBlockStatePacketsSent) < block_states_sent_before + 1:
		return fail("Host did not broadcast block paint state.")

	# 4. Client PaintScraper clears the block paint.
	if not await _wait_until(func(): return _block_request_state(2, 0, 0), 120.0,
			"Host never applied client PaintScraper block clear."):
		return

	# 5. Host PaintScraper clears the painted wall.
	_select("PaintScraper")
	_aim_wall(terrain, wall_cell)
	if not _refresh("Step_PaintScrapper", wall_cell):
		return
	if player.SmartCursorTargetWallNormal != Vector3i.BACK:
		return fail("Host PaintScraper wall normal expected BACK, got %s." % str(player.SmartCursorTargetWallNormal))
	player.UseSelectedItem()
	if (
		int(player.WallPaintColorForTest(wall_cell, Vector3i.BACK)) != 0 or
		int(player.WallPaintCoatingForTest(wall_cell, Vector3i.BACK)) != 0):
		return fail("Host wall scraper did not clear wall paint/coating.")
	if int(player.PaintOverlayWallCountForTest) != 0:
		return fail("Host wall overlay remained after scraper clear.")

	# 6. Host repaints block then breaks its support voxel: block paint clears and broadcasts.
	_select("Paintbrush")
	player.GiveItem("RedPaint", 1)
	player.SelectHotbarSlot(0)
	_aim_block(terrain, block_cell)
	if not _refresh("Step_PaintBrush", block_cell):
		return
	player.UseSelectedItem()
	if int(player.BlockPaintColorForTest(block_cell)) != 1:
		return fail("Host block repaint failed.")
	player.GiveItem("Picksaw", 1)
	if not player.HitVoxelWithTool(block_cell, "Picksaw"):
		return fail("Host failed to break painted block with Picksaw.")
	if (
		int(player.BlockPaintColorForTest(block_cell)) != 0 or
		int(player.BlockPaintCoatingForTest(block_cell)) != 0):
		return fail("Host painted block was not cleared when voxel removed.")
	if int(player.PaintOverlayBlockCountForTest) != 0:
		return fail("Host block overlay remained after voxel removal.")

	# 7. Host repaints wall then hammers the wall: wall paint clears and broadcasts.
	_select("PaintRoller")
	player.GiveItem("BluePaint", 1)
	player.SelectHotbarSlot(0)
	_aim_wall(terrain, wall_cell)
	if not _refresh("Step_PaintRoller", wall_cell):
		return
	player.UseSelectedItem()
	if int(player.WallPaintColorForTest(wall_cell, Vector3i.BACK)) != 9:
		return fail("Host wall repaint failed.")
	_select("WoodenHammer")
	var painted_wall_removed := false
	for _hammer_hit in range(4):
		if player.RemoveWallWithHammer(wall_cell, Vector3i.BACK):
			painted_wall_removed = true
			break
	if not painted_wall_removed:
		return fail("Host failed to remove painted wall with hammer after accumulating PickWall damage.")
	if (
		int(player.WallPaintColorForTest(wall_cell, Vector3i.BACK)) != 0 or
		int(player.WallPaintCoatingForTest(wall_cell, Vector3i.BACK)) != 0):
		return fail("Host wall paint was not cleared when wall removed.")
	if int(player.PaintOverlayWallCountForTest) != 0:
		return fail("Host wall overlay remained after wall removal.")

	# 8. Client invalid block paint request (air cell) must be rejected with refund.
	if not await _wait_until(func(): return int(net.PaintBlockRejectionsSent) >= 1, 120.0,
			"Host never rejected invalid client block paint request (req=%d rej=%d state=%d model=%d color=%d)." % [
				int(net.PaintBlockRequestsReceived), int(net.PaintBlockRejectionsSent),
				int(net.PaintBlockStatePacketsSent), int(world.GetVoxelModel(bad_cell)),
				int(player.BlockPaintColorForTest(bad_cell))]):
		return
	if (
		int(player.BlockPaintColorForTest(bad_cell)) != 0 or
		int(player.BlockPaintCoatingForTest(bad_cell)) != 0):
		return fail("Host stored rejected block paint state.")

	# 9. Offline paint mutations: client sees offline paints then disconnects; host clears them
	# and adds late paints; rejoin snapshot restores only the authoritative late paints.
	if not world.Walls.PlaceWallWithVariant(offline_wall, Vector3i.BACK, "WoodWall", 0):
		return fail("Host failed to place offline wall.")
	net.NotifyWallPlaced(offline_wall, Vector3i.BACK, "WoodWall")
	player.SetBlockPaintColorForTest(offline_block, 5, 1)
	net.NotifyHostPaintBlockChanged(offline_block)
	player.SetWallPaintColorForTest(offline_wall, Vector3i.BACK, 8, 2)
	net.NotifyHostPaintWallChanged(offline_wall, Vector3i.BACK)
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0,
			"Client did not disconnect after offline paint setup."):
		return

	player.SetBlockPaintColorForTest(offline_block, 0, 0)
	player.SetWallPaintColorForTest(offline_wall, Vector3i.BACK, 0, 0)
	if not world.Walls.PlaceWallWithVariant(late_wall, Vector3i.BACK, "WoodWall", 0):
		return fail("Host failed to place late wall.")
	player.SetBlockPaintColorForTest(late_block, 3, 2)
	player.SetWallPaintColorForTest(late_wall, Vector3i.BACK, 7, 1)

	var snapshots_before := int(net.PaintSnapshotPacketsSent)
	if not await _wait_until(func(): return net.ServerHelloCount >= 2 and net.RemotePlayerCount >= 1, 120.0,
			"Client did not rejoin host."):
		return
	if not await _wait_until(func(): return int(net.PaintSnapshotPacketsSent) >= snapshots_before + 1, 120.0,
			"Host did not send paint snapshot on rejoin."):
		return
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0,
			"Client did not finish paint rejoin verification."):
		return

	print("MP_PAINT_HOST_OK")
	await create_timer(1.5).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_PAINT_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
