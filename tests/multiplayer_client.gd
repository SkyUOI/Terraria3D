extends SceneTree

# Multiplayer client half of the two-process ENet integration check.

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
			call_deferred("run_client")
	elif Time.get_ticks_msec() - start_ms > 20000:
		fail("Timed out waiting for player to settle.")
	return false

func run_client():
	current_scene.get_node("SpawnManager/SpawnTimer").stop()
	var spawn_pos := player.global_position
	var base := Vector3i((spawn_pos / 0.5).floor())
	var pos_a := base + Vector3i(3, 2, 2)
	var pos_b := base + Vector3i(4, 2, 2)

	if current_scene.VoxelSync == null or str(current_scene.VoxelSync.get_class()) != "VoxelTerrainMultiplayerSynchronizer":
		return fail("VoxelTerrainMultiplayerSynchronizer is not attached to the client terrain.")
	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))

	var deadline := Time.get_ticks_msec() + 15000
	while Time.get_ticks_msec() < deadline and not (net.IsHandshakeComplete and net.RemotePlayerCount >= 1):
		await create_timer(0.1).timeout
	if not net.IsHandshakeComplete or net.RemotePlayerCount < 1:
		return fail("Client never connected/helloed (handshake=%s remotes=%d)." % [str(net.IsHandshakeComplete), net.RemotePlayerCount])
	await create_timer(0.8).timeout

	# Move client so the host can observe transform sync.
	player.global_position = spawn_pos + Vector3(-3.0, 0, 0)

	# Wait for host's block, then place our own block for host verification.
	deadline = Time.get_ticks_msec() + 10000
	while Time.get_ticks_msec() < deadline and current_scene.GetVoxelModel(pos_a) == 0:
		await create_timer(0.1).timeout
	if current_scene.GetVoxelModel(pos_a) == 0:
		return fail("Client never received host voxel edit at %s." % str(pos_a))
	var host_model: int = current_scene.GetVoxelModel(pos_a)

	player.GiveItem("StoneBlock", 1)
	player.SelectItemById("StoneBlock")
	if not player.PlaceSelectedBlockAt(pos_b):
		return fail("Client failed to place StoneBlock at %s." % str(pos_b))
	if current_scene.GetVoxelModel(pos_b) != host_model:
		return fail("Client block placement did not write expected model id.")

	var wanted := spawn_pos + Vector3(2.5, 0, 0)
	var host_avatar_ok := false
	deadline = Time.get_ticks_msec() + 6000
	while Time.get_ticks_msec() < deadline and not host_avatar_ok:
		if net.HasRemotePlayer(1):
			var p: Vector3 = net.GetRemotePosition(1)
			if Vector2(p.x - wanted.x, p.z - wanted.z).length() < 1.5:
				host_avatar_ok = true
				break
		await create_timer(0.1).timeout
	if not host_avatar_ok:
		return fail("Client remote host avatar did not track the host's position (wanted %s)." % str(wanted))

	# Host-authoritative enemy/boss proxies: spawn state, HP, damage round-trip and death removal.
	var enemy_id: int = 0
	var boss_id: int = 0
	deadline = Time.get_ticks_msec() + 9000
	while Time.get_ticks_msec() < deadline and (enemy_id == 0 or boss_id == 0):
		enemy_id = net.FindProxyByType("GoblinPeon")
		boss_id = net.FindProxyByType("KingSlime")
		if enemy_id == 0 or boss_id == 0:
			await create_timer(0.1).timeout
	if enemy_id == 0 or boss_id == 0:
		return fail("Client never received host enemy/boss spawns (enemy=%d boss=%d proxies=%d)." % [enemy_id, boss_id, net.ProxyCount])
	if net.GetProxyMaxHealth(enemy_id) != 40:
		return fail("GoblinPeon proxy max health mismatch: %d." % net.GetProxyMaxHealth(enemy_id))
	if net.GetProxyMaxHealth(boss_id) != 2000:
		return fail("KingSlime proxy max health mismatch: %d." % net.GetProxyMaxHealth(boss_id))
	if net.GetProxyPosition(enemy_id).distance_to(spawn_pos) > 30.0:
		return fail("Enemy proxy spawned at an unexpected position.")

	# Client-side hit routes to host; host applies damage (after defense) and syncs HP back.
	net.RequestEntityDamage(enemy_id, 10, 0)
	deadline = Time.get_ticks_msec() + 5000
	while Time.get_ticks_msec() < deadline and net.HasProxy(enemy_id) and net.GetProxyHealth(enemy_id) >= 40:
		await create_timer(0.1).timeout
	if not net.HasProxy(enemy_id) or net.GetProxyHealth(enemy_id) >= 40 or net.GetProxyHealth(enemy_id) <= 0:
		return fail("Host-authoritative damage did not sync reduced HP to client (hp=%d)." % net.GetProxyHealth(enemy_id))

	# Respect the host entity's invincibility frames, then send lethal damage.
	await create_timer(0.8).timeout
	net.RequestEntityDamage(enemy_id, 500, 0)
	deadline = Time.get_ticks_msec() + 5000
	while Time.get_ticks_msec() < deadline and net.HasProxy(enemy_id):
		await create_timer(0.1).timeout
	if net.HasProxy(enemy_id):
		return fail("Enemy proxy remained after host-authoritative death.")

	# Kill the boss from the client and wait for host-authoritative death + loot drop mirrors.
	net.RequestEntityDamage(boss_id, 9999, 0)
	deadline = Time.get_ticks_msec() + 5000
	while Time.get_ticks_msec() < deadline and net.HasProxy(boss_id):
		await create_timer(0.1).timeout
	if net.HasProxy(boss_id):
		return fail("Boss proxy remained after host-authoritative death.")
	deadline = Time.get_ticks_msec() + 5000
	while Time.get_ticks_msec() < deadline and net.DropProxyCount < 1:
		await create_timer(0.1).timeout
	if net.DropProxyCount < 1:
		return fail("Boss loot drops were not synchronized to the client.")
	var drop_id: int = net.FirstDropNetId()
	if str(net.GetDropItemId(drop_id)).is_empty():
		return fail("Synchronized drop proxy has an empty item id.")

	print("MP_CLIENT_OK")
	# Let reliable packets (voxel edit) flush before disconnecting.
	await create_timer(2.0).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
