extends SceneTree

# Host half of the two-process ENet Constant (DontStarveWorld) identity sync test.
# Both processes start with the same seed but host has DontStarveWorld=true and the
# client starts with DontStarveWorld=false, so the only mismatch is the Constant flag.

const PORT := 17795
const HOST_SEED := 2111255746

var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	DirAccess.make_dir_recursive_absolute("user://Worlds")
	var f := FileAccess.open("user://Worlds/Test.wld", FileAccess.WRITE)
	f.store_string('{"WorldName":"Test","Seed":%d,"WorldSize":"Medium","WorldEvil":"Corruption","Difficulty":"Classic","DontStarveWorld":true}' % HOST_SEED)
	f.close()
	call_deferred("setup")

func setup() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	net = world.Network

func _physics_process(_delta: float) -> bool:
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

func run_host() -> void:
	current_scene.get_node("SpawnManager/SpawnTimer").stop()
	if not bool(current_scene.DontStarveWorldActiveForTest):
		return fail("Host world did not load DontStarveWorld=true.")
	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_CONST_HOST_READY")

	# The client must reject its DontStarveWorld=false world, reset with host identity
	# flags and reconnect (second ServerHello).
	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.ServerHelloCount < 2:
		await create_timer(0.1).timeout
	if net.ServerHelloCount < 2:
		return fail("Client did not reset/rejoin after Constant identity mismatch (hellos=%d)." % int(net.ServerHelloCount))
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.RemotePlayerCount < 1:
		await create_timer(0.1).timeout
	if net.RemotePlayerCount < 1:
		return fail("Client did not appear on host after Constant reset/rejoin.")
	if not bool(current_scene.DontStarveWorldActiveForTest):
		return fail("Host DontStarveWorld flag unexpectedly changed.")
	# Keep the host alive briefly so the client can finish handshake/world sync checks.
	await create_timer(5.0).timeout
	print("MP_CONST_HOST_OK")
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> void:
	push_error("MP_CONST_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
