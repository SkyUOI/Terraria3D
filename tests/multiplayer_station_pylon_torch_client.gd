extends SceneTree

# MP client half of MP-STATIONS-PYLONS-TORCHES-SYNC.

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

func _supports_ready() -> bool:
	for col in [0, 1, 4, 10, 11, 12, 13, 14, 15, 16, 17, 20,
			26, 27, 28, 29, 30, 32, 33, 40, 44, 45, 47, 48, 49]:
		if world.GetVoxelModel(anchors["host_station"] + Vector3i(col, -1, 0)) == 0:
			return false
	return world.GetVoxelModel(anchors["client_station"]) == 0

func _place_item(item_id: String, anchor: Vector3i):
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return fail("Client could not select %s." % item_id)
	if not player.PlaceSelectedBlockAt(anchor):
		return fail("Client failed to place %s at %s." % [item_id, str(anchor)])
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
	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return
	if not await _wait_until(_supports_ready, 120.0, "Client never received arena/support sync."):
		return
	if not await _wait_until(func(): return _station_at(anchors["host_station"], "WorkBench") != null \
			and _pylon_at(anchors["host_pylon"], "Purity") != null \
			and _torch_at_cell(anchors["host_torch"]) != null \
			and _station_at(anchors["host_wartable"], "WarTable") != null, 120.0,
			"Client never received host station/pylon/torch proxies."):
		return
	if not bool(_station_at(anchors["host_station"], "WorkBench").IsNetworkProxy) \
			or not bool(_pylon_at(anchors["host_pylon"], "Purity").IsNetworkProxy) \
			or not bool(_torch_at_cell(anchors["host_torch"]).IsNetworkProxy):
		return fail("Host station/pylon/torch proxies must be marked network proxy.")

	if not _place_item("Furnace", anchors["client_station"]):
		return
	if not _place_item("TeleportationPylonJungle", anchors["client_pylon"]):
		return
	if not _place_item("Torch", anchors["client_torch"]):
		return
	if not _place_item("WarTable", anchors["client_wartable"]):
		return
	if not await _wait_until(func(): return net.StationPlaceRequestsSent >= 2 \
			and net.PylonPlaceRequestsSent >= 1 and net.TorchPlaceRequestsSent >= 1 \
			and net.StationSpawnPacketsReceived >= 4 and net.PylonSpawnPacketsReceived >= 2 \
			and net.TorchSpawnPacketsReceived >= 2 \
			and bool(_station_at(anchors["client_station"], "Furnace").IsNetworkProxy) \
			and bool(_pylon_at(anchors["client_pylon"], "Jungle").IsNetworkProxy) \
			and bool(_torch_at_cell(anchors["client_torch"]).IsNetworkProxy) \
			and bool(_station_at(anchors["client_wartable"], "WarTable").IsNetworkProxy), 120.0,
			"Client placements were not confirmed by host spawn broadcasts."):
		return

	# Host Torch God attack extinguishes host torch; client sees IsLit=false, then requests
	# style 23 + relight through host-authoritative ServerRequestTorchState.
	if not await _wait_until(func(): return not bool(_torch_at_cell(anchors["host_torch"]).IsLit) \
			and net.TorchStatePacketsReceived >= 1, 120.0,
			"Client did not receive host torch unlit state."):
		return
	if not net.RequestTorchState(anchors["host_torch"], 23, true):
		return fail("Client failed to send torch state request.")
	if not await _wait_until(func(): return net.TorchStateRequestsSent >= 1 \
			and bool(_torch_at_cell(anchors["host_torch"]).IsLit) \
			and int(_torch_at_cell(anchors["host_torch"]).TorchStyle) == 23 \
			and net.TorchStatePacketsReceived >= 2, 120.0,
			"Client torch state request was not confirmed by host broadcast."):
		return
	net.rpc_id(1, "ServerRequestTorchState", Vector3i(9999, 9999, 9999), 0, true)
	if not await _wait_until(func(): return net.TorchStateRejectionsReceived >= 1, 120.0,
			"Host did not reject invalid torch state request."):
		return

	# Client smashes host DemonAltar with Pwnhammer: vanilla tile 26 needs 100
	# hammer damage (Pwnhammer 80 -> two hits); host validates Hardmode/hammer,
	# generates hardmode ore veins on the second hit and broadcasts removal.
	player.ClearMainInventory()
	player.GiveItem("Pwnhammer", 1)
	player.SelectItemById("Pwnhammer")
	if not player.HammerVoxelAt(anchors["altar"]):
		return fail("Client failed to send first DemonAltar hammer request.")
	if not await _wait_until(func(): return net.AltarHammerRequestsSent >= 1 \
			and net.AltarHammerAcceptedReceived >= 1, 120.0,
			"Client first DemonAltar hammer hit was not accepted by host."):
		return
	if _station_at(anchors["altar"], "DemonAltar") == null:
		return fail("DemonAltar smashed on the first 80-damage Pwnhammer hit.")
	if not player.HammerVoxelAt(anchors["altar"]):
		return fail("Client failed to send second DemonAltar hammer request.")
	if not await _wait_until(func(): return net.AltarHammerRequestsSent >= 2 \
			and net.AltarHammerAcceptedReceived >= 2 \
			and _station_at(anchors["altar"], "DemonAltar") == null, 120.0,
			"Client second DemonAltar hammer hit was not accepted/removed by host."):
		return
	net.rpc_id(1, "ServerRequestAltarHammer", Vector3i(9999, 9999, 9999), "Pwnhammer")
	if not await _wait_until(func(): return net.AltarHammerRejectionsReceived >= 1, 120.0,
			"Host did not reject invalid DemonAltar hammer request."):
		return

	# Reject duplicate/invalid placement and removal requests.
	net.rpc_id(1, "ServerRequestStationPlace", "WorkBench", anchors["host_station"])
	net.rpc_id(1, "ServerRequestPylonPlace", "Purity", anchors["client_station"])
	net.rpc_id(1, "ServerRequestTorchPlace", anchors["host_torch"], 0)
	net.rpc_id(1, "ServerRequestStationRemove", Vector3i(9999, 9999, 9999), "WorkBench")
	if not await _wait_until(func(): return net.StationPlaceRejectionsReceived >= 1 \
			and net.PylonPlaceRejectionsReceived >= 1 and net.TorchPlaceRejectionsReceived >= 1 \
			and net.StationRemoveRejectionsReceived >= 1, 120.0,
			"Host did not reject duplicate/invalid station/pylon/torch requests."):
		return

	# Host war table removal mirrors to client.
	if not await _wait_until(func(): return _station_at(anchors["host_wartable"], "WarTable") == null \
			and net.StationRemovePacketsReceived >= 1, 120.0,
			"Client did not mirror host WarTable removal."):
		return

	# Client reclaims own WarTable: host removes + grants item back.
	player.ClearMainInventory()
	player.GiveItem("CopperHammer", 1)
	player.SelectItemById("CopperHammer")
	var table_before := int(player.CountInventoryItem("WarTable"))
	if not player.HammerVoxelAt(anchors["client_wartable"]):
		return fail("Client failed to request WarTable reclaim.")
	if not await _wait_until(func(): return net.StationRemoveRequestsSent >= 1 \
			and net.StationRemoveGrantsReceived >= 1 \
			and _station_at(anchors["client_wartable"], "WarTable") == null \
			and net.StationRemovePacketsReceived >= 2, 120.0,
			"Client WarTable reclaim was not confirmed by host grant/removal."):
		return
	if int(player.CountInventoryItem("WarTable")) != table_before + 1:
		return fail("Client WarTable reclaim grant did not return one item.")

	# Disconnect; place stale local station/torch/pylon while offline; rejoin snapshot.
	net.Disconnect()
	await create_timer(1.5).timeout
	player.ClearMainInventory()
	if not _place_item("WorkBench", anchors["stale_station"]):
		return
	if not _place_item("Torch", anchors["stale_torch"]):
		return
	if not _place_item("TeleportationPylonOcean", anchors["stale_pylon"]):
		return
	if _station_at(anchors["stale_station"], "WorkBench") == null \
			or _torch_at_cell(anchors["stale_torch"]) == null \
			or _pylon_at(anchors["stale_pylon"], "Ocean") == null:
		return fail("Offline stale station/pylon/torch nodes missing.")
	await create_timer(0.4).timeout
	err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("RejoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client rejoin handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return net.StationSnapshotPacketsReceived >= 1 \
			and net.PylonSnapshotPacketsReceived >= 1 and net.TorchSnapshotPacketsReceived >= 1, 120.0,
			"Client did not receive rejoin station/pylon/torch snapshots."):
		return
	if not await _wait_until(_rejoin_ready, 120.0, "Rejoin station/pylon/torch snapshot did not converge."):
		return
	if int(net.StationSnapshotRemovals) < 1 or int(net.PylonSnapshotRemovals) < 1 \
			or int(net.TorchSnapshotRemovals) < 1:
		return fail("Expected stale snapshot removals for all 3 types, got station=%d pylon=%d torch=%d." % [
			int(net.StationSnapshotRemovals), int(net.PylonSnapshotRemovals), int(net.TorchSnapshotRemovals)])

	print("MP_STATION_PYLON_TORCH_CLIENT_OK station_sent=%d pylon_sent=%d torch_sent=%d station_spawn=%d pylon_spawn=%d torch_spawn=%d station_grant=%d station_snap_rem=%d pylon_snap_rem=%d torch_snap_rem=%d" % [
		int(net.StationPlaceRequestsSent), int(net.PylonPlaceRequestsSent),
		int(net.TorchPlaceRequestsSent), int(net.StationSpawnPacketsReceived),
		int(net.PylonSpawnPacketsReceived), int(net.TorchSpawnPacketsReceived),
		int(net.StationRemoveGrantsReceived), int(net.StationSnapshotRemovals),
		int(net.PylonSnapshotRemovals), int(net.TorchSnapshotRemovals)])
	await create_timer(0.6).timeout
	if is_instance_valid(net):
		net.Disconnect()
	await create_timer(0.4).timeout
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func _rejoin_state() -> String:
	var parts := []
	for key in ["host_station", "client_station", "offline_station", "stale_station", "host_wartable", "client_wartable"]:
		var st = _station_at(anchors[key])
		parts.append("%s=%s" % [key, str(st.StationId) + "/" + str(st.IsNetworkProxy) if st != null else "none"])
	for key in ["host_pylon", "client_pylon", "stale_pylon"]:
		var py = _pylon_at(anchors[key])
		parts.append("%s=%s" % [key, str(py.PylonType) + "/" + str(py.IsNetworkProxy) if py != null else "none"])
	for key in ["host_torch", "client_torch", "stale_torch"]:
		var to = _torch_at_cell(anchors[key])
		parts.append("%s=%s" % [key, str(to.IsNetworkProxy) if to != null else "none"])
	return " ".join(parts)

