extends SceneTree

# Host half of WIRING-REMOTE-EFFECT-MP-SYNC: switchable lights/music boxes,
# remote pressure plates, trap projectile mirrors, pump liquid snapshots and
# late-join fixture recovery.

const PORT := 17849

var world
var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false
var a := {}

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
	net.LocalDisplayName = "Host"

func _physics_process(_delta):
	if finished or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finished = true
			call_deferred("run_host")
	elif Time.get_ticks_msec() - start_ms > 180000:
		finished = true
		fail("Timed out waiting for host player to settle.")
	return false

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _build_anchors() -> void:
	var base := Vector3i((player.global_position / 0.5).floor())
	var music := base + Vector3i(10, 16, 0)
	var lamp := base + Vector3i(16, 16, 0)
	var plate := base + Vector3i(24, 16, 0)
	var trap := base + Vector3i(34, 16, 0)
	var pump_sw := base + Vector3i(44, 28, 0)
	a = {
		"music": music,
		"music_sw": music + Vector3i.LEFT,
		"lamp": lamp,
		"lamp_sw": lamp + Vector3i.LEFT,
		"plate": plate,
		"plate_w1": plate + Vector3i.RIGHT,
		"plate_lamp": plate + Vector3i.RIGHT * 2,
		"trap": trap,
		"trap_sw": trap + Vector3i.LEFT,
		"pump_sw": pump_sw,
		"inlet": pump_sw + Vector3i.RIGHT,
		"pump_mid": pump_sw + Vector3i.RIGHT * 2,
		"outlet": pump_sw + Vector3i.RIGHT * 3,
		"late": base + Vector3i(54, 16, 0),
		"ack": base + Vector3i(-10, 16, 4),
	}

func _prepare_anchor_supports() -> void:
	# Fixtures need deterministic vanilla support: clear their occupied air
	# volumes and lay a solid stone block beneath every fixture/device anchor.
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = world.GetBlockModel("Stone")
	for key in a:
		var cell: Vector3i = a[key]
		for dx in range(-2, 3):
			for dy in range(0, 4):
				for dz in range(-2, 3):
					tool.set_voxel(cell + Vector3i(dx, dy, dz), 0)
	for key in a:
		tool.set_voxel(a[key] + Vector3i.DOWN, stone)

func _place_device(item_id: String, cell: Vector3i) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return player.PlaceSelectedBlockAt(cell)

func _place_wires(cells: Array) -> bool:
	player.ClearMainInventory()
	player.GiveItem("Wire", 64)
	if not player.SelectItemById("Wire"):
		return false
	for cell in cells:
		if not player.PlaceSelectedBlockAt(cell):
			return false
	return true

