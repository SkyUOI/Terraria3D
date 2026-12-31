extends SceneTree

# Multiplayer client half of the COM-18 Old One's Army world snapshot regression:
# verifies wave state, Eternia Crystal / lane portal / sentry tower visual proxies
# from ClientWorldSnapshot, and sends ServerRequestDd2SkipWait on crystal interaction.

const PORT := 17795

var player: CharacterBody3D
var net
var world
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
	world = load("res://src/main.tscn").instantiate()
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

func run_client():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.set_physics_process(false)
	player.Health = 100000
	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and not (net.IsHandshakeComplete and net.WorldInfoSynced):
		await create_timer(0.1).timeout
	if not net.IsHandshakeComplete or not net.WorldInfoSynced:
		return fail("Client handshake/world info did not complete.")

	var events = world.WorldEvents
	# Wait for host snapshot: Old One's Army Tier 1 wave 1 between-wave wait.
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		if str(events.ActiveInvasion) == "OldOnesArmy" and int(events.OldOnesArmyTier) == 1 and \
				int(events.OldOnesArmyWave) == 1 and bool(events.OldOnesArmyBetweenWaves) and \
				float(events.OldOnesArmyWaveDelayLeft) > 1.0:
			break
		await create_timer(0.05).timeout
	if str(events.ActiveInvasion) != "OldOnesArmy":
		return fail("Client never received OldOnesArmy world snapshot (invasion='%s')." % str(events.ActiveInvasion))
	if int(events.OldOnesArmyTier) != 1 or int(events.OldOnesArmyWave) != 1:
		return fail("Client DD2 wave state mismatch (tier=%d wave=%d)." % [int(events.OldOnesArmyTier), int(events.OldOnesArmyWave)])
	if int(events.OldOnesArmyWaveKills) != 60 or int(events.OldOnesArmyRequiredKills) != 60:
		return fail("Client DD2 kill state mismatch (%d/%d)." % [int(events.OldOnesArmyWaveKills), int(events.OldOnesArmyRequiredKills)])
	if not bool(events.OldOnesArmyBetweenWaves):
		return fail("Client did not receive between-wave wait state.")
	if not bool(events.HasDd2NetworkCrystal):
		return fail("Client did not receive Eternia Crystal visual proxy.")
	if int(events.Dd2NetworkPortalCount) != 2:
		return fail("Client expected 2 lane portal visual proxies, got %d." % int(events.Dd2NetworkPortalCount))
	if int(events.Dd2NetworkTowerProxyCount) != 1:
		return fail("Client expected 1 sentry tower visual proxy, got %d." % int(events.Dd2NetworkTowerProxyCount))
	var crystal = events.Dd2NetworkCrystal
	if not bool(crystal.IsNetworkProxy) or int(crystal.Health.MaxHealth) != 5000:
		return fail("Client Eternia Crystal proxy metadata wrong (proxy=%s maxHp=%d)." % [
			str(crystal.IsNetworkProxy), int(crystal.Health.MaxHealth)])
	var crystal_group_count := 0
	for node in get_nodes_in_group("eternia_crystal"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			crystal_group_count += 1
	if crystal_group_count != 1:
		return fail("Client should have exactly 1 crystal proxy in group, got %d." % crystal_group_count)
	var portal_proxy_count := 0
	for node in get_nodes_in_group("dd2_lane_portal"):
		if is_instance_valid(node) and bool(node.IsNetworkProxy) and str(node.get_node("PortalSprite").SpriteName) == "NPC_549":
			portal_proxy_count += 1
	if portal_proxy_count != 2:
		return fail("Client lane portal proxies missing/invalid (count=%d)." % portal_proxy_count)
	var tower_found := false
	for node in get_nodes_in_group("dd2_sentry"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and bool(node.IsNetworkProxy) and \
				str(node.ItemId) == "DD2FlameburstTowerT1Popper":
			tower_found = true
			if int(node.BaseDamage) != 17 or int(node.NetId) <= 0 or int(node.OwnerPeerId) != 1:
				return fail("Client sentry tower proxy metadata wrong (dmg=%d netId=%d owner=%d)." % [
					int(node.BaseDamage), int(node.NetId), int(node.OwnerPeerId)])
			if str(node.SpriteName) != "Projectile_663" or int(node.TotalFrames) != 7:
				return fail("Client sentry tower proxy visual wrong (%s frames=%d)." % [
					str(node.SpriteName), int(node.TotalFrames)])
	if not tower_found:
		return fail("Client did not receive DD2 sentry tower visual proxy.")

	# Interaction with the crystal during the wait routes ServerRequestDd2SkipWait to host.
	if not bool(events.TrySkipOldOnesArmyWaveDelay()):
		return fail("Client TrySkipOldOnesArmyWaveDelay did not route the request.")
	if int(net.Dd2SkipWaitRequestsSent) < 1:
		return fail("Client did not send ServerRequestDd2SkipWait.")
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and float(events.OldOnesArmyWaveDelayLeft) > 1.01:
		await create_timer(0.05).timeout
	if float(events.OldOnesArmyWaveDelayLeft) > 1.01:
		return fail("Host snapshot never cut the client between-wave delay to <= 1 s (got %.3f)." % float(events.OldOnesArmyWaveDelayLeft))
	print("MP_DD2_CLIENT_OK")
	await create_timer(0.5).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_DD2_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
