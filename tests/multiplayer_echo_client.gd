extends SceneTree

# Client half of ECHO-MONOLITH-MP-SYNC.

const PORT := 17829

var world
var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false
var host_a := Vector3i.ZERO
var client_b := Vector3i.ZERO
var bad_cell := Vector3i.ZERO
var late_cell := Vector3i.ZERO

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
		fail("Timed out waiting for client player to settle.")
	return false

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _monolith(cell: Vector3i):
	for node in get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world and node.FurnitureId == "EchoMonolith" and node.VoxelPos == cell:
			return node
	return null

func _monolith_count() -> int:
	var count := 0
	for node in get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world and node.FurnitureId == "EchoMonolith":
			count += 1
	return count

func _place_monolith(cell: Vector3i) -> bool:
	player.ClearMainInventory()
	player.GiveItem("EchoMonolith", 1)
	if not player.SelectItemById("EchoMonolith"):
		return false
	return player.PlaceSelectedBlockAt(cell)

func _supports_ready(cell: Vector3i) -> bool:
	if str(world.GetVoxelBlockId(cell + Vector3i.DOWN)) != "Stone":
		return false
	if str(world.GetVoxelBlockId(cell + Vector3i(1, -1, 0))) != "Stone":
		return false
	for x in [0, 1]:
		for y in [0, 1, 2]:
			if int(world.GetVoxelModel(cell + Vector3i(x, y, 0))) != 0:
				return false
	return true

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

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	host_a = base + Vector3i(4, 12, 0)
	client_b = base + Vector3i(10, 12, 0)
	bad_cell = base + Vector3i(16, 12, 0)
	late_cell = base + Vector3i(22, 12, 0)

	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return int(net.EchoMonolithSnapshotPacketsReceived) >= 1, 120.0,
			"Client did not receive initial monolith snapshot."):
		return
	if not await _wait_until(func(): return _monolith(host_a) != null and not _monolith(host_a).EchoMonolithActive, 120.0,
			"Client never received host monolith A state."):
		return
	if player.EchoSightActiveForTest:
		return fail("Inactive host monolith A should not grant echo sight.")

	# 1. Client places monolith B optimistically; host validates and broadcasts state.
	if not await _wait_until(func(): return _supports_ready(client_b), 120.0,
			"Client never received host support blocks for monolith B."):
		return
	if not _place_monolith(client_b):
		return fail("Client failed to optimistically place monolith B.")
	if _monolith(client_b) == null:
		return fail("Client optimistic monolith B missing.")
	if int(net.EchoMonolithPlaceRequestsSent) < 1:
		return fail("Client monolith B placement did not request host validation.")
	if not await _wait_until(func(): return _monolith(client_b) != null and _monolith(client_b).IsNetworkProxy and int(net.EchoMonolithStatePacketsReceived) >= 1, 120.0,
			"Client never received confirmation for monolith B placement."):
		return

	# 2. Invalid client placement (host has no support): optimistic local then rejected + refund.
	var tool = world.Terrain.get_voxel_tool()
	var stone := int(world.GetBlockModel("Stone"))
	for x in [0, 1]:
		for y in [0, 1, 2]:
			tool.set_voxel(bad_cell + Vector3i(x, y, 0), 0)
	tool.set_voxel(bad_cell + Vector3i.DOWN, stone)
	tool.set_voxel(bad_cell + Vector3i(1, -1, 0), stone)
	await process_frame
	if not _place_monolith(bad_cell):
		return fail("Client failed to optimistically place invalid monolith.")
	if _monolith(bad_cell) == null:
		return fail("Client invalid optimistic monolith missing before reject.")
	var place_requests_before := int(net.EchoMonolithPlaceRequestsSent)
	if place_requests_before < 2:
		return fail("Client invalid monolith placement did not send request.")
	if not await _wait_until(func(): return int(net.EchoMonolithPlaceRejectionsReceived) >= 1 and _monolith(bad_cell) == null, 120.0,
			"Host rejection did not remove/refund invalid client monolith."):
		return
	if int(player.CountInventoryItem("EchoMonolith")) != 1:
		return fail("Rejected client monolith did not refund EchoMonolith (got %d)." % int(player.CountInventoryItem("EchoMonolith")))

	# 3. Host toggles A active -> client mirror and echo sight enable.
	if not await _wait_until(func(): return _monolith(host_a) != null and _monolith(host_a).EchoMonolithActive and player.EchoSightActiveForTest, 120.0,
			"Client never mirrored host monolith A activation/echo sight."):
		return

	# 4. Client toggles A off (optimistic) -> host-authoritative broadcast remains off.
	_monolith(host_a).ToggleFixture()
	if _monolith(host_a).EchoMonolithActive:
		return fail("Client optimistic toggle did not deactivate monolith A.")
	if int(net.EchoMonolithStateRequestsSent) < 1:
		return fail("Client monolith toggle did not send ServerRequestEchoMonolithState.")
	if player.EchoSightActiveForTest:
		return fail("All monoliths inactive should disable client echo sight.")

	# 5. Host wiring pulse activates B -> client mirror and echo sight.
	if not await _wait_until(func(): return _monolith(client_b) != null and _monolith(client_b).EchoMonolithActive and player.EchoSightActiveForTest, 120.0,
			"Client never mirrored host wiring activation of monolith B."):
		return

	# 6. Client direct toggle B off, wait for host authority, then client wire pulse B on.
	var off_packets_before := int(net.EchoMonolithStatePacketsReceived)
	_monolith(client_b).ToggleFixture()
	if _monolith(client_b).EchoMonolithActive:
		return fail("Client direct toggle did not deactivate monolith B.")
	if int(net.EchoMonolithStateRequestsSent) < 2:
		return fail("Client direct monolith B toggle did not send state request.")
	if not await _wait_until(func(): return int(net.EchoMonolithStatePacketsReceived) >= off_packets_before + 1 and not _monolith(client_b).EchoMonolithActive, 120.0,
			"Client did not receive host confirmation for direct deactivation of B."):
		return
	if not world.Wiring.PlaceWireColor(client_b, 0):
		return fail("Client failed to place local wire at monolith B.")
	var states_before := int(net.EchoMonolithStatePacketsReceived)
	var pulses_before := int(net.WiringPulseRequestsSent)
	if world.Wiring.TriggerAtColor(client_b, 0) <= 0:
		return fail("Client wiring pulse did not dispatch to host for monolith B.")
	if int(net.WiringPulseRequestsSent) < pulses_before + 1:
		return fail("Client wiring pulse did not send ServerRequestWiringPulse.")
	if _monolith(client_b) == null:
		return fail("Client monolith B missing after wiring pulse request.")
	if not await _wait_until(func(): return int(net.EchoMonolithStatePacketsReceived) >= states_before + 1 and _monolith(client_b) != null and _monolith(client_b).EchoMonolithActive, 120.0,
			"Client did not receive host-authoritative wiring activation of B."):
		return

	# 7. Host hammers A -> client mirror removes it while active B keeps echo sight.
	if not await _wait_until(func(): return _monolith(host_a) == null and _monolith(client_b) != null and _monolith(client_b).EchoMonolithActive, 120.0,
			"Client never mirrored host hammer removal of monolith A."):
		return
	if not player.EchoSightActiveForTest:
		return fail("Active monolith B should keep echo sight after A removal.")

	# 8. Client hammers B -> request sent, host broadcast removes mirror and disables echo sight.
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	if not player.HitVoxelWithTool(client_b, "Picksaw"):
		return fail("Client failed to hammer-remove monolith B.")
	if int(net.EchoMonolithRemoveRequestsSent) < 1:
		return fail("Client hammer removal did not send request.")
	if not await _wait_until(func(): return int(net.EchoMonolithRemovePacketsReceived) >= 1 and _monolith(client_b) == null, 120.0,
			"Client never mirrored host removal of monolith B."):
		return
	if player.EchoSightActiveForTest:
		return fail("Removing final active monolith should disable client echo sight.")
	if _monolith_count() != 0:
		return fail("Client still has monoliths after both removals.")

	# 9. Disconnect and rejoin to verify late-join snapshot restores active late monolith.
	await create_timer(0.25).timeout
	net.Disconnect()
	await create_timer(0.8).timeout
	var err2 = net.JoinServer("127.0.0.1", PORT)
	if err2 != OK:
		return fail("RejoinServer failed: %s" % str(err2))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client rejoin handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return int(net.EchoMonolithSnapshotPacketsReceived) >= 1, 120.0,
			"Client did not receive rejoin monolith snapshot."):
		return
	if not await _wait_until(func(): return _monolith(late_cell) != null and _monolith(late_cell).EchoMonolithActive and _monolith_count() == 1, 120.0,
			"Rejoin snapshot did not restore the active late monolith."):
		return
	if not player.EchoSightActiveForTest:
		return fail("Late-join active monolith snapshot should grant echo sight.")

	print("MP_ECHO_CLIENT_OK")
	await create_timer(0.9).timeout
	if is_instance_valid(net):
		net.Disconnect()
	await create_timer(0.4).timeout
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_ECHO_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
