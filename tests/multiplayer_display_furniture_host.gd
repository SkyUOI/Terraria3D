extends SceneTree

# Host half of DISPLAY-FURNITURE-CONTENT-MP-SYNC:
# - host places single-slot ItemFrame + multi-slot Mannequin/HatRack
# - validates client display content place/clear requests
# - occupied KillTile content clear + support-loss furniture/content drop
# - late-join snapshot restores single/multi-slot content with PrefixId

const PORT := 17842

var world
var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false
var anchors := {}
var floor_y := 0
var z := 0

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

func _drop_count(item_id: String, prefix: int = -1) -> int:
	var count := 0
	for node in get_nodes_in_group("dropped_item"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if str(node.ItemId) != item_id:
			continue
		if prefix >= 0 and int(node.PrefixId) != prefix:
			continue
		count += int(node.Amount)
	return count

func _clear_drops() -> void:
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await process_frame
	await process_frame

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _put(furn, item_id: String, prefix: int) -> bool:
	player.ClearMainInventory()
	player.GiveItemWithPrefixForTest(item_id, 1, prefix)
	if not player.SelectItemById(item_id):
		return fail("Host could not select %s." % item_id)
	if not furn.TryInteractDisplay(player):
		return fail("Host display rejected %s." % item_id)
	return true

func _place(item_id: String, anchor: Vector3i):
	player.ClearMainInventory()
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
	player.set_physics_process(false)

	var base := Vector3i((player.global_position / 0.5).floor())
	floor_y = base.y + 12
	z = base.z
	anchors = {
		"frame_host": Vector3i(base.x + 4, floor_y, z),
		"frame_client": Vector3i(base.x + 10, floor_y, z),
		"frame_loss": Vector3i(base.x + 16, floor_y, z),
		"doll": Vector3i(base.x + 22, floor_y, z),
		"rack": Vector3i(base.x + 28, floor_y, z),
		"frame_snap": Vector3i(base.x + 36, floor_y, z),
	}
	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_DISPLAY_FURNITURE_HOST_READY")
	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return

	# Clear air and build a stone support row for all display anchors.
	var tool = world.Terrain.get_voxel_tool()
	for x in range(base.x + 1, base.x + 41):
		for y in range(floor_y - 1, floor_y + 7):
			for zz in range(z - 1, z + 2):
				tool.set_voxel(Vector3i(x, y, zz), 0)
	tool = null
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("StoneBlock", 24)
	if not player.SelectItemById("StoneBlock"):
		return fail("Host could not select StoneBlock.")
	for dx in [4, 5, 10, 11, 16, 17, 22, 23, 27, 28, 29, 36, 37]:
		if not player.PlaceSelectedBlockAt(Vector3i(base.x + dx, floor_y - 1, z)):
			return fail("Host failed display support at dx=%d." % dx)
	await create_timer(0.4).timeout

	var frame_host = _place("ItemFrame", anchors["frame_host"])
	var doll = _place("Mannequin", anchors["doll"])
	var rack = _place("HatRack", anchors["rack"])
	var frame_loss = _place("ItemFrame", anchors["frame_loss"])
	if frame_host == null or doll == null or rack == null or frame_loss == null:
		return
	await create_timer(0.4).timeout

	# 1. Host puts WoodenSword prefix5 into frame_host; client replaces with TerraBlade4.
	if not _put(frame_host, "WoodenSword", 5):
		return
	if not await _wait_until(func(): return net.DisplayContentStatePacketsSent >= 1, 120.0,
			"Host did not broadcast initial frame content."):
		return
	if not await _wait_until(func(): return net.DisplayContentPlaceRequestsReceived >= 1 \
			and str(frame_host.DisplayContentItemId) == "TerraBlade" \
			and int(frame_host.DisplayContentPrefixId) == 4 \
			and _drop_count("WoodenSword", 5) >= 1, 120.0,
			"Host did not validate client frame replacement / drop old prefix5."):
		return

	# 2. Client places its own ItemFrame; host puts Apple prefix0 in it.
	if not await _wait_until(func(): return net.FurniturePlaceRequestsReceived >= 1 \
			and _furn_at(anchors["frame_client"], "ItemFrame") != null, 120.0,
			"Host never validated client ItemFrame placement."):
		return
	var frame_client = _furn_at(anchors["frame_client"], "ItemFrame")
	if frame_client.IsNetworkProxy:
		return fail("Host authoritative frame_client must not be proxy.")
	var sent_before := int(net.DisplayContentStatePacketsSent)
	if not _put(frame_client, "Apple", 0):
		return
	if not await _wait_until(func(): return int(net.DisplayContentStatePacketsSent) >= sent_before + 1, 120.0,
			"Host did not broadcast frame_client Apple content."):
		return

	# 3. Client empty-hand retrieves Apple; then occupied KillTile clears frame_host content.
	if not await _wait_until(func(): return net.DisplayContentClearRequestsReceived >= 1 \
			and not bool(frame_client.HasDisplayContent) \
			and _drop_count("Apple", 0) >= 1, 120.0,
			"Host did not process client empty-hand frame retrieval."):
		return
	if not await _wait_until(func(): return net.DisplayContentClearRequestsReceived >= 2 \
			and not bool(frame_host.HasDisplayContent) \
			and _drop_count("TerraBlade", 4) >= 1 \
			and _furn_at(anchors["frame_host"], "ItemFrame") != null, 120.0,
			"Host did not process client occupied KillTile content clear."):
		return

	# 4. Multi-slot Mannequin: host equips head + misc; client adds accessory.
	if not _put(doll, "GoldHelmet", 5):
		return
	if not _put(doll, "WoodenSword", 4):
		return
	if not await _wait_until(func(): return net.DisplayContentPlaceRequestsReceived >= 2 \
			and str(doll.MultiSlotItemId(0)) == "GoldHelmet" \
			and int(doll.MultiSlotPrefixId(0)) == 5 \
			and str(doll.MultiSlotItemId(3)) == "Shackle" \
			and int(doll.MultiSlotPrefixId(3)) == 8 \
			and str(doll.MultiSlotItemId(18)) == "WoodenSword" \
			and int(doll.MultiSlotPrefixId(18)) == 4, 120.0,
			"Host did not validate client Mannequin accessory placement."):
		return

	# 4b. DisplayDoll pose sync: host cycles 0->1; client request cycles 1->2.
	if not doll.ChangeDisplayDollPose():
		return fail("Host failed to change DisplayDoll pose.")
	if int(doll.DisplayDollPose) != 1:
		return fail("Host DisplayDoll pose did not advance to 1.")
	if not await _wait_until(func(): return int(net.DisplayPoseRequestsReceived) >= 1 \
			and int(doll.DisplayDollPose) == 2, 120.0,
			"Host did not process client DisplayDoll pose request / cycle to 2."):
		return

	# 5. HatRack: host adds TopHat3; client adds GoldHelmet9.
	if not _put(rack, "TopHat", 3):
		return
	if not await _wait_until(func(): return net.DisplayContentPlaceRequestsReceived >= 3 \
			and str(rack.MultiSlotItemId(0)) == "TopHat" \
			and int(rack.MultiSlotPrefixId(0)) == 3 \
			and str(rack.MultiSlotItemId(1)) == "GoldHelmet" \
			and int(rack.MultiSlotPrefixId(1)) == 9, 120.0,
			"Host did not validate client HatRack placement."):
		return
	# Occupied HatRack is unbreakable on host.
	if player.HitVoxelWithTool(rack.VoxelPos, "Picksaw"):
		return fail("Occupied HatRack should be unbreakable on host.")
	if _furn_at(anchors["rack"], "HatRack") == null:
		return fail("Occupied HatRack disappeared after mining attempt.")

	# 6. Client retrieves all Mannequin content over network -> host drops with prefixes.
	if not await _wait_until(func(): return net.DisplayContentClearRequestsReceived >= 3 \
			and not bool(doll.HasMultiSlotDisplayContent) \
			and _drop_count("GoldHelmet", 5) >= 1 \
			and _drop_count("Shackle", 8) >= 1 \
			and _drop_count("WoodenSword", 4) >= 1, 120.0,
			"Host did not process client Mannequin retrieve-all drops."):
		return
	if not await _wait_until(func(): return net.DisplayContentRejectionsSent >= 1, 120.0,
			"Host did not reject invalid client display content request."):
		return

	# 7. Support loss on occupied frame_loss drops content7 + furniture and mirrors removal.
	if not _put(frame_loss, "WoodenSword", 7):
		return
	await create_timer(0.2).timeout
	await _clear_drops()
	var support_cell: Vector3i = anchors["frame_loss"] + Vector3i(0, -1, 0)
	if not player.HitVoxelWithTool(support_cell, "Picksaw"):
		return fail("Host failed to mine frame_loss support.")
	if not await _wait_until(func(): return _furn_at(anchors["frame_loss"], "ItemFrame") == null \
			and _drop_count("ItemFrame", 0) >= 1 \
			and _drop_count("WoodenSword", 7) >= 1, 120.0,
			"Host support-loss framing did not drop ItemFrame/content7."):
		return

	# 8. Place frame_snap + Starfury6 and wait client disconnect, then rejoin snapshot.
	var frame_snap = _place("ItemFrame", anchors["frame_snap"])
	if frame_snap == null:
		return
	if not _put(frame_snap, "Starfury", 6):
		return
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0, "Client did not disconnect."):
		return
	var snap_before := int(net.FurnitureSnapshotPacketsSent)
	if not await _wait_until(func(): return net.ServerHelloCount >= 2 and net.RemotePlayerCount >= 1, 120.0,
			"Client did not rejoin host."):
		return
	if not await _wait_until(func(): return int(net.FurnitureSnapshotPacketsSent) >= snap_before + 1, 120.0,
			"Host did not send rejoin furniture/display snapshot."):
		return
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0,
			"Client did not finish rejoin display verification."):
		return

	print("MP_DISPLAY_FURNITURE_HOST_OK place_req=%d clear_req=%d reject_sent=%d state_sent=%d snap_sent=%d" % [
		int(net.DisplayContentPlaceRequestsReceived), int(net.DisplayContentClearRequestsReceived),
		int(net.DisplayContentRejectionsSent), int(net.DisplayContentStatePacketsSent),
		int(net.FurnitureSnapshotPacketsSent)])
	await create_timer(1.2).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_DISPLAY_FURNITURE_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
