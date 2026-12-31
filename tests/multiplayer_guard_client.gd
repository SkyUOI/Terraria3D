extends SceneTree

# Client half of the handshake guard / disconnect feedback regression.
const HOST_SEED := 2111255746
var mode := "wrongpass"
var role := "probe"
var port := 17961
var password := "wrong"
var expected := "WrongPassword"
var world
var player
var net
var settled := false
var start_ms := 0

func _initialize():
	start_ms = Time.get_ticks_msec()
	mode = OS.get_environment("MP_GUARD_CASE").strip_edges()
	role = OS.get_environment("MP_CLIENT_ROLE").strip_edges()
	password = OS.get_environment("MP_PASSWORD")
	expected = OS.get_environment("MP_EXPECT_CODE").strip_edges()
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
	if mode == "banned":
		net.LocalDisplayName = "BannedTester"
	elif role == "keeper":
		net.LocalDisplayName = "KeeperClient"
	else:
		net.LocalDisplayName = "ProbeClient"

func _physics_process(_delta):
	if settled or player == null:
		return false
	if player.is_on_floor():
		settled = true
		call_deferred("run_client")
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for client player to settle.")
	return false

func fail(reason: String):
	push_error("GUARD_CLIENT_FAIL: " + reason)
	quit(1)

func _wait_until(pred: Callable, timeout_s: float) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_s * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if bool(pred.call()):
			return true
		await create_timer(0.05).timeout
	return bool(pred.call())

func run_client():
	world.get_node("SpawnManager/SpawnTimer").stop()
	player.Health = 100000
	player.HealthMax = 100000
	var err = net.JoinServerWithPassword("127.0.0.1", port, password)
	if err != OK:
		return fail("JoinServerWithPassword failed: %s" % str(err))
	if role == "keeper":
		if not await _wait_until(func(): return net.IsHandshakeComplete and net.RemotePlayerCount >= 1, 90.0):
			return fail("Keeper client never handshook.")
		print("MP_GUARD_KEEPER_JOINED")
		await create_timer(120.0).timeout
		print("MP_GUARD_KEEPER_OK")
		net.Disconnect()
		quit(0)
		return
	if mode == "disconnect":
		if not await _wait_until(func(): return net.IsHandshakeComplete and net.RemotePlayerCount >= 1, 90.0):
			return fail("Client never handshook for disconnect test.")
		var dropped := await _wait_until(func(): return not net.SessionActive and str(net.LastJoinFailureCode) == "Disconnected", 60.0)
		if not dropped:
			return fail("Host disconnect was not reported (code='%s' active=%s)." % [str(net.LastJoinFailureCode), str(net.SessionActive)])
		await create_timer(0.3).timeout
		var overlay = world.MainGameUi.MultiplayerOverlayForTest
		if overlay == null or not bool(overlay.FailureOverlayVisible):
			return fail("Disconnect failure overlay did not appear.")
		if str(overlay.FailureMessage) == "":
			return fail("Disconnect failure overlay message is empty.")
		print("MP_GUARD_CLIENT_OK")
		quit(0)
		return
	var rejected := await _wait_until(func(): return not net.SessionActive and str(net.LastJoinFailureCode) != "", 60.0)
	if not rejected:
		return fail("Join was not rejected (active=%s code='%s')." % [str(net.SessionActive), str(net.LastJoinFailureCode)])
	if str(net.LastJoinFailureCode) != expected:
		return fail("Rejected with '%s', expected '%s'." % [str(net.LastJoinFailureCode), expected])
	await create_timer(0.3).timeout
	var overlay = world.MainGameUi.MultiplayerOverlayForTest
	if overlay == null or not bool(overlay.FailureOverlayVisible):
		return fail("Rejection overlay did not appear.")
	if mode == "wrongpass" and not bool(overlay.PasswordInputVisible):
		return fail("Password input was not shown for a password rejection.")
	print("MP_GUARD_CLIENT_OK")
	quit(0)
