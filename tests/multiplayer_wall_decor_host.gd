extends SceneTree

# Host half of WALL-DECOR-MP-SYNC: wall-mounted trophies/paintings + GemLock sync.

const PORT := 17831
const BACK := Vector3i.BACK

var world
var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false
var base := Vector3i.ZERO
var host_solid := Vector3i.ZERO
var client_solid := Vector3i.ZERO
var gem_solid := Vector3i.ZERO
var late_solid := Vector3i.ZERO
var bad_solid := Vector3i.ZERO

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

func _decor(solid: Vector3i, normal: Vector3i):
	var origin := solid + normal
	for node in get_nodes_in_group("placed_moon_boss_trophy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world and node.VoxelPos == origin and node.WallNormal == normal:
			return node
	return null

func _decor_count() -> int:
	var count := 0
	for node in get_nodes_in_group("placed_moon_boss_trophy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world and not node.IsRelic and node.WallNormal != Vector3i.ZERO:
			count += 1
	return count

func _drops_named(item_id: String) -> int:
	var count := 0
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			count += 1
	return count

func _clear_box(tool, center: Vector3i, rx: int, ry: int, rz: int) -> void:
	for x in range(-rx, rx + 1):
		for y in range(-ry, ry + 1):
			for z in range(-rz, rz + 1):
				tool.set_voxel(center + Vector3i(x, y, z), 0)

func _build_panel(tool) -> bool:
	player.ClearMainInventory()
	player.GiveItem("StoneBlock", 99)
	if not player.SelectItemById("StoneBlock"):
		return false
	for x in range(-4, 9):
		for y in range(-1, 2):
			var cell := base + Vector3i(x, 8 + y, 0)
			if not player.PlaceSelectedBlockAt(cell):
				return false
	for x in range(-4, 9):
		for y in range(-1, 2):
			var cell := base + Vector3i(x, 8 + y, 0)
			if not world.Walls.PlaceWallWithVariant(cell, BACK, "WoodWall", 0):
				return false
			net.NotifyWallPlaced(cell, BACK, "WoodWall")
	return true

func _place_decor(item_id: String, solid: Vector3i) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return player.PlaceSelectedDecorationOnWall(solid, BACK)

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
	host_solid = base + Vector3i(-3, 8, 0)
	client_solid = base + Vector3i(0, 8, 0)
	gem_solid = base + Vector3i(3, 8, 0)
	late_solid = base + Vector3i(6, 8, 0)
	bad_solid = base + Vector3i(13, 8, 0)

	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_DECOR_HOST_READY")
	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return

	player.set_physics_process(false)
	var tool = world.Terrain.get_voxel_tool()
	_clear_box(tool, base + Vector3i(2, 8, 0), 10, 4, 2)
	_clear_box(tool, bad_solid, 3, 3, 2)
	await create_timer(0.15).timeout
	if not _build_panel(tool):
		return fail("Host failed to build wall decoration panel.")
	await create_timer(0.3).timeout

	# 1. Host places Eye of Cthulhu trophy -> broadcast.
	if not _place_decor("EyeofCthulhuTrophy", host_solid):
		return fail("Host failed to place host trophy.")
	await process_frame
	var host_trophy = _decor(host_solid, BACK)
	if host_trophy == null or host_trophy.ItemId != "EyeofCthulhuTrophy" or host_trophy.IsNetworkProxy:
		return fail("Host trophy missing or invalid after placement.")

	# 2. Client places StrangeGrowth painting -> host validates and broadcasts variant.
	if not await _wait_until(func(): return int(net.WallDecorPlaceRequestsReceived) >= 1 and _decor(client_solid, BACK) != null, 120.0,
			"Host never validated client painting placement."):
		return
	var client_decor = _decor(client_solid, BACK)
	if client_decor.ItemId != "StrangeGrowth" or client_decor.IsNetworkProxy or client_decor.Variant < 0 or client_decor.Variant > 3:
		return fail("Host client painting state invalid: item=%s variant=%d proxy=%s" % [client_decor.ItemId, client_decor.Variant, str(client_decor.IsNetworkProxy)])

	# 3. Client invalid placement (no host wall) rejected, host has no node there.
	if not await _wait_until(func(): return int(net.WallDecorPlaceRejectionsSent) >= 1, 120.0,
			"Host never rejected invalid client wall decoration placement."):
		return
	if _decor(bad_solid, BACK) != null:
		return fail("Host retained rejected wall decoration.")

	# 4. Host places GemLockRuby -> broadcast; client inserts then ejects gem through host authority.
	if not _place_decor("GemLockRuby", gem_solid):
		return fail("Host failed to place GemLockRuby.")
	await process_frame
	var socket = _decor(gem_solid, BACK)
	if socket == null or socket.Kind != "GemLock" or socket.GemInserted:
		return fail("Host GemLock missing or unexpectedly inserted.")
	if not await _wait_until(func(): return int(net.GemLockToggleRequestsReceived) >= 1 and _decor(gem_solid, BACK) != null and _decor(gem_solid, BACK).GemInserted, 120.0,
			"Host never applied client GemLock insertion."):
		return
	if not await _wait_until(func(): return int(net.GemLockToggleRequestsReceived) >= 2 and _decor(gem_solid, BACK) != null and not _decor(gem_solid, BACK).GemInserted, 120.0,
			"Host never applied client GemLock ejection."):
		return
	if _drops_named("LargeRuby") < 1:
		return fail("Host GemLock ejection did not drop LargeRuby.")
	# Let the client observe the ejected state broadcast before the next host state change.
	await create_timer(0.6).timeout

	# 5. Host local GemLock insertion -> broadcast authoritative state.
	var state_packets_before := int(net.WallDecorStatePacketsSent)
	player.ClearMainInventory()
	player.GiveItem("LargeRuby", 1)
	if not player.TryToggleGemLockAt(gem_solid + BACK):
		return fail("Host failed local GemLock insertion.")
	if int(net.WallDecorStatePacketsSent) < state_packets_before + 1:
		return fail("Host did not broadcast GemLock state.")
	if not _decor(gem_solid, BACK).GemInserted:
		return fail("Host GemLock was not inserted locally.")

	# 6. Host directly detaches trophy with pickaxe path -> drop + broadcast removal.
	if not player.TryDetachWallDecoration(host_solid, BACK):
		return fail("Host failed to directly detach host trophy.")
	await process_frame
	if _decor(host_solid, BACK) != null:
		return fail("Host trophy remained after direct detach.")
	if _drops_named("EyeofCthulhuTrophy") < 1:
		return fail("Host direct detach did not drop trophy.")
	if int(net.WallDecorRemovePacketsSent) < 1:
		return fail("Host did not broadcast direct detach removal.")
	if not world.Walls.HasWall(host_solid, BACK):
		return fail("Host direct detach should leave backing wall intact.")

	# 7. Client directly detaches its painting -> host request removes/drops/broadcasts.
	if not await _wait_until(func(): return int(net.WallDecorRemoveRequestsReceived) >= 1 and _decor(client_solid, BACK) == null, 120.0,
			"Host never removed client-detached painting."):
		return
	if int(net.WallDecorRemovePacketsSent) < 2:
		return fail("Host did not broadcast client painting removal.")
	if _drops_named("StrangeGrowth") < 1:
		return fail("Host client painting removal did not drop StrangeGrowth.")
	if not world.Walls.HasWall(client_solid, BACK):
		return fail("Client direct detach should leave backing wall intact.")

	# 8. Client disconnects; host places late Mourning Wood trophy for rejoin snapshot.
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0, "Client did not disconnect."):
		return
	if not _place_decor("MourningWoodTrophy", late_solid):
		return fail("Host failed to place late MourningWoodTrophy.")
	await process_frame
	if _decor(late_solid, BACK) == null:
		return fail("Host late trophy missing.")
	var snapshots_before := int(net.WallDecorSnapshotPacketsSent)

	# 9. Client rejoins -> snapshot restores GemLock (inserted) + late trophy only.
	if not await _wait_until(func(): return net.ServerHelloCount >= 2 and net.RemotePlayerCount >= 1, 120.0,
			"Client did not rejoin host."):
		return
	if not await _wait_until(func(): return int(net.WallDecorSnapshotPacketsSent) >= snapshots_before + 1, 120.0,
			"Host did not send wall decoration snapshot on rejoin."):
		return
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0,
			"Client did not finish rejoin verification."):
		return

	print("MP_DECOR_HOST_OK")
	await create_timer(1.0).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_DECOR_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
