extends SceneTree

# Multiplayer client half of MP-MINING-HIT-SYNC (vanilla NetMessage 125 / GetOtherPlayersPickTile):
# - requests host validation for own pick/axe/wall hits
# - renders host/peer progressive cracks + dust via remote hit RPCs
# - final voxel/wall edits remain host-authoritative; protected tile bypass rejected
# - late join clears transient hit/crack state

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
		finished = true
		fail("Timed out waiting for client player to settle.")
	return false

func fail(reason: String) -> bool:
	push_error("MP_MINING_CLIENT_FAIL: " + reason)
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

func _proxy_drop_count(item_id: String) -> int:
	var count := 0
	for node in get_nodes_in_group("network_drop_proxy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			count += 1
	return count

func _select_tool(item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		fail("Client could not select " + item_id)

func _initial_ready() -> bool:
	var stone := int(world.GetBlockModel("Stone"))
	var lihzahrd := int(world.GetBlockModel("LihzahrdBrick"))
	for key in ["block_remote", "block_break", "block_host", "wall_host", "wall_client", "late",
			"fall_host", "fall_client"]:
		if world.GetVoxelModel(anchors[key]) != stone:
			return false
	var dirt := int(world.GetBlockModel("Dirt"))
	var sand := int(world.GetBlockModel("Sand"))
	for key in ["fall_host", "fall_client"]:
		if world.GetVoxelModel(anchors[key] + Vector3i.UP) != dirt or \
				world.GetVoxelModel(anchors[key] + Vector3i.UP * 2) != sand:
			return false
	if world.GetVoxelModel(anchors["protected"]) != lihzahrd:
		return false
	return world.Walls.GetWallId(anchors["wall_host"], Vector3i.BACK) == "DirtWall" and \
		world.Walls.GetWallId(anchors["wall_client"], Vector3i.BACK) == "DirtWall"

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
	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return
	if not await _wait_until(_initial_ready, 120.0, "Client never received host mining test anchors/walls."):
		return

	# Unauthorized wall removal request without accumulated hits must be rejected by host.
	if not net.RequestWallRemove(anchors["wall_client"], Vector3i.BACK):
		return fail("Client failed to send unauthorized wall removal request.")
	if not await _wait_until(func(): return int(net.WallRemoveRejectionsReceived) >= 1 and \
			world.Walls.HasWall(anchors["wall_client"], Vector3i.BACK), 120.0,
			"Host did not reject unauthorized wall removal request."):
		return

	# Invalid host-validation probes: malformed/duplicate inventory payloads, forged/unheld
	# tool and out-of-range hit must be rejected by host before the legitimate chain.
	_select_tool("CopperPickaxe")
	net.rpc_id(1, "ServerSubmitMiningInventoryState", "0|0:CopperPickaxe:1,0:Picksaw:1")
	net.rpc_id(1, "ServerSubmitMiningInventoryState", "10|0:CopperPickaxe:1")
	net.rpc_id(1, "ServerSubmitMiningInventoryState", "0|0:CopperPickaxe:2")
	net.ForceMiningToolStateSyncForTest()
	net.rpc_id(1, "ServerSubmitMiningBlockHit", anchors["block_remote"], 0, "Picksaw")
	net.rpc_id(1, "ServerSubmitMiningBlockHit", anchors["far"], 0, "CopperPickaxe")
	await create_timer(0.15).timeout

	# 1. Client first hit on block_remote -> ServerSubmitMiningBlockHit; host observes it.
	if player.HitVoxelWithTool(anchors["block_remote"], "CopperPickaxe"):
		return fail("Client CopperPickaxe broke block_remote on hit 1.")
	if int(world.MiningSystem.GetBlockDamage(anchors["block_remote"])) != 35:
		return fail("Client local block_remote damage expected 35, got %d." % int(world.MiningSystem.GetBlockDamage(anchors["block_remote"])))
	if not bool(world.MiningSystem.HasCrackOverlay(anchors["block_remote"])):
		return fail("Client local block_remote crack overlay missing after hit 1.")
	if int(net.MiningBlockHitRequestsSent) < 1:
		return fail("Client did not send first block hit request.")

	# 2. Observe host's two block hits: remote crack stages + dust.
	var dust_baseline: int = int(get_nodes_in_group("mining_dust").size())
	var dust_peak: int = dust_baseline
	var saw_host_hit := false
	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		var dust_now: int = int(get_nodes_in_group("mining_dust").size())
		if dust_now > dust_peak:
			dust_peak = dust_now
		var dmg: int = int(world.MiningSystem.GetBlockDamage(anchors["block_host"]))
		if dmg >= 70 and int(world.MiningSystem.GetCrackStage(anchors["block_host"])) >= 1 and \
				int(net.MiningBlockHitPacketsReceived) >= 2 and int(net.MiningBlockHitVisualsApplied) >= 2 and \
				int(net.LastRemoteMiningBlockDamage) >= 35:
			saw_host_hit = true
			break
		await create_timer(0.02).timeout
	if not saw_host_hit:
		return fail("Client never rendered host's progressive block cracks (dmg=%d packets=%d applied=%d)." % [
			int(world.MiningSystem.GetBlockDamage(anchors["block_host"])),
			int(net.MiningBlockHitPacketsReceived), int(net.MiningBlockHitVisualsApplied)])
	if dust_peak <= dust_baseline:
		return fail("Client never spawned remote mining dust for host hits.")
	if net.LastRemoteMiningBlockCell != anchors["block_host"]:
		return fail("Client LastRemoteMiningBlockCell mismatch: %s." % str(net.LastRemoteMiningBlockCell))

	# Second client hit on block_remote (host waits >= 70 before breaking block_host).
	if player.HitVoxelWithTool(anchors["block_remote"], "CopperPickaxe"):
		return fail("Client CopperPickaxe broke block_remote on hit 2.")
	if int(world.MiningSystem.GetBlockDamage(anchors["block_remote"])) != 70:
		return fail("Client local block_remote damage expected 70, got %d." % int(world.MiningSystem.GetBlockDamage(anchors["block_remote"])))

	# Host third hit breaks block_host; client must clear transient crack/state on break.
	if not await _wait_until(func(): return world.GetVoxelModel(anchors["block_host"]) == 0 and \
			int(world.MiningSystem.GetBlockDamage(anchors["block_host"])) == 0 and \
			not bool(world.MiningSystem.HasCrackOverlay(anchors["block_host"])) and \
			int(net.MiningHitClearPacketsReceived) >= 1, 120.0,
			"Client did not clear host block_host crack state on authoritative break."):
		return

	# Third client hit breaks block_remote (authoritative host removal).
	if not player.HitVoxelWithTool(anchors["block_remote"], "CopperPickaxe"):
		return fail("Client third CopperPickaxe hit should break block_remote.")
	if world.GetVoxelModel(anchors["block_remote"]) != 0 or \
			int(world.MiningSystem.GetBlockDamage(anchors["block_remote"])) != 0:
		return fail("Client block_remote local state remained after break.")

	# 3. Wall hits: observe host wall_host cracks, then hammer wall_client locally.
	if not await _wait_until(func(): return int(world.MiningSystem.GetWallDamage(anchors["wall_host"], Vector3i.BACK)) >= 74 and \
			bool(world.MiningSystem.HasWallCrackOverlay(anchors["wall_host"], Vector3i.BACK)) and \
			int(net.MiningWallHitPacketsReceived) >= 2, 120.0,
			"Client never rendered host's progressive wall cracks."):
		return
	_select_tool("WoodenHammer")
	var removed := false
	for _i in range(4):
		if player.RemoveWallWithHammer(anchors["wall_client"], Vector3i.BACK):
			removed = true
			break
	if not removed:
		return fail("Client failed to accumulate 100 wall damage/request removal on wall_client.")
	if int(net.MiningWallHitRequestsSent) < 3:
		return fail("Client did not send wall hit requests (got %d)." % int(net.MiningWallHitRequestsSent))
	if not await _wait_until(func(): return not world.Walls.HasWall(anchors["wall_host"], Vector3i.BACK) and \
			not world.Walls.HasWall(anchors["wall_client"], Vector3i.BACK) and \
			int(world.MiningSystem.GetWallDamage(anchors["wall_host"], Vector3i.BACK)) == 0 and \
			int(world.MiningSystem.GetWallDamage(anchors["wall_client"], Vector3i.BACK)) == 0 and \
			int(net.WallRemovePacketsReceived) >= 2, 120.0,
			"Client did not mirror host-authoritative wall removals/state clears."):
		return
	if not await _wait_until(func(): return _proxy_drop_count("DirtWall") >= 2, 120.0,
			"Client did not receive host-synced DirtWall wall drops."):
		return

	# 3b. Host-triggered falling sand mirrors to client; client mining support triggers
	# host-authoritative fall and mirrors the landed sand block back.
	if not await _wait_until(func(): return world.GetVoxelBlockId(anchors["fall_host"] + Vector3i.UP) == "Sand" and \
			world.GetVoxelBlockId(anchors["fall_host"] + Vector3i.UP * 2) == "Air", 120.0,
			"Client did not mirror host-triggered falling sand landing."):
		return
	_select_tool("Picksaw")
	if not player.HitVoxelWithTool(anchors["fall_client"] + Vector3i.UP, "Picksaw"):
		return fail("Client failed to mine fall_client Dirt support.")
	if not await _wait_until(func(): return world.GetVoxelBlockId(anchors["fall_client"] + Vector3i.UP) == "Sand" and \
			world.GetVoxelBlockId(anchors["fall_client"] + Vector3i.UP * 2) == "Air", 120.0,
			"Client did not mirror host-authoritative falling sand after client support removal."):
		return

	# 4. Protected LihzahrdBrick: local pick gate; malicious direct edit rejected; Picksaw works.
	var lihzahrd_model := int(world.GetBlockModel("LihzahrdBrick"))
	_select_tool("CopperPickaxe")
	if player.HitVoxelWithTool(anchors["protected"], "CopperPickaxe"):
		return fail("Client CopperPickaxe should not break protected LihzahrdBrick.")
	if world.GetVoxelModel(anchors["protected"]) != lihzahrd_model:
		return fail("Client CopperPickaxe altered protected LihzahrdBrick.")
	if int(world.MiningSystem.GetBlockDamage(anchors["protected"])) != 0:
		return fail("Client CopperPickaxe created damage state on protected LihzahrdBrick.")
	var tool = world.Terrain.get_voxel_tool()
	tool.set_voxel(anchors["protected"], 0)
	net.NotifyLocalVoxelEdit(anchors["protected"], 0)
	if not await _wait_until(func(): return int(net.VoxelEditRejectionsReceived) >= 1 and \
			world.GetVoxelModel(anchors["protected"]) == lihzahrd_model, 120.0,
			"Client malicious protected block removal was not rejected/restored by host."):
		return
	_select_tool("Picksaw")
	var hits_before := int(net.MiningBlockHitRequestsSent)
	if player.HitVoxelWithTool(anchors["protected"], "Picksaw"):
		return fail("Client first Picksaw hit should not break LihzahrdBrick.")
	if int(world.MiningSystem.GetBlockDamage(anchors["protected"])) != 52:
		return fail("Client Picksaw hit on LihzahrdBrick expected 52 damage, got %d." % int(world.MiningSystem.GetBlockDamage(anchors["protected"])))
	if not player.HitVoxelWithTool(anchors["protected"], "Picksaw"):
		return fail("Client second Picksaw hit should break LihzahrdBrick.")
	if world.GetVoxelModel(anchors["protected"]) != 0 or \
			int(world.MiningSystem.GetBlockDamage(anchors["protected"])) != 0:
		return fail("Client LihzahrdBrick local state remained after legitimate Picksaw break.")
	if int(net.MiningBlockHitRequestsSent) < hits_before + 2:
		return fail("Client Picksaw hits did not send block hit requests.")
	# Give host time to process/validate protected break before late-join disconnect.
	await create_timer(0.4).timeout

	# 5. Late-join: partial remote crack state from host's late block must clear on rejoin.
	if not await _wait_until(func(): return int(world.MiningSystem.GetBlockDamage(anchors["late"])) >= 35 and \
			bool(world.MiningSystem.HasCrackOverlay(anchors["late"])), 120.0,
			"Client never received host's partial hit on late block."):
		return
	net.Disconnect()
	await create_timer(0.9).timeout
	var err2 = net.JoinServer("127.0.0.1", PORT)
	if err2 != OK:
		return fail("RejoinServer failed: %s" % str(err2))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client rejoin handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return int(net.MiningHitClearPacketsReceived) >= 1 and \
			int(world.MiningSystem.GetBlockDamage(anchors["late"])) == 0 and \
			not bool(world.MiningSystem.HasCrackOverlay(anchors["late"])), 120.0,
			"Late-join transient mining hit state was not cleared."):
		return
	print("MP_MINING_CLIENT_OK block_req=%d block_pkt=%d wall_req=%d wall_pkt=%d clear=%d reject=%d tool_state=%d" % [
		int(net.MiningBlockHitRequestsSent), int(net.MiningBlockHitPacketsReceived),
		int(net.MiningWallHitRequestsSent), int(net.MiningWallHitPacketsReceived),
		int(net.MiningHitClearPacketsReceived), int(net.VoxelEditRejectionsReceived),
		int(net.MiningToolStatePacketsSent)])
	net.Disconnect()
	current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)
