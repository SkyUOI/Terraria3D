extends SceneTree

# Multiplayer host half of the ART-F24 fishing crate sync regression:
# - host-authoritative opening of a client-held WoodenCrate (all-min deterministic roll)
# - client-requested GoldenCrate placement validated by the host and broadcast back
# - host-placed stacked IronCrates broadcast to the client, then client-removed chain
#   drops exactly one host-authoritative drop per crate with no loss or duplication.

const PORT := 17797

var world
var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false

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

func _physics_process(_delta):
	if finished or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finished = true
			call_deferred("run_host")
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for player to settle.")
	return false

func _anchors() -> Dictionary:
	var base := Vector3i((player.global_position / 0.5).floor())
	return {
		"client_crate": base + Vector3i(4, 12, 0),
		"chain_crate": base + Vector3i(8, 12, 0),
	}

func _zero_rolls(count: int = 256) -> Array:
	var rolls: Array = []
	for _i in range(count):
		rolls.append(0)
	return rolls

func _crate_nodes() -> Array:
	var result: Array = []
	for node in get_nodes_in_group("fishing_crates"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			result.append(node)
	return result

func _crate_in(cell: Vector3i):
	for node in _crate_nodes():
		var off: Vector3i = cell - node.VoxelPos
		if off.x >= 0 and off.x < 2 and off.y >= 0 and off.y < 2 and off.z >= 0 and off.z < 2:
			return node
	return null

func _drops_of(item_id: String) -> Array:
	var result: Array = []
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			result.append(node)
	return result

func run_host():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000

	var anchors := _anchors()
	player.ClearMainInventory()
	player.SetCrateRollQueueForTest(_zero_rolls())

	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_CRATE_HOST_READY")

	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.RemotePlayerCount < 1:
		await create_timer(0.05).timeout
	if net.RemotePlayerCount < 1:
		return fail("Client never joined host.")

	# Shared support floor for both crate footprints. Clear the volume and place
	# four stone support columns per anchor (synced via VoxelTerrainMultiplayerSynchronizer).
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for key in ["client_crate", "chain_crate"]:
		var origin: Vector3i = anchors[key]
		for x in 2:
			for z in 2:
				for y in range(-1, 4):
					tool.set_voxel(origin + Vector3i(x, y, z), 0)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("StoneBlock", 16)
	player.SelectItemById("StoneBlock")
	for key in ["client_crate", "chain_crate"]:
		var origin: Vector3i = anchors[key]
		for x in 2:
			for z in 2:
				if not player.PlaceSelectedBlockAt(origin + Vector3i(x, -1, z)):
					return fail("Host failed to place support stone at %s for %s." % [
						str(origin + Vector3i(x, -1, z)), key])

	# Client-requested GoldenCrate placement must be validated and spawned by host.
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and int(net.CratePlaceRequestsReceived) < 1:
		await create_timer(0.05).timeout
	if int(net.CratePlaceRequestsReceived) < 1:
		return fail("Host never received ServerRequestCratePlace from client.")
	await process_frame
	await process_frame
	var client_crate = _crate_in(anchors["client_crate"])
	if client_crate == null:
		return fail("Host did not spawn the client's GoldenCrate at %s." % str(anchors["client_crate"]))
	if str(client_crate.FurnitureId) != "GoldenCrate":
		return fail("Host client-placed crate id mismatch: %s." % str(client_crate.FurnitureId))
	if int(net.CrateSpawnPacketsSent) < 1:
		return fail("Host did not broadcast ClientSpawnCrate for client placement.")

	# Host places two stacked IronCrates; both placements must broadcast to client.
	player.ClearMainInventory()
	player.GiveItem("IronCrate", 2)
	player.SelectItemById("IronCrate")
	if not player.PlaceSelectedBlockAt(anchors["chain_crate"]):
		return fail("Host failed to place bottom IronCrate at %s." % str(anchors["chain_crate"]))
	if not player.PlaceSelectedBlockAt(anchors["chain_crate"] + Vector3i.UP * 2):
		return fail("Host failed to place stacked IronCrate at %s." % str(anchors["chain_crate"] + Vector3i.UP * 2))
	if _crate_in(anchors["chain_crate"]) == null or _crate_in(anchors["chain_crate"] + Vector3i.UP * 2) == null:
		return fail("Host stacked IronCrates are missing after placement.")
	if int(net.CrateSpawnPacketsSent) < 3:
		return fail("Host did not broadcast all three crate placements (sent=%d)." % int(net.CrateSpawnPacketsSent))
	if _drops_of("IronCrate").size() != 0:
		return fail("Host spawned IronCrate drops before chain removal.")

	# Client removes the bottom crate; host must destroy both and spawn one drop each.
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and (int(net.CrateRemoveRequestsReceived) < 1 or int(net.CrateRemovePacketsSent) < 2):
		await create_timer(0.05).timeout
	if int(net.CrateRemoveRequestsReceived) < 1:
		return fail("Host never received ServerRequestCrateRemove from client.")
	await process_frame
	await process_frame
	if _crate_in(anchors["chain_crate"]) != null or _crate_in(anchors["chain_crate"] + Vector3i.UP * 2) != null:
		return fail("Host still has stacked IronCrates after chain removal.")
	if int(net.CrateRemovePacketsSent) != 2:
		return fail("Host should broadcast exactly 2 chain removal packets, got %d." % int(net.CrateRemovePacketsSent))
	var iron_drops := _drops_of("IronCrate")
	if iron_drops.size() != 2:
		return fail("Host chain removal must drop exactly 2 IronCrates, got %d." % iron_drops.size())
	if int(iron_drops[0].Amount) != 1 or int(iron_drops[1].Amount) != 1:
		return fail("Host IronCrate drop stack amounts wrong (expected 1 each).")
	if _crate_in(anchors["client_crate"]) == null:
		return fail("Host GoldenCrate was removed unexpectedly by chain cleanup.")

	# Host must have rolled the client's WoodenCrate loot authoritatively.
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and (int(net.CrateOpenRequestsReceived) < 1 or int(net.CrateLootRollsOnHost) < 1):
		await create_timer(0.05).timeout
	if int(net.CrateOpenRequestsReceived) < 1 or int(net.CrateLootRollsOnHost) < 1:
		return fail("Host did not roll client crate loot (requests=%d rolls=%d)." % [
			int(net.CrateOpenRequestsReceived), int(net.CrateLootRollsOnHost)])

	print("MP_CRATE_HOST_OK")
	await create_timer(1.8).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_CRATE_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
