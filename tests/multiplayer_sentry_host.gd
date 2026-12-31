extends SceneTree

# Multiplayer host half of the COM-10 sentry lifetime + sync regression:
# host-authoritative summon, late-join remaining-lifetime snapshot, attack visual
# broadcast (visual-only SentryLaser on client) and expiry removal broadcast.

const PORT := 17793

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
		npc.set_physics_process(false)
	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))

	var host_pos: Vector3 = player.global_position + Vector3(4.0, 2.0, -4.0)
	var host_sentry = player.SpawnPlayerSentryAt("MoonlordTurretStaff", 166, host_pos)
	if host_sentry == null:
		return fail("Host failed to spawn its authoritative Lunar Portal sentry.")
	await process_frame
	if int(net.HostSentryCount) != 1:
		return fail("HostSentryCount expected 1, got %d." % int(net.HostSentryCount))
	if int(host_sentry.OwnerPeerId) != 1 or bool(host_sentry.IsNetworkProxy) or int(host_sentry.NetId) <= 0:
		return fail("Host sentry metadata wrong (owner=%d proxy=%s netId=%d)." % [
			int(host_sentry.OwnerPeerId), str(host_sentry.IsNetworkProxy), int(host_sentry.NetId)])
	if int(host_sentry.LifetimeTicksRemaining) > 36000 or int(host_sentry.LifetimeTicksRemaining) < 35000:
		return fail("Host sentry did not start with vanilla ~36000 ticks (%d)." % int(host_sentry.LifetimeTicksRemaining))
	if get_nodes_in_group("player_sentry").size() != 1:
		return fail("Host should have exactly 1 local sentry node before client join.")

	# Late-join snapshot must carry the remaining lifetime (not a fresh 600 s).
	host_sentry.RemainingLifetime = 180.0
	print("MP_SENTRY_HOST_READY")

	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.RemotePlayerCount < 1:
		await create_timer(0.05).timeout
	if net.RemotePlayerCount < 1:
		return fail("Client never joined host.")

	# Client-owned sentry request must be spawned host-authoritatively.
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.SentrySummonRequestsReceived < 1:
		await create_timer(0.05).timeout
	if net.SentrySummonRequestsReceived < 1:
		return fail("Host never received ServerRequestSentrySummon from client.")
	await process_frame
	if int(net.HostSentryCount) != 2:
		return fail("Host should track 2 sentries after client summon, got %d." % int(net.HostSentryCount))
	var client_sentry_found := false
	for sentry in get_nodes_in_group("player_sentry"):
		if is_instance_valid(sentry) and not sentry.is_queued_for_deletion() and int(sentry.OwnerPeerId) != 1 and not bool(sentry.IsNetworkProxy):
			client_sentry_found = true
	if not client_sentry_found:
		return fail("Host did not spawn an authoritative sentry for the client's request.")

	# Dummy enemy near the host sentry triggers a host-authoritative attack broadcast.
	var target_pos: Vector3 = host_sentry.global_position + Vector3(1.8, -0.3, 0.0)
	var target = current_scene.SpawnManager.SpawnLunarEnemy("VortexHornet", target_pos, "VortexPillar")
	if target == null:
		return fail("Host failed to spawn sentry test target.")
	target.set_physics_process(false)
	target.Health.CurrentHealth = 5000
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.SentryAttackPacketsSent < 1:
		await create_timer(0.05).timeout
	if net.SentryAttackPacketsSent < 1:
		return fail("Host sentry never broadcast an attack packet.")
	# Hold long enough for the client to observe the visual-only laser mirror.
	await create_timer(1.5).timeout

	# Expire the host-owned sentry; removal must be broadcast and its slot freed.
	if not is_instance_valid(host_sentry):
		return fail("Host sentry disappeared before expiry test.")
	host_sentry.RemainingLifetime = 0.12
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and (net.SentryRemovePacketsSent < 1 or int(net.HostSentryCount) != 1):
		await create_timer(0.05).timeout
	if net.SentryRemovePacketsSent < 1:
		return fail("Host did not broadcast sentry removal on lifetime expiry.")
	if int(net.HostSentryCount) != 1:
		return fail("Host sentry slot was not released after expiry (count=%d)." % int(net.HostSentryCount))
	await process_frame
	await process_frame
	if is_instance_valid(host_sentry) and not host_sentry.is_queued_for_deletion():
		return fail("Expired host sentry node still exists.")

	print("MP_SENTRY_HOST_OK")
	await create_timer(1.8).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_SENTRY_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
