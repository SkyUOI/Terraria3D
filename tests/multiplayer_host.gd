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
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for player to settle.")
	return false

func find_enemy(type_id: String, near: Vector3):
	var best = null
	var best_dist := 999.0
	for e in get_nodes_in_group("enemy"):
		if e.TypeId == type_id:
			var d: float = e.global_position.distance_to(near)
			if d < best_dist:
				best_dist = d
				best = e
	return best

func run_host():
	current_scene.get_node("SpawnManager/SpawnTimer").stop()
	var spawn_pos := player.global_position
	var base := Vector3i((spawn_pos / 0.5).floor())
	var pos_a := base + Vector3i(3, 2, 2)
	var pos_b := base + Vector3i(4, 2, 2)

	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))

	# Acquire the starter chest lock before the client joins so the RPC handshake below
	# deterministically exercises deny -> release -> grant -> release.
	var lock_chests := get_nodes_in_group("placed_chest")
	if lock_chests.is_empty():
		return fail("Host missing starter chest for chest lock check.")
	var lock_key: String = net.ChestKeyFor(lock_chests[0])
	if not net.TryAcquireHostChestLock(lock_key, 1, "Host"):
		return fail("Host could not acquire its own chest lock.")

	# Late-join authoritative world state: frozen clock + rain must reach a client
	# that joins after these were changed.
	current_scene.DayCycleNode.SetMinutes(612.0)
	current_scene.DayCycleNode.TimeFrozen = true
	current_scene.WorldEvents.SetRain(true)
	# Late-join host appearance/equipment.
	for piece in ["GoldHelmet", "GoldChainmail", "GoldGreaves"]:
		player.GiveItem(piece, 1)
		player.EquipSelectedArmor(piece)

	# Late-join enemy and loot drops created before any client connects.
	var late_enemy_pos := spawn_pos + Vector3(5.0, 1.0, 5.0)
	current_scene.SpawnManager.SpawnMinion("GoblinPeon", late_enemy_pos)
	var drop_spot := spawn_pos + Vector3(-3.0, 1.0, 3.5)
	current_scene.SpawnManager.SpawnMinion("GreenSlime", drop_spot)
	var late_slime = find_enemy("GreenSlime", drop_spot)
	if late_slime == null:
		return fail("Host failed to spawn late-join GreenSlime drop source.")
	late_slime.TakeDamage(999, Vector3.ZERO, 0.0, 0)
	await process_frame
	if net.HostEntityCount < 1 or net.HostDropCount < 2:
		return fail("Host late-join world setup failed (entities=%d drops=%d)." % [net.HostEntityCount, net.HostDropCount])
	await create_timer(0.9).timeout
	print("MP_HOST_READY")

	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and (net.RemotePlayerCount < 1 or net.RemoteViewerCount < 1):
		await create_timer(0.1).timeout
	if net.RemotePlayerCount < 1:
		return fail("Client never appeared on host.")
	if net.RemoteViewerCount < 1:
		return fail("Host did not create a remote VoxelViewer for the joined client.")
	if current_scene.VoxelSync == null or str(current_scene.VoxelSync.get_class()) != "VoxelTerrainMultiplayerSynchronizer":
		return fail("VoxelTerrainMultiplayerSynchronizer is not attached to the host terrain.")

	# The test client deliberately starts with a different world seed; it must reset its
	# local replica from host world info and reconnect (second ServerHello from a new peer).
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.ServerHelloCount < 2:
		await create_timer(0.1).timeout
	if net.ServerHelloCount < 2:
		return fail("Client did not reconnect after seed mismatch reset (hellos=%d)." % net.ServerHelloCount)
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and (net.RemotePlayerCount < 1 or net.RemoteViewerCount < 1):
		await create_timer(0.1).timeout
	if net.RemotePlayerCount < 1 or net.RemoteViewerCount < 1:
		return fail("Reconnected client missing on host after seed reset (remotes=%d viewers=%d)." % [net.RemotePlayerCount, net.RemoteViewerCount])
	await create_timer(0.5).timeout

	# Host-authoritative chest mutex lock RPC handshake (host lock was acquired above).
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.ChestLockDeniedCount < 1:
		await create_timer(0.05).timeout
	if net.ChestLockDeniedCount < 1:
		return fail("Host never rejected the client's chest lock request.")
	net.ReleaseHostChestLock(lock_key, 1)
	if net.ChestLockCount != 0:
		return fail("Host lock release failed.")
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and (net.ChestLockGrantedCount < 2 or net.ChestLockCount != 0 or net.ChestLockReleasedCount < 2):
		await create_timer(0.05).timeout
	if net.ChestLockGrantedCount < 2:
		return fail("Client did not acquire the released chest lock.")
	if net.ChestLockCount != 0 or net.ChestLockReleasedCount < 2:
		return fail("Client did not release the chest lock (count=%d released=%d)." % [net.ChestLockCount, net.ChestLockReleasedCount])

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
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and current_scene.GetVoxelModel(pos_b) != expected_model:
		await create_timer(0.1).timeout
	if current_scene.GetVoxelModel(pos_b) != expected_model:
		return fail("Host never received client voxel edit at %s (got %d, expected %d)." % [str(pos_b), current_scene.GetVoxelModel(pos_b), expected_model])

	# Wait for the client's moved avatar to interpolate to the expected location.
	var wanted := spawn_pos + Vector3(-3.0, 0, 0)
	var remote_ok := false
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and not remote_ok:
		if net.GetFirstRemotePeerId() != 0:
			var p: Vector3 = net.GetFirstRemotePosition()
			if Vector2(p.x - wanted.x, p.z - wanted.z).length() < 1.5:
				remote_ok = true
				break
		await create_timer(0.1).timeout
	if not remote_ok:
		return fail("Host remote avatar did not track the client's position (wanted %s, peer=%d, got=%s, target=%s)." % [str(wanted), net.GetFirstRemotePeerId(), str(net.GetFirstRemotePosition()), str(net.GetRemoteTarget(net.GetFirstRemotePeerId()))])

	# Client appearance/equipment payload must reach the host and apply the HD-2D layers.
	var client_peer: int = int(net.GetFirstRemotePeerId())
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		var payload: String = str(net.GetRemoteAppearancePayload(client_peer))
		if payload.contains("IronHelmet") and net.RemoteAvatarUsesHd2d(client_peer):
			break
		await create_timer(0.1).timeout
	var client_payload: String = str(net.GetRemoteAppearancePayload(client_peer))
	if not client_payload.contains("IronHelmet") or not net.RemoteAvatarUsesHd2d(client_peer):
		return fail("Client equipment/appearance did not sync to host (payload=%s hd2d=%s)." % [client_payload, str(net.RemoteAvatarUsesHd2d(client_peer))])

	# Live host-authoritative moon event snapshots: night Frost Moon wave 14 -> Pumpkin Moon.
	current_scene.DayCycleNode.SetMinutes(1200.0)
	current_scene.DayCycleNode.TimeFrozen = true
	var host_events = current_scene.WorldEvents
	host_events.set_process(false)
	host_events.StartFrostMoon()
	host_events.SetMoonEventWaveForTest(14)
	host_events.AddMoonEventPointsForTest(500)
	await create_timer(1.8).timeout
	host_events.StartPumpkinMoon()
	host_events.SetMoonEventWaveForTest(10)
	host_events.AddMoonEventPointsForTest(120)
	await create_timer(1.8).timeout
	host_events.ForceStopMoonEventForTest()

	# Live host-authoritative clock/weather change after join.
	current_scene.DayCycleNode.SetMinutes(900.0)
	current_scene.DayCycleNode.TimeFrozen = true
	current_scene.WorldEvents.SetRain(false)

	# Host-authoritative enemy, boss, and drop synchronization:
	# spawn one ordinary enemy and one boss; the client will verify proxies,
	# route damage to the host, and observe death + boss loot drop mirrors.
	current_scene.SpawnManager.SpawnMinion("GoblinPeon", spawn_pos + Vector3(0.0, 1.0, 4.0))
	current_scene.SpawnManager.SpawnBossNearPlayer("KingSlime")
	var synced_projectile = current_scene.SpawnManager.SpawnHostileProjectile(
		spawn_pos + Vector3(0.0, 6.0, 0.0), Vector3(0.0, 4.0, 0.0), Color(1.0, 0.45, 0.15), 12, 0.35, 12.0, player,
		"", 1, 0.03, 8.0, false, "", null)
	await process_frame
	if net.HostEntityCount < 2:
		return fail("Host did not track spawned enemy/boss for synchronization (count=%d)." % net.HostEntityCount)
	if synced_projectile == null or net.HostBossProjectileCount < 1:
		return fail("Host did not track spawned boss hazard projectile (count=%d)." % net.HostBossProjectileCount)

	# Wait for the client's far pickup rejection + valid near pickup + duplicate request.
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and (net.PickupDeniedCount < 1 or net.PickupGrantedCount < 1):
		await create_timer(0.1).timeout
	if net.PickupDeniedCount < 1:
		return fail("Host did not reject out-of-range drop pickup request.")
	if net.PickupGrantedCount < 1:
		return fail("Host did not grant a valid drop pickup request.")

	# Let the client observe the boss hazard mirror, then remove it host-authoritatively.
	await create_timer(5.0).timeout
	if is_instance_valid(synced_projectile):
		synced_projectile.queue_free()
	await process_frame
	await create_timer(0.2).timeout
	if net.HostBossProjectileCount != 0:
		return fail("Removed boss hazard projectile stayed tracked on host (count=%d)." % net.HostBossProjectileCount)

	# Keep the server alive so the client can finish its entity/drop assertions.
	await create_timer(4.0).timeout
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
