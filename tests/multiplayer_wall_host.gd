extends SceneTree

# Multiplayer host half of the WALL-MP-SYNC background wall regression:
# - host support setup + host wall placement (direct variant 2 and real Smart Cursor Player path)
# - client wall placement validated/broadcast by host; invalid placement rejected with item return
# - client hammer removal request -> host authoritative removal and broadcast
# - host hammer removal broadcast; backing voxel removal removes attached wall and broadcasts
# - client disconnect: offline wall removal + new offline wall; rejoin snapshot restores exact walls/variants

const PORT := 17825

var world
var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false
var anchors := {}
var smart_cell := Vector3i.ZERO
var late_cell := Vector3i.ZERO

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

func _wall_at(anchor: Vector3i, normal: Vector3i) -> Array:
	if world.Walls.HasWall(anchor, normal):
		return [world.Walls.GetWallId(anchor, normal), int(world.Walls.GetWallStoredVariant(anchor, normal))]
	return []

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _set_support(tool: VoxelTool, cell: Vector3i, model: int) -> void:
	for x in range(-1, 2):
		for y in range(-1, 2):
			for z in range(-1, 2):
				tool.set_voxel(cell + Vector3i(x, y, z), 0)
	tool.set_voxel(cell, model)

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
	anchors = {
		"host_a": base + Vector3i(4, 8, 0),
		"client_b": base + Vector3i(8, 8, 0),
		"backing": base + Vector3i(12, 8, 0),
		"offline": base + Vector3i(16, 8, 0),
		"late": base + Vector3i(20, 8, 0),
	}
	smart_cell = base + Vector3i(2, 1, 0)
	late_cell = anchors["late"]

	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_WALL_HOST_READY")
	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return

	var tool = world.Terrain.get_voxel_tool()
	var stone := int(world.GetBlockModel("Stone"))
	# High isolated support voxels for network placements; no nearby terrain.
	for key in anchors:
		_set_support(tool, anchors[key], stone)

	# Smart Cursor support setup near the player (same coordinate pattern as test_wall_catalog).
	for x in range(base.x - 6, base.x + 7):
		for y in range(base.y, base.y + 6):
			for z in range(base.z - 6, base.z + 7):
				tool.set_voxel(Vector3i(x, y, z), 0)
	tool.set_voxel(smart_cell, stone)
	await process_frame

	# 1. Host wall A with explicit variant 2; broadcast to client.
	if not world.Walls.PlaceWallWithVariant(anchors["host_a"], Vector3i.BACK, "DirtWall", 2):
		return fail("Host failed to place wall A.")
	net.NotifyWallPlaced(anchors["host_a"], Vector3i.BACK, "DirtWall")

	# 2. Real Player Smart Cursor placement path at smart_cell/right face.
	var aim_origin: Vector3 = world.Terrain.to_global(Vector3(base) + Vector3(0.5, 1.5, 0.5))
	player.ClearMainInventory()
	player.GiveItem("DirtWall", 2)
	player.SelectHotbarSlot(0)
	player.SetSmartCursorAimForTest(aim_origin, Vector3.RIGHT)
	player.SetSmartCursorWanted(true, false)
	if not player.RefreshSmartCursorForTest(false):
		return fail("Host Smart Cursor did not lock onto Step_Walls for support %s." % str(smart_cell))
	if str(player.SmartCursorStepName) != "Step_Walls":
		return fail("Host Smart Cursor step expected Step_Walls, got %s." % str(player.SmartCursorStepName))
	var target_cell: Vector3i = player.SmartCursorTargetVoxel
	var target_norm: Vector3i = player.SmartCursorTargetWallNormal
	if target_cell != smart_cell or target_norm != Vector3i.LEFT:
		return fail("Host Smart Cursor target mismatch: cell=%s normal=%s (expected %s LEFT)." % [
			str(target_cell), str(target_norm), str(smart_cell)])
	player.UseSelectedItem()
	if str(world.Walls.GetWallId(smart_cell, Vector3i.LEFT)) != "DirtWall":
		return fail("Host Player.UseSelectedItem did not place Smart Cursor wall at %s." % str(smart_cell))
	if int(player.CountInventoryItem("DirtWall")) != 1:
		return fail("Host Smart Cursor wall placement did not consume one DirtWall.")

	# 3. Host places backing and offline walls; the client mirrors them before the tests below.
	if not world.Walls.PlaceWallWithVariant(anchors["backing"], Vector3i.BACK, "StoneWall", 0):
		return fail("Host failed to place backing wall.")
	net.NotifyWallPlaced(anchors["backing"], Vector3i.BACK, "StoneWall")
	if not world.Walls.PlaceWallWithVariant(anchors["offline"], Vector3i.BACK, "WoodWall", 1):
		return fail("Host failed to place offline wall.")
	net.NotifyWallPlaced(anchors["offline"], Vector3i.BACK, "WoodWall")
	await create_timer(0.25).timeout

	# 4. Client remote placement B (variant 1) must be validated and accepted by host.
	if not await _wait_until(func(): return int(net.WallPlaceRequestsReceived) >= 1 and not _wall_at(anchors["client_b"], Vector3i.BACK).is_empty(), 120.0,
			"Host never validated/spawned client wall B."):
		return
	var b: Array = _wall_at(anchors["client_b"], Vector3i.BACK)
	if b.is_empty() or str(b[0]) != "DirtWall" or int(b[1]) != 1:
		return fail("Host wall B state mismatch: %s." % str(b))
	# Client also sends an unsupported placement; host must reject it.
	if not await _wait_until(func(): return int(net.WallPlaceRejectionsSent) >= 1, 120.0,
			"Host never rejected the client invalid wall placement."):
		return
	if not _wall_at(base + Vector3i(28, 8, 0), Vector3i.BACK).is_empty():
		return fail("Host retained a rejected client wall.")

	# 5. Client hammer removal of B -> host removes authoritative wall and broadcasts.
	if not await _wait_until(func(): return int(net.WallRemoveRequestsReceived) >= 1 and _wall_at(anchors["client_b"], Vector3i.BACK).is_empty(), 120.0,
			"Host never removed client-hammered wall B."):
		return
	if int(net.WallRemovePacketsSent) < 1:
		return fail("Host did not broadcast client wall B removal.")

	# 6. Host hammer removal of A -> broadcast to client.
	player.ClearMainInventory()
	player.GiveItem("WoodenHammer", 1)
	if not player.SelectItemById("WoodenHammer"):
		return fail("Host could not select WoodenHammer.")
	var host_removed := false
	for _hammer_hit in range(4):
		if player.RemoveWallWithHammer(anchors["host_a"], Vector3i.BACK):
			host_removed = true
			break
	if not host_removed:
		return fail("Host failed to remove wall A with hammer after accumulating PickWall damage.")
	if not _wall_at(anchors["host_a"], Vector3i.BACK).is_empty():
		return fail("Host wall A still exists after hammer removal.")

	# 7. Host removes backing voxel -> attached backing wall must be removed and broadcast.
	player.GiveItem("Picksaw", 1)
	if not player.HitVoxelWithTool(anchors["backing"], "Picksaw"):
		return fail("Host failed to break backing support voxel with Picksaw.")
	await process_frame
	if not _wall_at(anchors["backing"], Vector3i.BACK).is_empty():
		return fail("Host wall mounted on removed backing voxel still exists.")
	await create_timer(0.25).timeout

	# 8. Client disconnects; host removes the offline wall and adds a new wall for rejoin snapshot.
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0, "Client did not disconnect."):
		return
	world.Walls.RemoveWall(anchors["offline"], Vector3i.BACK)
	_set_support(tool, late_cell, stone)
	if not world.Walls.PlaceWallWithVariant(late_cell, Vector3i.BACK, "StoneWall", 1):
		return fail("Host failed to place late offline wall.")
	await process_frame

	# 9. Client rejoins and receives snapshot with the surviving walls/variants.
	var snapshots_before := int(net.WallSnapshotPacketsSent)
	if not await _wait_until(func(): return net.ServerHelloCount >= 2 and net.RemotePlayerCount >= 1, 120.0,
			"Client did not rejoin host."):
		return
	if not await _wait_until(func(): return int(net.WallSnapshotPacketsSent) >= snapshots_before + 1, 120.0,
			"Host did not send wall snapshot on rejoin."):
		return
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0,
			"Client did not finish wall rejoin verification."):
		return

	print("MP_WALL_HOST_OK")
	await create_timer(1.5).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_WALL_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
