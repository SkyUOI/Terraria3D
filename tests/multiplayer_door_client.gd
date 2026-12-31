extends SceneTree

# Multiplayer client half of the ART-F26 door sync regression.

const DEFAULT_PORT := 17823
var port := DEFAULT_PORT

var world
var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false
var anchors := {}

func _initialize():
	start_ms = Time.get_ticks_msec()
	var port_env := OS.get_environment("TERRARIA3D_TEST_PORT")
	if port_env.is_valid_int():
		port = int(port_env)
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

func _door_at(anchor: Vector3i):
	for node in get_nodes_in_group("placed_doors"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.VoxelPos == anchor:
			return node
	return null

func _door_count() -> int:
	var count := 0
	for node in get_nodes_in_group("placed_doors"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			count += 1
	return count

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _supports_ready() -> bool:
	for key in ["a", "b", "c"]:
		var origin: Vector3i = anchors[key]
		for x in [0, 1]:
			for y in [-1, 3]:
				if world.GetVoxelModel(origin + Vector3i(x, y, 0)) == 0:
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

	var base := Vector3i((player.global_position / 0.5).floor())
	anchors = {
		"a": base + Vector3i(4, 12, 0),
		"b": base + Vector3i(8, 12, 0),
		"c": base + Vector3i(12, 12, 0),
	}
	var err = net.JoinServer("127.0.0.1", port)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return
	if not await _wait_until(_supports_ready, 120.0, "Client never received host door supports."):
		return
	if not await _wait_until(func(): return _door_at(anchors["a"]) != null and bool(_door_at(anchors["a"]).IsNetworkProxy), 120.0,
			"Client never received host-placed door A."):
		return

	var door_a = _door_at(anchors["a"])
	if door_a.IsOpen:
		return fail("Door A should start closed.")
	var actor_back: Vector3 = door_a.global_position + Vector3(0.25, 0.75, 0.8)
	if not door_a.UseDoorFrom(world, actor_back):
		return fail("Client failed to send door A open request.")
	if not await _wait_until(func(): return door_a.IsOpen and int(door_a.OpenDirection) == -1, 120.0,
			"Client mirror door A did not open toward -Z via host."):
		return
	if not door_a.UseDoorFrom(world, actor_back):
		return fail("Client failed to send door A close request.")
	if not await _wait_until(func(): return not door_a.IsOpen, 120.0,
			"Client close request for door A did not close mirror."):
		return

	# Host wiring opens door A; client mirror sees authoritative state.
	if not await _wait_until(func(): return door_a.IsOpen and not bool(door_a.AutoOpened), 120.0,
			"Client did not receive host wired-open door state."):
		return
	await create_timer(0.25).timeout

	# Client pickaxe reclaims door A -> host drop + mirrored removal, no local item dupe.
	var inv_before: int = int(player.CountInventoryItem("EbonwoodDoor"))
	if not player.HitVoxelWithTool(anchors["a"], "Picksaw"):
		return fail("Client failed to send door A reclaim request.")
	if not await _wait_until(func(): return int(net.DoorRemovePacketsReceived) >= 1 and _door_at(anchors["a"]) == null, 120.0,
			"Client mirror door A was not removed by host broadcast."):
		return
	if not await _wait_until(func(): return int(net.FindDropByItem("EbonwoodDoor")) > 0, 120.0,
			"Host door reclaim drop proxy never reached client."):
		return
	if int(player.CountInventoryItem("EbonwoodDoor")) != inv_before:
		return fail("Client reclaim duplicated/lost EbonwoodDoor inventory.")

	# Client remote places door B; host validates/spawns and opens toward -Z.
	player.GiveItem("EbonwoodDoor", 1)
	if not player.SelectItemById("EbonwoodDoor"):
		return fail("Client could not select EbonwoodDoor for placement.")
	if not player.PlaceSelectedBlockAt(anchors["b"]):
		return fail("Client failed to place door B remotely.")
	if int(net.DoorPlaceRequestsSent) < 1:
		return fail("Client placement did not send ServerRequestDoorPlace.")
	if not await _wait_until(func(): return _door_at(anchors["b"]) != null and bool(_door_at(anchors["b"]).IsNetworkProxy), 120.0,
			"Client mirror door B was not confirmed by host."):
		return
	if int(player.CountInventoryItem("EbonwoodDoor")) != 0:
		return fail("Client door B placement did not consume item.")
	var door_b = _door_at(anchors["b"])
	if not await _wait_until(func(): return door_b.IsOpen and int(door_b.OpenDirection) == -1, 120.0,
			"Host did not open door B toward -Z on client mirror."):
		return

	# Abrupt disconnect/rejoin: host snapshot restores B and offline-placed C with directions.
	net.Disconnect()
	await create_timer(0.8).timeout
	err = net.JoinServer("127.0.0.1", port)
	if err != OK:
		return fail("RejoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client rejoin handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return int(net.DoorSnapshotPacketsReceived) >= 1, 120.0,
			"Client did not receive rejoin door snapshot."):
		return
	if not await _wait_until(func(): return _rejoin_ready(), 120.0,
			"Rejoin door snapshot did not match B/C state/directions."):
		return

	print("MP_DOOR_CLIENT_OK")
	await create_timer(0.6).timeout
	if is_instance_valid(net):
		net.Disconnect()
	await create_timer(0.4).timeout
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func _rejoin_ready() -> bool:
	# Snapshot also includes natural Dungeon/world-gen doors as network proxies;
	# verify A is gone and B/C states rather than requiring exactly two doors.
	var a = _door_at(anchors["a"])
	var b = _door_at(anchors["b"])
	var c = _door_at(anchors["c"])
	if a != null or b == null or c == null:
		return false
	if not bool(b.IsNetworkProxy) or not bool(c.IsNetworkProxy):
		return false
	if not bool(b.IsOpen) or int(b.OpenDirection) != -1:
		return false
	if not bool(c.IsOpen) or int(c.OpenDirection) != -1:
		return false
	return true

func fail(reason: String) -> bool:
	push_error("MP_DOOR_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
