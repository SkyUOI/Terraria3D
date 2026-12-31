extends SceneTree

# Multiplayer client half of the COM-22 Betsy / Betsy pet regression:
# verifies the Betsy network proxy body (NPC_551 11 frames), Projectile 686 fireball
# proxies from FireballVolley, client Betsy pet (Projectile 901), and damage round-trip.

const PORT := 17796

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

func _find_fireball_proxy() -> Node:
	for node in get_nodes_in_group("boss_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if bool(node.get("IsNetworkProxy")) and str(node.get("SpriteName")) == "Projectile_686":
			return node
	return null

func run_client():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		if npc.has_node("Ai"):
			npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000

	# Client-side Betsy pet must show during a live multiplayer session too.
	player.ClearMainInventory()
	player.GiveItem("DD2BetsyPetItem", 1)
	await process_frame
	await physics_frame
	await physics_frame
	var spec = player.SpecialEquip
	if not bool(spec.BetsyPetVisible) or str(spec.BetsyPetSpriteName) != "Projectile_901" or int(spec.BetsyPetFrameCount) != 12:
		return fail("Client Betsy pet did not appear as Projectile_901 x12 (visible=%s sprite=%s frames=%d)." % [
			str(spec.BetsyPetVisible), str(spec.BetsyPetSpriteName), int(spec.BetsyPetFrameCount)])

	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and not (net.IsHandshakeComplete and net.WorldInfoSynced):
		await create_timer(0.1).timeout
	if not net.IsHandshakeComplete or not net.WorldInfoSynced:
		return fail("Client handshake/world info did not complete.")

	# Host authoritative Betsy proxy body uses the authentic 11-frame NPC_551 sheet.
	var boss_id: int = 0
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		boss_id = net.FindProxyByType("Betsy")
		if boss_id != 0:
			break
		await create_timer(0.05).timeout
	if boss_id == 0:
		return fail("Client never received host Betsy proxy (proxies=%d)." % int(net.ProxyCount))
	if int(net.GetProxyMaxHealth(boss_id)) != 50000:
		return fail("Betsy proxy max health mismatch: %d" % int(net.GetProxyMaxHealth(boss_id)))
	var boss_proxy: Node = null
	for node in get_nodes_in_group("network_proxy"):
		if is_instance_valid(node) and str(node.TypeId) == "Betsy":
			boss_proxy = node
			break
	if boss_proxy == null:
		return fail("Client network_proxy node for Betsy missing.")
	if not bool(boss_proxy.IsBoss):
		return fail("Betsy proxy IsBoss flag is false.")
	var proxy_sprite = boss_proxy.get_node_or_null("ProxySprite")
	if proxy_sprite == null:
		return fail("Betsy proxy sprite missing.")
	if str(proxy_sprite.SpriteName) != "NPC_551" or int(proxy_sprite.TotalFrames) != 11:
		return fail("Betsy proxy sprite should use NPC_551 11 frames (got %s x%d)." % [
			str(proxy_sprite.SpriteName), int(proxy_sprite.TotalFrames)])

	# Host FireballVolley Projectile 686 proxies reach clients.
	deadline = Time.get_ticks_msec() + 60000
	var fireball: Node = null
	while Time.get_ticks_msec() < deadline:
		fireball = _find_fireball_proxy()
		if fireball != null and int(net.BossProjectileSpawnPacketsReceived) >= 1:
			break
		await create_timer(0.05).timeout
	if fireball == null:
		return fail("Client never received Betsy Projectile_686 fireball proxy.")
	if int(net.BossProjectileSpawnPacketsReceived) < 1:
		return fail("Client BossProjectileSpawnPacketsReceived was zero.")
	if not bool(spec.BetsyPetVisible) or str(spec.BetsyPetSpriteName) != "Projectile_901":
		return fail("Client Betsy pet disappeared during multiplayer session.")

	# Client-side hit routes to host; reduced HP syncs back via entity snapshots.
	net.RequestEntityDamage(boss_id, 777, 0, false)
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and int(net.GetProxyHealth(boss_id)) >= 50000:
		await create_timer(0.05).timeout
	var synced_hp: int = int(net.GetProxyHealth(boss_id))
	if synced_hp >= 50000:
		return fail("Host-authoritative Betsy damage did not sync back (hp=%d)." % synced_hp)

	print("MP_BETSY_CLIENT_OK")
	await create_timer(1.5).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_BETSY_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
