extends SceneTree

# Multiplayer host half of the ART-F25 storage chest sync regression:
# - host-placed chests and contents broadcast to a late-joining client
# - client full-chest Loot All + return with Legendary prefixes, host-authoritative
# - simultaneous open lock denial, partial chest shift transfer with prefix/stack counts
# - client remote chest placement validated/broadcast by host
# - client pickaxe reclaim of an empty chest -> host drop + mirrored removal
# - client disconnect closes open chest locks; host updates chests while offline;
#   rejoin snapshot restores exact chest contents without duplicates.

const PORT := 17821

var world
var player: CharacterBody3D
var ui: Control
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
	ui = world.get_node("MainGameUI")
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

func _chest_at(anchor: Vector3i):
	for node in get_nodes_in_group("storage_chests"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.VoxelPos == anchor:
			return node
	return null

func _drops_of(item_id: String) -> Array:
	var result := []
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			result.append(node)
	return result

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _place_host_chest(anchor: Vector3i):
	player.ClearMainInventory()
	player.GiveItem("IceChest", 1)
	if not player.SelectItemById("IceChest"):
		fail("Host could not select IceChest for placement.")
		return null
	if not player.PlaceSelectedBlockAt(anchor):
		fail("Host failed to place IceChest at %s." % str(anchor))
		return null
	return _chest_at(anchor)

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
		"full": base + Vector3i(4, 12, -2),
		"partial": base + Vector3i(8, 12, -2),
		"host_dyn": base + Vector3i(4, 12, 2),
		"client_dyn": base + Vector3i(8, 12, 2),
		"reclaim": base + Vector3i(4, 12, 6),
		"vanish": base + Vector3i(8, 12, 6),
	}

	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_STORAGE_HOST_READY")

	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return

	# Clear the chest volumes and place shared support floors so the client can
	# validate the same placement geometry on both ends.
	var tool = world.Terrain.get_voxel_tool()
	for key in anchors:
		var origin: Vector3i = anchors[key]
		for x in 2:
			for z in 2:
				for y in range(-1, 4):
					tool.set_voxel(origin + Vector3i(x, y, z), 0)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("StoneBlock", 4 * anchors.size())
	player.SelectItemById("StoneBlock")
	for key in anchors:
		var origin: Vector3i = anchors[key]
		for x in 2:
			for z in 2:
				if not player.PlaceSelectedBlockAt(origin + Vector3i(x, -1, z)):
					return fail("Host failed to place support at %s for %s." % [
						str(origin + Vector3i(x, -1, z)), str(key)])
	await create_timer(0.5).timeout

	var chest_full = _place_host_chest(anchors["full"])
	if chest_full == null:
		return
	chest_full.AddItem("CopperPickaxe", 40, 1)
	var chest_partial = _place_host_chest(anchors["partial"])
	if chest_partial == null:
		return
	chest_partial.AddItem("Wood", 300, 0)
	chest_partial.AddItem("CopperShortsword", 1, 1)
	chest_partial.AddItem("Torch", 77, 0)
	var chest_host_dyn = _place_host_chest(anchors["host_dyn"])
	if chest_host_dyn == null:
		return
	chest_host_dyn.AddItem("IronBar", 55, 0)
	var chest_reclaim = _place_host_chest(anchors["reclaim"])
	var chest_vanish = _place_host_chest(anchors["vanish"])
	player.ClearMainInventory()
	if chest_reclaim == null or chest_vanish == null:
		return
	player.set_physics_process(false)
	player.global_position = world.Terrain.to_global(Vector3(anchors["host_dyn"]) + Vector3(-1, -3, 0))
	await process_frame

	# 1. Client opens the full chest; host's simultaneous open must be denied.
	if not await _wait_until(func(): return chest_full.IsOpen, 120.0, "Client never opened full chest."):
		return
	ui.OpenChest(chest_full)
	if int(net.ChestLockDeniedCount) < 1 or str(net.LastChestLockDeniedHolder) != "Client":
		return fail("Simultaneous host open was not denied by holder Client (denied=%d holder=%s)." % [
			int(net.ChestLockDeniedCount), str(net.LastChestLockDeniedHolder)])
	if ui.PlayerInventoryOpen:
		return fail("Host opened a chest already held by Client.")

	# Client Loot All -> host mirror becomes empty; then client returns all 40 prefix-1 stacks.
	if not await _wait_until(func(): return chest_full.CountItem("CopperPickaxe") == 0, 120.0,
			"Client full-chest Loot All never reached host."):
		return
	if not await _wait_until(func(): return chest_full.CountItem("CopperPickaxe") == 40 and net.GetChestLockHolder(net.ChestKeyFor(chest_full)) == 0, 120.0,
			"Client never returned 40 pickaxes and released the full chest."):
		return
	if int(chest_full.FilledSlotCount()) != 40 or not chest_full.AllFilledSlotsMatch("CopperPickaxe", 1, 1):
		return fail("Host full chest content mismatch after transfer (slots=%d prefixMatch=%s)." % [
			int(chest_full.FilledSlotCount()), str(chest_full.AllFilledSlotsMatch("CopperPickaxe", 1, 1))])

	# 2. Partial chest shift transfer preserves other stacks and Legendary prefix.
	if not await _wait_until(func(): return chest_partial.CountItem("Wood") == 0 and net.GetChestLockHolder(net.ChestKeyFor(chest_partial)) == 0, 120.0,
			"Client did not shift Wood out and release the partial chest."):
		return
	if chest_partial.CountItem("Torch") != 77 or chest_partial.CountItem("CopperShortsword") != 1 or not chest_partial.HasItemWithPrefix("CopperShortsword", 1):
		return fail("Host partial chest content mismatch after shift transfer (Torch=%d Shortsword=%d)." % [
			chest_partial.CountItem("Torch"), chest_partial.CountItem("CopperShortsword")])

	# 3. Client-remote chest placement validated and broadcast by host.
	if not await _wait_until(func(): return net.ChestPlaceRequestsReceived >= 1 and _chest_at(anchors["client_dyn"]) != null, 120.0,
			"Host never received client chest placement."):
		return
	var client_chest = _chest_at(anchors["client_dyn"])
	if str(client_chest.ChestKey) != "IceChest":
		return fail("Host client-placed chest key mismatch: %s." % str(client_chest.ChestKey))
	client_chest.AddItem("SilverOre", 12, 0)

	# 4. Client pickaxe reclaim: host spawns the drop and removes the authoritative chest.
	if not await _wait_until(func(): return net.ChestRemoveRequestsReceived >= 1 and _chest_at(anchors["reclaim"]) == null, 120.0,
			"Host never removed the client-mined empty chest."):
		return
	if int(net.ChestRemovePacketsSent) < 1:
		return fail("Host did not broadcast ClientRemoveChest for reclaim.")
	if _drops_of("IceChest").size() != 1:
		return fail("Host expected exactly 1 reclaim IceChest drop, got %d." % _drops_of("IceChest").size())

	# 5. Client opens a chest then disconnects abruptly: host must close/release it.
	if not await _wait_until(func(): return chest_host_dyn.IsOpen, 120.0,
			"Client never opened the host dynamic chest before disconnect."):
		return
	if not await _wait_until(func(): return net.RemotePlayerCount == 0 and int(net.ChestDisconnectCloses) >= 1, 120.0,
			"Client disconnect did not close the open chest / release lock."):
		return
	if chest_host_dyn.IsOpen:
		return fail("Host dynamic chest remained open after client disconnected.")
	if int(net.ChestLockCount) != 0:
		return fail("Host chest lock count not zero after client disconnect: %d." % int(net.ChestLockCount))

	# Host can acquire the released chest and mutate contents while client is offline.
	ui.OpenChest(chest_host_dyn)
	if not ui.PlayerInventoryOpen or not chest_host_dyn.IsOpen:
		return fail("Host could not open the chest released by disconnected Client.")
	chest_host_dyn.AddItem("GoldBar", 7, 0)
	ui.SetPlayerInventoryOpen(false)
	await create_timer(0.25).timeout
	if chest_host_dyn.IsOpen:
		return fail("Host dynamic chest did not close.")

	# Remove an empty chest while the client is offline; rejoin snapshot must drop its stale mirror.
	if not player.HitVoxelWithTool(anchors["vanish"], "Picksaw"):
		return fail("Host failed to reclaim the empty vanish chest.")
	await process_frame
	if _chest_at(anchors["vanish"]) != null:
		return fail("Host vanish chest still exists after reclaim.")
	if _drops_of("IceChest").size() != 2:
		return fail("Host expected 2 IceChest drops (reclaim + vanish), got %d." % _drops_of("IceChest").size())

	# 6. Client rejoins; late-join snapshot must include all surviving chests/states.
	var snapshots_before := int(net.ChestSnapshotPacketsSent)
	if not await _wait_until(func(): return net.ServerHelloCount >= 2 and net.RemotePlayerCount >= 1, 120.0,
			"Client did not rejoin host."):
		return
	if not await _wait_until(func(): return int(net.ChestSnapshotPacketsSent) >= snapshots_before + 1, 120.0,
			"Host did not send chest snapshot on rejoin."):
		return
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0,
			"Client did not finish rejoin verification."):
		return

	print("MP_STORAGE_HOST_OK")
	await create_timer(1.5).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_STORAGE_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
