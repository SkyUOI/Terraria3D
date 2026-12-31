extends SceneTree

# Multiplayer client half of the Portal Gun sync regression (COM-08).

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
			call_deferred("run_client")
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for player to settle.")
	return false

func find_portal(owner_peer: int, form: int):
	for gate in get_nodes_in_group("portal_gate"):
		if is_instance_valid(gate) and not gate.is_queued_for_deletion() and int(gate.OwnerPeerId) == owner_peer and int(gate.Form) == form:
			return gate
	return null

func run_client():
	current_scene.get_node("SpawnManager/SpawnTimer").stop()
	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))

	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and not (net.IsHandshakeComplete and net.WorldInfoSynced):
		await create_timer(0.1).timeout
	if not net.IsHandshakeComplete or not net.WorldInfoSynced:
		return fail("Client handshake/world info did not complete.")

	# Host-placed orange/blue portals must arrive from the late-join snapshot.
	deadline = Time.get_ticks_msec() + 60000
	var orange = null
	var blue = null
	while Time.get_ticks_msec() < deadline:
		orange = find_portal(1, 0)
		blue = find_portal(1, 1)
		if orange != null and blue != null:
			break
		await create_timer(0.1).timeout
	if orange == null or blue == null:
		return fail("Client never received host-owned portal pair (orange=%s blue=%s count=%d)." % [
			str(orange), str(blue), get_nodes_in_group("portal_gate").size()])
	if net.PortalSyncReceivedCount < 2:
		return fail("Client portal sync counter too low (%d)." % net.PortalSyncReceivedCount)

	# Client requests its own host-authoritative portal on cell C.
	var spawn_pos := player.global_position
	var base := Vector3i((spawn_pos / 0.5).floor())
	var cell_c := base + Vector3i(7, 2, 2)
	net.RequestPortalPlacement(cell_c, Vector3.UP, 0)
	deadline = Time.get_ticks_msec() + 60000
	var own_portal = null
	while Time.get_ticks_msec() < deadline:
		for gate in get_nodes_in_group("portal_gate"):
			if is_instance_valid(gate) and not gate.is_queued_for_deletion() and int(gate.OwnerPeerId) != 1 and int(gate.Form) == 0:
				own_portal = gate
				break
		if own_portal != null:
			break
		await create_timer(0.05).timeout
	if own_portal == null:
		return fail("Client never received its own host-created portal mirror (count=%d)." % get_nodes_in_group("portal_gate").size())

	# Local player teleports through the host-owned pair and immediately syncs transform.
	var orange_pos: Vector3 = orange.global_position
	var blue_pos: Vector3 = blue.global_position
	var expected_exit: Vector3 = blue_pos + blue.SurfaceNormal * 1.25 - Vector3.UP * 0.9
	player.set_physics_process(false)
	player.velocity = Vector3.ZERO
	player.global_position = orange_pos - Vector3.UP * 0.1
	deadline = Engine.get_physics_frames() + 120
	while Engine.get_physics_frames() < deadline and player.global_position.distance_to(expected_exit) > 0.6:
		await physics_frame
	if player.global_position.distance_to(expected_exit) > 0.8:
		return fail("Client local player was not teleported by synced portals (at %s expected %s)." % [str(player.global_position), str(expected_exit)])
	await create_timer(0.5).timeout

	print("MP_PORTAL_CLIENT_OK")
	await create_timer(1.8).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_PORTAL_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
