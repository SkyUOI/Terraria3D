extends SceneTree

# Multiplayer host half of MP-MINING-HIT-SYNC (vanilla NetMessage 125 / GetOtherPlayersPickTile):
# - validates client block hit requests (pick/axe) and relays damage to clients
# - relays host block/wall strike hits to the client for remote cracks/dust
# - host-authoritative final voxel/wall edits; rejects protected tile removal without hits
# - clears transient hit state on late-join snapshot

const PORT := 17861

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
		finished = true
		fail("Timed out waiting for host player to settle.")
	return false

func fail(reason: String) -> bool:
	push_error("MP_MINING_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _clear_box(tool, center: Vector3i) -> void:
	for x in range(-1, 2):
		for y in range(-1, 2):
			for z in range(-1, 2):
				tool.set_voxel(center + Vector3i(x, y, z), 0)

func _setup_anchors() -> void:
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	# Client-submitted hits must be inside the vanilla host reach box (5/3 + body/bonus);
	# host-local direct API hits may stay isolated far above the surface.
	anchors = {
		"block_remote": base + Vector3i(2, 1, 2),
		"block_break": base + Vector3i(8, 12, 0),
		"block_host": base + Vector3i(12, 12, 0),
		"wall_host": base + Vector3i(16, 12, 0),
		"wall_client": base + Vector3i(-2, 1, 2),
		"protected": base + Vector3i(-2, 1, -2),
		"late": base + Vector3i(28, 12, 0),
		"fall_host": base + Vector3i(32, 12, 0),
		"fall_client": base + Vector3i(2, 1, -2),
		"far": base + Vector3i(70, 12, 0),
	}
	var tool = world.Terrain.get_voxel_tool()
	for key in anchors:
		_clear_box(tool, anchors[key])
	var stone := int(world.GetBlockModel("Stone"))
	for key in ["block_remote", "block_break", "block_host", "wall_host", "wall_client", "late",
			"fall_host", "fall_client", "far"]:
		tool.set_voxel(anchors[key], stone)
	tool.set_voxel(anchors["protected"], int(world.GetBlockModel("LihzahrdBrick")))
	var dirt := int(world.GetBlockModel("Dirt"))
	var sand := int(world.GetBlockModel("Sand"))
	for key in ["fall_host", "fall_client"]:
		tool.set_voxel(anchors[key] + Vector3i.UP, dirt)
		tool.set_voxel(anchors[key] + Vector3i.UP * 2, sand)
	world.Walls.PlaceWallWithVariant(anchors["wall_host"], Vector3i.BACK, "DirtWall", 0)
	net.NotifyWallPlaced(anchors["wall_host"], Vector3i.BACK, "DirtWall")
	world.Walls.PlaceWallWithVariant(anchors["wall_client"], Vector3i.BACK, "DirtWall", 0)
	net.NotifyWallPlaced(anchors["wall_client"], Vector3i.BACK, "DirtWall")

func _drop_count(item_id: String) -> int:
	var count := 0
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			count += 1
	return count

func _select_tool(item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		fail("Host could not select " + item_id)

func run_host():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000

	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_MINING_HOST_READY")
	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return
	await create_timer(0.25).timeout
	_setup_anchors()
	await create_timer(0.4).timeout

	# 1. Client first hit on block_remote (also proves client loaded anchors).
	if not await _wait_until(func(): return int(world.MiningSystem.GetBlockDamage(anchors["block_remote"])) >= 35, 120.0,
			"Host never observed client's partial block hit."):
		return
	if int(net.MiningBlockHitRequestsReceived) < 1 or int(net.MiningBlockHitVisualsApplied) < 1:
		return fail("Host missing client block hit request/visual counters.")
	if int(net.MiningToolStatePacketsReceived) < 1:
		return fail("Host never received client mining inventory snapshot.")
	if int(net.MiningToolStateRejectionsSent) < 3:
		return fail("Host did not reject malformed/duplicate/overstacked mining inventory snapshots (got %d)." % int(net.MiningToolStateRejectionsSent))
	if int(net.MiningOwnershipRejectionsSent) < 1:
		return fail("Host did not reject forged/unheld mining tool ownership request.")
	if int(net.MiningDistanceRejectionsSent) < 1:
		return fail("Host did not reject out-of-range mining hit request.")
	if world.GetVoxelBlockId(anchors["far"]) != "Stone" or \
			int(world.MiningSystem.GetBlockDamage(anchors["far"])) != 0:
		return fail("Rejected out-of-range mining hit modified far block.")
	if not bool(world.MiningSystem.HasCrackOverlay(anchors["block_remote"])):
		return fail("Host did not render remote client's block crack overlay.")

	# 2. Host strikes block_host twice: client must see remote cracks/dust.
	if player.HitVoxelWithTool(anchors["block_host"], "CopperPickaxe"):
		return fail("Host CopperPickaxe unexpectedly broke block_host on hit 1.")
	await create_timer(0.7).timeout
	if player.HitVoxelWithTool(anchors["block_host"], "CopperPickaxe"):
		return fail("Host CopperPickaxe unexpectedly broke block_host on hit 2.")
	if int(world.MiningSystem.GetBlockDamage(anchors["block_host"])) != 70:
		return fail("Host local block_host damage expected 70, got %d." % int(world.MiningSystem.GetBlockDamage(anchors["block_host"])))
	if int(net.MiningBlockHitPacketsSent) < 2:
		return fail("Host did not broadcast its block hits to the client.")

	# Client waits for block_host >= 70 then performs second hit on block_remote.
	if not await _wait_until(func(): return int(world.MiningSystem.GetBlockDamage(anchors["block_remote"])) >= 70, 120.0,
			"Host never observed client's second block hit."):
		return

	# Host third hit breaks block_host and broadcasts final edit/clear.
	if not player.HitVoxelWithTool(anchors["block_host"], "CopperPickaxe"):
		return fail("Host third CopperPickaxe hit should break block_host.")
	if world.GetVoxelModel(anchors["block_host"]) != 0:
		return fail("Host block_host remained after break.")
	# Wait client third block_remote hit and host-authoritative removal.
	if not await _wait_until(func(): return world.GetVoxelModel(anchors["block_remote"]) == 0 and \
			int(world.MiningSystem.GetBlockDamage(anchors["block_remote"])) == 0, 120.0,
			"Host never received client's final block_remote break edit."):
		return
	if int(net.MiningBlockHitRequestsReceived) < 3:
		return fail("Host did not receive all three client block hits (got %d)." % int(net.MiningBlockHitRequestsReceived))

	# 3. Wall hit sync + host-authoritative removal validation.
	_select_tool("WoodenHammer")
	if player.RemoveWallWithHammer(anchors["wall_host"], Vector3i.BACK):
		return fail("Host WoodenHammer broke wall_host on hit 1.")
	if player.RemoveWallWithHammer(anchors["wall_host"], Vector3i.BACK):
		return fail("Host WoodenHammer broke wall_host on hit 2.")
	if int(world.MiningSystem.GetWallDamage(anchors["wall_host"], Vector3i.BACK)) != 74:
		return fail("Host wall_host damage expected 74, got %d." % int(world.MiningSystem.GetWallDamage(anchors["wall_host"], Vector3i.BACK)))
	if not await _wait_until(func(): return int(net.MiningWallHitRequestsReceived) >= 1 and \
			int(net.MiningWallHitVisualsApplied) >= 1 and net.LastRemoteMiningWallCell == anchors["wall_client"], 120.0,
			"Host never observed client wall hammer hit."):
		return
	if int(net.MiningWallHitRequestsReceived) < 1 or int(net.MiningWallHitVisualsApplied) < 1:
		return fail("Host missing remote wall hit tracking.")
	if not player.RemoveWallWithHammer(anchors["wall_host"], Vector3i.BACK):
		return fail("Host third WoodenHammer hit should remove wall_host.")
	if world.Walls.HasWall(anchors["wall_host"], Vector3i.BACK):
		return fail("Host wall_host remained after hammer removal.")
	if not await _wait_until(func(): return not world.Walls.HasWall(anchors["wall_client"], Vector3i.BACK) and \
			int(net.WallRemoveRequestsReceived) >= 2, 120.0,
			"Host never removed client-hammered wall_client."):
		return
	if int(net.WallRemoveRejectionsSent) < 1:
		return fail("Host did not reject unauthorized wall removal request.")
	if int(net.WallRemovePacketsSent) < 2:
		return fail("Host did not broadcast host/client wall removals.")
	if not await _wait_until(func(): return _drop_count("DirtWall") >= 2, 120.0,
			"Host did not spawn DirtWall drops for both broken walls."):
		return

	# 3b. Falling sand: host-triggered fall lands via deterministic tick advance; then
	# client-triggered support removal runs host-authoritative physics and syncs back.
	if not player.HitVoxelWithTool(anchors["fall_host"] + Vector3i.UP, "Picksaw"):
		return fail("Host failed to mine fall_host Dirt support.")
	if not await _wait_until(func(): return player.ActiveFallingBlockCountForTest() >= 1, 120.0,
			"Host did not start falling sand above removed support."):
		return
	player.AdvanceFallingBlocksForTest(300)
	if world.GetVoxelBlockId(anchors["fall_host"] + Vector3i.UP) != "Sand" or \
			world.GetVoxelBlockId(anchors["fall_host"] + Vector3i.UP * 2) != "Air":
		return fail("Host-triggered falling sand did not settle at expected cell.")
	if not await _wait_until(func(): return world.GetVoxelBlockId(anchors["fall_client"] + Vector3i.UP) == "Sand" \
			and world.GetVoxelBlockId(anchors["fall_client"] + Vector3i.UP * 2) == "Air" \
			and int(player.ActiveFallingBlockCountForTest()) == 0, 120.0,
			"Host did not process client-triggered falling sand via physics ticks."):
		return

	# 4. Protected block: reject unauthorized removal, accept legitimate 210-power mining.
	if not await _wait_until(func(): return int(net.VoxelEditRejectionsSent) >= 1, 120.0,
			"Host did not reject unauthorized protected block removal."):
		return
	if world.GetVoxelModel(anchors["protected"]) != int(world.GetBlockModel("LihzahrdBrick")):
		return fail("Host protected LihzahrdBrick was removed by unauthorized edit.")
	# Host partially hits the late-join test block.
	if player.HitVoxelWithTool(anchors["late"], "CopperPickaxe"):
		return fail("Host CopperPickaxe unexpectedly broke late block on hit 1.")
	if not await _wait_until(func(): return world.GetVoxelModel(anchors["protected"]) == 0 and \
			int(world.MiningSystem.GetBlockDamage(anchors["protected"])) == 0, 120.0,
			"Host never accepted client's legitimate Picksaw break of protected LihzahrdBrick."):
		return
	if int(net.MiningBlockHitRequestsReceived) < 7:
		return fail("Host expected >=7 block hit requests after protected mining (got %d)." % int(net.MiningBlockHitRequestsReceived))

	# 5. Client disconnects/rejoins: late-join clear RPC must fire, then client finishes and leaves.
	if not await _wait_until(func(): return int(net.ServerHelloCount) >= 2 and int(net.RemotePlayerCount) == 0, 120.0,
			"Client did not rejoin and disconnect after late-join mining clear."):
		return
	if int(net.MiningWallHitPacketsSent) < 1:
		return fail("Host did not broadcast wall hit packets.")
	print("MP_MINING_HOST_OK block_req=%d block_pkt=%d wall_req=%d wall_pkt=%d clear=%d reject=%d tool_state=%d tool_state_rej=%d own_rej=%d dist_rej=%d" % [
		int(net.MiningBlockHitRequestsReceived), int(net.MiningBlockHitPacketsSent),
		int(net.MiningWallHitRequestsReceived), int(net.MiningWallHitPacketsSent),
		int(net.MiningHitClearPacketsSent), int(net.VoxelEditRejectionsSent),
		int(net.MiningToolStatePacketsReceived), int(net.MiningToolStateRejectionsSent),
		int(net.MiningOwnershipRejectionsSent), int(net.MiningDistanceRejectionsSent)])
	net.Disconnect()
	current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)
