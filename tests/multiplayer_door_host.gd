extends SceneTree

# Multiplayer host half of the ART-F26 door sync regression:
# - host support build + host door placement snapshot
# - client remote open/close and host-authoritative direction
# - host wiring pulse opens door and broadcasts state
# - client pickaxe reclaim -> host drop + mirrored removal
# - client remote door placement validated by host
# - client disconnect/rejoin -> door snapshot restores B/C directions/open state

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

func _door_at(anchor: Vector3i):
	for node in get_nodes_in_group("placed_doors"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.VoxelPos == anchor:
			return node
	return null

func _drops_of(item_id: String) -> Array:
	var result := []
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			result.append(node)
	return result

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _place_host_door(anchor: Vector3i) -> Variant:
	player.ClearMainInventory()
	player.GiveItem("EbonwoodDoor", 1)
	if not player.SelectItemById("EbonwoodDoor"):
		fail("Host could not select EbonwoodDoor.")
		return null
	if not player.PlaceSelectedBlockAt(anchor):
		fail("Host failed to place EbonwoodDoor at %s." % str(anchor))
		return null
	return _door_at(anchor)

func run_host():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000

	var base := Vector3i((player.global_position / 0.5).floor())
	anchors = {
		"a": base + Vector3i(4, 12, 0),
		"b": base + Vector3i(8, 12, 0),
		"c": base + Vector3i(12, 12, 0),
	}
	var err = net.HostServer(port, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_DOOR_HOST_READY")
	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return

	var tool = world.Terrain.get_voxel_tool()
	for key in anchors:
		var origin: Vector3i = anchors[key]
		for x in range(-1, 3):
			for z in range(-2, 3):
				for y in range(-1, 5):
					tool.set_voxel(origin + Vector3i(x, y, z), 0)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("StoneBlock", 4 * 3 * anchors.size())
	player.SelectItemById("StoneBlock")
	for key in anchors:
		var origin: Vector3i = anchors[key]
		for x in [0, 1]:
			for y in [-1, 3]:
				if not player.PlaceSelectedBlockAt(origin + Vector3i(x, y, 0)):
					return fail("Host support failed at %s for %s." % [str(origin + Vector3i(x, y, 0)), str(key)])
	await create_timer(0.5).timeout

	var door_a = _place_host_door(anchors["a"])
	if door_a == null:
		return
	await process_frame

	# Client remote open from +Z side -> host authoritative -Z direction.
	# Polling IsOpen here can miss a fast open->close round trip; the client mirror
	# already verifies the open state, and OpenDirection remains -1 after closing.
	if not await _wait_until(func(): return int(net.DoorStateRequestsReceived) >= 1 and int(door_a.OpenDirection) == -1, 120.0,
			"Client remote open of door A never reached host with direction -1."):
		return
	if not await _wait_until(func(): return not door_a.IsOpen and int(net.DoorStateRequestsReceived) >= 2, 120.0,
			"Client remote close of door A never reached host."):
		return
	# Let the client mirror observe the closed broadcast before the next wired open.
	await create_timer(0.8).timeout

	# Host wiring opens the closed door; state broadcasts to the client.
	var wiring = world.Wiring
	var sw: Vector3i = anchors["a"] + Vector3i(3, 0, 0)
	if not wiring.AddDeviceColored(sw, "Switch", 0):
		return fail("Host failed to add door switch.")
	wiring.PlaceWireColor(anchors["a"], 0)
	wiring.PlaceWireColor(anchors["a"] + Vector3i.RIGHT, 0)
	wiring.PlaceWireColor(anchors["a"] + Vector3i.RIGHT * 2, 0)
	wiring.TriggerAtColor(sw, 0)
	if not door_a.IsOpen:
		return fail("Host wired pulse did not open door A.")
	if bool(door_a.AutoOpened):
		return fail("Wired door A should not be marked auto-opened.")
	await process_frame

	# Client reclaims the door via pickaxe request; host spawns one tracked drop.
	if not await _wait_until(func(): return int(net.DoorRemoveRequestsReceived) >= 1 and _door_at(anchors["a"]) == null, 120.0,
			"Host never removed client-reclaimed door A."):
		return
	if int(net.DoorRemovePacketsSent) < 1:
		return fail("Host did not broadcast ClientRemoveDoor.")
	if _drops_of("EbonwoodDoor").size() != 1:
		return fail("Host expected one EbonwoodDoor reclaim drop, got %d." % _drops_of("EbonwoodDoor").size())

	# Client remote places door B; host validates/spawns, then opens toward -Z.
	if not await _wait_until(func(): return int(net.DoorPlaceRequestsReceived) >= 1 and _door_at(anchors["b"]) != null, 120.0,
			"Host never validated/spawned client door B."):
		return
	var door_b = _door_at(anchors["b"])
	if str(door_b.FurnitureId) != "EbonwoodDoor":
		return fail("Host client door B furniture mismatch: %s." % str(door_b.FurnitureId))
	if not door_b.UseDoorFrom(world, door_b.global_position + Vector3(0.25, 0.75, 0.9)):
		return fail("Host failed to open door B after client placement.")
	if int(door_b.OpenDirection) != -1:
		return fail("Host door B direction expected -1, got %d." % int(door_b.OpenDirection))

	# Client disconnects; host prepares offline door C.
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0, "Client did not disconnect."):
		return
	var door_c = _place_host_door(anchors["c"])
	if door_c == null:
		return
	if not door_c.UseDoorFrom(world, door_c.global_position + Vector3(0.25, 0.75, 0.9)):
		return fail("Host failed to open offline door C.")
	if int(door_c.OpenDirection) != -1:
		return fail("Host door C direction expected -1, got %d." % int(door_c.OpenDirection))
	await process_frame

	var snap_before := int(net.DoorSnapshotPacketsSent)
	if not await _wait_until(func(): return net.ServerHelloCount >= 2 and net.RemotePlayerCount >= 1, 120.0,
			"Client did not rejoin host."):
		return
	if not await _wait_until(func(): return int(net.DoorSnapshotPacketsSent) >= snap_before + 1, 120.0,
			"Host did not send door snapshot on rejoin."):
		return
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0,
			"Client did not finish door rejoin verification."):
		return

	print("MP_DOOR_HOST_OK")
	await create_timer(1.5).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_DOOR_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
