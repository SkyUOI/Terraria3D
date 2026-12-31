extends SceneTree

# Multiplayer client half of the WALL-MP-SYNC background wall regression.

const PORT := 17825

var world
var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false
var anchors := {}
var smart_cell := Vector3i.ZERO
var bad_cell := Vector3i.ZERO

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

func _wall_at(anchor: Vector3i, normal: Vector3i) -> Array:
	if world.Walls.HasWall(anchor, normal):
		return [world.Walls.GetWallId(anchor, normal), int(world.Walls.GetWallStoredVariant(anchor, normal))]
	return []

func _wall_count() -> int:
	return int(world.Walls.WallCount)

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _initial_walls_ready() -> bool:
	if _wall_at(anchors["host_a"], Vector3i.BACK) != ["DirtWall", 2]:
		return false
	# Smart Cursor wall variant is random 0..2; accept any stored variant.
	var smart_wall: Array = _wall_at(smart_cell, Vector3i.LEFT)
	if smart_wall.is_empty() or str(smart_wall[0]) != "DirtWall":
		return false
	if _wall_at(anchors["backing"], Vector3i.BACK) != ["StoneWall", 0]:
		return false
	if _wall_at(anchors["offline"], Vector3i.BACK) != ["WoodWall", 1]:
		return false
	return true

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
	anchors = {
		"host_a": base + Vector3i(4, 8, 0),
		"client_b": base + Vector3i(8, 8, 0),
		"backing": base + Vector3i(12, 8, 0),
		"offline": base + Vector3i(16, 8, 0),
		"late": base + Vector3i(20, 8, 0),
	}
	smart_cell = base + Vector3i(2, 1, 0)
	bad_cell = base + Vector3i(28, 8, 0)

	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return
	if not await _wait_until(_initial_walls_ready, 120.0,
			"Client never received initial host walls/variants."):
		return
	if int(net.WallSpawnPacketsReceived) < 1:
		return fail("Client expected at least one wall spawn packet.")

	# 1. Client remote placement B at a host-backed cell, variant 1.
	var spawns_before := int(net.WallSpawnPacketsReceived)
	if not world.Walls.PlaceWallWithVariant(anchors["client_b"], Vector3i.BACK, "DirtWall", 1):
		return fail("Client failed to optimistically place wall B.")
	net.NotifyWallPlaced(anchors["client_b"], Vector3i.BACK, "DirtWall")
	if int(net.WallPlaceRequestsSent) < 1:
		return fail("Client wall placement did not send ServerRequestWallPlace.")
	if not await _wait_until(func(): return int(net.WallSpawnPacketsReceived) >= spawns_before + 1 and _wall_at(anchors["client_b"], Vector3i.BACK) == ["DirtWall", 1], 120.0,
			"Host did not broadcast confirmed wall B."):
		return

	# 2. Client invalid placement (no host backing) is optimistically local, then rejected and refunded.
	player.ClearMainInventory()
	if not world.Walls.PlaceWallWithVariant(bad_cell, Vector3i.BACK, "DirtWall", 0):
		return fail("Client failed to optimistically place invalid wall.")
	net.NotifyWallPlaced(bad_cell, Vector3i.BACK, "DirtWall")
	if not await _wait_until(func(): return int(net.WallPlaceRejectionsReceived) >= 1 and _wall_at(bad_cell, Vector3i.BACK).is_empty(), 120.0,
			"Host rejection did not remove/refund invalid client wall."):
		return
	if int(player.CountInventoryItem("DirtWall")) != 1:
		return fail("Rejected client wall did not refund DirtWall (got %d)." % int(player.CountInventoryItem("DirtWall")))

	# 3. Client hammers wall B: request sent, host broadcasts removal, mirror clears.
	player.ClearMainInventory()
	player.GiveItem("WoodenHammer", 1)
	if not player.SelectItemById("WoodenHammer"):
		return fail("Client could not select WoodenHammer.")
	# WoodenHammer needs 3 hits (37 PickWall damage each) before the client requests removal.
	var requested_removal := false
	for _hammer_hit in range(4):
		if player.RemoveWallWithHammer(anchors["client_b"], Vector3i.BACK):
			requested_removal = true
			break
	if not requested_removal:
		return fail("Client failed to request wall B hammer removal after accumulating 100 damage.")
	if int(net.WallRemoveRequestsSent) < 1:
		return fail("Client hammer removal did not send ServerRequestWallRemove.")
	if not await _wait_until(func(): return _wall_at(anchors["client_b"], Vector3i.BACK).is_empty() and int(net.WallRemovePacketsReceived) >= 1, 120.0,
			"Client wall B mirror was not removed by host broadcast."):
		return

	# 4. Host hammer removal of wall A mirrors on client.
	if not await _wait_until(func(): return _wall_at(anchors["host_a"], Vector3i.BACK).is_empty(), 120.0,
			"Client never mirrored host wall A hammer removal."):
		return

	# 5. Host backing voxel removal removes and broadcasts the backing wall.
	if not await _wait_until(func(): return _wall_at(anchors["backing"], Vector3i.BACK).is_empty(), 120.0,
			"Client never mirrored backing voxel wall removal."):
		return

	# 6. Wait for offline wall before abrupt disconnect; host removes it offline and adds a late wall.
	if not await _wait_until(func(): return _wall_at(anchors["offline"], Vector3i.BACK) == ["WoodWall", 1], 120.0,
			"Client never received host offline wall."):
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
	if not await _wait_until(func(): return int(net.WallSnapshotPacketsReceived) >= 1, 120.0,
			"Client did not receive rejoin wall snapshot."):
		return
	if not await _wait_until(_rejoin_walls_ready, 120.0,
			"Rejoin wall snapshot did not restore the surviving walls/variants."):
		return

	print("MP_WALL_CLIENT_OK")
	await create_timer(0.6).timeout
	if is_instance_valid(net):
		net.Disconnect()
	await create_timer(0.4).timeout
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func _rejoin_walls_ready() -> bool:
	# Host snapshots include world-generated walls, so validate the test anchors
	# explicitly rather than comparing global Walls.WallCount to 2.
	if not _wall_at(anchors["offline"], Vector3i.BACK).is_empty():
		return false
	if not _wall_at(anchors["host_a"], Vector3i.BACK).is_empty():
		return false
	if not _wall_at(anchors["client_b"], Vector3i.BACK).is_empty():
		return false
	if not _wall_at(anchors["backing"], Vector3i.BACK).is_empty():
		return false
	if not _wall_at(bad_cell, Vector3i.BACK).is_empty():
		return false
	var smart_wall: Array = _wall_at(smart_cell, Vector3i.LEFT)
	if smart_wall.is_empty() or str(smart_wall[0]) != "DirtWall":
		return false
	if _wall_at(anchors["late"], Vector3i.BACK) != ["StoneWall", 1]:
		return false
	return true

func fail(reason: String) -> bool:
	push_error("MP_WALL_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
