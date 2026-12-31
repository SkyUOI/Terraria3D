extends SceneTree

# Multiplayer host half of the Portal Gun sync regression (COM-08).

const PORT := 17792

var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false

func _initialize():
	start_ms = Time.get_ticks_msec()
	DirAccess.make_dir_recursive_absolute("user://Worlds")
	var f := FileAccess.open("user://Worlds/Test.wld", FileAccess.WRITE)
	f.store_string('{"WorldName":"Test","Seed":2111255746}')
	f.close()
	call_deferred("setup")

func setup():
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	net = world.Network

func _physics_process(_delta):
	if finished or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finished = true
			call_deferred("run_host")
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for player to settle.")
	return false

func run_host():
	current_scene.get_node("SpawnManager/SpawnTimer").stop()
	var spawn_pos := player.global_position
	var base := Vector3i((spawn_pos / 0.5).floor())
	var cell_a := base + Vector3i(3, 2, 2)
	var cell_b := base + Vector3i(5, 2, 2)
	var cell_c := base + Vector3i(7, 2, 2)
	var tool = current_scene.Terrain.get_voxel_tool()
	var stone: int = int(current_scene.GetBlockModel("Stone"))
	tool.set_voxel(cell_a, stone)
	tool.set_voxel(cell_b, stone)
	tool.set_voxel(cell_c, stone)

	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))

	# Host-authoritative portals (owner peer 1) placed before the client joins;
	# the late-join snapshot must replicate them.
	var orange = net.HostPlacePortal(1, cell_a, Vector3.UP, 0)
	var blue = net.HostPlacePortal(1, cell_b, Vector3.UP, 1)
	if orange == null or blue == null:
		return fail("HostPlacePortal failed before client join (orange=%s blue=%s)" % [str(orange), str(blue)])
	await process_frame
	if get_nodes_in_group("portal_gate").size() != 2:
		return fail("Host does not have 2 local portals after placement (count=%d)." % get_nodes_in_group("portal_gate").size())
	# Share the expected exit point with the client through a deterministic world offset
	# (computed from the same seeded terrain + same support cell).
	var expected_exit: Vector3 = blue.global_position + blue.SurfaceNormal * 1.25 - Vector3.UP * 0.9
	print("MP_PORTAL_HOST_READY")

	# Wait for client handshake and its host-authoritative portal placement request.
	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.RemotePlayerCount < 1:
		await create_timer(0.1).timeout
	if net.RemotePlayerCount < 1:
		return fail("Client never joined host.")
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.PortalPlacementRequestsReceived < 1:
		await create_timer(0.05).timeout
	if net.PortalPlacementRequestsReceived < 1:
		return fail("Host never received the client's ServerRequestPortalPlacement RPC.")
	# The client's own portal (owner peer != 1, form 0) must have been spawned by the host.
	var client_portal_found := false
	for gate in get_nodes_in_group("portal_gate"):
		if is_instance_valid(gate) and int(gate.OwnerPeerId) != 1 and int(gate.Form) == 0:
			client_portal_found = true
	if not client_portal_found:
		return fail("Host did not create the client-owned portal from its placement request.")

	# Wait for the client's portal teleport to be submitted back to the host.
	var client_peer: int = int(net.GetFirstRemotePeerId())
	var synced := false
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		if client_peer != 0:
			var target: Vector3 = net.GetRemoteTarget(client_peer)
			if target.distance_to(expected_exit) <= 1.2:
				synced = true
				break
		await create_timer(0.05).timeout
	if not synced:
		return fail("Host never observed the client's remote avatar teleport near the exit portal (target=%s expected=%s)." % [
			str(net.GetRemoteTarget(client_peer)) if client_peer != 0 else "<none>", str(expected_exit)])

	print("MP_PORTAL_HOST_OK")
	await create_timer(1.5).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_PORTAL_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
