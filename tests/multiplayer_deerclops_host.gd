extends SceneTree

# Multiplayer host half of the COM-21 dedicated Deerclops sync regression:
# host-authoritative Deerclops body (NPC_668 25-frame proxy), Projectile_961 ice spikes,
# Projectile_965 shadow hands with dash motion redirects, and client damage round-trip.

const PORT := 17794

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
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))

	var spawn_pos: Vector3 = player.global_position + Vector3(3.0, 2.8, -4.0)
	var boss = current_scene.SpawnManager.SpawnBossAt("Deerclops", spawn_pos)
	if boss == null:
		return fail("Host failed to spawn authoritative Deerclops.")
	await process_frame
	if int(net.HostEntityCount) < 1:
		return fail("Host did not track Deerclops for entity sync (count=%d)." % int(net.HostEntityCount))
	if int(boss.Health.MaxHealth) != 7000:
		return fail("Host Deerclops max health mismatch: %d" % int(boss.Health.MaxHealth))
	boss.set_physics_process(false)
	print("MP_DEERCLOPS_HOST_READY")

	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.RemotePlayerCount < 1:
		await create_timer(0.05).timeout
	if net.RemotePlayerCount < 1:
		return fail("Client never joined host.")
	# Let the client finish handshake/world-info and begin observing proxies.
	await create_timer(1.5).timeout

	# Host-authoritative Projectile_961 ice spikes.
	boss.set_physics_process(true)
	boss.ForceDeerclopsAttack("ForwardSpikes")
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and (int(boss.DeerclopsSpikesSpawned) < 4 or int(net.BossProjectileSpawnPacketsSent) < 1 or int(net.HostBossProjectileCount) < 1):
		await create_timer(0.05).timeout
	if int(boss.DeerclopsSpikesSpawned) < 4 or int(net.HostBossProjectileCount) < 1:
		return fail("Host did not spawn/track Deerclops ice spikes (spawned=%d tracked=%d)." % [
			int(boss.DeerclopsSpikesSpawned), int(net.HostBossProjectileCount)])
	boss.set_physics_process(false)

	# Host-authoritative Projectile_965 shadow hands + redirect motion when they dash.
	boss.set_physics_process(true)
	boss.ForceDeerclopsAttack("ShadowHands")
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and int(boss.DeerclopsShadowHandsSpawned) < 6:
		await create_timer(0.05).timeout
	if int(boss.DeerclopsShadowHandsSpawned) < 6:
		return fail("Host did not spawn 6 Deerclops shadow hands (spawned=%d)." % int(boss.DeerclopsShadowHandsSpawned))
	boss.set_physics_process(false)
	# Let the wait/dash window pass so NotifyHostBossProjectileMotion redirects reach clients.
	await create_timer(1.35).timeout

	# Client-requested damage must apply on the host authoritative hero and sync back.
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and int(boss.Health.CurrentHealth) >= 7000:
		await create_timer(0.05).timeout
	if int(boss.Health.CurrentHealth) >= 7000:
		return fail("Host never applied client-requested Deerclops damage (hp=%d)." % int(boss.Health.CurrentHealth))

	print("MP_DEERCLOPS_HOST_OK")
	await create_timer(1.8).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_DEERCLOPS_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
