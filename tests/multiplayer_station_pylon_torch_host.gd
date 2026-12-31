extends SceneTree

# MP host half of MP-STATIONS-PYLONS-TORCHES-SYNC.

const PORT := 17837

var world
var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false
var anchors := {}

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

func _station_at(anchor: Vector3i, id: String = ""):
	for node in get_nodes_in_group("placed_station"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.VoxelPos == anchor:
			if id == "" or str(node.StationId) == id:
				return node
	return null

func _pylon_at(anchor: Vector3i, type: String = ""):
	for node in get_nodes_in_group("placed_pylon"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.VoxelPos == anchor:
			if type == "" or str(node.PylonType) == type:
				return node
	return null

func _torch_at_cell(anchor: Vector3i):
	for node in get_nodes_in_group("placed_torch"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			var cell: Vector3i = (world.Terrain.to_local(node.position)).floor()
			if cell == anchor:
				return node
	return null

func _place_item(item_id: String, anchor: Vector3i):
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return fail("Host could not select %s." % item_id)
	if not player.PlaceSelectedBlockAt(anchor):
		return fail("Host failed to place %s at %s." % [item_id, str(anchor)])
	return true

func run_host():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000

	var base := Vector3i((player.global_position / 0.5).floor()) + Vector3i(4, 12, 0)
	anchors = {
		"host_station": base + Vector3i(0, 0, 0),
		"host_pylon": base + Vector3i(4, 0, 0),
		"host_torch": base + Vector3i(8, 0, 0),
		"host_wartable": base + Vector3i(12, 0, 0),
		"client_station": base + Vector3i(16, 0, 0),
		"client_pylon": base + Vector3i(20, 0, 0),
		"client_torch": base + Vector3i(24, 0, 0),
		"client_wartable": base + Vector3i(28, 0, 0),
		"stale_station": base + Vector3i(32, 0, 0),
		"stale_torch": base + Vector3i(36, 0, 0),
		"stale_pylon": base + Vector3i(40, 0, 0),
		"offline_station": base + Vector3i(44, 0, 0),
		"altar": base + Vector3i(48, 0, 0),
	}
	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_STATION_PYLON_TORCH_HOST_READY")
	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return

	var tool = world.Terrain.get_voxel_tool()
	for x in range(-2, 52):
		for z in range(-2, 3):
			for y in range(-3, 6):
				tool.set_voxel(base + Vector3i(x, y, z), 0)
	await process_frame

	player.ClearMainInventory()
	player.GiveItem("StoneBlock", 64)
	if not player.SelectItemById("StoneBlock"):
		return fail("Host could not select StoneBlock.")
	# Support rows for every placed footprint: host WorkBench(2), Furnace(3),
	# WarTables(5 each), offline/stale WorkBenches(2 each), DemonAltar(3).
	var support_columns := [0, 1, 4, 10, 11, 12, 13, 14, 15, 16, 17, 20,
		26, 27, 28, 29, 30, 32, 33, 40, 44, 45, 47, 48, 49]
	for col in support_columns:
		var support := base + Vector3i(col, -1, 0)
		if not player.PlaceSelectedBlockAt(support):
			return fail("Host failed support placement at %s." % str(support))
	await create_timer(0.4).timeout

	# Host placements.
	world.SetHardmodeForTest(true)
	if not _place_item("DemonAltar", anchors["altar"]):
		return
	if not _place_item("WorkBench", anchors["host_station"]):
		return
	if not _place_item("TeleportationPylonPurity", anchors["host_pylon"]):
		return
	if not _place_item("Torch", anchors["host_torch"]):
		return
	if not _place_item("WarTable", anchors["host_wartable"]):
		return
	if not await _wait_until(func(): return net.StationSpawnPacketsSent >= 2 \
			and net.PylonSpawnPacketsSent >= 1 and net.TorchSpawnPacketsSent >= 1, 120.0,
			"Host placements did not broadcast station/pylon/torch spawns."):
		return

	# Client placements validated/spawned on host.
	if not await _wait_until(func(): return net.StationPlaceRequestsReceived >= 2 \
			and net.PylonPlaceRequestsReceived >= 1 and net.TorchPlaceRequestsReceived >= 1 \
			and _station_at(anchors["client_station"], "Furnace") != null \
			and _pylon_at(anchors["client_pylon"], "Jungle") != null \
			and _torch_at_cell(anchors["client_torch"]) != null \
			and _station_at(anchors["client_wartable"], "WarTable") != null, 120.0,
			"Host never validated/spawned client station/pylon/torch placements."):
		return
	if bool(_station_at(anchors["client_station"], "Furnace").IsNetworkProxy) \
			or bool(_pylon_at(anchors["client_pylon"], "Jungle").IsNetworkProxy) \
			or bool(_torch_at_cell(anchors["client_torch"]).IsNetworkProxy):
		return fail("Host authoritative station/pylon/torch must not be network proxies.")

	# Torch God attack extinguishes the host torch and broadcasts IsLit=false; client then
	# requests style 23 + relight via host-authoritative ServerRequestTorchState.
	world.TorchGod.AttackTorchForTest(_torch_at_cell(anchors["host_torch"]), false)
	if _torch_at_cell(anchors["host_torch"]).IsLit:
		return fail("Host Torch God attack did not extinguish host torch.")
	if not await _wait_until(func(): return net.TorchStatePacketsSent >= 1, 120.0,
			"Host did not broadcast torch lit state change."):
		return
	if not await _wait_until(func(): return net.TorchStateRequestsReceived >= 1 \
			and bool(_torch_at_cell(anchors["host_torch"]).IsLit) \
			and int(_torch_at_cell(anchors["host_torch"]).TorchStyle) == 23 \
			and net.TorchStatePacketsSent >= 2, 120.0,
			"Host did not apply/broadcast client torch style+lit state request."):
		return
	world.TorchGod.ResetForTest()

	# Client Pwnhammer smashes host DemonAltar: host validates Hardmode/hammer and
	# generates hardmode ore veins, then broadcasts station removal.
	if not await _wait_until(func(): return net.AltarHammerRequestsReceived >= 2 \
			and net.AltarHammerAcceptedSent >= 2 \
			and _station_at(anchors["altar"], "DemonAltar") == null \
			and int(world.AltarSmashCount) == 1 and int(world.LastAltarOreBlocks) > 0, 120.0,
			"Host did not process client two-hit Pwnhammer DemonAltar hardmode ore flow."):
		return
	if not await _wait_until(func(): return net.AltarHammerRejectionsSent >= 1, 120.0,
			"Host did not reject invalid altar hammer request."):
		return

	# Host reclaims its WarTable; client WarTable reclaim waits for request.
	player.ClearMainInventory()
	player.GiveItem("CopperHammer", 1)
	player.SelectItemById("CopperHammer")
	if not player.HammerVoxelAt(anchors["host_wartable"]):
		return fail("Host failed to reclaim host WarTable.")
	if _station_at(anchors["host_wartable"], "WarTable") != null:
		return fail("Host WarTable was not removed.")
	if _station_at(anchors["client_wartable"], "WarTable") == null:
		return fail("Client WarTable unexpectedly absent before client reclaim.")
	if not await _wait_until(func(): return net.StationRemoveRequestsReceived >= 1 \
			and _station_at(anchors["client_wartable"], "WarTable") == null, 120.0,
			"Host did not process client WarTable remove request."):
		return
	if net.StationRemovePacketsSent < 2:
		return fail("Host expected >=2 station remove broadcasts, got %d." % int(net.StationRemovePacketsSent))

	# Client disconnects; host places offline WorkBench then rejoin snapshot.
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0, "Client did not disconnect."):
		return
	if not _place_item("WorkBench", anchors["offline_station"]):
		return
	_torch_at_cell(anchors["host_torch"]).SetLit(false)
	await process_frame
	if not await _wait_until(func(): return net.ServerHelloCount >= 2 and net.RemotePlayerCount >= 1, 120.0,
			"Client did not rejoin host."):
		return
	if not await _wait_until(func(): return net.StationSnapshotPacketsSent >= 2 \
			and net.PylonSnapshotPacketsSent >= 2 and net.TorchSnapshotPacketsSent >= 2, 120.0,
			"Host did not send station/pylon/torch snapshots on rejoin."):
		return
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0,
			"Client did not finish station/pylon/torch rejoin verification."):
		return

	print("MP_STATION_PYLON_TORCH_HOST_OK station_req=%d pylon_req=%d torch_req=%d station_rem=%d station_rem_sent=%d station_snap=%d pylon_snap=%d torch_snap=%d" % [
		int(net.StationPlaceRequestsReceived), int(net.PylonPlaceRequestsReceived),
		int(net.TorchPlaceRequestsReceived), int(net.StationRemoveRequestsReceived),
		int(net.StationRemovePacketsSent), int(net.StationSnapshotPacketsSent),
		int(net.PylonSnapshotPacketsSent), int(net.TorchSnapshotPacketsSent)])
	await create_timer(1.5).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_STATION_PYLON_TORCH_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
