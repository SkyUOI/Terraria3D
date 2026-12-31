extends SceneTree

# Client half of WIRING-REMOTE-EFFECT-MP-SYNC.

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
	net.LocalDisplayName = "Client"

func _physics_process(_delta):
	if finished or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finished = true
			call_deferred("run_client")
	elif Time.get_ticks_msec() - start_ms > 180000:
		finished = true
		fail("Timed out waiting for client player to settle.")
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
		"lamp": lamp,
		"plate": plate,
		"trap": trap,
		"pump_sw": pump_sw,
		"inlet": pump_sw + Vector3i.RIGHT,
		"outlet": pump_sw + Vector3i.RIGHT * 3,
		"late": base + Vector3i(54, 16, 0),
		"stale": base + Vector3i(60, 16, 0),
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
	player.GiveItem("Wire", 32)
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

func run_client():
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
	var lamp: Vector3i = a["lamp"]
	var plate: Vector3i = a["plate"]
	var plate_lamp: Vector3i = plate + Vector3i.RIGHT * 2
	var trap: Vector3i = a["trap"]
	var inlet: Vector3i = a["inlet"]
	var outlet: Vector3i = a["outlet"]
	var late_cell: Vector3i = a["late"]
	var ack: Vector3i = a["ack"]

	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return net.FixtureSnapshotPacketsReceived >= 1, 120.0,
			"Client did not receive initial fixture snapshot."):
		return

	# Host broadcasts the authoritative music box + lamp as synced furniture proxies.
	if not await _wait_until(func(): return _fixture_at(music) != null and str(_fixture_at(music).FurnitureId) == "MusicBoxUnderground" and _fixture_at(lamp) != null and str(_fixture_at(lamp).FurnitureId) == "GoldenLamp" and int(net.FurnitureSpawnPacketsReceived) >= 2, 120.0,
			"Client did not receive host synced fixtures."):
		return
	if not await _place_wires([ack]):
		return fail("Client failed to place ack wire.")
	var music_fixture = _fixture_at(music)
	var lamp_fixture = _fixture_at(lamp)
	if music_fixture == null or lamp_fixture == null:
		return fail("Client synced fixtures missing after receive.")
	if not await _wait_until(func(): return wiring.HasWire(ack, 0) and net.WiringOperationRequestsSent >= 1, 120.0,
			"Client ack wire not accepted."):
		return

	# Phase A: host pulses both fixtures; client mirrors state.
	if not await _wait_until(func(): return net.FixtureStatePacketsReceived >= 2 and bool(music_fixture.MusicPlaying) and bool(lamp_fixture.LightOff), 120.0,
			"Client did not mirror host fixture pulse states (packets=%d music=%s lightOff=%s)." % [net.FixtureStatePacketsReceived, str(music_fixture.MusicPlaying), str(lamp_fixture.LightOff)]):
		return
	# Client direct toggle request is applied by host and broadcast back.
	var packets_before := int(net.FixtureStatePacketsReceived)
	music_fixture.ToggleFixture()
	if not bool(music_fixture.MusicPlaying):
		return fail("Client direct toggle optimistically changed state before host authority.")
	if net.FixtureStateRequestsSent < 1:
		return fail("Client direct toggle did not send fixture state request.")
	if not await _wait_until(func(): return net.FixtureStatePacketsReceived >= packets_before + 1 and not bool(music_fixture.MusicPlaying), 120.0,
			"Client did not receive host authority for direct fixture toggle."):
		return

	# Phase B: client stands on pressure plate, host detects remote player, then release.
	var plate_world: Vector3 = world.Terrain.to_global(Vector3(plate) + Vector3.ONE * 0.5)
	player.global_position = plate_world
	if not await _wait_until(func(): return wiring.GetDeviceStateAt(plate) and wiring.GetDeviceStateAt(plate_lamp), 120.0,
			"Client never mirrored remote-player pressure plate press."):
		return
	player.global_position = plate_world + Vector3(4.0, 0.0, 0.0)
	if not await _wait_until(func(): return not wiring.GetDeviceStateAt(plate), 120.0,
			"Client never mirrored pressure plate release."):
		return

	# Phase C: host trap visual/counter mirror.
	if not await _wait_until(func(): return wiring.TrapShotsFired >= 1 and str(wiring.LastTrapType) == "DartTrap" and int(wiring.LastTrapDamage) == 20 and int(net.WiringTrapPacketsReceived) >= 1, 120.0,
			"Client never mirrored host trap shot (shots=%d type=%s dmg=%d packets=%d)." % [wiring.TrapShotsFired, str(wiring.LastTrapType), int(wiring.LastTrapDamage), int(net.WiringTrapPacketsReceived)]):
		return
	var visual_found := false
	for node in get_nodes_in_group("magic_projectile"):
		if is_instance_valid(node) and bool(node.NetworkVisualOnly):
			visual_found = true
			break
	if not visual_found:
		return fail("Client trap mirror did not spawn display-only projectile.")

	# Phase D: host pump liquid cells mirrored by wiring state snapshot.
	var inlet_world: Vector3 = world.Terrain.to_global(Vector3(inlet) + Vector3.ONE * 0.5)
	var outlet_world: Vector3 = world.Terrain.to_global(Vector3(outlet) + Vector3.ONE * 0.5)
	if not await _wait_until(func(): return wiring.HasDeviceAt(outlet, "OutletPump") and world.FluidSystem.GetSimulationLevelAt(outlet_world) == 5 and world.FluidSystem.GetSimulationFluidTypeAt(outlet_world) == 1 and world.FluidSystem.GetSimulationLevelAt(inlet_world) == 0, 120.0,
			"Client did not mirror pump liquid transfer (out=%d/%d in=%d)." % [world.FluidSystem.GetSimulationLevelAt(outlet_world), world.FluidSystem.GetSimulationFluidTypeAt(outlet_world), world.FluidSystem.GetSimulationLevelAt(inlet_world)]):
		return

	# Phase E: create local-only fixtures while offline so the rejoin fixture snapshot
	# must remove host-absent ones (stale + wrong-id at host late cell) and spawn late fixture.
	var stale_cell: Vector3i = a["stale"]
	await process_frame
	net.Disconnect()
	await create_timer(0.8).timeout
	# Host block streaming overwrites pre-join client edits, so re-prepare local
	# support cells while offline for the two client-only fixtures.
	var local_tool = world.Terrain.get_voxel_tool()
	var local_stone: int = world.GetBlockModel("Stone")
	for cell in [stale_cell, late_cell]:
		for dx in range(-2, 3):
			for dy in range(0, 4):
				for dz in range(-2, 3):
					local_tool.set_voxel(cell + Vector3i(dx, dy, dz), 0)
		local_tool.set_voxel(cell + Vector3i.DOWN, local_stone)
	await process_frame
	if not _place_device("MusicBoxUnderground", stale_cell):
		return fail("Client failed to place stale local fixture.")
	if not _place_device("MusicBoxUnderground", late_cell):
		return fail("Client failed to place wrong-id local fixture at late cell.")
	if _fixture_at(stale_cell) == null or _fixture_at(late_cell) == null:
		return fail("Client local stale/wrong-id fixtures missing before rejoin.")
	await process_frame
	err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("RejoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client rejoin handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return net.FixtureSnapshotPacketsReceived >= 1, 120.0,
			"Client did not receive rejoin fixture snapshot."):
		return
	if not await _wait_until(func(): return _fixture_at(late_cell) != null and str(_fixture_at(late_cell).FurnitureId) == "GoldenLamp" and bool(_fixture_at(late_cell).IsNetworkProxy) and bool(_fixture_at(late_cell).LightOff) and _fixture_at(music) != null and not bool(_fixture_at(music).MusicPlaying) and _fixture_at(lamp) != null and bool(_fixture_at(lamp).LightOff) and _fixture_at(stale_cell) == null and int(net.FixtureSnapshotRemovals) >= 2, 120.0,
			"Rejoin fixture snapshot did not restore/spawn late lights or remove stale/wrong-id fixtures (removed=%d)." % int(net.FixtureSnapshotRemovals)):
		return
	print("MP_WIRING_FX_CLIENT_OK fixtures=%d spawned=%d removed=%d" % [net.FixtureStatePacketsReceived, net.FixtureSpawnPacketsReceived, net.FixtureSnapshotRemovals])
	await create_timer(0.9).timeout
	if is_instance_valid(net):
		net.Disconnect()
	await create_timer(0.4).timeout
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_WIRING_FX_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
