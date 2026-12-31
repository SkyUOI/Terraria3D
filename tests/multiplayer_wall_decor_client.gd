extends SceneTree

# Client half of WALL-DECOR-MP-SYNC.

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

func _decor(solid: Vector3i, normal: Vector3i):
	var origin := solid + normal
	for node in get_nodes_in_group("placed_moon_boss_trophy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world and node.VoxelPos == origin and node.WallNormal == normal:
			return node
	return null

func _decor_count() -> int:
	# World generation already seeds trophies/paintings elsewhere; count only the
	# decoration anchors owned by this two-process sync test.
	var count := 0
	for solid in [host_solid, client_solid, gem_solid, late_solid, bad_solid]:
		if _decor(solid, BACK) != null:
			count += 1
	return count

func _panel_ready() -> bool:
	for x in range(-4, 9):
		for y in [-1, 0, 1]:
			var cell := base + Vector3i(x, 8 + y, 0)
			if str(world.GetVoxelBlockId(cell)) != "Stone":
				return false
			if not world.Walls.HasWall(cell, BACK):
				return false
			if int(world.GetVoxelModel(cell + BACK)) != 0:
				return false
	return true

func _place_decor(item_id: String, solid: Vector3i) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return player.PlaceSelectedDecorationOnWall(solid, BACK)

func _build_fake_bad_wall() -> void:
	var tool = world.Terrain.get_voxel_tool()
	var stone := int(world.GetBlockModel("Stone"))
	for ax in [-1, 0, 1]:
		for ay in [-1, 0, 1]:
			var backing := bad_solid + Vector3i(ax, ay, 0)
			for dz in range(-2, 2):
				tool.set_voxel(backing + Vector3i(0, 0, dz), 0)
			tool.set_voxel(backing, stone)
			world.Walls.PlaceWallWithVariant(backing, BACK, "WoodWall", 0)
	await process_frame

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
	host_solid = base + Vector3i(-3, 8, 0)
	client_solid = base + Vector3i(0, 8, 0)
	gem_solid = base + Vector3i(3, 8, 0)
	late_solid = base + Vector3i(6, 8, 0)
	bad_solid = base + Vector3i(13, 8, 0)

	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return int(net.WallDecorSnapshotPacketsReceived) >= 1, 120.0,
			"Client did not receive initial wall decoration snapshot."):
		return
	if not await _wait_until(_panel_ready, 120.0, "Client never received host wall decoration panel."):
		return
	if not await _wait_until(func(): return _decor(host_solid, BACK) != null and _decor(host_solid, BACK).ItemId == "EyeofCthulhuTrophy" and _decor(host_solid, BACK).IsNetworkProxy, 120.0,
			"Client never received host trophy placement."):
		return

	# 1. Client places StrangeGrowth -> optimistic local, host validates and broadcasts variant.
	if not _place_decor("StrangeGrowth", client_solid):
		return fail("Client failed to place StrangeGrowth painting.")
	if _decor(client_solid, BACK) == null:
		return fail("Client optimistic painting missing.")
	if int(net.WallDecorPlaceRequestsSent) < 1:
		return fail("Client painting placement did not send request.")
	if not await _wait_until(func(): return _decor(client_solid, BACK) != null and _decor(client_solid, BACK).IsNetworkProxy and int(net.WallDecorStatePacketsReceived) >= 1, 120.0,
			"Client never received confirmation for painting placement."):
		return
	if _decor(client_solid, BACK).Variant < 0 or _decor(client_solid, BACK).Variant > 3:
		return fail("Confirmed StrangeGrowth variant out of range: %d" % _decor(client_solid, BACK).Variant)

	# 2. Client invalid placement (local-only wall/backing) rejected and refunded.
	_build_fake_bad_wall()
	if not _place_decor("EyeofCthulhuTrophy", bad_solid):
		return fail("Client failed to optimistically place invalid decoration.")
	if _decor(bad_solid, BACK) == null:
		return fail("Client invalid optimistic decoration missing before reject.")
	if int(net.WallDecorPlaceRequestsSent) < 2:
		return fail("Client invalid placement did not send request.")
	if not await _wait_until(func(): return int(net.WallDecorPlaceRejectionsReceived) >= 1 and _decor(bad_solid, BACK) == null, 120.0,
			"Host rejection did not remove/refund invalid client decoration."):
		return
	if int(player.CountInventoryItem("EyeofCthulhuTrophy")) != 1:
		return fail("Rejected wall decoration did not refund item (got %d)." % int(player.CountInventoryItem("EyeofCthulhuTrophy")))

	# 3. Host places GemLockRuby -> client mirror; client inserts then ejects gem via host authority.
	if not await _wait_until(func(): return _decor(gem_solid, BACK) != null and _decor(gem_solid, BACK).Kind == "GemLock" and _decor(gem_solid, BACK).IsNetworkProxy, 120.0,
			"Client never received GemLock placement."):
		return
	if _decor(gem_solid, BACK).GemInserted:
		return fail("GemLock should start without a gem.")
	player.ClearMainInventory()
	player.GiveItem("LargeRuby", 1)
	if not player.TryToggleGemLockAt(gem_solid + BACK):
		return fail("Client GemLock insertion request failed.")
	if int(net.GemLockToggleRequestsSent) < 1:
		return fail("Client GemLock insertion did not send request.")
	if int(player.CountInventoryItem("LargeRuby")) != 0:
		return fail("Client GemLock insertion did not consume LargeRuby.")
	if not await _wait_until(func(): return _decor(gem_solid, BACK) != null and _decor(gem_solid, BACK).GemInserted and _decor(gem_solid, BACK).IsNetworkProxy, 120.0,
			"Client never received GemLock insertion state."):
		return
	var states_before_eject := int(net.WallDecorStatePacketsReceived)
	if not player.TryToggleGemLockAt(gem_solid + BACK):
		return fail("Client GemLock ejection request failed.")
	if int(net.GemLockToggleRequestsSent) < 2:
		return fail("Client GemLock ejection did not send request.")
	if not await _wait_until(func(): return int(net.WallDecorStatePacketsReceived) >= states_before_eject + 1 and _decor(gem_solid, BACK) != null and not _decor(gem_solid, BACK).GemInserted, 120.0,
			"Client never received GemLock ejection state."):
		return

	# 4. Host local insertion -> client mirror inserted state.
	var states_before_host_insert := int(net.WallDecorStatePacketsReceived)
	if not await _wait_until(func(): return int(net.WallDecorStatePacketsReceived) >= states_before_host_insert + 1 and _decor(gem_solid, BACK) != null and _decor(gem_solid, BACK).GemInserted, 120.0,
			"Client never mirrored host local GemLock insertion."):
		return

	# 5. Host direct detach trophy -> client mirror removes it.
	if not await _wait_until(func(): return _decor(host_solid, BACK) == null and int(net.WallDecorRemovePacketsReceived) >= 1, 120.0,
			"Client never mirrored host trophy direct detach."):
		return
	if not world.Walls.HasWall(host_solid, BACK):
		return fail("Host direct detach removed the backing wall on client.")

	# 6. Client directly detaches its painting -> host confirms mirror removal.
	if not player.TryDetachWallDecoration(client_solid, BACK):
		return fail("Client failed to request painting direct detach.")
	if int(net.WallDecorRemoveRequestsSent) < 1:
		return fail("Client painting detach did not send request.")
	if not await _wait_until(func(): return _decor(client_solid, BACK) == null and int(net.WallDecorRemovePacketsReceived) >= 2, 120.0,
			"Client never mirrored painting removal."):
		return
	if not world.Walls.HasWall(client_solid, BACK):
		return fail("Client painting detach removed the backing wall.")
	if _decor_count() != 1 or _decor(gem_solid, BACK) == null or not _decor(gem_solid, BACK).GemInserted:
		return fail("Unexpected decor state before disconnect: count=%d" % _decor_count())

	# 7. Disconnect and rejoin -> snapshot restores inserted GemLock + late trophy only.
	await create_timer(0.25).timeout
	net.Disconnect()
	await create_timer(0.8).timeout
	var err2 = net.JoinServer("127.0.0.1", PORT)
	if err2 != OK:
		return fail("RejoinServer failed: %s" % str(err2))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client rejoin handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return int(net.WallDecorSnapshotPacketsReceived) >= 1, 120.0,
			"Client did not receive rejoin wall decoration snapshot."):
		return
	if not await _wait_until(func(): return _decor_count() == 2 and _decor(late_solid, BACK) != null and _decor(late_solid, BACK).ItemId == "MourningWoodTrophy" and _decor(late_solid, BACK).IsNetworkProxy and _decor(gem_solid, BACK) != null and _decor(gem_solid, BACK).GemInserted and _decor(gem_solid, BACK).IsNetworkProxy, 120.0,
			"Rejoin snapshot did not restore the inserted GemLock and late trophy."):
		return
	if _decor(host_solid, BACK) != null or _decor(client_solid, BACK) != null:
		return fail("Rejoin snapshot retained removed decorations.")

	print("MP_DECOR_CLIENT_OK")
	await create_timer(0.9).timeout
	if is_instance_valid(net):
		net.Disconnect()
	await create_timer(0.4).timeout
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_DECOR_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
