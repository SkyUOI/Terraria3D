extends SceneTree

# Multiplayer client half of MP-MINING-PAINT-SCRAPER-LONG-MOSS-DROP-SYNC.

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
	push_error("MP_LONGMOSS_CLIENT_FAIL: " + reason)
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

func _select(item_id: String, count: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, count)
	player.SelectHotbarSlot(0)

func _cell_style(cell: Vector3i) -> int:
	var model := int(world.GetVoxelModel(cell))
	if model <= 0 or not bool(world.MossSystem.IsLongMossModelForTest(model)):
		return -1
	return int(world.MossSystem.LongMossStyleForModelForTest(model))

func _proxy_drop_count(item_id: String) -> int:
	var count := 0
	for node in get_nodes_in_group("network_drop_proxy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			count += 1
	return count

func _initial_ready() -> bool:
	return _cell_style(anchors["green"]) == 0 and \
		_cell_style(anchors["rainbow"]) == 10 and \
		_cell_style(anchors["bad"]) == 3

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
	var terrain = world.Terrain
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	anchors = {
		"green": base + Vector3i(4, 8, 0),
		"rainbow": base + Vector3i(8, 8, 0),
		"bad": base + Vector3i(12, 8, 0),
	}

	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return
	if not await _wait_until(_initial_ready, 120.0,
			"Client never received host's three LongMoss anchor cells."):
		return

	# 1. Forged ownership: Picksaw is selected, request claims PaintScraper -> host rejects.
	_select("Picksaw")
	if player.TryScrapeLongMossAt(anchors["bad"]):
		return fail("Client Picksaw scraped LongMoss locally.")
	if _cell_style(anchors["bad"]) != 3:
		return fail("Client Picksaw altered LongMoss cell.")
	if not net.NotifyLocalPaintScraperLongMossScrape(anchors["bad"], 3, "PaintScraper"):
		return fail("Client could not send forged ownership request.")
	if not await _wait_until(func(): return int(net.LongMossScrapeRejectionsReceived) >= 1, 120.0,
			"Host did not reject forged Paint Scraper ownership request."):
		return
	if _cell_style(anchors["bad"]) != 3:
		return fail("Forged request rejection did not restore LongMoss cell.")

	# 2. Mismatched style: selected PaintScraper but request claims style 0 for style-3 tile.
	_select("PaintScraper")
	if not net.NotifyLocalPaintScraperLongMossScrape(anchors["bad"], 0, "PaintScraper"):
		return fail("Client could not send mismatched-style request.")
	if not await _wait_until(func(): return int(net.LongMossScrapeRejectionsReceived) >= 2, 120.0,
			"Host did not reject mismatched LongMoss style request."):
		return
	if _cell_style(anchors["bad"]) != 3:
		return fail("Mismatched-style rejection did not restore LongMoss cell.")

	# 3. Valid client scrapes: client roll override 1 would suppress a local roll, proving the
	# host owns the vanilla 1/9 roll and replicates the resulting moss drop to the client.
	player.PaintScraperLongMossRollOverrideForTest = 1
	if not player.TryScrapeLongMossAt(anchors["green"]):
		return fail("Client Paint Scraper failed to scrape GreenMoss LongMoss.")
	if not await _wait_until(func(): return world.GetVoxelModel(anchors["green"]) == 0 and \
			_proxy_drop_count("GreenMoss") >= 1, 120.0,
			"Host did not apply GreenMoss scrape / replicate GreenMoss drop proxy."):
		return
	player.PaintScraperLongMossRollOverrideForTest = -1
	if not player.TryScrapeLongMossAt(anchors["rainbow"]):
		return fail("Client Paint Scraper failed to scrape RainbowMoss LongMoss.")
	if not await _wait_until(func(): return world.GetVoxelModel(anchors["rainbow"]) == 0 and \
			_proxy_drop_count("RainbowMoss") >= 1, 120.0,
			"Host did not apply RainbowMoss scrape / replicate RainbowMoss drop proxy."):
		return
	if not player.TryScrapeLongMossAt(anchors["bad"]):
		return fail("Client Paint Scraper failed to scrape BlueMoss LongMoss after rejections.")
	if not await _wait_until(func(): return world.GetVoxelModel(anchors["bad"]) == 0 and \
			_proxy_drop_count("BlueMoss") >= 1, 120.0,
			"Host did not apply BlueMoss scrape / replicate BlueMoss drop proxy."):
		return
	if int(net.LongMossScrapeRequestsSent) < 5 or int(net.LongMossScrapeRejectionsReceived) < 2:
		return fail("Client LongMoss scrape counters mismatch (sent=%d rej=%d)." % [
			int(net.LongMossScrapeRequestsSent), int(net.LongMossScrapeRejectionsReceived)])
	print("MP_LONGMOSS_CLIENT_OK sent=%d rej=%d drops=%d/%d/%d" % [
		int(net.LongMossScrapeRequestsSent), int(net.LongMossScrapeRejectionsReceived),
		_proxy_drop_count("GreenMoss"), _proxy_drop_count("RainbowMoss"), _proxy_drop_count("BlueMoss")])
	await create_timer(0.3).timeout
	if is_instance_valid(net):
		net.Disconnect()
	await create_timer(0.4).timeout
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)
