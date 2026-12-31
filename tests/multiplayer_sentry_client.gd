extends SceneTree

# Multiplayer client half of the COM-10 sentry lifetime + sync regression.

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
			call_deferred("run_client")
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for player to settle.")
	return false

func find_sentry(host_owned: bool, kind: String):
	for sentry in get_nodes_in_group("player_sentry"):
		if not is_instance_valid(sentry) or sentry.is_queued_for_deletion():
			continue
		var is_host: bool = int(sentry.OwnerPeerId) == 1
		if is_host == host_owned and str(sentry.SentryKind) == kind:
			return sentry
	return null

func run_client():
	current_scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.set_physics_process(false)
	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))

	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and not (net.IsHandshakeComplete and net.WorldInfoSynced):
		await create_timer(0.1).timeout
	if not net.IsHandshakeComplete or not net.WorldInfoSynced:
		return fail("Client handshake/world info did not complete.")

	# Late-join host sentry mirror with synced remaining lifetime (~180 s).
	deadline = Time.get_ticks_msec() + 60000
	var host_sentry = null
	while Time.get_ticks_msec() < deadline:
		host_sentry = find_sentry(true, "LunarPortal")
		if host_sentry != null:
			break
		await create_timer(0.05).timeout
	if host_sentry == null:
		return fail("Client never received the late-join host sentry mirror (sentries=%d)." % get_nodes_in_group("player_sentry").size())
	if not bool(host_sentry.IsNetworkProxy) or int(host_sentry.NetId) <= 0:
		return fail("Host sentry mirror metadata wrong (proxy=%s netId=%d)." % [
			str(host_sentry.IsNetworkProxy), int(host_sentry.NetId)])
	# Host sets ~180 s before READY, then the sentry keeps ticking during client
	# world load; allow slow headless loads while still rejecting a fresh 600 s sentry.
	var synced_lifetime := float(host_sentry.RemainingLifetime)
	if synced_lifetime < 140.0 or synced_lifetime > 181.0:
		return fail("Late-join sentry did not sync remaining lifetime (~180 s), got %s." % str(host_sentry.RemainingLifetime))
	if int(net.SentrySyncReceivedCount) < 1:
		return fail("Client SentrySyncReceivedCount too low (%d)." % int(net.SentrySyncReceivedCount))
	if int(host_sentry.BaseDamage) != 166:
		return fail("Host sentry damage sync mismatch (%d)." % int(host_sentry.BaseDamage))

	# Client requests its own host-authoritative Rainbow Crystal sentry.
	var own_pos: Vector3 = player.global_position + Vector3(-4.0, 2.0, -4.0)
	player.SpawnPlayerSentryAt("RainbowCrystalStaff", 159, own_pos)
	await process_frame
	if int(net.SentrySummonRequestsSent) < 1:
		return fail("Client did not send a sentry summon request.")
	deadline = Time.get_ticks_msec() + 60000
	var own_sentry = null
	while Time.get_ticks_msec() < deadline:
		own_sentry = find_sentry(false, "RainbowCrystal")
		if own_sentry != null:
			break
		await create_timer(0.05).timeout
	if own_sentry == null:
		return fail("Client never received its own host-created sentry mirror.")
	if not bool(own_sentry.IsNetworkProxy) or int(own_sentry.BaseDamage) != 159:
		return fail("Own sentry mirror metadata wrong (proxy=%s damage=%d)." % [
			str(own_sentry.IsNetworkProxy), int(own_sentry.BaseDamage)])
	await process_frame
	if int(player.ActiveSentryCount) != 1:
		return fail("Client local ActiveSentryCount expected 1, got %d." % int(player.ActiveSentryCount))
	if get_nodes_in_group("player_sentry").size() != 2:
		return fail("Client expected 2 sentry mirrors, got %d." % get_nodes_in_group("player_sentry").size())

	# Host-broadcast attacks must play visual-only mirrors (no local damage).
	var saw_visual_only_laser := false
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		for laser in get_nodes_in_group("sentry_laser"):
			if is_instance_valid(laser) and not laser.is_queued_for_deletion() and bool(laser.VisualOnly):
				if laser.find_child("BeamGlow", true, false) != null and int(laser.HitCount) == 0:
					saw_visual_only_laser = true
		if saw_visual_only_laser and int(net.SentryAttackPacketsReceived) >= 1:
			break
		await physics_frame
	if int(net.SentryAttackPacketsReceived) < 1:
		return fail("Client never received sentry attack broadcast.")
	if not saw_visual_only_laser:
		return fail("Client did not render a visual-only SentryLaser mirror for host attack.")

	# Host expiry must remove only the host-owned mirror; client's own sentry stays.
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		if find_sentry(true, "LunarPortal") == null and int(net.SentryRemovePacketsReceived) >= 1:
			break
		await create_timer(0.05).timeout
	if find_sentry(true, "LunarPortal") != null:
		return fail("Host sentry mirror was not removed after lifetime expiry.")
	if int(net.SentryRemovePacketsReceived) < 1:
		return fail("Client did not receive ClientRemoveSentry packet.")
	await process_frame
	await process_frame
	if find_sentry(false, "RainbowCrystal") == null:
		return fail("Client-owned sentry mirror was removed along with host sentry.")
	if get_nodes_in_group("player_sentry").size() != 1:
		return fail("Client should have exactly 1 sentry mirror left, got %d." % get_nodes_in_group("player_sentry").size())
	if int(player.ActiveSentryCount) != 1:
		return fail("Client ActiveSentryCount should remain 1 for its own sentry, got %d." % int(player.ActiveSentryCount))

	print("MP_SENTRY_CLIENT_OK")
	await create_timer(1.5).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_SENTRY_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
