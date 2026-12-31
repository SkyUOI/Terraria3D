extends SceneTree

# Client half of RELIC-MP-SYNC.

const PORT := 17833

var world
var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false
var base := Vector3i.ZERO
var host_cell := Vector3i.ZERO
var client_cell := Vector3i.ZERO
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

func _relic(cell: Vector3i):
	for node in get_nodes_in_group("placed_moon_boss_trophy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world and node.IsRelic and node.VoxelPos == cell:
			return node
	return null

func _relic_count() -> int:
	var count := 0
	for node in get_nodes_in_group("placed_moon_boss_trophy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world and node.IsRelic:
			count += 1
	return count

func _place_relic(item_id: String, cell: Vector3i) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return player.PlaceSelectedBlockAt(cell)

func _stage_ready() -> bool:
	for cell in [host_cell, client_cell, late_cell]:
		if int(world.GetVoxelModel(cell)) != 0:
			return false
		if str(world.GetVoxelBlockId(cell + Vector3i.DOWN)) != "Stone":
			return false
	if int(world.GetVoxelModel(bad_cell)) != 0:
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

	base = Vector3i(world.Terrain.to_local(player.global_position).floor())
	host_cell = base + Vector3i(3, 8, 0)
	client_cell = base + Vector3i(7, 8, 0)
	bad_cell = base + Vector3i(11, 8, 0)
	late_cell = base + Vector3i(15, 8, 0)

	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return int(net.RelicSnapshotPacketsReceived) >= 1, 120.0,
			"Client did not receive initial relic snapshot."):
		return
	if not await _wait_until(_stage_ready, 120.0, "Client never received host relic support stage."):
		return
	if not await _wait_until(func(): return _relic(host_cell) != null and _relic(host_cell).ItemId == "EyeofCthulhuMasterTrophy" and _relic(host_cell).IsNetworkProxy, 120.0,
			"Client never received host relic placement."):
		return

	# 1. Client places Moon Lord relic -> host validation and proxy confirmation.
	if not _place_relic("MoonLordMasterTrophy", client_cell):
		return fail("Client failed to place MoonLordMasterTrophy.")
	if _relic(client_cell) == null:
		return fail("Client optimistic relic missing.")
	if int(net.RelicPlaceRequestsSent) < 1:
		return fail("Client relic placement did not send request.")
	if not await _wait_until(func(): return _relic(client_cell) != null and _relic(client_cell).IsNetworkProxy and int(net.RelicStatePacketsReceived) >= 1, 120.0,
			"Client never received host confirmation for relic placement."):
		return

	# 2. Invalid placement: local-only support, host rejects and refunds.
	var tool = world.Terrain.get_voxel_tool()
	tool.set_voxel(bad_cell + Vector3i.DOWN, int(world.GetBlockModel("Stone")))
	await process_frame
	if not _place_relic("KingSlimeMasterTrophy", bad_cell):
		return fail("Client failed to optimistically place invalid relic.")
	if _relic(bad_cell) == null:
		return fail("Client invalid optimistic relic missing before reject.")
	if int(net.RelicPlaceRequestsSent) < 2:
		return fail("Client invalid relic placement did not send request.")
	if not await _wait_until(func(): return int(net.RelicPlaceRejectionsReceived) >= 1 and _relic(bad_cell) == null, 120.0,
			"Host rejection did not remove/refund invalid relic."):
		return
	if int(player.CountInventoryItem("KingSlimeMasterTrophy")) != 1:
		return fail("Rejected relic did not refund item (got %d)." % int(player.CountInventoryItem("KingSlimeMasterTrophy")))

	# 3. Host reclaims host relic with pickaxe -> client mirror removed.
	if not await _wait_until(func(): return _relic(host_cell) == null and int(net.RelicRemovePacketsReceived) >= 1, 120.0,
			"Client never mirrored host relic reclaim."):
		return

	# 4. Client reclaims its relic with pickaxe -> host request/broadcast removes mirror.
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	if not player.HitVoxelWithTool(client_cell, "Picksaw"):
		return fail("Client failed to reclaim its relic with pickaxe.")
	if int(net.RelicRemoveRequestsSent) < 1:
		return fail("Client relic reclaim did not send request.")
	if not await _wait_until(func(): return _relic(client_cell) == null and int(net.RelicRemovePacketsReceived) >= 2, 120.0,
			"Client never mirrored its relic reclaim."):
		return
	if _relic_count() != 0:
		return fail("Client still has relics after both reclaims: %d" % _relic_count())

	# 5. Disconnect/rejoin snapshot restores only the late relic.
	await create_timer(0.25).timeout
	net.Disconnect()
	await create_timer(0.8).timeout
	var err2 = net.JoinServer("127.0.0.1", PORT)
	if err2 != OK:
		return fail("RejoinServer failed: %s" % str(err2))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client rejoin handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return int(net.RelicSnapshotPacketsReceived) >= 1, 120.0,
			"Client did not receive rejoin relic snapshot."):
		return
	if not await _wait_until(func(): return _relic(late_cell) != null and _relic(late_cell).ItemId == "PumpkingMasterTrophy" and _relic(late_cell).IsNetworkProxy and _relic_count() == 1, 120.0,
			"Rejoin snapshot did not restore the late Pumpking relic."):
		return
	if _relic(host_cell) != null or _relic(client_cell) != null:
		return fail("Rejoin snapshot retained removed relics.")

	print("MP_RELIC_CLIENT_OK")
	await create_timer(0.9).timeout
	if is_instance_valid(net):
		net.Disconnect()
	await create_timer(0.4).timeout
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_RELIC_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
