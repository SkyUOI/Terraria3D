extends SceneTree

# Two-process host half of NET-BOSS-PROJECTILE-EVENT-SYNC:
# - authoritative boss phase change (TheDestroyer phase 1 -> 2 at <=50% HP)
# - boss hazard projectile player hit -> impact + removal packets
# - world snapshot event progress (Frost Moon wave 6 + Old One's Army wave 1 completion)

const PORT := 17799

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

func find_air_above_solid() -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor())
	for radius in range(1, 8):
		for dx in range(-radius, radius + 1):
			for dz in range(-radius, radius + 1):
				if abs(dx) != radius and abs(dz) != radius:
					continue
				for y in range(base.y + 4, base.y - 10, -1):
					var solid_cell := Vector3i(base.x + dx, y, base.z + dz)
					if world.GetVoxelModel(solid_cell) != 0:
						var air_cell := Vector3i(solid_cell.x, y + 1, solid_cell.z)
						if world.GetVoxelModel(air_cell) == 0 and bool(world.WorldEvents.IsOldOnesArmyArenaValid(air_cell)):
							return air_cell
	return base + Vector3i(3, 4, -3)

func start_old_ones_army() -> bool:
	var cell := find_air_above_solid()
	player.GiveItem("DD2ElderCrystalStand", 1)
	player.SelectItemById("DD2ElderCrystalStand")
	if not player.PlaceSelectedBlockAt(cell):
		return false
	await process_frame
	player.GiveItem("DD2ElderCrystal", 1)
	player.SelectItemById("DD2ElderCrystal")
	player.UseSelectedItem()
	await process_frame
	await physics_frame
	return str(world.WorldEvents.ActiveInvasion) == "OldOnesArmy"

func run_host():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		if npc.has_node("Ai"):
			npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)

	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))

	var spawn_pos: Vector3 = player.global_position + Vector3(4.0, 3.0, -7.0)
	var boss = world.SpawnManager.SpawnBossAt("TheDestroyer", spawn_pos)
	if boss == null:
		return fail("Host failed to spawn authoritative TheDestroyer.")
	await process_frame
	if int(net.HostEntityCount) < 1:
		return fail("Host did not track boss for entity sync (count=%d)." % int(net.HostEntityCount))
	print("MP_NET_BOSS_HOST_READY")

	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.RemotePlayerCount < 1:
		await create_timer(0.05).timeout
	if net.RemotePlayerCount < 1:
		return fail("Client never joined host.")
	await create_timer(2.0).timeout

	# 1. Boss phase transition: TheDestroyer phases 2 threshold = 50% HP.
	boss.Health.CurrentHealth = int(boss.Health.MaxHealth / 3)
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and int(boss.CurrentPhaseIndex) < 1:
		await create_timer(0.05).timeout
	if int(boss.CurrentPhaseIndex) < 1:
		return fail("Host TheDestroyer did not enter phase 2 (hp=%d phase=%d)." % [
			int(boss.Health.CurrentHealth), int(boss.CurrentPhaseIndex)])
	if int(net.EntitySnapshotPacketsReceived) != 0:
		return fail("Host should not receive entity snapshots from clients.")
	await create_timer(1.4).timeout

	# Silence TheDestroyer/probes and clear in-flight hazards so only the test projectile
	# produces hit packets during the hitPlayer assertion.
	for group in ["boss", "boss_part", "boss_minion", "boss_projectile"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and node.has_method("set_physics_process"):
				node.set_physics_process(false)
			if group == "boss_projectile" and is_instance_valid(node):
				node.queue_free()
	await process_frame
	await create_timer(0.2).timeout

	# 2. Boss projectile hit: spawn overlapping the host player; records player hit +
	#    removal packets via MultiplayerManager.
	var hit_proj = world.SpawnManager.SpawnHostileProjectile(
		player.global_position + Vector3(0.0, 0.7, 0.0), Vector3.ZERO,
		Color(1.0, 0.42, 0.2), 5, 0.5, 5.0, player, "", 1, 0.03, 8.0, false, "", null)
	if hit_proj == null or int(net.HostBossProjectileCount) < 1:
		return fail("Host did not track hit-test projectile (count=%d)." % int(net.HostBossProjectileCount))
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and (int(net.BossProjectileHitPacketsSent) < 1 or int(net.HostBossProjectileCount) > 0):
		await create_timer(0.05).timeout
	if int(net.BossProjectileHitPacketsSent) < 1 or int(net.BossProjectileRemovePacketsSent) < 1:
		return fail("Host did not send projectile hit/remove packets (hit=%d remove=%d remaining=%d)." % [
			int(net.BossProjectileHitPacketsSent), int(net.BossProjectileRemovePacketsSent), int(net.HostBossProjectileCount)])
	await create_timer(1.0).timeout

	# 3. Event progress snapshots: Frost Moon wave 6 + Old One's Army wave 1 completion.
	var events = world.WorldEvents
	events.set_process(false)
	events.StartFrostMoon()
	events.SetMoonEventWaveForTest(6)
	events.AddMoonEventPointsForTest(150)
	# Keep wave 6 alive across several 0.5s snapshot broadcasts so a client still
	# catching up on entity/projectile packets cannot miss the progress bar state.
	await create_timer(8.0).timeout
	if int(net.WorldSnapshotPacketsSent) < 1:
		return fail("Host did not send world snapshots.")
	events.ForceStopMoonEventForTest()
	events.set_process(true)
	if not await start_old_ones_army():
		return fail("Host failed to start Old One's Army.")
	events = world.WorldEvents
	events.AddOldOnesArmyKillsForTest(int(events.OldOnesArmyRequiredKills))
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and not bool(events.OldOnesArmyBetweenWaves):
		await create_timer(0.05).timeout
	if not bool(events.OldOnesArmyBetweenWaves):
		return fail("Host did not enter Old One's Army between-wave wait (wave=%d kills=%d/%d)." % [
			int(events.OldOnesArmyWave), int(events.OldOnesArmyWaveKills), int(events.OldOnesArmyRequiredKills)])
	events.set_process(false)
	await create_timer(8.0).timeout
	print("MP_NET_BOSS_HOST_OK phase=%d boss_hp=%d hit_packets=%d dd2_wave=%d dd2_total=%d" % [
		int(boss.CurrentPhaseIndex), int(boss.Health.CurrentHealth),
		int(net.BossProjectileHitPacketsSent), int(events.OldOnesArmyWave), int(events.OldOnesArmyTotalKills)])
	await create_timer(2.0).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_NET_BOSS_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
