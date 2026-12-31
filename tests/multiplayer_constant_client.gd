extends SceneTree

# Client half of the two-process ENet Constant (DontStarveWorld) identity sync test.
# Starts with the same seed/evil/difficulty/size as host but DontStarveWorld=false;
# host's ClientWorldIdentity must trigger a reset that copies DontStarveWorld=true and
# rejoin with WorldInfoSynced=true.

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
	f.store_string('{"WorldName":"Test","Seed":%d,"WorldSize":"Medium","WorldEvil":"Corruption","Difficulty":"Classic","DontStarveWorld":false}' % HOST_SEED)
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
			call_deferred("run_client")
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for player to settle.")
	return false

func run_client() -> void:
	current_scene.get_node("SpawnManager/SpawnTimer").stop()
	if bool(current_scene.DontStarveWorldActiveForTest):
		return fail("Client initial Test world should not have DontStarveWorld enabled.")
	var old_scene = current_scene
	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))

	# Same seed, only DontStarveWorld differs: host ClientWorldIdentity must trigger
	# legacy ResetWorldForMultiplayer with rewritten test world flags and reload/rejoin.
	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		if current_scene != null and current_scene != old_scene and is_instance_valid(current_scene) and current_scene.get_node_or_null("Player") != null:
			break
		await create_timer(0.05).timeout
	if current_scene == null or current_scene == old_scene or not is_instance_valid(current_scene):
		return fail("Client did not reset/reload for Constant identity mismatch.")
	player = current_scene.get_node("Player")
	net = current_scene.Network
	current_scene.get_node("SpawnManager/SpawnTimer").stop()
	if int(current_scene.WorldSeed) != HOST_SEED:
		return fail("Client seed changed unexpectedly after Constant reset: %d" % int(current_scene.WorldSeed))
	if not bool(current_scene.DontStarveWorldActiveForTest):
		return fail("Constant flag DontStarveWorld was not copied during legacy world reset.")

	var settle_deadline := Time.get_ticks_msec() + 60000
	var floor_frames := 0
	while Time.get_ticks_msec() < settle_deadline and floor_frames < 15:
		await physics_frame
		if is_instance_valid(player) and player.is_on_floor():
			floor_frames += 1
		else:
			floor_frames = 0

	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and not (net.IsHandshakeComplete and net.RemotePlayerCount >= 1 and net.WorldInfoSynced):
		await create_timer(0.1).timeout
	if not net.IsHandshakeComplete or net.RemotePlayerCount < 1:
		return fail("Client did not reconnect after Constant reset (handshake=%s remotes=%d)." % [str(net.IsHandshakeComplete), int(net.RemotePlayerCount)])
	if not net.WorldInfoSynced:
		return fail("Client WorldInfoSynced is false after Constant reset/rejoin.")
	await create_timer(0.5).timeout
	if not bool(current_scene.DontStarveWorldActiveForTest):
		return fail("Constant flag DontStarveWorld lost after rejoin.")
	print("MP_CONST_CLIENT_OK")
	await create_timer(1.0).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> void:
	push_error("MP_CONST_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
