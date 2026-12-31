extends SceneTree

# Multiplayer host half of MP-MINING-PAINT-SCRAPER-LONG-MOSS-DROP-SYNC:
# - host seeds three LongMoss cells with support blocks and replicates them
# - host validates client Paint Scraper ownership + reach + tile/style
# - rejects forged-tool and mismatched-style requests, restoring client state
# - applies valid client requests, rolls host-authoritative Next(9), spawns moss drops

const PORT := 17873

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
	push_error("MP_LONGMOSS_HOST_FAIL: " + reason)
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

func _drop_count(item_id: String) -> int:
	var count := 0
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			count += 1
	return count

func _cell_style(cell: Vector3i) -> int:
	var model := int(world.GetVoxelModel(cell))
	if model <= 0 or not bool(world.MossSystem.IsLongMossModelForTest(model)):
		return -1
	return int(world.MossSystem.LongMossStyleForModelForTest(model))

func _setup_anchors(terrain) -> void:
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	anchors = {
		"green": base + Vector3i(4, 8, 0),
		"rainbow": base + Vector3i(8, 8, 0),
		"bad": base + Vector3i(12, 8, 0),
	}
	var tool = terrain.get_voxel_tool()
	for key in anchors:
		_clear_box(tool, anchors[key])
	world.SetVoxelForTest(anchors["green"] + Vector3i.DOWN, "GreenMoss")
	world.MossSystem.SetLongMossVariantForTest(anchors["green"], 0, 0, 1)
	world.SetVoxelForTest(anchors["rainbow"] + Vector3i.DOWN, "RainbowMossBrick")
	world.MossSystem.SetLongMossVariantForTest(anchors["rainbow"], 10, 0, 2)
	world.SetVoxelForTest(anchors["bad"] + Vector3i.DOWN, "BlueMoss")
	world.MossSystem.SetLongMossVariantForTest(anchors["bad"], 3, 0, 0)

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
	print("MP_LONGMOSS_HOST_READY")
	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return
	player.set_physics_process(false)
	var terrain = world.Terrain
	# Host roll 0 guarantees the valid client scrapes drop one style-mapped moss item.
	player.PaintScraperLongMossRollOverrideForTest = 0
	_setup_anchors(terrain)
	await create_timer(0.5).timeout

	# 1. Client forged ownership request (Picksaw selected, claims PaintScraper) rejected.
	if not await _wait_until(func(): return int(net.LongMossScrapeOwnershipRejectionsSent) >= 1, 120.0,
			"Host never rejected forged Paint Scraper ownership request."):
		return
	if int(net.LongMossScrapeRequestsReceived) < 1 or int(net.LongMossScrapeRejectionsSent) < 1:
		return fail("Host counters missing forged-ownership rejection.")
	if _cell_style(anchors["bad"]) != 3 or _drop_count("BlueMoss") != 0:
		return fail("Forged Paint Scraper request removed/mutated bad LongMoss cell.")

	# 2. Client wrong-style request rejected and cell restored.
	if not await _wait_until(func(): return int(net.LongMossScrapeRejectionsSent) >= 2, 120.0,
			"Host never rejected mismatched LongMoss style request."):
		return
	if _cell_style(anchors["bad"]) != 3 or _drop_count("BlueMoss") != 0:
		return fail("Mismatched-style request removed/mutated bad LongMoss cell.")

	# 3. Valid client scrapes apply on host and spawn authoritative drops.
	if not await _wait_until(func(): return int(net.LongMossScrapeHostAppliedCount) >= 1, 120.0,
			"Host never applied client GreenMoss LongMoss scrape."):
		return
	if world.GetVoxelModel(anchors["green"]) != 0 or _drop_count("GreenMoss") < 1:
		return fail("Host did not authoritatively remove/drop GreenMoss LongMoss scrape.")
	if not await _wait_until(func(): return int(net.LongMossScrapeHostAppliedCount) >= 3, 120.0,
			"Host never applied all three valid client LongMoss scrapes."):
		return
	if world.GetVoxelModel(anchors["rainbow"]) != 0 or world.GetVoxelModel(anchors["bad"]) != 0:
		return fail("Host did not authoritatively remove Rainbow/Blue LongMoss scrapes.")
	if _drop_count("RainbowMoss") < 1 or _drop_count("BlueMoss") < 1:
		return fail("Host missing style-mapped Rainbow/Blue Moss drops (rainbow=%d blue=%d)." % [
			_drop_count("RainbowMoss"), _drop_count("BlueMoss")])
	if int(net.LongMossScrapeRequestsReceived) < 5:
		return fail("Host expected 5 LongMoss scrape requests, got %d." % int(net.LongMossScrapeRequestsReceived))
	print("MP_LONGMOSS_HOST_OK req=%d rej=%d own=%d applied=%d" % [
		int(net.LongMossScrapeRequestsReceived), int(net.LongMossScrapeRejectionsSent),
		int(net.LongMossScrapeOwnershipRejectionsSent), int(net.LongMossScrapeHostAppliedCount)])
	await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0,
		"Client never disconnected after LongMoss scrape verification.")
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)
