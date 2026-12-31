extends SceneTree

# Client half of DISPLAY-FURNITURE-CONTENT-MP-SYNC.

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
	if world.GetVoxelBlockId(Vector3i(base_x() + 4, floor_y - 1, z)) != "Stone":
		return false
	for x in [4, 5, 10, 11, 16, 17, 22, 23, 27, 28, 29, 36, 37]:
		if world.GetVoxelModel(Vector3i(base_x() + x, floor_y - 1, z)) == 0:
			return false
	return true

func base_x() -> int:
	return int((player.global_position / 0.5).floor().x)

func _select(item_id: String, prefix: int = 0) -> void:
	player.ClearMainInventory()
	player.GiveItemWithPrefixForTest(item_id, 1, prefix)
	if not player.SelectItemById(item_id):
		fail("Client could not select %s." % item_id)

func _place_item(item_id: String, anchor: Vector3i):
	player.ClearMainInventory()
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
	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return
	if not await _wait_until(_supports_ready, 120.0, "Client never received display furniture supports."):
		return
	if not await _wait_until(func(): return _furn_at(anchors["frame_host"], "ItemFrame") != null \
			and _furn_at(anchors["doll"], "Mannequin") != null \
			and _furn_at(anchors["rack"], "HatRack") != null \
			and _furn_at(anchors["frame_loss"], "ItemFrame") != null, 120.0,
			"Client never received host display furniture proxies."):
		return
	var frame_host = _furn_at(anchors["frame_host"], "ItemFrame")
	var frame_loss = _furn_at(anchors["frame_loss"], "ItemFrame")
	var doll = _furn_at(anchors["doll"], "Mannequin")
	var rack = _furn_at(anchors["rack"], "HatRack")
	for node in [frame_host, frame_loss, doll, rack]:
		if not bool(node.IsNetworkProxy):
			return fail("Host-placed display furniture must be network proxies on client.")

	# 1. Client sees host WoodenSword5, replaces with TerraBlade4 via request.
	if not await _wait_until(func(): return str(frame_host.DisplayContentItemId) == "WoodenSword" \
			and int(frame_host.DisplayContentPrefixId) == 5 \
			and frame_host.get_node_or_null("DisplayContentVisual") != null, 120.0,
			"Client never received initial frame content WoodenSword5."):
		return
	_select("TerraBlade", 4)
	if not frame_host.TryInteractDisplay(player):
		return fail("Client display proxy rejected TerraBlade interaction.")
	if int(player.CountInventoryItem("TerraBlade")) != 0:
		return fail("Client display place request did not consume held item.")
	if not await _wait_until(func(): return str(frame_host.DisplayContentItemId) == "TerraBlade" \
			and int(frame_host.DisplayContentPrefixId) == 4 \
			and int(net.FindDropByItem("WoodenSword")) > 0, 120.0,
			"Client did not receive TerraBlade4 content / WoodenSword drop proxy."):
		return

	# 2. Client places its own ItemFrame; host puts Apple; client retrieves with empty hand.
	var frame_client = _place_item("ItemFrame", anchors["frame_client"])
	if frame_client == null:
		return
	if not await _wait_until(func(): return net.FurniturePlaceRequestsSent >= 1 \
			and bool(frame_client.IsNetworkProxy) \
			and str(frame_client.DisplayContentItemId) == "Apple", 120.0,
			"Client ItemFrame proxy never received host Apple content."):
		return
	player.ClearMainInventory()
	if not frame_client.TryInteractDisplay(player):
		return fail("Client empty-hand retrieval request failed.")
	if not await _wait_until(func(): return not bool(frame_client.HasDisplayContent) \
			and frame_client.get_node_or_null("DisplayContentVisual") == null \
			and int(net.FindDropByItem("Apple")) > 0, 120.0,
			"Client never saw Apple cleared/drop proxy after retrieval."):
		return

	# 3. Occupied KillTile from client clears content via host, frame stays.
	if not await _wait_until(func(): return str(frame_host.DisplayContentItemId) == "TerraBlade", 120.0,
			"frame_host TerraBlade missing before occupied KillTile."):
		return
	if player.HitVoxelWithTool(anchors["frame_host"], "Picksaw"):
		return fail("Occupied display KillTile should return false on client.")
	if not await _wait_until(func(): return not bool(frame_host.HasDisplayContent) \
			and _furn_at(anchors["frame_host"], "ItemFrame") != null \
			and int(net.FindDropByItem("TerraBlade")) > 0, 120.0,
			"Client occupied KillTile did not request host content drop."):
		return

	# 4. Mannequin: host equips GoldHelmet5 + WoodenSword4; client adds Shackle8.
	if not await _wait_until(func(): return str(doll.MultiSlotItemId(0)) == "GoldHelmet" \
			and int(doll.MultiSlotPrefixId(0)) == 5 \
			and str(doll.MultiSlotItemId(18)) == "WoodenSword" \
			and int(doll.MultiSlotPrefixId(18)) == 4 \
			and doll.get_node_or_null("MultiSlotContentVisual") != null, 120.0,
			"Client never received Mannequin host content."):
		return
	_select("Shackle", 8)
	if not doll.TryInteractDisplay(player):
		return fail("Client Mannequin proxy rejected Shackle placement.")
	if int(player.CountInventoryItem("Shackle")) != 0:
		return fail("Client Mannequin placement did not consume Shackle.")
	if not await _wait_until(func(): return str(doll.MultiSlotItemId(3)) == "Shackle" \
			and int(doll.MultiSlotPrefixId(3)) == 8, 120.0,
			"Client did not receive Mannequin Shackle8 content update."):
		return

	# 4b. DisplayDoll pose sync: wait host pose 1, then request pose 2 via host.
	if not await _wait_until(func(): return int(doll.DisplayDollPose) == 1 \
			and doll.get_node_or_null("MultiSlotContentVisual") != null, 120.0,
			"Client never received host DisplayDoll pose 1."):
		return
	if not doll.ChangeDisplayDollPose():
		return fail("Client DisplayDoll pose request failed.")
	if not await _wait_until(func(): return int(net.DisplayPoseRequestsSent) >= 1 \
			and int(doll.DisplayDollPose) == 2, 120.0,
			"Client never received host-confirmed DisplayDoll pose 2."):
		return
	var pose_overlay = doll.get_node_or_null("MultiSlotContentVisual")
	if pose_overlay == null or pose_overlay.position.y <= 0.02:
		return fail("Client DisplayDoll pose 2 did not update preview.")

	# 5. HatRack: host TopHat3; client adds GoldHelmet9; occupied rack unbreakable.
	if not await _wait_until(func(): return str(rack.MultiSlotItemId(0)) == "TopHat" \
			and int(rack.MultiSlotPrefixId(0)) == 3, 120.0,
			"Client never received HatRack TopHat3."):
		return
	_select("GoldHelmet", 9)
	if not rack.TryInteractDisplay(player):
		return fail("Client HatRack proxy rejected GoldHelmet placement.")
	if not await _wait_until(func(): return str(rack.MultiSlotItemId(1)) == "GoldHelmet" \
			and int(rack.MultiSlotPrefixId(1)) == 9 \
			and rack.get_node_or_null("MultiSlotContentVisual") != null, 120.0,
			"Client did not receive HatRack GoldHelmet9 content update."):
		return
	player.ClearMainInventory()
	if player.HitVoxelWithTool(anchors["rack"], "Picksaw"):
		return fail("Occupied HatRack should be unbreakable on client.")
	if _furn_at(anchors["rack"], "HatRack") == null:
		return fail("Occupied HatRack vanished on client.")

	# 6. Client empty-hand retrieves all Mannequin content via host clear request.
	var clear_sent_before := int(net.DisplayContentClearRequestsSent)
	if not doll.TryInteractDisplay(player):
		return fail("Client Mannequin empty-hand retrieval request failed.")
	if not await _wait_until(func(): return int(net.DisplayContentClearRequestsSent) >= clear_sent_before + 1 \
			and not bool(doll.HasMultiSlotDisplayContent) \
			and doll.get_node_or_null("MultiSlotContentVisual") == null \
			and int(net.FindDropByItem("Shackle")) > 0 \
			and int(net.FindDropByItem("GoldHelmet")) > 0, 120.0,
			"Client never saw Mannequin content cleared / item drops."):
		return

	# 7. Invalid direct content request is rejected by host; frame_host stays empty.
	net.rpc_id(1, "ServerRequestDisplayContentPlace", anchors["frame_host"], "ItemFrame", -1, "UnregisteredFakeItem", 0)
	if not await _wait_until(func(): return net.DisplayContentRejectionsReceived >= 1, 120.0,
			"Host did not reject invalid display content request."):
		return
	if bool(frame_host.HasDisplayContent):
		return fail("Rejected display content request mutated frame_host.")

	# 8. Support loss: host drops frame_loss content7+furniture and removes it; then rejoin.
	if not await _wait_until(func(): return _furn_at(anchors["frame_loss"], "ItemFrame") == null \
			and int(net.FindDropByItem("ItemFrame")) > 0, 120.0,
			"Client never saw frame_loss support-loss removal/drop proxy."):
		return

	net.Disconnect()
	await create_timer(0.7).timeout
	err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("RejoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client rejoin handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return int(net.FurnitureSnapshotPacketsReceived) >= 1, 120.0,
			"Client did not receive rejoin furniture/display snapshot."):
		return
	if not await _wait_until(_rejoin_ready, 120.0, "Rejoin display content snapshot did not converge."):
		return

	print("MP_DISPLAY_FURNITURE_CLIENT_OK place_sent=%d clear_sent=%d reject_recv=%d state_recv=%d snap_recv=%d" % [
		int(net.DisplayContentPlaceRequestsSent), int(net.DisplayContentClearRequestsSent),
		int(net.DisplayContentRejectionsReceived), int(net.DisplayContentStatePacketsReceived),
		int(net.FurnitureSnapshotPacketsReceived)])
	await create_timer(0.6).timeout
	if is_instance_valid(net):
		net.Disconnect()
	await create_timer(0.4).timeout
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func _rejoin_ready() -> bool:
	var frame_snap = _furn_at(anchors["frame_snap"], "ItemFrame")
	var frame_client = _furn_at(anchors["frame_client"], "ItemFrame")
	var doll = _furn_at(anchors["doll"], "Mannequin")
	var rack = _furn_at(anchors["rack"], "HatRack")
	if frame_snap == null or frame_client == null or doll == null or rack == null:
		return false
	if _furn_at(anchors["frame_loss"], "ItemFrame") != null:
		return false
	if not bool(frame_snap.IsNetworkProxy) or not bool(doll.IsNetworkProxy) or not bool(rack.IsNetworkProxy):
		return false
	if str(frame_snap.DisplayContentItemId) != "Starfury" or int(frame_snap.DisplayContentPrefixId) != 6:
		return false
	if frame_snap.get_node_or_null("DisplayContentVisual") == null:
		return false
	if bool(frame_client.HasDisplayContent):
		return false
	if bool(doll.HasMultiSlotDisplayContent):
		return false
	if str(rack.MultiSlotItemId(0)) != "TopHat" or int(rack.MultiSlotPrefixId(0)) != 3:
		return false
	if str(rack.MultiSlotItemId(1)) != "GoldHelmet" or int(rack.MultiSlotPrefixId(1)) != 9:
		return false
	if rack.get_node_or_null("MultiSlotContentVisual") == null:
		return false
	return true

func fail(reason: String) -> bool:
	push_error("MP_DISPLAY_FURNITURE_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
