extends SceneTree

# Multiplayer client half of the COM-21 dedicated Deerclops sync regression.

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
			call_deferred("run_client")
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for player to settle.")
	return false

func _find_projectile_proxy(kind: String, sprite: String) -> Node:
	for node in get_nodes_in_group("boss_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if bool(node.get("IsNetworkProxy")) and str(node.get("Kind")) == kind and str(node.get("SpriteName")) == sprite:
			return node
	return null

func run_client():
	current_scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))

	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and not (net.IsHandshakeComplete and net.WorldInfoSynced):
		await create_timer(0.1).timeout
	if not net.IsHandshakeComplete or not net.WorldInfoSynced:
		return fail("Client handshake/world info did not complete.")

	# Host-authoritative Deerclops proxy with authentic 25-frame NPC_668 5x5 body sheet.
	var boss_id: int = 0
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		boss_id = net.FindProxyByType("Deerclops")
		if boss_id != 0:
			break
		await create_timer(0.05).timeout
	if boss_id == 0:
		return fail("Client never received host Deerclops proxy (proxies=%d)." % int(net.ProxyCount))
	if int(net.GetProxyMaxHealth(boss_id)) != 7000:
		return fail("Deerclops proxy max health mismatch: %d" % int(net.GetProxyMaxHealth(boss_id)))
	var boss_proxy: Node = null
	for node in get_nodes_in_group("network_proxy"):
		if is_instance_valid(node) and str(node.TypeId) == "Deerclops":
			boss_proxy = node
			break
	if boss_proxy == null:
		return fail("Client network_proxy node for Deerclops missing.")
	if not bool(boss_proxy.IsBoss):
		return fail("Deerclops proxy IsBoss flag is false.")
	var proxy_sprite = boss_proxy.get_node_or_null("ProxySprite")
	if proxy_sprite == null:
		return fail("Deerclops proxy sprite missing.")
	if str(proxy_sprite.SpriteName) != "NPC_668" or int(proxy_sprite.TotalFrames) != 25:
		return fail("Deerclops proxy sprite should use NPC_668 25 frames (got %s x%d)." % [
			str(proxy_sprite.SpriteName), int(proxy_sprite.TotalFrames)])
	if not bool(proxy_sprite.ColumnMajorFrames):
		return fail("Deerclops proxy sprite should read the NPC_668 sheet column-major.")

	# Projectile_961 ice spike proxy is reconstructed as DeerclopsBossProjectile (not generic).
	deadline = Time.get_ticks_msec() + 60000
	var spike_proxy: Node = null
	while Time.get_ticks_msec() < deadline:
		spike_proxy = _find_projectile_proxy("IceSpike", "Projectile_961")
		if spike_proxy != null and int(net.BossProjectileSpawnPacketsReceived) >= 1:
			break
		await create_timer(0.05).timeout
	if spike_proxy == null:
		return fail("Client never received Deerclops IceSpike proxy.")
	if int(net.BossProjectileSpawnPacketsReceived) < 1:
		return fail("Client BossProjectileSpawnPacketsReceived was zero.")

	# Projectile_965 shadow hand proxy receives host redirect velocity motion update on dash.
	deadline = Time.get_ticks_msec() + 60000
	var hand_proxy: Node = null
	var saw_dash_motion := false
	while Time.get_ticks_msec() < deadline and not saw_dash_motion:
		hand_proxy = _find_projectile_proxy("ShadowHand", "Projectile_965")
		if hand_proxy != null:
			var hand_velocity = hand_proxy.get("Velocity")
			if typeof(hand_velocity) == TYPE_VECTOR3 and Vector3(hand_velocity).length() > 1.0:
				saw_dash_motion = true
				break
		await create_timer(0.05).timeout
	if hand_proxy == null:
		return fail("Client never received Deerclops ShadowHand proxy.")
	if not saw_dash_motion:
		return fail("Client ShadowHand proxy never received host dash motion redirect.")

	# Client-side hit routes to host; reduced HP syncs back via entity snapshots.
	net.RequestEntityDamage(boss_id, 777, 0, false)
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and int(net.GetProxyHealth(boss_id)) >= 7000:
		await create_timer(0.05).timeout
	var synced_hp: int = int(net.GetProxyHealth(boss_id))
	if synced_hp >= 7000:
		return fail("Host-authoritative Deerclops damage did not sync back (hp=%d)." % synced_hp)

	print("MP_DEERCLOPS_CLIENT_OK")
	await create_timer(1.5).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_DEERCLOPS_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
