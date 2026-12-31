extends SceneTree

# Consolidated two-process (host + client) ENet multiplayer regression suite.
# Covers in one repeatable headless run:
#   - block building/mining convergence and mined-block drops
#   - storage chest UI open, host-authoritative mutex denial, content sync and reclaim drop
#   - panel door client open/close, host wiring pulse, client-originated wire pulse and reclaim
#   - boss/minion proxy sync, client damage round-trip, host projectile mirror and boss loot
#   - host-authoritative drop pickup range/duplicate validation
#   - abrupt client disconnect cleanup + rejoin snapshots (chests, doors, entities,
#     boss HP, projectile, drops) and post-rejoin gameplay.
#
# Run either through tests/gdunit/MultiplayerRegressionSuiteTests.cs or manually:
#   MP_SUITE_ROLE=host   <godot> --headless --path . --script tests/multiplayer_regression_suite.gd
#   MP_SUITE_ROLE=client <godot> --headless --path . --script tests/multiplayer_regression_suite.gd
# (alternatively pass `-- --role=host|client` as user args).

const PORT := 17841
const HOST_SEED := 2111255746

var role := ""
var world
var player: CharacterBody3D
var ui: Control
var net
var anchors := {}
var spawn_ground := Vector3.ZERO
var frames_on_floor := 0
var start_ms := 0
var finished := false
var phase := "init"

func _initialize():
	start_ms = Time.get_ticks_msec()
	role = OS.get_environment("MP_SUITE_ROLE").strip_edges()
	if role == "":
		for arg in OS.get_cmdline_user_args():
			if arg.begins_with("--role="):
				role = arg.trim_prefix("--role=")
	if role != "host" and role != "client":
		push_error("MP_SUITE_FAIL: set MP_SUITE_ROLE=host|client or pass -- --role=host|client")
		quit(2)
		return
	DirAccess.make_dir_recursive_absolute("user://Worlds")
	var f := FileAccess.open("user://Worlds/Test.wld", FileAccess.WRITE)
	f.store_string('{"WorldName":"Test","Seed":%d}' % HOST_SEED)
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
	net.LocalDisplayName = "Host" if role == "host" else "Client"

func _physics_process(_delta):
	if finished or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finished = true
			if role == "host":
				call_deferred("run_host")
			else:
				call_deferred("run_client")
	elif Time.get_ticks_msec() - start_ms > 180000:
		finished = true
		fail("Timed out waiting for %s player to settle." % role)
	return false

func _prepare_common():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	spawn_ground = player.global_position
	player.set_physics_process(false)
	var base := Vector3i((spawn_ground / 0.5).floor())
	anchors = {
		"build_a": base + Vector3i(4, 8, 3),
		"build_b": base + Vector3i(6, 8, 3),
		"chest_lock": base + Vector3i(3, 8, -4),
		"chest_rejoin": base + Vector3i(8, 8, -4),
		"chest_reclaim": base + Vector3i(13, 8, -4),
		"door": base + Vector3i(4, 12, 4),
		"door_offline": base + Vector3i(10, 12, 4),
	}

