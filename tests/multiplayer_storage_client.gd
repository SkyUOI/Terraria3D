extends SceneTree

# Multiplayer client half of the ART-F25 storage chest sync regression.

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

func _chest_at(anchor: Vector3i):
	for node in get_nodes_in_group("storage_chests"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.VoxelPos == anchor:
			return node
	return null

func _storage_chest_count() -> int:
	var count := 0
	for node in get_nodes_in_group("storage_chests"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			count += 1
	return count

func _shift_click(slot_name: String) -> void:
	var event := InputEventMouseButton.new()
	event.pressed = true
	event.button_index = MOUSE_BUTTON_LEFT
	event.shift_pressed = true
	var slot = ui.find_child(slot_name, true, false)
	if slot == null:
		fail("Missing UI slot " + slot_name)
		return
	slot.gui_input.emit(event)

func _press_chest_action(index: int) -> void:
	var panel = ui.find_child("VanillaChestLayer", true, false)
	if panel == null:
		fail("Missing VanillaChestLayer.")
		return
	var actions = panel.get_child(panel.get_child_count() - 1)
	var button = actions.get_child(index)
	button.pressed.emit()

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _initial_stage_ready() -> bool:
	for key in ["full", "partial", "host_dyn", "reclaim", "vanish", "client_dyn"]:
		var anchor: Vector3i = anchors[key]
		if _chest_at(anchor) == null and key != "client_dyn":
			return false
		for x in 2:
			for z in 2:
				if world.GetVoxelModel(anchor + Vector3i(x, -1, z)) == 0:
					return false
	var full = _chest_at(anchors["full"])
	var partial = _chest_at(anchors["partial"])
	var hdyn = _chest_at(anchors["host_dyn"])
	if full == null or partial == null or hdyn == null:
		return false
	if int(full.CountItem("CopperPickaxe")) != 40 or not full.HasItemWithPrefix("CopperPickaxe", 1) or full.HasItemWithPrefix("CopperPickaxe", 0):
		return false
	if int(partial.CountItem("Wood")) != 300 or int(partial.CountItem("Torch")) != 77 or int(partial.CountItem("CopperShortsword")) != 1 or not partial.HasItemWithPrefix("CopperShortsword", 1):
		return false
	if int(hdyn.CountItem("IronBar")) != 55:
		return false
	return bool(full.IsNetworkProxy) and bool(partial.IsNetworkProxy) and bool(hdyn.IsNetworkProxy)

func _rejoin_stage_ready() -> bool:
	# World generation already seeds storage dressers/chests; validate only the
	# explicit two-process test anchors instead of a global storage_chests count.
	for key in ["reclaim", "vanish"]:
		if _chest_at(anchors[key]) != null:
			return false
	var full = _chest_at(anchors["full"])
	var partial = _chest_at(anchors["partial"])
	var hdyn = _chest_at(anchors["host_dyn"])
	var cdyn = _chest_at(anchors["client_dyn"])
	if full == null or partial == null or hdyn == null or cdyn == null:
		return false
	for chest in [full, partial, hdyn, cdyn]:
		if not bool(chest.IsNetworkProxy):
			return false
	if int(full.CountItem("CopperPickaxe")) != 40 or not full.HasItemWithPrefix("CopperPickaxe", 1) or full.HasItemWithPrefix("CopperPickaxe", 0):
		return false
	if int(partial.CountItem("Wood")) != 0 or int(partial.CountItem("Torch")) != 77 or int(partial.CountItem("CopperShortsword")) != 1 or not partial.HasItemWithPrefix("CopperShortsword", 1):
		return false
	if int(hdyn.CountItem("IronBar")) != 55 or int(hdyn.CountItem("GoldBar")) != 7:
		return false
	if int(cdyn.CountItem("SilverOre")) != 12:
		return false
	return true

func run_client():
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

	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return
	if not await _wait_until(_initial_stage_ready, 120.0,
			"Client never received host chests/contents/supports."):
		return
	if int(net.ChestSpawnPacketsReceived) < 5:
		return fail("Client expected at least 5 chest spawn packets, got %d." % int(net.ChestSpawnPacketsReceived))

	# Keep the test player near the elevated display platform so the vanilla
	# 4.5-world-unit chest interaction range does not auto-close the UI.
	player.set_physics_process(false)
	player.global_position = world.Terrain.to_global(Vector3(anchors["host_dyn"]) + Vector3(-1, -3, 0))

	# 1. Full chest transfer with Legendary prefixes; host lock mutex blocks simultaneous open.
	player.ClearMainInventory()
	var chest_full = _chest_at(anchors["full"])
	ui.OpenChest(chest_full)
	if not await _wait_until(func(): return ui.PlayerInventoryOpen and chest_full.IsOpen and int(net.ChestLockGrantedCount) >= 1, 120.0, "Client could not acquire the full chest lock."):
		return
	await create_timer(0.45).timeout
	var sync_before := int(net.ChestSlotSyncPacketsReceived)
	_press_chest_action(0)
	if player.CountInventoryItem("CopperPickaxe") != 40:
		return fail("Client Loot All expected 40 CopperPickaxe, got %d." % player.CountInventoryItem("CopperPickaxe"))
	if not await _wait_until(func(): return int(net.ChestSlotSyncPacketsReceived) >= sync_before + 1 and int(chest_full.CountItem("CopperPickaxe")) == 0, 120.0,
			"Host did not confirm empty full chest after Loot All."):
		return
	if player.GetInventoryItemPrefix("CopperPickaxe") != 1:
		return fail("Client Loot All lost Legendary prefix: got %d." % player.GetInventoryItemPrefix("CopperPickaxe"))

	# Deposit All moves the 30 non-hotbar stacks, then shift-click the 10 hotbar stacks.
	sync_before = int(net.ChestSlotSyncPacketsReceived)
	_press_chest_action(1)
	for i in range(10):
		_shift_click("InvSlot_%d" % i)
	if player.CountInventoryItem("CopperPickaxe") != 0:
		return fail("Client inventory still has CopperPickaxe after returning all: %d." % player.CountInventoryItem("CopperPickaxe"))
	if not await _wait_until(func(): return int(net.ChestSlotSyncPacketsReceived) >= sync_before + 1 and int(chest_full.CountItem("CopperPickaxe")) == 40 and int(chest_full.FilledSlotCount()) == 40 and chest_full.AllFilledSlotsMatch("CopperPickaxe", 1, 1), 120.0,
			"Host did not confirm 40 returned prefix-1 CopperPickaxe."):
		return
	ui.SetPlayerInventoryOpen(false)
	await create_timer(0.4).timeout
	if chest_full.IsOpen:
		return fail("Client full chest did not close.")

	# 2. Partial chest shift transfer: Wood moves to inventory, Torch/Shortsword intact.
	var chest_partial = _chest_at(anchors["partial"])
	ui.OpenChest(chest_partial)
	if not await _wait_until(func(): return ui.PlayerInventoryOpen and chest_partial.IsOpen, 120.0,
			"Client could not open partial chest."):
		return
	sync_before = int(net.ChestSlotSyncPacketsReceived)
	_shift_click("ChestSlot_0")
	if player.CountInventoryItem("Wood") != 300:
		return fail("Client shift-click did not move 300 Wood: got %d." % player.CountInventoryItem("Wood"))
	if not await _wait_until(func(): return int(net.ChestSlotSyncPacketsReceived) >= sync_before + 1 and int(chest_partial.CountItem("Wood")) == 0, 120.0,
			"Host did not confirm Wood removal from partial chest."):
		return
	if int(chest_partial.CountItem("Torch")) != 77 or int(chest_partial.CountItem("CopperShortsword")) != 1 or not chest_partial.HasItemWithPrefix("CopperShortsword", 1):
		return fail("Partial chest lost Torch/Shortsword/prefix after shift transfer.")
	ui.SetPlayerInventoryOpen(false)
	await create_timer(0.4).timeout
	if chest_partial.IsOpen:
		return fail("Client partial chest did not close.")

	# 3. Client remote chest placement must be validated and mirrored by host.
	var spawn_before := int(net.ChestSpawnPacketsReceived)
	player.GiveItem("IceChest", 1)
	if not player.SelectItemById("IceChest"):
		return fail("Client could not select IceChest for remote placement.")
	if not player.PlaceSelectedBlockAt(anchors["client_dyn"]):
		return fail("Client failed to place IceChest at remote anchor.")
	if int(net.ChestPlaceRequestsSent) < 1:
		return fail("Client placement did not send ServerRequestChestPlace.")
	if not await _wait_until(func(): return int(net.ChestSpawnPacketsReceived) >= spawn_before + 1 and _chest_at(anchors["client_dyn"]) != null and bool(_chest_at(anchors["client_dyn"]).IsNetworkProxy) and int(_chest_at(anchors["client_dyn"]).CountItem("SilverOre")) == 12, 120.0,
			"Host did not accept/mirror client chest placement or add SilverOre."):
		return
	if player.CountInventoryItem("IceChest") != 0:
		return fail("Client IceChest was not consumed on accepted remote placement.")

	# 4. Client pickaxe reclaim of empty chest -> host drop proxy + mirrored removal.
	var inv_ice_before: int = int(player.CountInventoryItem("IceChest"))
	if _chest_at(anchors["reclaim"]) == null:
		return fail("Client reclaim chest missing before mining.")
	if not player.HitVoxelWithTool(anchors["reclaim"], "Picksaw"):
		return fail("Client failed to request empty chest reclaim.")
	if not await _wait_until(func(): return int(net.ChestRemovePacketsReceived) >= 1 and _chest_at(anchors["reclaim"]) == null, 120.0,
			"Host did not remove reclaimed chest mirror."):
		return
	if not await _wait_until(func(): return int(net.FindDropByItem("IceChest")) > 0, 120.0,
			"Host reclaim drop proxy never reached client."):
		return
	if player.CountInventoryItem("IceChest") != inv_ice_before:
		return fail("Client reclaim duplicated/lost IceChest inventory count.")

	# 5. Open host dynamic chest, disconnect abruptly, then rejoin for snapshot restore.
	var chest_host_dyn = _chest_at(anchors["host_dyn"])
	ui.OpenChest(chest_host_dyn)
	if not await _wait_until(func(): return ui.PlayerInventoryOpen and chest_host_dyn.IsOpen, 120.0,
			"Client could not open host dynamic chest before disconnect."):
		return
	await create_timer(0.3).timeout
	net.Disconnect()
	ui.SetPlayerInventoryOpen(false)
	await create_timer(0.8).timeout

	var err2 = net.JoinServer("127.0.0.1", PORT)
	if err2 != OK:
		return fail("RejoinServer failed: %s" % str(err2))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client rejoin handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return int(net.ChestSnapshotPacketsReceived) >= 1, 120.0,
			"Client did not receive rejoin chest snapshot."):
		return
	if not await _wait_until(_rejoin_stage_ready, 120.0,
			"Rejoin chest snapshot did not match host contents/counts."):
		return

	# Rejoined mirror is usable for normal open/close.
	var rejoined_dyn = _chest_at(anchors["host_dyn"])
	ui.OpenChest(rejoined_dyn)
	if not await _wait_until(func(): return ui.PlayerInventoryOpen and rejoined_dyn.IsOpen, 120.0,
			"Client could not open rejoined host dynamic chest."):
		return
	if int(rejoined_dyn.CountItem("GoldBar")) != 7:
		return fail("Rejoined chest missing offline-added GoldBar x7.")
	ui.SetPlayerInventoryOpen(false)
	await create_timer(0.35).timeout

	print("MP_STORAGE_CLIENT_OK")
	await create_timer(0.6).timeout
	if is_instance_valid(net):
		net.Disconnect()
	await create_timer(0.4).timeout
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_STORAGE_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
