extends SceneTree

# Host half of the two-process handshake guard / disconnect feedback regression.
# MP_GUARD_CASE = wrongpass | banned | full | disconnect
const HOST_SEED := 2111255746
var mode := "wrongpass"
var port := 17961
var world
var player
var net
var settled := false
var start_ms := 0

func _initialize():
	start_ms = Time.get_ticks_msec()
	mode = OS.get_environment("MP_GUARD_CASE").strip_edges()
	if mode == "":
		mode = "wrongpass"
	var port_text := OS.get_environment("MP_GUARD_PORT").strip_edges()
	if port_text != "":
		port = int(port_text)
	DirAccess.make_dir_recursive_absolute("user://Worlds")
	var f := FileAccess.open("user://Worlds/Test.wld", FileAccess.WRITE)
	f.store_string('{"WorldName":"Test","Seed":%d}' % HOST_SEED)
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
	net.LocalDisplayName = "GuardHost"

func _physics_process(_delta):
	if settled or player == null:
		return false
	if player.is_on_floor():
		settled = true
		call_deferred("run_host")
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for host player to settle.")
	return false

func fail(reason: String):
	push_error("GUARD_HOST_FAIL: " + reason)
	quit(1)

func _wait_until(pred: Callable, timeout_s: float) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_s * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if bool(pred.call()):
			return true
		await create_timer(0.05).timeout
	return bool(pred.call())

func run_host():
	world.get_node("SpawnManager/SpawnTimer").stop()
	player.Health = 100000
	player.HealthMax = 100000
	var ban_path := OS.get_environment("MP_BANLIST")
	if mode == "banned":
		var bf := FileAccess.open(ban_path, FileAccess.WRITE)
		bf.store_string("name:BannedTester\n")
		bf.close()
		net.ConfigureServer("", 2, "", ban_path, false)
	elif mode == "full":
		net.ConfigureServer("", 1, "", ban_path, false)
	else:
		net.ConfigureServer("correct", 2, "", ban_path, false)
	var err = net.HostServer(port, 2)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_GUARD_HOST_READY")

	match mode:
		"wrongpass":
			if not await _wait_until(func(): return int(net.PasswordRejectionsSent) >= 1, 90.0):
				return fail("Host never rejected a wrong-password client.")
		"banned":
			if not await _wait_until(func(): return int(net.BanRejectionsSent) >= 1, 90.0):
				return fail("Host never rejected a banned client.")
		"full":
			if not await _wait_until(func(): return int(net.RemotePlayerCount) >= 1 and int(net.ServerHelloCount) >= 1, 90.0):
				return fail("Keeper client never joined full-test host.")
			if not await _wait_until(func(): return int(net.FullRejectionsSent) >= 1, 90.0):
				return fail("Host never rejected a client when full.")
		"disconnect":
			if not await _wait_until(func(): return int(net.RemotePlayerCount) >= 1 and int(net.ServerHelloCount) >= 1, 90.0):
				return fail("Client never joined host for disconnect test.")
			await create_timer(0.8).timeout
			net.Disconnect()
			print("MP_GUARD_HOST_OK")
			quit(0)
			return
	if int(net.RejectedJoinCount) < 1:
		return fail("No rejected join recorded.")
	# Stay alive until the rejected client has processed the reliable rejection and
	# closed its own connection (keeps the test deterministic under CPU load).
	var expected_max_peers := 2 if mode == "full" else 1
	var settled := await _wait_until(func(): return int(net.ConnectedPeerCount) <= expected_max_peers, 60.0)
	if not settled:
		return fail("Rejected client did not close its connection after rejection (peers=%d)." % int(net.ConnectedPeerCount))
	print("MP_GUARD_HOST_OK")
	await create_timer(0.5).timeout
	net.Disconnect()
	quit(0)
