extends SceneTree

# Multiplayer host half of the COM-18 Old One's Army world snapshot regression:
# streams wave/between-wave state + Eternia Crystal / lane portals / sentry tower
# visuals to a late-joining client, and accepts ServerRequestDd2SkipWait.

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
	return world.WorldEvents.ActiveInvasion == "OldOnesArmy"

func run_host():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.set_physics_process(false)
	player.Health = 100000
	world.DayCycleNode.TimeFrozen = true
	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	if not await start_old_ones_army():
		return fail("Host failed to start Old One's Army for snapshot test.")
	var events = world.WorldEvents
	var tower = player.SpawnDd2SentryTowerAt("DD2FlameburstTowerT1Popper", 17,
		player.global_position + Vector3(1.8, 0.0, 0.0))
	if tower == null:
		return fail("Host failed to spawn DD2 sentry tower.")
	await process_frame
	# Complete wave 1 and freeze the host simulation in the 30 s between-wave wait.
	events.AddOldOnesArmyKillsForTest(int(events.OldOnesArmyRequiredKills))
	if not bool(events.OldOnesArmyBetweenWaves):
		return fail("Host did not enter between-wave wait after completing wave 1.")
	events.set_process(false)
	if get_nodes_in_group("eternia_crystal").size() != 1:
		return fail("Host should have one authoritative Eternia Crystal.")
	if get_nodes_in_group("dd2_lane_portal").size() != 2:
		return fail("Host should have two lane portals.")
	print("MP_DD2_HOST_READY")

	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.RemotePlayerCount < 1:
		await create_timer(0.05).timeout
	if net.RemotePlayerCount < 1:
		return fail("Client never joined host.")

	# Client requests the between-wave skip through ServerRequestDd2SkipWait.
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and int(net.Dd2SkipWaitRequestsReceived) < 1:
		await create_timer(0.05).timeout
	if int(net.Dd2SkipWaitRequestsReceived) < 1:
		return fail("Host never received ServerRequestDd2SkipWait.")
	if int(net.Dd2SkipWaitRequestsAccepted) < 1:
		return fail("Host did not accept the DD2 skip wait request.")
	if float(events.OldOnesArmyWaveDelayLeft) > 1.01:
		return fail("Host wave delay was not cut to <= 1 s (got %.3f)." % float(events.OldOnesArmyWaveDelayLeft))
	# Keep the ENet session alive long enough for the duplicate skip snapshots to reach
	# the client even if its main thread hitches while loading terrain.
	await create_timer(1.8).timeout
	print("MP_DD2_HOST_OK")
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_DD2_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
