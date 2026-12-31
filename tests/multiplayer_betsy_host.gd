extends SceneTree

# Multiplayer host half of the COM-22 Betsy / Betsy pet regression:
# - hosts with Betsy's Egg (DD2BetsyPetItem) and verifies Projectile 901 pet visibility
# - spawns authoritative Betsy (NPC 551) tracked for host entity snapshots
# - forces FireballVolley Projectile 686 tracking and accepts client-requested damage.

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
			call_deferred("run_host")
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for player to settle.")
	return false

func run_host():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		if npc.has_node("Ai"):
			npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000

	# Host-side Betsy pet (Projectile 901, 12-frame sheet).
	player.ClearMainInventory()
	player.GiveItem("DD2BetsyPetItem", 1)
	await process_frame
	await physics_frame
	await physics_frame
	var spec = player.SpecialEquip
	if not bool(spec.BetsyPetVisible) or str(spec.BetsyPetSpriteName) != "Projectile_901" or int(spec.BetsyPetFrameCount) != 12:
		return fail("Host Betsy pet did not appear as Projectile_901 x12 (visible=%s sprite=%s frames=%d)." % [
			str(spec.BetsyPetVisible), str(spec.BetsyPetSpriteName), int(spec.BetsyPetFrameCount)])

	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))

	var spawn_pos: Vector3 = player.global_position + Vector3(3.0, 3.6, -6.0)
	var boss = world.SpawnManager.SpawnBossAt("Betsy", spawn_pos)
	if boss == null:
		return fail("Host failed to spawn authoritative Betsy.")
	await process_frame
	if int(net.HostEntityCount) < 1:
		return fail("Host did not track Betsy for entity sync (count=%d)." % int(net.HostEntityCount))
	if int(boss.Health.MaxHealth) != 50000:
		return fail("Host Betsy max health mismatch: %d" % int(boss.Health.MaxHealth))
	boss.set_physics_process(false)
	print("MP_BETSY_HOST_READY")

	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.RemotePlayerCount < 1:
		await create_timer(0.05).timeout
	if net.RemotePlayerCount < 1:
		return fail("Client never joined host.")
	await create_timer(1.5).timeout

	# Host-authoritative FireballVolley Projectile 686 tracking.
	boss.set_physics_process(true)
	boss.ForceBetsyAttack("FireballVolley")
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and (int(boss.BetsyFireballsSpawned) < 6 or int(net.HostBossProjectileCount) < 1):
		await create_timer(0.05).timeout
	if int(boss.BetsyFireballsSpawned) < 6 or int(net.HostBossProjectileCount) < 1:
		return fail("Host did not spawn/track Betsy fireballs (spawned=%d tracked=%d)." % [
			int(boss.BetsyFireballsSpawned), int(net.HostBossProjectileCount)])
	boss.set_physics_process(false)

	# Client-requested damage must apply on the host authoritative Betsy and sync back.
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and int(boss.Health.CurrentHealth) >= 50000:
		await create_timer(0.05).timeout
	if int(boss.Health.CurrentHealth) >= 50000:
		return fail("Host never applied client-requested Betsy damage (hp=%d)." % int(boss.Health.CurrentHealth))

	print("MP_BETSY_HOST_OK")
	await create_timer(1.8).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_BETSY_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
