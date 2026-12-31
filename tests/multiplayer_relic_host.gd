extends SceneTree

# Host half of RELIC-MP-SYNC: floor Master Relic placement/reclaim + late join snapshot.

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

func _drops_named(item_id: String) -> int:
	var count := 0
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			count += 1
	return count

func _place_relic(item_id: String, cell: Vector3i) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return player.PlaceSelectedBlockAt(cell)

func _clear_stage(tool, origin: Vector3i) -> void:
	for x in range(-2, 18):
		for y in range(-2, 4):
			for z in range(-2, 3):
				tool.set_voxel(origin + Vector3i(x, y, z), 0)

func _place_supports() -> bool:
	for cell in [host_cell, client_cell, late_cell]:
		player.ClearMainInventory()
		player.GiveItem("StoneBlock", 1)
		if not player.SelectItemById("StoneBlock"):
			return false
		if not player.PlaceSelectedBlockAt(cell + Vector3i.DOWN):
			return false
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

	base = Vector3i(world.Terrain.to_local(player.global_position).floor())
	host_cell = base + Vector3i(3, 8, 0)
	client_cell = base + Vector3i(7, 8, 0)
	bad_cell = base + Vector3i(11, 8, 0)
	late_cell = base + Vector3i(15, 8, 0)

	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_RELIC_HOST_READY")
	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return

	player.set_physics_process(false)
	var tool = world.Terrain.get_voxel_tool()
	_clear_stage(tool, base + Vector3i(2, 8, 0))
	await create_timer(0.15).timeout
	if not _place_supports():
		return fail("Host failed to place relic supports.")
	await create_timer(0.25).timeout

	# 1. Host places Eye of Cthulhu Master Relic -> broadcast.
	if not _place_relic("EyeofCthulhuMasterTrophy", host_cell):
		return fail("Host failed to place host relic.")
	await process_frame
	if _relic(host_cell) == null or _relic(host_cell).ItemId != "EyeofCthulhuMasterTrophy" or _relic(host_cell).IsNetworkProxy:
		return fail("Host relic missing/invalid after placement.")

	# 2. Client places Moon Lord Master Relic -> host validates/spawns/broadcasts.
	if not await _wait_until(func(): return int(net.RelicPlaceRequestsReceived) >= 1 and _relic(client_cell) != null, 120.0,
			"Host never validated client relic placement."):
		return
	if _relic(client_cell).ItemId != "MoonLordMasterTrophy" or _relic(client_cell).IsNetworkProxy:
		return fail("Host client relic state invalid.")

	# 3. Client invalid placement (host has no support) rejected.
	if not await _wait_until(func(): return int(net.RelicPlaceRejectionsSent) >= 1, 120.0,
			"Host never rejected invalid client relic placement."):
		return
	if _relic(bad_cell) != null:
		return fail("Host retained rejected client relic.")

	# 4. Host pickaxe reclaim of host relic -> drop + broadcast removal.
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	if not player.HitVoxelWithTool(host_cell, "Picksaw"):
		return fail("Host failed to reclaim host relic with pickaxe.")
	await process_frame
	if _relic(host_cell) != null:
		return fail("Host relic remained after pickaxe reclaim.")
	if _drops_named("EyeofCthulhuMasterTrophy") < 1:
		return fail("Host relic reclaim did not drop EyeofCthulhuMasterTrophy.")
	if int(net.RelicRemovePacketsSent) < 1:
		return fail("Host did not broadcast host relic reclaim.")

	# 5. Client pickaxe reclaim -> host request removes/drops/broadcasts.
	if not await _wait_until(func(): return int(net.RelicRemoveRequestsReceived) >= 1 and _relic(client_cell) == null, 120.0,
			"Host never removed client-reclaimed relic."):
		return
	if int(net.RelicRemovePacketsSent) < 2:
		return fail("Host did not broadcast client relic reclaim.")
	if _drops_named("MoonLordMasterTrophy") < 1:
		return fail("Host client relic reclaim did not drop MoonLordMasterTrophy.")

	# 6. Disconnect/rejoin: host places late Pumpking relic for snapshot.
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0, "Client did not disconnect."):
		return
	if _relic_count() != 0:
		return fail("Host still has relics before late placement: %d" % _relic_count())
	if not _place_relic("PumpkingMasterTrophy", late_cell):
		return fail("Host failed to place late relic.")
	await process_frame
	if _relic(late_cell) == null:
		return fail("Host late relic missing.")
	var snapshots_before := int(net.RelicSnapshotPacketsSent)

	if not await _wait_until(func(): return net.ServerHelloCount >= 2 and net.RemotePlayerCount >= 1, 120.0,
			"Client did not rejoin host."):
		return
	if not await _wait_until(func(): return int(net.RelicSnapshotPacketsSent) >= snapshots_before + 1, 120.0,
			"Host did not send relic snapshot on rejoin."):
		return
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0,
			"Client did not finish rejoin verification."):
		return

	print("MP_RELIC_HOST_OK")
	await create_timer(1.0).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_RELIC_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
