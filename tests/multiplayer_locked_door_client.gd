extends SceneTree

# Multiplayer client half of the locked-door TempleKey regression.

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

func _supports_ready() -> bool:
	for x in [0, 1]:
		for y in [-1, 3]:
			if world.GetVoxelModel(anchor + Vector3i(x, y, 0)) == 0:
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
	player.set_physics_process(false)

	var base := Vector3i((player.global_position / 0.5).floor())
	anchor = base + Vector3i(4, 12, 0)
	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return
	if not await _wait_until(_supports_ready, 120.0, "Client never received host locked-door supports."):
		return
	if not await _wait_until(func(): return _door_at(anchor) != null and bool(_door_at(anchor).IsDoorLocked) and _lock_visible(_door_at(anchor)), 120.0,
			"Client never received locked LihzahrdDoor with lock visual."):
		return
	var door = _door_at(anchor)
	if bool(door.IsOpen):
		return fail("Locked door should be closed on client.")
	var actor_back: Vector3 = door.global_position + Vector3(0.25, 0.75, 0.8)

	# Client without a key cannot unlock and must not send a futile use request.
	player.ClearMainInventory()
	if door.UseDoorFrom(world, actor_back):
		return fail("Locked door opened on client without TempleKey.")
	if not bool(door.IsDoorLocked) or not _lock_visible(door):
		return fail("Locked door state changed after failed no-key use.")
	if int(net.DoorStateRequestsSent) != 0:
		return fail("Client sent door use request while lacking TempleKey.")

	# Client spends its own key; host unlocks without spending host's key.
	player.GiveItem("TempleKey", 2)
	if int(player.CountInventoryItem("TempleKey")) != 2:
		return fail("Client could not add two TempleKeys.")
	if not door.UseDoorFrom(world, actor_back):
		return fail("Client failed to request unlock with TempleKey.")
	if int(player.CountInventoryItem("TempleKey")) != 1:
		return fail("Client unlock must consume exactly one local TempleKey.")
	if int(net.DoorStateRequestsSent) < 1:
		return fail("Client unlock did not send ServerRequestDoorUse.")
	if not await _wait_until(func(): return not bool(door.IsDoorLocked) and not _lock_visible(door), 120.0,
			"Host unlock state did not sync back to client."):
		return
	if int(player.CountInventoryItem("TempleKey")) != 1:
		return fail("Client TempleKey count changed during host sync.")

	# Unlocked door now opens on the next interaction and syncs back.
	if not door.UseDoorFrom(world, actor_back):
		return fail("Client failed to open door after unlock sync.")
	if not await _wait_until(func(): return bool(door.IsOpen) and int(door.OpenDirection) == -1, 120.0,
			"Unlocked door did not open toward -Z after unlock."):
		return
	if bool(door.IsDoorLocked) or _lock_visible(door):
		return fail("Opened unlocked door must stay unlocked with hidden lock visual.")

	print("MP_LOCKED_DOOR_CLIENT_OK")
	await create_timer(0.6).timeout
	if is_instance_valid(net):
		net.Disconnect()
	await create_timer(0.4).timeout
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_LOCKED_DOOR_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
