extends SceneTree

# Multiplayer host half of the two-process ENet integration check.

const PORT := 17791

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
	elif Time.get_ticks_msec() - start_ms > 20000:
		fail("Timed out waiting for player to settle.")
	return false

func run_host():
	current_scene.get_node("SpawnManager/SpawnTimer").stop()
	var spawn_pos := player.global_position
	var base := Vector3i((spawn_pos / 0.5).floor())
	var pos_a := base + Vector3i(3, 2, 2)
	var pos_b := base + Vector3i(4, 2, 2)

	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_HOST_READY")

	var deadline := Time.get_ticks_msec() + 18000
	while Time.get_ticks_msec() < deadline and (net.RemotePlayerCount < 1 or net.RemoteViewerCount < 1):
		await create_timer(0.1).timeout
	if net.RemotePlayerCount < 1:
		return fail("Client never appeared on host.")
	if net.RemoteViewerCount < 1:
		return fail("Host did not create a remote VoxelViewer for the joined client.")
	if current_scene.VoxelSync == null or str(current_scene.VoxelSync.get_class()) != "VoxelTerrainMultiplayerSynchronizer":
		return fail("VoxelTerrainMultiplayerSynchronizer is not attached to the host terrain.")
	await create_timer(0.8).timeout

	# Move host so the client can observe host transform sync.
	player.global_position = spawn_pos + Vector3(2.5, 0, 0)

	# Place a block that the client must observe.
	player.GiveItem("StoneBlock", 1)
	player.SelectItemById("StoneBlock")
	if not player.PlaceSelectedBlockAt(pos_a):
		return fail("Host failed to place StoneBlock at %s." % str(pos_a))
	var expected_model: int = current_scene.GetVoxelModel(pos_a)
	if expected_model == 0:
		return fail("Host block placement did not write voxel data.")

	# Wait for the client's remote block edit.
	deadline = Time.get_ticks_msec() + 10000
	while Time.get_ticks_msec() < deadline and current_scene.GetVoxelModel(pos_b) != expected_model:
		await create_timer(0.1).timeout
	if current_scene.GetVoxelModel(pos_b) != expected_model:
		return fail("Host never received client voxel edit at %s (got %d, expected %d)." % [str(pos_b), current_scene.GetVoxelModel(pos_b), expected_model])

	# Wait for the client's moved avatar to interpolate to the expected location.
	var wanted := spawn_pos + Vector3(-3.0, 0, 0)
	var remote_ok := false
	deadline = Time.get_ticks_msec() + 6000
	while Time.get_ticks_msec() < deadline and not remote_ok:
		if net.GetFirstRemotePeerId() != 0:
			var p: Vector3 = net.GetFirstRemotePosition()
			if Vector2(p.x - wanted.x, p.z - wanted.z).length() < 1.5:
				remote_ok = true
				break
		await create_timer(0.1).timeout
	if not remote_ok:
		return fail("Host remote avatar did not track the client's position (wanted %s, peer=%d, got=%s, target=%s)." % [str(wanted), net.GetFirstRemotePeerId(), str(net.GetFirstRemotePosition()), str(net.GetRemoteTarget(net.GetFirstRemotePeerId()))])

	# Host-authoritative enemy, boss, and drop synchronization:
	# spawn one ordinary enemy and one boss; the client will verify proxies,
	# route damage to the host, and observe death + boss loot drop mirrors.
	current_scene.SpawnManager.SpawnMinion("GoblinPeon", spawn_pos + Vector3(0.0, 1.0, 4.0))
	current_scene.SpawnManager.SpawnBossNearPlayer("KingSlime")
	await process_frame
	if net.HostEntityCount < 2:
		return fail("Host did not track spawned enemy/boss for synchronization (count=%d)." % net.HostEntityCount)

	# Keep the server alive so the client can finish its entity/drop assertions.
	await create_timer(5.5).timeout
	print("MP_HOST_OK")
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