func _chest_at(anchor: Vector3i):
	for node in get_nodes_in_group("storage_chests"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.VoxelPos == anchor:
			return node
	return null

func _door_at(anchor: Vector3i):
	for node in get_nodes_in_group("placed_doors"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.VoxelPos == anchor:
			return node
	return null

func _drops_of(item_id: String) -> Array:
	var result := []
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			result.append(node)
	return result

func _node_dead_or_freed(instance_id: int) -> bool:
	if not is_instance_id_valid(instance_id):
		return true
	var node = instance_from_id(instance_id)
	if node == null:
		return true
	return bool(node.IsDead)

func _alive_node_hp_below(instance_id: int, threshold: int) -> bool:
	if not is_instance_id_valid(instance_id):
		return false
	var node = instance_from_id(instance_id)
	if node == null or bool(node.IsDead):
		return false
	var hp := int(node.Health.CurrentHealth)
	return hp > 0 and hp < threshold

func _enemy_of(type_id: String, near: Vector3):
	var best = null
	var best_dist := 999.0
	for e in get_nodes_in_group("enemy"):
		if is_instance_valid(e) and str(e.TypeId) == type_id:
			var d: float = e.global_position.distance_to(near)
			if d < best_dist:
				best_dist = d
				best = e
	return best

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _setup_ready() -> bool:
	for key in ["chest_lock", "chest_rejoin", "chest_reclaim"]:
		var origin: Vector3i = anchors[key]
		for x in 2:
			for z in 2:
				if world.GetVoxelModel(origin + Vector3i(x, -1, z)) == 0:
					return false
		var chest = _chest_at(origin)
		if chest == null or not bool(chest.IsNetworkProxy):
			return false
	for key in ["door", "door_offline"]:
		var origin: Vector3i = anchors[key]
		for x in [0, 1]:
			for y in [-1, 3]:
				if world.GetVoxelModel(origin + Vector3i(x, y, 0)) == 0:
					return false
	var chest_lock = _chest_at(anchors["chest_lock"])
	var chest_rejoin = _chest_at(anchors["chest_rejoin"])
	var chest_reclaim = _chest_at(anchors["chest_reclaim"])
	if chest_lock == null or chest_rejoin == null or chest_reclaim == null:
		return false
	if int(chest_lock.CountItem("IronBar")) != 55:
		return false
	if int(chest_rejoin.CountItem("Torch")) != 77:
		return false
	if int(chest_reclaim.FilledSlotCount()) != 0:
		return false
	return true

func _rejoin_state_ready(prev_boss_hp: int) -> bool:
	var chest_lock = _chest_at(anchors["chest_lock"])
	var chest_rejoin = _chest_at(anchors["chest_rejoin"])
	if chest_lock == null or chest_rejoin == null:
		return false
	if _chest_at(anchors["chest_reclaim"]) != null:
		return false
	if not bool(chest_lock.IsNetworkProxy) or not bool(chest_rejoin.IsNetworkProxy):
		return false
	if int(chest_lock.CountItem("IronBar")) != 55 or int(chest_lock.CountItem("GoldBar")) != 7:
		return false
	if int(chest_rejoin.CountItem("Torch")) != 77 or int(chest_rejoin.CountItem("GoldBar")) != 7:
		return false
	var door_offline = _door_at(anchors["door_offline"])
	if door_offline == null or not bool(door_offline.IsNetworkProxy):
		return false
	if not bool(door_offline.IsOpen) or int(door_offline.OpenDirection) != -1:
		return false
	if _door_at(anchors["door"]) != null:
		return false
	var boss_id: int = int(net.FindProxyByType("KingSlime"))
	if boss_id == 0:
		return false
	var boss_hp: int = int(net.GetProxyHealth(boss_id))
	if boss_hp <= 0 or boss_hp >= prev_boss_hp:
		return false
	var goblin_id: int = int(net.FindProxyByType("GoblinPeon"))
	if goblin_id == 0 or int(net.GetProxyMaxHealth(goblin_id)) != 60:
		return false
	if int(net.FindDropByItem("EbonwoodDoor")) == 0 or int(net.FindDropByItem("Wood")) == 0:
		return false
	if int(net.FindDropByItem("Torch")) != 0:
		return false
	if int(net.BossProjectileProxyCount) < 1:
		return false
	if int(net.EntitySnapshotPacketsReceived) < 1 or int(net.WorldSnapshotPacketsReceived) < 1:
		return false
	return true

func _host_setup_world() -> bool:
	phase = "host_setup"
	var tool = world.Terrain.get_voxel_tool()
	for key in ["chest_lock", "chest_rejoin", "chest_reclaim"]:
		var origin: Vector3i = anchors[key]
		for x in 2:
			for z in 2:
				for y in range(-1, 4):
					tool.set_voxel(origin + Vector3i(x, y, z), 0)
	for key in ["door", "door_offline"]:
		var origin: Vector3i = anchors[key]
		for x in range(-1, 3):
			for z in range(-2, 3):
				for y in range(-1, 5):
					tool.set_voxel(origin + Vector3i(x, y, z), 0)
	for key in ["build_a", "build_b"]:
		var origin: Vector3i = anchors[key]
		for x in range(-1, 2):
			for z in range(-1, 2):
				for y in range(-1, 2):
					tool.set_voxel(origin + Vector3i(x, y, z), 0)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("StoneBlock", 100)
	if not player.SelectItemById("StoneBlock"):
		return fail("Host could not select StoneBlock for support construction.")
	for key in ["chest_lock", "chest_rejoin", "chest_reclaim"]:
		var origin: Vector3i = anchors[key]
		for x in 2:
			for z in 2:
				if not player.PlaceSelectedBlockAt(origin + Vector3i(x, -1, z)):
					return fail("Host failed to place chest support at %s." % str(origin + Vector3i(x, -1, z)))
	for key in ["door", "door_offline"]:
		var origin: Vector3i = anchors[key]
		for x in [0, 1]:
			for y in [-1, 3]:
				if not player.PlaceSelectedBlockAt(origin + Vector3i(x, y, 0)):
					return fail("Host failed to place door support at %s." % str(origin + Vector3i(x, y, 0)))
	for key in ["chest_lock", "chest_rejoin", "chest_reclaim"]:
		player.ClearMainInventory()
		player.GiveItem("IceChest", 1)
		if not player.SelectItemById("IceChest"):
			return fail("Host could not select IceChest.")
		if not player.PlaceSelectedBlockAt(anchors[key]):
			return fail("Host failed to place IceChest at %s." % str(anchors[key]))
		if _chest_at(anchors[key]) == null:
			return fail("Host chest placement produced no node at %s." % str(anchors[key]))
	var chest_lock = _chest_at(anchors["chest_lock"])
	chest_lock.AddItem("IronBar", 55, 0)
	var chest_rejoin = _chest_at(anchors["chest_rejoin"])
	chest_rejoin.AddItem("Torch", 77, 0)
	await create_timer(0.35).timeout
	return true

func run_host():
	_prepare_common()
	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_SUITE_HOST_READY")
	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return
	if not await _host_setup_world():
		return

	# 1. Build/mining convergence.
	phase = "build"
	player.ClearMainInventory()
	player.GiveItem("StoneBlock", 2)
	if not player.SelectItemById("StoneBlock"):
		return fail("Host could not select StoneBlock for build phase.")
	if not player.PlaceSelectedBlockAt(anchors["build_a"]):
		return fail("Host failed to place build_a.")
	if world.GetVoxelModel(anchors["build_a"]) == 0:
		return fail("Host build_a placement did not write a voxel model.")
	if not await _wait_until(func(): return world.GetVoxelModel(anchors["build_b"]) != 0 and world.GetVoxelModel(anchors["build_a"]) == 0, 120.0,
			"Host never observed client build_b placement + build_a mining."):
		return
	# Mining now spawns a physical DroppedItem (vanilla WorldGen.KillTile_DropItems).
	# Hold test drops in place (no terrain body under the cleared build pocket) and let
	# the client pick up build_a before the host mines build_b, otherwise the host
	# player standing on the adjacent build_b drop would pick up both.
	for stone_drop in _drops_of("StoneBlock"):
		stone_drop.freeze = true
		stone_drop.gravity_scale = 0.0
		stone_drop.linear_velocity = Vector3.ZERO
	if not await _wait_until(func(): return _drops_of("StoneBlock").is_empty(), 120.0,
			"Client did not pick up its mined build_a StoneBlock drop."):
		return
	var stone_before_mine := int(player.CountInventoryItem("StoneBlock"))
	if player.HitVoxelWithTool(anchors["build_b"], "CopperPickaxe"):
		return fail("Host CopperPickaxe broke StoneBlock in one hit.")
	if player.HitVoxelWithTool(anchors["build_b"], "CopperPickaxe"):
		return fail("Host CopperPickaxe broke StoneBlock in two hits (vanilla needs three).")
	if not player.HitVoxelWithTool(anchors["build_b"], "CopperPickaxe"):
		return fail("Host failed to mine client-placed build_b in three hits.")
	if world.GetVoxelModel(anchors["build_b"]) != 0:
		return fail("Host build_b voxel remained after mining.")
	if not await _wait_until(func(): return _drops_of("StoneBlock").size() >= 1, 120.0,
			"Host mining a StoneBlock did not spawn a physical drop."):
		return
	var host_stone_drops := _drops_of("StoneBlock")
	var host_stone_drop = host_stone_drops[0]
	host_stone_drop.freeze = true
	host_stone_drop.gravity_scale = 0.0
	host_stone_drop.linear_velocity = Vector3.ZERO
	var host_pickup_deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < host_pickup_deadline:
		if not is_instance_valid(host_stone_drop) or host_stone_drop.is_queued_for_deletion():
			break
		player.global_position = host_stone_drop.global_position + Vector3(0.0, 0.4, 0.0)
		await create_timer(0.1).timeout
		if int(player.CountInventoryItem("StoneBlock")) == stone_before_mine + 1:
			break
	if int(player.CountInventoryItem("StoneBlock")) != stone_before_mine + 1:
		return fail("Host did not pick up the mined StoneBlock drop (got %d expected %d)." % [
			int(player.CountInventoryItem("StoneBlock")), stone_before_mine + 1])

	# 2. Chest UI open, host-authoritative mutex denial, content sync and reclaim.
	phase = "chest"
	var chest_lock = _chest_at(anchors["chest_lock"])
	var chest_rejoin = _chest_at(anchors["chest_rejoin"])
	if chest_lock == null or chest_rejoin == null:
		return fail("Host missing setup chests.")
	var lock_key: String = net.ChestKeyFor(chest_lock)
	if not await _wait_until(func(): return bool(chest_lock.IsOpen) and net.GetChestLockHolder(lock_key) != 0, 120.0,
			"Client did not open/lock chest_lock on host."):
		return
	player.global_position = world.Terrain.to_global(Vector3(anchors["chest_lock"]) + Vector3(-1, -3, 0))
	await process_frame
	var denied_before := int(net.ChestLockDeniedCount)
	ui.OpenChest(chest_lock)
	if int(net.ChestLockDeniedCount) != denied_before + 1:
		return fail("Host simultaneous open of client-locked chest was not denied (before=%d now=%d)." % [denied_before, int(net.ChestLockDeniedCount)])
	if str(net.LastChestLockDeniedHolder) != "Client":
		return fail("Host chest lock denial holder mismatch: '%s'." % str(net.LastChestLockDeniedHolder))
	if ui.PlayerInventoryOpen:
		return fail("Host opened chest UI despite client holding the lock.")
	if not await _wait_until(func(): return not bool(chest_lock.IsOpen) and net.GetChestLockHolder(lock_key) == 0, 120.0,
			"Client did not close/release chest_lock."):
		return
	if int(net.ChestLockReleasedCount) < 1:
		return fail("Host never counted release of the client chest lock.")
	ui.OpenChest(chest_lock)
	if not ui.PlayerInventoryOpen or not bool(chest_lock.IsOpen) or net.GetChestLockHolder(lock_key) != 1:
		return fail("Host could not open the released chest (ui=%s open=%s holder=%d)." % [
			str(ui.PlayerInventoryOpen), str(chest_lock.IsOpen), int(net.GetChestLockHolder(lock_key))])
	chest_lock.AddItem("GoldBar", 7, 0)
	ui.SetPlayerInventoryOpen(false)
	if not await _wait_until(func(): return not ui.PlayerInventoryOpen and not bool(chest_lock.IsOpen) and net.GetChestLockHolder(lock_key) == 0, 120.0,
			"Host did not close/release chest_lock after content sync."):
		return

	# 3. Panel door: client open/close, host wire pulse, client wire pulse, reclaim drop.
	phase = "door"
	player.ClearMainInventory()
	player.GiveItem("EbonwoodDoor", 1)
	if not player.SelectItemById("EbonwoodDoor"):
		return fail("Host could not select EbonwoodDoor.")
	if not player.PlaceSelectedBlockAt(anchors["door"]):
		return fail("Host failed to place door A.")
	var door_a = _door_at(anchors["door"])
	if door_a == null:
		return fail("Host door A placement produced no placed_doors node.")
	if not await _wait_until(func(): return bool(door_a.IsOpen) and int(door_a.OpenDirection) == -1, 120.0,
			"Client door A open direction -1 did not reach host."):
		return
	if not await _wait_until(func(): return not bool(door_a.IsOpen) and int(net.DoorStateRequestsReceived) >= 2, 120.0,
			"Client door A close did not reach host."):
		return
	# Let the client observe the closed mirror before the host fires the wired pulse.
	await create_timer(0.6).timeout
	var wiring = world.Wiring
	var sw: Vector3i = anchors["door"] + Vector3i(3, 0, 0)
	if not wiring.AddDeviceColored(sw, "Switch", 0):
		return fail("Host failed to add door switch.")
	if not wiring.PlaceWireColor(anchors["door"], 0) or not wiring.PlaceWireColor(anchors["door"] + Vector3i.RIGHT, 0) or not wiring.PlaceWireColor(anchors["door"] + Vector3i.RIGHT * 2, 0):
		return fail("Host failed to place door wires.")
	if wiring.TriggerAtColor(sw, 0) <= 0:
		return fail("Host door switch pulse did not trigger.")
	if not bool(door_a.IsOpen):
		return fail("Host wired pulse did not open door A.")
	if bool(door_a.AutoOpened):
		return fail("Host wired door A should not be flagged auto-opened.")
	if not await _wait_until(func(): return int(net.DoorWireRequestsReceived) >= 1 and not bool(door_a.IsOpen), 120.0,
			"Client wire pulse did not close door A on host."):
		return
	if not await _wait_until(func(): return int(net.DoorRemoveRequestsReceived) >= 1 and _door_at(anchors["door"]) == null, 120.0,
			"Client door A reclaim never reached host."):
		return
	if int(net.DoorRemovePacketsSent) < 1:
		return fail("Host did not broadcast client door removal.")
	if _drops_of("EbonwoodDoor").size() != 1:
		return fail("Host expected one EbonwoodDoor reclaim drop, got %d." % _drops_of("EbonwoodDoor").size())

	# 4. Boss/enemy/projectile sync, authoritative damage and controlled drop pickup.
	phase = "boss_pre_disconnect"
	player.global_position = spawn_ground
	await process_frame
	var boss = world.SpawnManager.SpawnBossNearPlayer("KingSlime")
	if boss == null:
		return fail("Host failed to spawn KingSlime.")
	var minion_pos: Vector3 = player.global_position + Vector3(3.0, 1.0, -4.0)
	world.SpawnManager.SpawnMinion("GoblinPeon", minion_pos)
	await process_frame
	var minion = _enemy_of("GoblinPeon", minion_pos)
	if minion == null:
		return fail("Host failed to spawn GoblinPeon minion.")
	var minion_iid := int(minion.get_instance_id())
	var boss_iid := int(boss.get_instance_id())
	var persistent = world.SpawnManager.SpawnHostileProjectile(
		player.global_position + Vector3(0.0, 8.0, 0.0), Vector3.ZERO,
		Color(1.0, 0.45, 0.15), 12, 0.35, 120.0, player, "", 1, 0.03, 8.0, true, "", null)
	if persistent == null:
		return fail("Host failed to spawn boss hazard projectile.")
	var torch_pickups_before := int(net.PickupGrantedCount)
	var torch_denials_before := int(net.PickupDeniedCount)
	var torch_drop = world.SpawnManager.SpawnDroppedItem("Torch", 5, player.global_position + Vector3(6.0, 0.8, 6.0))
	if torch_drop == null:
		return fail("Host failed to spawn controlled Torch drop.")
	torch_drop.freeze = true
	torch_drop.gravity_scale = 0.0
	torch_drop.linear_velocity = Vector3.ZERO
	var initial_boss_hp := int(boss.Health.CurrentHealth)
	if not await _wait_until(func(): return _node_dead_or_freed(minion_iid), 120.0,
			"Client never killed GoblinPeon on host."):
		return
	if not await _wait_until(func(): return _alive_node_hp_below(boss_iid, initial_boss_hp), 120.0,
			"Client boss damage never reached host."):
		return
	var boss_hp_after_client_hit := int(boss.Health.CurrentHealth)
	if not await _wait_until(func(): return int(net.PickupGrantedCount) >= torch_pickups_before + 1, 120.0,
			"Client valid Torch pickup was not granted by host."):
		return
	if int(net.PickupDeniedCount) < torch_denials_before + 1:
		return fail("Host did not reject the client's out-of-range Torch pickup.")
	if not await _wait_until(func(): return bool(chest_rejoin.IsOpen) and net.GetChestLockHolder(net.ChestKeyFor(chest_rejoin)) != 0, 120.0,
			"Client never opened chest_rejoin before disconnect."):
		return
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0,
			"Client did not disconnect."):
		return
	if not await _wait_until(func(): return int(net.ChestDisconnectCloses) >= 1 and int(net.ChestLockCount) == 0 and not bool(chest_rejoin.IsOpen), 120.0,
			"Client disconnect did not close/release chest_rejoin (closes=%d locks=%d open=%s)." % [
				int(net.ChestDisconnectCloses), int(net.ChestLockCount), str(chest_rejoin.IsOpen)]):
		return

	# 5. Offline host mutations, then rejoin snapshot restore and post-rejoin gameplay.
	phase = "offline_mutations"
	boss.TakeDamage(400, Vector3.ZERO, 0.0, 0)
	if not is_instance_valid(boss) or bool(boss.IsDead) or int(boss.Health.CurrentHealth) >= boss_hp_after_client_hit:
		return fail("Host offline boss damage did not reduce HP (before=%d after=%d)." % [
			boss_hp_after_client_hit, int(boss.Health.CurrentHealth) if is_instance_valid(boss) else -1])
	var offline_boss_hp := int(boss.Health.CurrentHealth)
	world.SpawnManager.SpawnMinion("GoblinPeon", player.global_position + Vector3(-3.0, 1.0, -4.0))
	var wood_drop = world.SpawnManager.SpawnDroppedItem("Wood", 7, player.global_position + Vector3(-6.0, 0.8, 6.0))
	if wood_drop == null:
		return fail("Host failed to spawn offline Wood drop.")
	wood_drop.freeze = true
	wood_drop.gravity_scale = 0.0
	wood_drop.linear_velocity = Vector3.ZERO
	chest_rejoin.AddItem("GoldBar", 7, 0)
	player.ClearMainInventory()
	player.GiveItem("EbonwoodDoor", 1)
	if not player.SelectItemById("EbonwoodDoor"):
		return fail("Host could not select EbonwoodDoor for offline placement.")
	if not player.PlaceSelectedBlockAt(anchors["door_offline"]):
		return fail("Host failed to place offline door.")
	var door_offline = _door_at(anchors["door_offline"])
	if door_offline == null:
		return fail("Host offline door placement produced no node.")
	if not door_offline.UseDoorFrom(world, door_offline.global_position + Vector3(0.25, 0.75, 0.9)):
		return fail("Host failed to open offline door.")
	if not bool(door_offline.IsOpen) or int(door_offline.OpenDirection) != -1:
		return fail("Host offline door expected open direction -1 (open=%s dir=%d)." % [
			str(door_offline.IsOpen), int(door_offline.OpenDirection)])
	var chest_snaps_before := int(net.ChestSnapshotPacketsSent)
	var door_snaps_before := int(net.DoorSnapshotPacketsSent)
	var rejoin_pickups_before := int(net.PickupGrantedCount)
	var rejoin_denials_before := int(net.PickupDeniedCount)

	phase = "rejoin"
	if not await _wait_until(func(): return int(net.ServerHelloCount) >= 2 and net.RemotePlayerCount >= 1, 120.0,
			"Client did not rejoin host."):
		return
	if not await _wait_until(func(): return int(net.ChestSnapshotPacketsSent) > chest_snaps_before and int(net.DoorSnapshotPacketsSent) > door_snaps_before, 120.0,
			"Host did not send rejoin chest/door snapshots."):
		return
	if not await _wait_until(func(): return bool(chest_rejoin.IsOpen) and net.GetChestLockHolder(net.ChestKeyFor(chest_rejoin)) != 0, 120.0,
			"Client did not reopen chest_rejoin after rejoin."):
		return
	if not await _wait_until(func(): return not bool(chest_rejoin.IsOpen) and net.GetChestLockHolder(net.ChestKeyFor(chest_rejoin)) == 0, 120.0,
			"Client did not close chest_rejoin after rejoin."):
		return
	if not await _wait_until(func(): return int(net.PickupGrantedCount) >= rejoin_pickups_before + 1, 120.0,
			"Client did not pick up the offline Wood drop after rejoin."):
		return
	if int(net.PickupDeniedCount) < rejoin_denials_before + 1:
		return fail("Host did not reject the client's out-of-range rejoin Wood pickup.")
	if not await _wait_until(func(): return _node_dead_or_freed(boss_iid), 120.0,
			"Client did not kill boss after rejoin."):
		return
	if is_instance_valid(persistent):
		net.NotifyBossProjectileRemoved(persistent)
		persistent.queue_free()
	if int(net.BossProjectileRemovePacketsSent) < 1:
		return fail("Host did not broadcast removal of the persistent boss projectile.")
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0,
			"Client did not disconnect after finishing rejoin checks."):
		return

	phase = "done"
	print("MP_SUITE_HOST_OK chest_closes=%d door_req=%d wire_req=%d pickups=%d/%d boss_offline_hp=%d" % [
		int(net.ChestDisconnectCloses), int(net.DoorRemoveRequestsReceived), int(net.DoorWireRequestsReceived),
		int(net.PickupGrantedCount), int(net.PickupDeniedCount), offline_boss_hp])
	await create_timer(1.0).timeout
	net.Disconnect()
	current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func run_client():
	_prepare_common()
	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return
	if not await _wait_until(_setup_ready, 120.0,
			"Client never received host support geometry/chests."):
		return

	# 1. Build/mining convergence.
	phase = "build"
	if not await _wait_until(func(): return world.GetVoxelModel(anchors["build_a"]) != 0, 120.0,
			"Client never received host build_a placement."):
		return
	var stone_initial := int(player.CountInventoryItem("StoneBlock"))
	player.GiveItem("StoneBlock", 1)
	if int(player.CountInventoryItem("StoneBlock")) != stone_initial + 1:
		return fail("Client GiveItem StoneBlock did not add one item.")
	if not player.SelectItemById("StoneBlock"):
		return fail("Client could not select StoneBlock.")
	if not player.PlaceSelectedBlockAt(anchors["build_b"]):
		return fail("Client failed to place build_b.")
	if world.GetVoxelModel(anchors["build_b"]) == 0:
		return fail("Client build_b placement did not write a voxel model.")
	if int(player.CountInventoryItem("StoneBlock")) != stone_initial:
		return fail("Client build_b placement did not consume the StoneBlock.")
	player.GiveItem("CopperPickaxe", 1)
	if not player.SelectItemById("CopperPickaxe"):
		return fail("Client could not select CopperPickaxe for build phase mining.")
	if player.HitVoxelWithTool(anchors["build_a"], "CopperPickaxe"):
		return fail("Client CopperPickaxe broke StoneBlock in one hit.")
	if player.HitVoxelWithTool(anchors["build_a"], "CopperPickaxe"):
		return fail("Client CopperPickaxe broke StoneBlock in two hits (vanilla needs three).")
	if not player.HitVoxelWithTool(anchors["build_a"], "CopperPickaxe"):
		return fail("Client failed to mine host-placed build_a in three hits.")
	if world.GetVoxelModel(anchors["build_a"]) != 0:
		return fail("Client build_a voxel remained after mining.")
	if not await _wait_until(func(): return int(net.FindDropByItem("StoneBlock")) > 0, 120.0,
			"Client never received mined StoneBlock drop proxy."):
		return
	var stone_drop_id := int(net.FindDropByItem("StoneBlock"))
	var stone_target := stone_initial + 1
	# Follow the replicated physical drop (it settles on the terrain) and keep the
	# client player near it while the host validates pickup distance.
	var stone_pickup_deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < stone_pickup_deadline:
		if not net.HasDropProxy(stone_drop_id):
			break
		player.global_position = net.GetDropPosition(stone_drop_id) + Vector3(0.0, 0.4, 0.0)
		await create_timer(0.35).timeout
		net.RequestDropPickup(stone_drop_id)
		await create_timer(0.15).timeout
		if not net.HasDropProxy(stone_drop_id) or int(player.CountInventoryItem("StoneBlock")) >= stone_target:
			break
	if not await _wait_until(func(): return not net.HasDropProxy(stone_drop_id), 120.0,
			"Host did not remove StoneBlock drop after valid pickup."):
		return
	if not await _wait_until(func(): return int(player.CountInventoryItem("StoneBlock")) == stone_target, 120.0,
			"Client mining a StoneBlock did not grant the drop item (got %d expected %d)." % [
				int(player.CountInventoryItem("StoneBlock")), stone_target]):
		return
	if not await _wait_until(func(): return world.GetVoxelModel(anchors["build_b"]) == 0, 120.0,
			"Client never received host mining of build_b."):
		return

	# 2. Chest UI lock flow, host content sync and reclaim drop.
	phase = "chest"
	var chest_lock = _chest_at(anchors["chest_lock"])
	if chest_lock == null:
		return fail("Client missing chest_lock mirror.")
	player.global_position = world.Terrain.to_global(Vector3(anchors["chest_lock"]) + Vector3(-1, -3, 0))
	await process_frame
	ui.OpenChest(chest_lock)
	if not await _wait_until(func(): return ui.PlayerInventoryOpen and bool(chest_lock.IsOpen) and int(net.ChestLockGrantedCount) >= 1, 120.0,
			"Client could not open chest_lock via host lock grant."):
		return
	await create_timer(1.5).timeout
	if not ui.PlayerInventoryOpen or not bool(chest_lock.IsOpen):
		return fail("Client chest_lock UI closed before host lock denial round-trip.")
	ui.SetPlayerInventoryOpen(false)
	if not await _wait_until(func(): return not ui.PlayerInventoryOpen and not bool(chest_lock.IsOpen), 120.0,
			"Client chest_lock UI did not close."):
		return
	if not await _wait_until(func(): return int(chest_lock.CountItem("GoldBar")) == 7 and not bool(chest_lock.IsOpen), 120.0,
			"Client never received host-added GoldBar x7 content sync."):
		return
	var ice_before := int(player.CountInventoryItem("IceChest"))
	if _chest_at(anchors["chest_reclaim"]) == null:
		return fail("Client missing chest_reclaim mirror.")
	if not player.HitVoxelWithTool(anchors["chest_reclaim"], "Picksaw"):
		return fail("Client failed to request reclaim of chest_reclaim.")
	if not await _wait_until(func(): return int(net.ChestRemovePacketsReceived) >= 1 and _chest_at(anchors["chest_reclaim"]) == null, 120.0,
			"Client did not observe chest_reclaim removal."):
		return
	if not await _wait_until(func(): return int(net.FindDropByItem("IceChest")) > 0, 120.0,
			"Client never received reclaimed IceChest drop proxy."):
		return
	if int(player.CountInventoryItem("IceChest")) != ice_before:
		return fail("Client chest reclaim changed IceChest inventory count.")

	# 3. Panel door: client open/close, host wire pulse, client wire pulse, reclaim drop.
	phase = "door"
	if not await _wait_until(func(): return _door_at(anchors["door"]) != null, 120.0,
			"Client never received host door A."):
		return
	var door_a = _door_at(anchors["door"])
	if door_a == null or not bool(door_a.IsNetworkProxy) or bool(door_a.IsOpen):
		return fail("Client door A mirror is missing/proxy/open at start.")
	var actor_back: Vector3 = door_a.global_position + Vector3(0.25, 0.75, 0.8)
	if not door_a.UseDoorFrom(world, actor_back):
		return fail("Client failed to request door A open.")
	if not await _wait_until(func(): return bool(door_a.IsOpen) and int(door_a.OpenDirection) == -1, 120.0,
			"Client mirror door A did not open toward -Z."):
		return
	await create_timer(0.35).timeout
	if not door_a.UseDoorFrom(world, actor_back):
		return fail("Client failed to request door A close.")
	if not await _wait_until(func(): return not bool(door_a.IsOpen) and int(net.DoorStateRequestsSent) >= 2, 120.0,
			"Client mirror door A did not close via host."):
		return
	if not await _wait_until(func(): return bool(door_a.IsOpen) and not bool(door_a.AutoOpened), 120.0,
			"Client never received host wired-open door A state."):
		return
	if abs(int(door_a.OpenDirection)) != 1:
		return fail("Client wired-open door A has invalid direction %d." % int(door_a.OpenDirection))
	if not door_a.WireTriggerDoor(world):
		return fail("Client failed to send door A wire pulse request.")
	if not await _wait_until(func(): return not bool(door_a.IsOpen) and int(net.DoorWireRequestsSent) >= 1, 120.0,
			"Client wire pulse did not close door A mirror."):
		return
	var wood_before := int(player.CountInventoryItem("EbonwoodDoor"))
	if not player.HitVoxelWithTool(anchors["door"], "Picksaw"):
		return fail("Client failed to request reclaim of door A.")
	if not await _wait_until(func(): return _door_at(anchors["door"]) == null and int(net.DoorRemovePacketsReceived) >= 1, 120.0,
			"Client did not observe door A reclaim removal."):
		return
	if not await _wait_until(func(): return int(net.FindDropByItem("EbonwoodDoor")) > 0, 120.0,
			"Client never received reclaimed EbonwoodDoor drop proxy."):
		return
	if int(player.CountInventoryItem("EbonwoodDoor")) != wood_before:
		return fail("Client door reclaim changed EbonwoodDoor inventory count.")

	# 4. Boss/enemy/projectile sync, damage and controlled drop pickup.
	phase = "boss_pre_disconnect"
	var boss_id := 0
	var enemy_id := 0
	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		boss_id = int(net.FindProxyByType("KingSlime"))
		enemy_id = int(net.FindProxyByType("GoblinPeon"))
		if boss_id != 0 and enemy_id != 0 and int(net.BossProjectileProxyCount) >= 1:
			break
		await create_timer(0.05).timeout
	if boss_id == 0 or enemy_id == 0:
		return fail("Client never received KingSlime/GoblinPeon proxies (boss=%d enemy=%d)." % [boss_id, enemy_id])
	if int(net.BossProjectileProxyCount) < 1 or int(net.BossProjectileSpawnPacketsReceived) < 1:
		return fail("Client never received host boss hazard projectile mirror.")
	if int(net.GetProxyMaxHealth(enemy_id)) != 60:
		return fail("GoblinPeon proxy max health mismatch: %d." % int(net.GetProxyMaxHealth(enemy_id)))
	if int(net.GetProxyMaxHealth(boss_id)) != 2000:
		return fail("KingSlime proxy max health mismatch: %d." % int(net.GetProxyMaxHealth(boss_id)))
	if int(net.FirstBossProjectileProxyNetId()) == 0:
		return fail("Client boss projectile proxy has no net id.")

	net.RequestEntityDamage(enemy_id, 10, 0, false)
	if not await _wait_until(func(): return net.HasProxy(enemy_id) and int(net.GetProxyHealth(enemy_id)) < 60 and int(net.GetProxyHealth(enemy_id)) > 0, 120.0,
			"Host-authoritative enemy damage did not sync reduced HP to client."):
		return
	await create_timer(0.8).timeout
	net.RequestEntityDamage(enemy_id, 500, 0, false)
	if not await _wait_until(func(): return not net.HasProxy(enemy_id), 120.0,
			"GoblinPeon proxy remained after lethal host-authoritative damage."):
		return

	var boss_hp_start := int(net.GetProxyHealth(boss_id))
	net.RequestEntityDamage(boss_id, 100, 0, false)
	if not await _wait_until(func(): return net.HasProxy(boss_id) and int(net.GetProxyHealth(boss_id)) < boss_hp_start and int(net.GetProxyHealth(boss_id)) > 0, 120.0,
			"Host-authoritative boss damage did not sync reduced HP to client."):
		return
	var boss_hp_before_disconnect := int(net.GetProxyHealth(boss_id))
	await create_timer(0.8).timeout

	var torch_id := 0
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		torch_id = int(net.FindDropByItem("Torch"))
		if torch_id != 0:
			break
		await create_timer(0.05).timeout
	if torch_id == 0:
		return fail("Client never received controlled Torch drop proxy.")
	await create_timer(1.0).timeout
	var torch_before := int(player.CountInventoryItem("Torch"))
	var torch_amount := int(net.GetDropAmount(torch_id))
	if torch_amount != 5:
		return fail("Torch drop proxy amount mismatch: %d." % torch_amount)
	net.RequestDropPickup(torch_id)
	await create_timer(0.4).timeout
	if not net.HasDropProxy(torch_id):
		return fail("Out-of-range Torch pickup removed the drop proxy.")
	if int(player.CountInventoryItem("Torch")) != torch_before:
		return fail("Out-of-range Torch pickup granted items.")
	player.global_position = net.GetDropPosition(torch_id) + Vector3(0.0, 0.4, 0.0)
	await create_timer(0.6).timeout
	var torch_expected := torch_before + torch_amount
	var torch_pickup_deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < torch_pickup_deadline:
		net.RequestDropPickup(torch_id)
		await create_timer(0.15).timeout
		if not net.HasDropProxy(torch_id) or int(player.CountInventoryItem("Torch")) >= torch_expected:
			break
	if not await _wait_until(func(): return not net.HasDropProxy(torch_id), 120.0,
			"Host did not remove Torch drop after valid pickup."):
		return
	if not await _wait_until(func(): return int(player.CountInventoryItem("Torch")) == torch_expected, 120.0,
			"Host-authoritative Torch pickup did not grant expected count."):
		return
	await create_timer(0.5).timeout
	net.RequestDropPickup(torch_id)
	await create_timer(0.4).timeout
	if int(player.CountInventoryItem("Torch")) != torch_expected:
		return fail("Duplicate Torch pickup request granted the drop twice.")

	# 5. Abrupt disconnect with chest_rejoin open, then rejoin restore + post-rejoin actions.
	phase = "disconnect"
	var chest_rejoin = _chest_at(anchors["chest_rejoin"])
	if chest_rejoin == null:
		return fail("Client missing chest_rejoin mirror.")
	player.global_position = world.Terrain.to_global(Vector3(anchors["chest_rejoin"]) + Vector3(-1, -3, 0))
	await process_frame
	ui.OpenChest(chest_rejoin)
	if not await _wait_until(func(): return ui.PlayerInventoryOpen and bool(chest_rejoin.IsOpen) and int(net.ChestLockGrantedCount) >= 1, 120.0,
			"Client could not open chest_rejoin before disconnect."):
		return
	await create_timer(0.5).timeout
	net.Disconnect()
	ui.SetPlayerInventoryOpen(false)
	await create_timer(0.3).timeout
	if int(net.ProxyCount) != 0 or int(net.DropProxyCount) != 0 or int(net.BossProjectileProxyCount) != 0:
		return fail("Client disconnect did not clear network mirrors (proxies=%d drops=%d projectiles=%d)." % [
			int(net.ProxyCount), int(net.DropProxyCount), int(net.BossProjectileProxyCount)])
	await create_timer(1.7).timeout

	phase = "rejoin"
	var err2 = net.JoinServer("127.0.0.1", PORT)
	if err2 != OK:
		return fail("RejoinServer failed: %s" % str(err2))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client rejoin handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return int(net.ChestSnapshotPacketsReceived) >= 1 and int(net.DoorSnapshotPacketsReceived) >= 1, 120.0,
			"Client did not receive rejoin chest/door snapshots."):
		return
	if not await _wait_until(func(): return _rejoin_state_ready(boss_hp_before_disconnect), 120.0,
			"Client rejoin snapshots did not restore chests/doors/entities/projectiles/drops."):
		return

	var rejoin_chest = _chest_at(anchors["chest_rejoin"])
	ui.OpenChest(rejoin_chest)
	if not await _wait_until(func(): return ui.PlayerInventoryOpen and bool(rejoin_chest.IsOpen) and int(net.ChestLockGrantedCount) >= 1, 120.0,
			"Client could not reopen chest_rejoin after rejoin."):
		return
	if int(rejoin_chest.CountItem("Torch")) != 77 or int(rejoin_chest.CountItem("GoldBar")) != 7:
		return fail("Client rejoin chest_rejoin content mismatch (Torch=%d GoldBar=%d)." % [
			int(rejoin_chest.CountItem("Torch")), int(rejoin_chest.CountItem("GoldBar"))])
	await create_timer(0.35).timeout
	ui.SetPlayerInventoryOpen(false)
	if not await _wait_until(func(): return not ui.PlayerInventoryOpen and not bool(rejoin_chest.IsOpen), 120.0,
			"Client could not close chest_rejoin after rejoin."):
		return

	var wood_id := 0
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		wood_id = int(net.FindDropByItem("Wood"))
		if wood_id != 0:
			break
		await create_timer(0.05).timeout
	if wood_id == 0:
		return fail("Client never received offline Wood drop proxy after rejoin.")
	var wood_amount := int(net.GetDropAmount(wood_id))
	if wood_amount != 7:
		return fail("Offline Wood drop proxy amount mismatch: %d." % wood_amount)
	await create_timer(0.9).timeout
	var wood_item_before := int(player.CountInventoryItem("Wood"))
	net.RequestDropPickup(wood_id)
	await create_timer(0.4).timeout
	if not net.HasDropProxy(wood_id) or int(player.CountInventoryItem("Wood")) != wood_item_before:
		return fail("Out-of-range rejoin Wood pickup was accepted or removed the drop.")
	player.global_position = net.GetDropPosition(wood_id) + Vector3(0.0, 0.4, 0.0)
	await create_timer(0.7).timeout
	var wood_expected := wood_item_before + wood_amount
	var wood_pickup_deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < wood_pickup_deadline:
		net.RequestDropPickup(wood_id)
		await create_timer(0.15).timeout
		if not net.HasDropProxy(wood_id) or int(player.CountInventoryItem("Wood")) >= wood_expected:
			break
	if not await _wait_until(func(): return not net.HasDropProxy(wood_id), 120.0,
			"Offline Wood drop was not removed after valid pickup."):
		return
	if not await _wait_until(func(): return int(player.CountInventoryItem("Wood")) == wood_expected, 120.0,
			"Rejoin Wood pickup did not grant expected count."):
		return
	await create_timer(0.4).timeout
	net.RequestDropPickup(wood_id)
	await create_timer(0.3).timeout
	if int(player.CountInventoryItem("Wood")) != wood_expected:
		return fail("Duplicate rejoin Wood pickup granted the drop twice.")

	var boss_id2: int = int(net.FindProxyByType("KingSlime"))
	if boss_id2 == 0:
		return fail("Client missing boss proxy after rejoin.")
	if int(net.GetProxyHealth(boss_id2)) >= boss_hp_before_disconnect:
		return fail("Client boss proxy HP did not reflect offline host damage (prev=%d now=%d)." % [
			boss_hp_before_disconnect, int(net.GetProxyHealth(boss_id2))])
	net.RequestEntityDamage(boss_id2, 9999, 0, false)
	if not await _wait_until(func(): return not net.HasProxy(boss_id2), 120.0,
			"Boss proxy remained after post-rejoin lethal damage."):
		return
	var gold_id := 0
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		gold_id = int(net.FindDropByItem("Solidifier"))
		if gold_id != 0:
			break
		await create_timer(0.05).timeout
	if gold_id == 0 or int(net.GetDropAmount(gold_id)) <= 0:
		return fail("Client never received positive Solidifier boss loot after rejoin kill.")
	if not await _wait_until(func(): return int(net.BossProjectileProxyCount) == 0 and int(net.BossProjectileRemovePacketsReceived) >= 1, 120.0,
			"Persistent boss projectile proxy was not removed after rejoin combat."):
		return

	phase = "done"
	print("MP_SUITE_CLIENT_OK pickups=2 snapshots=%d/%d chests=2 doors=1" % [
		int(net.ChestSnapshotPacketsReceived), int(net.DoorSnapshotPacketsReceived)])
	await create_timer(0.6).timeout
	net.Disconnect()
	await create_timer(0.4).timeout
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_SUITE_%s_FAIL[%s]: %s" % [role.to_upper(), phase, reason])
	if net != null:
		net.Disconnect()
	quit(1)
	return false
