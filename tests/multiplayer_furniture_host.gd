extends SceneTree

# Multiplayer host half of MP-GENERAL-FURNITURE-AND-BANNER-SYNC:
# - builds replicated floor/banner supports
# - places host table + host hanging banner and broadcasts spawn state
# - validates/spawns client table + client hanging banner
# - reclaims host table (drop + mirrored removal)
# - removes client banner on client request (drop + mirrored removal)
# - offline places a table and removes the host banner, then verifies rejoin snapshot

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

func _furn_at(anchor: Vector3i, furniture_id: String = ""):
	for node in get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.VoxelPos == anchor:
			if furniture_id == "" or str(node.FurnitureId) == furniture_id:
				return node
	return null

func _drops_of(item_id: String) -> int:
	var count := 0
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			count += 1
	return count

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _place_floor_item(item_id: String, anchor: Vector3i):
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return fail("Host could not select %s." % item_id)
	if not player.PlaceSelectedBlockAt(anchor):
		return fail("Host failed to place %s at %s." % [item_id, str(anchor)])
	return _furn_at(anchor, item_id)

func run_host():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000

	var base := Vector3i((player.global_position / 0.5).floor())
	anchors = {
		"table_host": base + Vector3i(4, 12, 0),
		"table_client": base + Vector3i(10, 12, 0),
		"table_offline": base + Vector3i(16, 12, 0),
		"banner_host": base + Vector3i(22, 12, 0),
		"banner_client": base + Vector3i(26, 12, 0),
		"banner_stale": base + Vector3i(30, 12, 0),
	}
	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_FURNITURE_HOST_READY")
	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return

	var tool = world.Terrain.get_voxel_tool()
	for key in anchors:
		var origin: Vector3i = anchors[key]
		for x in range(-2, 3):
			for z in range(-1, 2):
				for y in range(-1, 5):
					tool.set_voxel(origin + Vector3i(x, y, z), 0)
	await process_frame

	player.ClearMainInventory()
	player.GiveItem("StoneBlock", 128)
	if not player.SelectItemById("StoneBlock"):
		return fail("Host could not select StoneBlock.")
	for key in ["table_host", "table_client", "table_offline"]:
		var origin: Vector3i = anchors[key]
		for dx in [-1, 0, 1]:
			if not player.PlaceSelectedBlockAt(origin + Vector3i(dx, -1, 0)):
				return fail("Host failed table support at %s for %s." % [str(origin + Vector3i(dx, -1, 0)), key])
	for key in ["banner_host", "banner_client", "banner_stale"]:
		var origin: Vector3i = anchors[key]
		if not player.PlaceSelectedBlockAt(origin + Vector3i(0, 1, 0)):
			return fail("Host failed banner support at %s for %s." % [str(origin + Vector3i(0, 1, 0)), key])
	await create_timer(0.4).timeout

	# Host places a general table and hanging banner; both broadcast spawn state.
	var host_table = _place_floor_item("BorealWoodTable", anchors["table_host"])
	if host_table == null:
		return
	if not await _wait_until(func(): return net.FurnitureSpawnPacketsSent >= 1, 120.0,
			"Host table placement did not broadcast furniture spawn."):
		return
	var host_banner = _place_floor_item("BlueBanner", anchors["banner_host"])
	if host_banner == null:
		return
	if not host_banner.IsBanner:
		return fail("Host BlueBanner node is not a hanging banner.")
	if not await _wait_until(func(): return net.FurnitureSpawnPacketsSent >= 2, 120.0,
			"Host banner placement did not broadcast furniture spawn."):
		return

	# Client places table + banner; host validates and spawns both.
	if not await _wait_until(func(): return net.FurniturePlaceRequestsReceived >= 2 \
			and _furn_at(anchors["table_client"], "BorealWoodTable") != null \
			and _furn_at(anchors["banner_client"], "BlueBanner") != null, 120.0,
			"Host never validated/spawned client furniture placements."):
		return
	var client_table = _furn_at(anchors["table_client"], "BorealWoodTable")
	var client_banner = _furn_at(anchors["banner_client"], "BlueBanner")
	if client_table.IsNetworkProxy or client_banner.IsNetworkProxy:
		return fail("Host authoritative furniture must not be marked network proxy.")
	if not client_banner.IsBanner:
		return fail("Host client banner is not a hanging banner.")
	if net.FurniturePlaceRequestsReceived < 2 or net.FurnitureSpawnPacketsSent < 4:
		return fail("Unexpected furniture place counters on host: req=%d sent=%d" % [
			int(net.FurniturePlaceRequestsReceived), int(net.FurnitureSpawnPacketsSent)])

	# Host reclaims host table: drop + client mirrored removal.
	if not player.HitVoxelWithTool(anchors["table_host"], "Picksaw"):
		return fail("Host failed to reclaim host table.")
	if not await _wait_until(func(): return _furn_at(anchors["table_host"], "BorealWoodTable") == null \
			and _drops_of("BorealWoodTable") >= 1 \
			and net.FurnitureRemovePacketsSent >= 1, 120.0,
			"Host table removal did not broadcast/drop."):
		return

	# Client reclaims client banner: host removes authoritative node + broadcasts.
	if not await _wait_until(func(): return net.FurnitureRemoveRequestsReceived >= 1 \
			and _furn_at(anchors["banner_client"], "BlueBanner") == null \
			and _drops_of("BlueBanner") >= 1, 120.0,
			"Host did not process client banner remove request."):
		return

	# Client disconnects; host places offline table and removes the host banner.
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0, "Client did not disconnect."):
		return
	var offline_table = _place_floor_item("BorealWoodTable", anchors["table_offline"])
	if offline_table == null:
		return
	if not player.HitVoxelWithTool(anchors["banner_host"], "Picksaw"):
		return fail("Host failed to reclaim host banner offline.")
	await process_frame

	var snap_before := int(net.FurnitureSnapshotPacketsSent)
	if not await _wait_until(func(): return net.ServerHelloCount >= 2 and net.RemotePlayerCount >= 1, 120.0,
			"Client did not rejoin host."):
		return
	if not await _wait_until(func(): return int(net.FurnitureSnapshotPacketsSent) >= snap_before + 1, 120.0,
			"Host did not send furniture snapshot on rejoin."):
		return
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0,
			"Client did not finish furniture rejoin verification."):
		return

	print("MP_FURNITURE_HOST_OK place_req=%d spawn_sent=%d remove_req=%d remove_sent=%d snapshot_sent=%d drops_table=%d drops_banner=%d" % [
		int(net.FurniturePlaceRequestsReceived), int(net.FurnitureSpawnPacketsSent),
		int(net.FurnitureRemoveRequestsReceived), int(net.FurnitureRemovePacketsSent),
		int(net.FurnitureSnapshotPacketsSent), _drops_of("BorealWoodTable"), _drops_of("BlueBanner")])
	await create_timer(1.5).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_FURNITURE_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
