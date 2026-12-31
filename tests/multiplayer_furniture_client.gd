extends SceneTree

# Multiplayer client half of MP-GENERAL-FURNITURE-AND-BANNER-SYNC.

const PORT := 17835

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

func _furn_at(anchor: Vector3i, furniture_id: String = ""):
	for node in get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.VoxelPos == anchor:
			if furniture_id == "" or str(node.FurnitureId) == furniture_id:
				return node
	return null

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _supports_ready() -> bool:
	for key in ["table_host", "table_client", "table_offline"]:
		var origin: Vector3i = anchors[key]
		for dx in [-1, 0, 1]:
			if world.GetVoxelModel(origin + Vector3i(dx, -1, 0)) == 0:
				return false
	for key in ["banner_host", "banner_client", "banner_stale"]:
		var origin: Vector3i = anchors[key]
		if world.GetVoxelModel(origin + Vector3i(0, 1, 0)) == 0:
			return false
	return true

func _place_item(item_id: String, anchor: Vector3i):
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return fail("Client could not select %s." % item_id)
	if not player.PlaceSelectedBlockAt(anchor):
		return fail("Client failed to place %s at %s." % [item_id, str(anchor)])
	return _furn_at(anchor, item_id)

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

	var base := Vector3i((player.global_position / 0.5).floor())
	anchors = {
		"table_host": base + Vector3i(4, 12, 0),
		"table_client": base + Vector3i(10, 12, 0),
		"table_offline": base + Vector3i(16, 12, 0),
		"banner_host": base + Vector3i(22, 12, 0),
		"banner_client": base + Vector3i(26, 12, 0),
		"banner_stale": base + Vector3i(30, 12, 0),
	}
	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return
	if not await _wait_until(_supports_ready, 120.0, "Client never received host furniture supports."):
		return
	if not await _wait_until(func(): return _furn_at(anchors["table_host"], "BorealWoodTable") != null \
			and _furn_at(anchors["banner_host"], "BlueBanner") != null, 120.0,
			"Client never received host-placed table/banner proxies."):
		return
	var host_table = _furn_at(anchors["table_host"], "BorealWoodTable")
	var host_banner = _furn_at(anchors["banner_host"], "BlueBanner")
	if not bool(host_table.IsNetworkProxy) or not bool(host_banner.IsNetworkProxy):
		return fail("Host-placed furniture must be network proxies on client.")
	if not bool(host_banner.IsBanner):
		return fail("Client host banner proxy is not a hanging banner.")

	# Client places table + banner; host validates/spawns and client adopts local nodes.
	var client_table = _place_item("BorealWoodTable", anchors["table_client"])
	if client_table == null:
		return
	var client_banner = _place_item("BlueBanner", anchors["banner_client"])
	if client_banner == null:
		return
	if not await _wait_until(func(): return net.FurniturePlaceRequestsSent >= 2 \
			and int(net.FurnitureSpawnPacketsReceived) >= 4 \
			and bool(client_table.IsNetworkProxy) and bool(client_banner.IsNetworkProxy), 120.0,
			"Client placements were not confirmed by host spawn broadcasts."):
		return
	if int(player.CountInventoryItem("BorealWoodTable")) != 0 \
			or int(player.CountInventoryItem("BlueBanner")) != 0:
		return fail("Client furniture placement did not consume items.")
	if not bool(client_banner.IsBanner):
		return fail("Client local banner did not initialize as hanging banner.")

	# Duplicate place request + unknown remove request are rejected by host.
	net.rpc_id(1, "ServerRequestFurniturePlace", "BorealWoodTable", anchors["table_client"])
	if not await _wait_until(func(): return net.FurniturePlaceRejectionsReceived >= 1, 120.0,
			"Host did not reject duplicate furniture placement request."):
		return
	if _furn_at(anchors["table_client"], "BorealWoodTable") == null:
		return fail("Duplicate rejection removed valid confirmed furniture.")
	net.rpc_id(1, "ServerRequestFurnitureRemove", Vector3i(999, 999, 999), "BorealWoodTable")
	if not await _wait_until(func(): return net.FurnitureRemoveRejectionsReceived >= 1, 120.0,
			"Host did not reject unknown furniture remove request."):
		return

	# Host reclaims host table: client mirror removed + proxy drop arrives.
	if not await _wait_until(func(): return _furn_at(anchors["table_host"], "BorealWoodTable") == null \
			and net.FurnitureRemovePacketsReceived >= 1 \
			and int(net.FindDropByItem("BorealWoodTable")) > 0, 120.0,
			"Client did not mirror host table removal/drop."):
		return

	# Client reclaims client banner: host removes real banner and broadcasts removal/drop.
	var inv_before := int(player.CountInventoryItem("BlueBanner"))
	if not player.HitVoxelWithTool(anchors["banner_client"], "Picksaw"):
		return fail("Client failed to request banner reclaim.")
	if not await _wait_until(func(): return net.FurnitureRemoveRequestsSent >= 1 \
			and _furn_at(anchors["banner_client"], "BlueBanner") == null \
			and net.FurnitureRemovePacketsReceived >= 2 \
			and int(net.FindDropByItem("BlueBanner")) > 0, 120.0,
			"Client banner reclaim was not confirmed by host."):
		return
	if int(player.CountInventoryItem("BlueBanner")) != inv_before:
		return fail("Client banner reclaim duplicated/lost inventory locally.")

	# Disconnect; create a stale local general furniture while offline, then rejoin.
	net.Disconnect()
	await create_timer(0.6).timeout
	player.GiveItem("BlueBanner", 1)
	player.SelectItemById("BlueBanner")
	if not player.PlaceSelectedBlockAt(anchors["banner_stale"]):
		return fail("Client failed to place offline stale banner.")
	var stale_local = _furn_at(anchors["banner_stale"], "BlueBanner")
	if stale_local == null:
		return fail("Offline stale banner node missing.")
	await create_timer(0.3).timeout
	err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("RejoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client rejoin handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return net.FurnitureSnapshotPacketsReceived >= 1, 120.0,
			"Client did not receive rejoin furniture snapshot."):
		return
	if not await _wait_until(_rejoin_ready, 120.0, "Rejoin furniture snapshot did not converge."):
		return
	if int(net.FurnitureSnapshotRemovals) < 2:
		return fail("Expected at least 2 stale furniture snapshot removals, got %d." % int(net.FurnitureSnapshotRemovals))

	print("MP_FURNITURE_CLIENT_OK place_sent=%d spawn_recv=%d remove_sent=%d remove_recv=%d place_rej=%d remove_rej=%d snapshot_recv=%d snapshot_removals=%d" % [
		int(net.FurniturePlaceRequestsSent), int(net.FurnitureSpawnPacketsReceived),
		int(net.FurnitureRemoveRequestsSent), int(net.FurnitureRemovePacketsReceived),
		int(net.FurniturePlaceRejectionsReceived), int(net.FurnitureRemoveRejectionsReceived),
		int(net.FurnitureSnapshotPacketsReceived), int(net.FurnitureSnapshotRemovals)])
	await create_timer(0.6).timeout
	if is_instance_valid(net):
		net.Disconnect()
	await create_timer(0.4).timeout
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func _rejoin_ready() -> bool:
	var table_client = _furn_at(anchors["table_client"], "BorealWoodTable")
	var table_offline = _furn_at(anchors["table_offline"], "BorealWoodTable")
	if table_client == null or table_offline == null:
		return false
	if not bool(table_client.IsNetworkProxy) or not bool(table_offline.IsNetworkProxy):
		return false
	if _furn_at(anchors["table_host"], "BorealWoodTable") != null:
		return false
	if _furn_at(anchors["banner_host"], "BlueBanner") != null:
		return false
	if _furn_at(anchors["banner_client"], "BlueBanner") != null:
		return false
	if _furn_at(anchors["banner_stale"], "BlueBanner") != null:
		return false
	return true

func fail(reason: String) -> bool:
	push_error("MP_FURNITURE_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
