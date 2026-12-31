extends SceneTree

# Multiplayer client half of the ART-F24 fishing crate sync regression.

const PORT := 17797

var world
var player: CharacterBody3D
var net
var ui: Control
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
	ui = world.get_node("MainGameUI")

func _physics_process(_delta):
	if finished or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finished = true
			call_deferred("run_client")
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for player to settle.")
	return false

func _anchors() -> Dictionary:
	var base := Vector3i((player.global_position / 0.5).floor())
	return {
		"client_crate": base + Vector3i(4, 12, 0),
		"chain_crate": base + Vector3i(8, 12, 0),
	}

func _right_click(slot_name: String) -> void:
	var event := InputEventMouseButton.new()
	event.pressed = true
	event.button_index = MOUSE_BUTTON_RIGHT
	var slot = ui.find_child(slot_name, true, false)
	if slot == null:
		return fail("Missing inventory slot " + slot_name)
	slot.gui_input.emit(event)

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

func run_client():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000

	if current_scene.VoxelSync == null or str(current_scene.VoxelSync.get_class()) != "VoxelTerrainMultiplayerSynchronizer":
		return fail("VoxelTerrainMultiplayerSynchronizer missing on client world.")
	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))

	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and not (net.IsHandshakeComplete and net.WorldInfoSynced):
		await create_timer(0.05).timeout
	if not net.IsHandshakeComplete or not net.WorldInfoSynced:
		return fail("Client handshake/world info did not complete.")

	var anchors := _anchors()

	# Wait for host support stones and cleared crate volume to sync down.
	deadline = Time.get_ticks_msec() + 60000
	var supports_ok := false
	while Time.get_ticks_msec() < deadline:
		supports_ok = true
		for key in ["client_crate", "chain_crate"]:
			var origin: Vector3i = anchors[key]
			for x in 2:
				for z in 2:
					if world.GetVoxelModel(origin + Vector3i(x, -1, z)) == 0:
						supports_ok = false
					for y in range(0, 4):
						if world.GetVoxelModel(origin + Vector3i(x, y, z)) != 0:
							supports_ok = false
		if supports_ok:
			break
		await create_timer(0.05).timeout
	if not supports_ok:
		return fail("Client never received host support floor / cleared crate volume at anchors %s." % str(anchors))

	# 1. Client opens WoodenCrate through the backpack UI: no local consume/roll,
	# host rolls vanilla all-min loot and replies with the authoritative payload.
	player.ClearMainInventory()
	player.SetCoinPurseCopper(0)
	player.GiveItem("WoodenCrate", 1)
	await process_frame
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	_right_click("InvSlot_0")
	if int(net.CrateOpenRequestsSent) < 1:
		return fail("Client right-click did not send ServerRequestCrateOpen.")
	if int(player.CountInventoryItem("WoodenCrate")) != 1:
		return fail("Client consumed the crate locally before the host response.")
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and int(net.CrateLootReceived) < 1:
		await create_timer(0.05).timeout
	if int(net.CrateLootReceived) < 1:
		return fail("Client never received ClientReceiveCrateLoot from host.")
	await process_frame
	if int(player.CountInventoryItem("WoodenCrate")) != 0:
		return fail("Client crate was not consumed after host loot reply.")
	var expected_counts := {
		"SailfishBoots": 1, "Aglet": 1, "CopperOre": 4,
		"ObsidianSkinPotion": 1, "LesserHealingPotion": 5, "JourneymanBait": 1,
	}
	for item_id in expected_counts:
		var got: int = int(player.CountInventoryItem(item_id))
		if got != int(expected_counts[item_id]):
			return fail("Host-authoritative loot mismatch for %s: got %d expected %d." % [
				item_id, got, int(expected_counts[item_id])])
	if int(player.TotalCopperCoins) != 10000:
		return fail("Host-authoritative GoldCoin loot missing: copper=%d expected 10000." % int(player.TotalCopperCoins))
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 2. Client places a GoldenCrate; host validates and spawns it, broadcast returns.
	player.ClearMainInventory()
	player.GiveItem("GoldenCrate", 1)
	if not player.SelectItemById("GoldenCrate"):
		return fail("Client failed to select GoldenCrate.")
	if not player.PlaceSelectedBlockAt(anchors["client_crate"]):
		return fail("Client failed to place GoldenCrate at %s." % str(anchors["client_crate"]))
	if int(player.CountInventoryItem("GoldenCrate")) != 0:
		return fail("Client GoldenCrate was not consumed from inventory on placement.")
	if int(net.CratePlaceRequestsSent) < 1:
		return fail("Client placement did not send ServerRequestCratePlace.")
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and int(net.CrateSpawnPacketsReceived) < 1:
		await create_timer(0.05).timeout
	if int(net.CrateSpawnPacketsReceived) < 1:
		return fail("Client never received host ClientSpawnCrate broadcast.")
	await process_frame
	var golden = _crate_in(anchors["client_crate"])
	if golden == null or str(golden.FurnitureId) != "GoldenCrate":
		return fail("Client GoldenCrate mirror wrong after host confirmation (crate=%s)." % str(golden))

	# 3. Host places stacked IronCrates; client mirrors both then removes the bottom
	# crate. Host must chain-remove both and spawn exactly one tracked drop each.
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and (
			_crate_in(anchors["chain_crate"]) == null or
			_crate_in(anchors["chain_crate"] + Vector3i.UP * 2) == null or
			int(net.CrateSpawnPacketsReceived) < 3):
		await create_timer(0.05).timeout
	var bottom = _crate_in(anchors["chain_crate"])
	var top = _crate_in(anchors["chain_crate"] + Vector3i.UP * 2)
	if bottom == null or top == null:
		return fail("Client did not mirror both host-placed stacked IronCrates (bottom=%s top=%s)." % [
			str(bottom), str(top)])
	if str(bottom.FurnitureId) != "IronCrate" or str(top.FurnitureId) != "IronCrate":
		return fail("Client stacked crate furniture ids wrong (%s, %s)." % [
			str(bottom.FurnitureId), str(top.FurnitureId)])
	if not player.HitVoxelWithTool(anchors["chain_crate"], "Picksaw"):
		return fail("Client failed to remove bottom stacked IronCrate.")
	if int(net.CrateRemoveRequestsSent) < 1:
		return fail("Client crate removal did not send ServerRequestCrateRemove.")
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and int(net.CrateRemovePacketsReceived) < 2:
		await create_timer(0.05).timeout
	if int(net.CrateRemovePacketsReceived) < 2:
		return fail("Client never received both chain ClientRemoveCrate broadcasts (got %d)." % int(net.CrateRemovePacketsReceived))
	await process_frame
	await process_frame
	if _crate_in(anchors["chain_crate"]) != null or _crate_in(anchors["chain_crate"] + Vector3i.UP * 2) != null:
		return fail("Client still has stacked IronCrate mirrors after host chain removal.")
	if _crate_in(anchors["client_crate"]) == null:
		return fail("Client GoldenCrate mirror was removed with the chain.")

	# Host-authoritative drops arrive as network proxies (no client-side local drops).
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and (
			net.FindDropByItem("IronCrate") == 0 or int(net.DropProxyCount) < 2):
		await create_timer(0.05).timeout
	if net.FindDropByItem("IronCrate") == 0:
		return fail("Client never received IronCrate drop proxy for chain removal.")
	if int(net.DropProxyCount) < 2:
		return fail("Client expected 2 IronCrate drop proxies, got %d." % int(net.DropProxyCount))
	if _crate_nodes().size() != 1:
		return fail("Client should have exactly 1 remaining crate mirror, got %d." % _crate_nodes().size())

	print("MP_CRATE_CLIENT_OK")
	await create_timer(1.8).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_CRATE_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