func _fixture_at(cell: Vector3i):
	for node in get_nodes_in_group("switchable_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world and node.VoxelPos == cell:
			return node
	return null

func run_host():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.FluidSystem.set_physics_process(false)
	_build_anchors()
	_prepare_anchor_supports()
	var wiring = world.Wiring
	var music: Vector3i = a["music"]
	var music_sw: Vector3i = a["music_sw"]
	var lamp: Vector3i = a["lamp"]
	var lamp_sw: Vector3i = a["lamp_sw"]
	var plate: Vector3i = a["plate"]
	var plate_w1: Vector3i = a["plate_w1"]
	var plate_lamp: Vector3i = a["plate_lamp"]
	var trap: Vector3i = a["trap"]
	var trap_sw: Vector3i = a["trap_sw"]
	var pump_sw: Vector3i = a["pump_sw"]
	var inlet: Vector3i = a["inlet"]
	var pump_mid: Vector3i = a["pump_mid"]
	var outlet: Vector3i = a["outlet"]
	var late_cell: Vector3i = a["late"]

	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_WIRING_FX_HOST_READY")
	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return

	# Client must place its local music box/light fixtures and ack via a wiring op first.
	if not _place_device("MusicBoxUnderground", music):
		return fail("Host failed to place music box.")
	if not _place_device("GoldenLamp", lamp):
		return fail("Host failed to place GoldenLamp.")
	if not await _wait_until(func(): return net.WiringOperationRequestsReceived >= 1 and wiring.HasWire(a["ack"], 0), 120.0,
			"Client never acked fixture placement (ops=%d)." % net.WiringOperationRequestsReceived):
		return
	var music_fixture = _fixture_at(music)
	var lamp_fixture = _fixture_at(lamp)
	if music_fixture == null or lamp_fixture == null:
		return fail("Host fixture nodes missing after placement.")

	# Phase A: host pulse toggles music box + lamp; fixture state syncs to client.
	if not _place_device("Switch", music_sw):
		return fail("Host failed to place music switch.")
	if not _place_wires([music, music + Vector3i.UP]):
		return fail("Host failed to place music wires.")
	if wiring.TriggerAtColor(music_sw, 0) <= 0:
		return fail("Host music pulse did not activate.")
	if not bool(music_fixture.MusicPlaying):
		return fail("Host music box did not start playing.")
	if not _place_device("Switch", lamp_sw):
		return fail("Host failed to place lamp switch.")
	if not _place_wires([lamp, lamp + Vector3i.UP, lamp + Vector3i.UP * 2]):
		return fail("Host failed to place lamp wires.")
	if wiring.TriggerAtColor(lamp_sw, 0) <= 0:
		return fail("Host lamp pulse did not activate.")
	if not bool(lamp_fixture.LightOff):
		return fail("Host GoldenLamp did not turn off.")
	if not await _wait_until(func(): return net.FixtureStateRequestsReceived >= 1 and not bool(music_fixture.MusicPlaying), 120.0,
			"Client direct fixture toggle did not reach host."):
		return

	# Phase B: pressure plate must react to remote client standing on it, then release.
	if not _place_device("RedPressurePlate", plate):
		return fail("Host failed to place pressure plate.")
	if not _place_wires([plate, plate_w1, plate_lamp]):
		return fail("Host failed to place plate wires.")
	if not _place_device("LogicGateLamp_Off", plate_lamp):
		return fail("Host failed to place plate lamp.")
	if not await _wait_until(func(): return wiring.GetDeviceStateAt(plate) and wiring.GetDeviceStateAt(plate_lamp), 120.0,
			"Host pressure plate never detected remote client."):
		return
	if not await _wait_until(func(): return not wiring.GetDeviceStateAt(plate) and wiring.PressurePlatePulses >= 1, 120.0,
			"Host pressure plate never released after remote client moved away."):
		return

	# Phase C: host trap pulse fires and mirrors projectile + counters to client.
	if not _place_device("Switch", trap_sw):
		return fail("Host failed to place trap switch.")
	if not _place_device("DartTrap", trap):
		return fail("Host failed to place DartTrap.")
	var trap_before := int(wiring.TrapShotsFired)
	if wiring.TriggerAtColor(trap_sw, 0) <= 0:
		return fail("Host trap pulse did not activate.")
	if wiring.TrapShotsFired < trap_before + 1 or str(wiring.LastTrapType) != "DartTrap" or wiring.LastTrapDamage != 20:
		return fail("Host trap shot counters invalid.")
	if net.WiringTrapPacketsSent < 1:
		return fail("Host did not send trap projectile mirror.")

	# Phase D: pump transfers liquid; state snapshot mirrors FluidSystem cells to client.
	if not _place_device("Switch", pump_sw):
		return fail("Host failed to place pump switch.")
	if not _place_device("InletPump", inlet):
		return fail("Host failed to place inlet pump.")
	if not _place_device("OutletPump", outlet):
		return fail("Host failed to place outlet pump.")
	if not _place_wires([inlet, pump_mid, outlet]):
		return fail("Host failed to place pump wires.")
	var inlet_world: Vector3 = world.Terrain.to_global(Vector3(inlet) + Vector3.ONE * 0.5)
	var outlet_world: Vector3 = world.Terrain.to_global(Vector3(outlet) + Vector3.ONE * 0.5)
	if not world.FluidSystem.AddSimulationSource(inlet_world, 1, 5):
		return fail("Host failed to seed inlet fluid.")
	if wiring.TriggerAtColor(pump_sw, 0) <= 0:
		return fail("Host pump pulse did not activate.")
	if wiring.PumpTransferEvents < 1:
		return fail("Host pump did not transfer fluid.")
	if world.FluidSystem.GetSimulationLevelAt(outlet_world) != 5 or world.FluidSystem.GetSimulationFluidTypeAt(outlet_world) != 1 or world.FluidSystem.GetSimulationLevelAt(inlet_world) != 0:
		return fail("Host pump outlet/inlet state invalid.")
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0, "Client did not disconnect."):
		return

	# Phase E: offline late fixture; rejoin snapshot spawns it on client with state.
	if not _place_device("GoldenLamp", late_cell):
		return fail("Host failed to place late GoldenLamp.")
	var late_fixture = _fixture_at(late_cell)
	if late_fixture == null:
		return fail("Host late fixture node missing.")
	late_fixture.ToggleFixture()
	if not bool(late_fixture.LightOff):
		return fail("Host late fixture did not toggle off.")
	if net.FixtureSnapshotPacketsSent < 1:
		return fail("Host did not send initial fixture snapshot.")
	if not await _wait_until(func(): return net.ServerHelloCount >= 2 and net.RemotePlayerCount >= 1, 120.0,
			"Client did not rejoin host."):
		return
	if not await _wait_until(func(): return net.FixtureSnapshotPacketsSent >= 2, 120.0,
			"Host did not send rejoin fixture snapshot."):
		return
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0, "Client did not finish rejoin verification."):
		return
	print("MP_WIRING_FX_HOST_OK fixtures=%d snapshots=%d" % [net.FixtureStatePacketsSent, net.FixtureSnapshotPacketsSent])
	await create_timer(0.8).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_WIRING_FX_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