func _rejoin_ready() -> bool:
	for key in ["host_station", "offline_station"]:
		var station = _station_at(anchors[key], "WorkBench")
		if station == null or not bool(station.IsNetworkProxy):
			return false
	if _station_at(anchors["client_station"], "Furnace") == null \
			or not bool(_station_at(anchors["client_station"], "Furnace").IsNetworkProxy):
		return false
	if _pylon_at(anchors["host_pylon"], "Purity") == null \
			or not bool(_pylon_at(anchors["host_pylon"], "Purity").IsNetworkProxy):
		return false
	if _pylon_at(anchors["client_pylon"], "Jungle") == null \
			or not bool(_pylon_at(anchors["client_pylon"], "Jungle").IsNetworkProxy):
		return false
	if _torch_at_cell(anchors["host_torch"]) == null or not bool(_torch_at_cell(anchors["host_torch"]).IsNetworkProxy):
		return false
	if bool(_torch_at_cell(anchors["host_torch"]).IsLit):
		return false
	if _torch_at_cell(anchors["client_torch"]) == null or not bool(_torch_at_cell(anchors["client_torch"]).IsNetworkProxy):
		return false
	if not bool(_torch_at_cell(anchors["client_torch"]).IsLit):
		return false
	if _station_at(anchors["stale_station"], "WorkBench") != null:
		return false
	if _pylon_at(anchors["stale_pylon"], "Ocean") != null:
		return false
	if _torch_at_cell(anchors["stale_torch"]) != null:
		return false
	if _station_at(anchors["host_wartable"], "WarTable") != null \
			or _station_at(anchors["client_wartable"], "WarTable") != null \
			or _station_at(anchors["altar"], "DemonAltar") != null:
		return false
	return true

func fail(reason: String) -> bool:
	push_error("MP_STATION_PYLON_TORCH_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
