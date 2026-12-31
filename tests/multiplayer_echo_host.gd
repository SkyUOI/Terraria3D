extends SceneTree

# Host half of ECHO-MONOLITH-MP-SYNC:
# - Host places EchoMonolith (broadcast); client placement validated; invalid client placement rejected
# - Host toggle -> client mirror; client toggle -> host authority; host/client wiring pulses -> sync
# - Host hammer removal broadcast; client hammer removal request -> host drop/broadcast
# - Late-join offline monolith activation snapshot restores state and echo sight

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
		fail("Timed out waiting for host player to settle.")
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

func _clear_anchor(tool, anchor: Vector3i) -> void:
	for x in range(-2, 4):
		for y in range(-2, 4):
			for z in range(-1, 2):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)

func _place_supports(anchor: Vector3i) -> bool:
	for dx in [0, 1]:
		player.ClearMainInventory()
		player.GiveItem("StoneBlock", 1)
		if not player.SelectItemById("StoneBlock"):
			return false
		if not player.PlaceSelectedBlockAt(anchor + Vector3i(dx, -1, 0)):
			return false
	return true

func _place_monolith(cell: Vector3i) -> bool:
	player.ClearMainInventory()
	player.GiveItem("EchoMonolith", 1)
	if not player.SelectItemById("EchoMonolith"):
		return false
	return player.PlaceSelectedBlockAt(cell)

func run_host():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	host_a = base + Vector3i(4, 12, 0)
	client_b = base + Vector3i(10, 12, 0)
	bad_cell = base + Vector3i(16, 12, 0)
	late_cell = base + Vector3i(22, 12, 0)

	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_ECHO_HOST_READY")
	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return

	player.set_physics_process(false)
	var stage_tool = world.Terrain.get_voxel_tool()
	for anchor in [host_a, client_b, bad_cell, late_cell]:
		_clear_anchor(stage_tool, anchor)
	await create_timer(0.15).timeout
	if not _place_supports(host_a):
		return fail("Host failed to place supports for host monolith.")
	if not _place_supports(client_b):
		return fail("Host failed to place supports for client monolith.")
	if not _place_supports(late_cell):
		return fail("Host failed to place supports for late monolith.")
	await create_timer(0.3).timeout

	# 1. Host places monolith A (inactive) -> broadcast.
	if not _place_monolith(host_a):
		return fail("Host failed to place host monolith A.")
	await process_frame
	var a = _monolith(host_a)
	if a == null:
		return fail("Host monolith A missing after placement.")
	if a.EchoMonolithActive:
		return fail("Fresh host monolith A should start inactive.")
	if int(net.EchoMonolithStatePacketsSent) < 1:
		return fail("Host did not broadcast monolith A placement.")

	# 2. Client places monolith B -> host validates and spawns; invalid client placement rejected.
	if not await _wait_until(func(): return int(net.EchoMonolithPlaceRequestsReceived) >= 1 and _monolith(client_b) != null, 120.0,
			"Host never validated client monolith placement."):
		return
	if int(net.EchoMonolithPlaceRejectionsSent) < 1:
		if not await _wait_until(func(): return int(net.EchoMonolithPlaceRejectionsSent) >= 1, 120.0,
				"Host never rejected invalid client monolith placement."):
			return
	if _monolith(bad_cell) != null:
		return fail("Host retained rejected client monolith.")
	var b = _monolith(client_b)
	if b == null or b.EchoMonolithActive or b.IsNetworkProxy:
		return fail("Host monolith B state invalid after client placement.")

	# 3. Host toggles A on -> broadcast.
	a.ToggleFixture()
	if not a.EchoMonolithActive:
		return fail("Host ToggleFixture did not activate monolith A.")
	if not await _wait_until(func(): return int(net.EchoMonolithStatePacketsSent) >= 2, 120.0,
			"Host did not broadcast monolith A toggle on."):
		return

	# 4. Client toggles A off -> request arrives, host applies and broadcasts.
	if not await _wait_until(func(): return int(net.EchoMonolithStateRequestsReceived) >= 1 and not a.EchoMonolithActive, 120.0,
			"Host never applied client monolith A toggle off."):
		return

	# 5. Host wiring pulse on monolith B activates it and broadcasts.
	if not world.Wiring.PlaceWireColor(client_b, 0):
		return fail("Host failed to place wire at monolith B.")
	if world.Wiring.TriggerAtColor(client_b, 0) <= 0:
		return fail("Host wiring pulse did not trigger monolith B.")
	b = _monolith(client_b)
	if b == null or not b.EchoMonolithActive:
		return fail("Host wiring pulse did not activate monolith B.")

	# 6. Client direct toggle B off, then client wire pulse B on -> host-authoritative pulse validates and activates B.
	if not await _wait_until(func(): return int(net.EchoMonolithStateRequestsReceived) >= 2 and _monolith(client_b) != null and not _monolith(client_b).EchoMonolithActive, 120.0,
			"Host never applied client direct monolith B toggle off."):
		return
	if not await _wait_until(func(): return int(net.WiringPulseRequestsReceived) >= 1 and _monolith(client_b) != null and _monolith(client_b).EchoMonolithActive, 120.0,
			"Host never applied client wiring monolith B pulse on."):
		return

	# 7. Host hammer removal of A broadcasts; host drop spawned.
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	if not player.HitVoxelWithTool(host_a, "Picksaw"):
		return fail("Host failed to hammer-remove monolith A.")
	await process_frame
	if _monolith(host_a) != null:
		return fail("Host monolith A remained after hammer removal.")
	if int(net.EchoMonolithRemovePacketsSent) < 1:
		return fail("Host did not broadcast monolith A removal.")
	if get_nodes_in_group("dropped_item").size() < 1:
		return fail("Host hammer removal did not spawn an EchoMonolith drop.")

	# 8. Client hammer removal request -> host removes, drops and broadcasts.
	if not await _wait_until(func(): return int(net.EchoMonolithRemoveRequestsReceived) >= 1 and _monolith(client_b) == null, 120.0,
			"Host never removed client-hammered monolith B."):
		return
	if int(net.EchoMonolithRemovePacketsSent) < 2:
		return fail("Host did not broadcast client monolith B removal.")

	# 9. Client disconnects; host places and activates a late monolith for the rejoin snapshot.
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0, "Client did not disconnect."):
		return
	if _monolith_count() != 0:
		return fail("Host still has monoliths before late placement: %d" % _monolith_count())
	if not _place_monolith(late_cell):
		return fail("Host failed to place late monolith.")
	await process_frame
	var late = _monolith(late_cell)
	if late == null:
		return fail("Host late monolith missing.")
	late.ToggleFixture()
	if not late.EchoMonolithActive:
		return fail("Host late monolith did not activate.")
	var snapshots_before := int(net.EchoMonolithSnapshotPacketsSent)

	# 10. Client rejoins -> host sends snapshot including late active monolith.
	if not await _wait_until(func(): return net.ServerHelloCount >= 2 and net.RemotePlayerCount >= 1, 120.0,
			"Client did not rejoin host."):
		return
	if not await _wait_until(func(): return int(net.EchoMonolithSnapshotPacketsSent) >= snapshots_before + 1, 120.0,
			"Host did not send monolith snapshot on rejoin."):
		return
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0,
			"Client did not finish rejoin verification."):
		return

	print("MP_ECHO_HOST_OK")
	await create_timer(1.0).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_ECHO_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
