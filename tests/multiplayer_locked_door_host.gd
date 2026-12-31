extends SceneTree

# Multiplayer host half of the locked-door TempleKey regression:
# - host places a LihzahrdDoor, locks it and broadcasts the locked state
# - client without a key cannot unlock it
# - client spends its own TempleKey; host unlocks without consuming host's key
# - unlocked state, hidden lock visual and opened door sync back to client

const PORT := 17853

var world
var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false
var anchor := Vector3i.ZERO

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

func _door_at(anchor_pos: Vector3i):
	for node in get_nodes_in_group("placed_doors"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.VoxelPos == anchor_pos:
			return node
	return null

func _lock_visual(door):
	if door == null:
		return null
	return door.get_node_or_null("DoorHinge/DoorLockVisual") as Node3D

func _lock_visible(door) -> bool:
	var visual = _lock_visual(door)
	return visual != null and visual.visible

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func run_host():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000

	var base := Vector3i((player.global_position / 0.5).floor())
	anchor = base + Vector3i(4, 12, 0)
	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_LOCKED_DOOR_HOST_READY")
	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return

	var tool = world.Terrain.get_voxel_tool()
	for x in range(-1, 3):
		for z in range(-2, 3):
			for y in range(-1, 5):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("StoneBlock", 4 * 2 * 2)
	player.SelectItemById("StoneBlock")
	for x in [0, 1]:
		for y in [-1, 3]:
			if not player.PlaceSelectedBlockAt(anchor + Vector3i(x, y, 0)):
				return fail("Host support failed at %s." % str(anchor + Vector3i(x, y, 0)))
	await create_timer(0.5).timeout

	player.ClearMainInventory()
	player.GiveItem("LihzahrdDoor", 1)
	player.SelectItemById("LihzahrdDoor")
	if not player.PlaceSelectedBlockAt(anchor):
		return fail("Host failed to place LihzahrdDoor.")
	var door = _door_at(anchor)
	if door == null:
		return fail("Host placed LihzahrdDoor but world node is missing.")
	player.ClearMainInventory()
	player.GiveItem("TempleKey", 1)
	if int(player.CountInventoryItem("TempleKey")) != 1:
		return fail("Host could not seed its own TempleKey.")
	door.ApplyDoorLocked(true)
	net.NotifyHostDoorChanged(door)
	if not bool(door.IsDoorLocked):
		return fail("Host door did not enter locked state.")
	if not _lock_visible(door):
		return fail("Host locked door did not show its lock visual.")

	if not await _wait_until(func(): return not bool(door.IsDoorLocked) and int(net.DoorStateRequestsReceived) >= 1, 120.0,
			"Client TempleKey unlock never reached host."):
		return
	if int(player.CountInventoryItem("TempleKey")) != 1:
		return fail("Host TempleKey was consumed by client unlock.")
	if _lock_visible(door):
		return fail("Host lock visual remained after unlock.")

	if not await _wait_until(func(): return bool(door.IsOpen) and int(door.OpenDirection) == -1 and int(net.DoorStateRequestsReceived) >= 2, 120.0,
			"Client door open after unlock never reached host with direction -1."):
		return
	if int(player.CountInventoryItem("TempleKey")) != 1:
		return fail("Host TempleKey changed after client opened unlocked door.")
	if _lock_visible(door):
		return fail("Host lock visual reappeared after opening unlocked door.")

	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0, "Client did not disconnect."):
		return
	print("MP_LOCKED_DOOR_HOST_OK")
	await create_timer(1.0).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_LOCKED_DOOR_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
