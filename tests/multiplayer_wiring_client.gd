extends SceneTree

# Client half of WIRING-MP-SYNC: mirrors host topology/pulses, submits valid
# topology/pulse/rod operations, verifies rejection refund/snapshot rollback
# and rejoin snapshot recovery.

const PORT := 17847

var world
var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false
var a := {}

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

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _build_anchors() -> void:
	var base := Vector3i((player.global_position / 0.5).floor())
	var rig := base + Vector3i(8, 16, 0)
	var gate := base + Vector3i(18, 16, 0)
	var c_rig := base + Vector3i(-12, 16, 0)
	var timer := base + Vector3i(40, 16, 0)
	var act := base + Vector3i(52, 16, 0)
	var late := base + Vector3i(62, 16, 0)
	a = {
		"rig_sw": rig,
		"rig_w1": rig + Vector3i.RIGHT,
		"rig_lamp": rig + Vector3i.RIGHT * 2,
		"gate": gate,
		"gate_lamp1": gate + Vector3i.UP,
		"gate_lamp2": gate + Vector3i.UP * 2,
		"gate_sw1": gate + Vector3i.LEFT * 3 + Vector3i.UP,
		"gate_sw2": gate + Vector3i.LEFT * 3 + Vector3i.UP * 2,
		"gate_out1": gate + Vector3i.RIGHT,
		"gate_out2": gate + Vector3i.RIGHT * 2,
		"gate_out_lamp": gate + Vector3i.RIGHT * 3,
		"client_sw": c_rig,
		"client_w": c_rig + Vector3i.RIGHT,
		"client_lamp": c_rig + Vector3i.RIGHT * 2,
		"secret": base + Vector3i(-24, 16, 0),
		"client_only": base + Vector3i(-30, 16, 0),
		"timer_sw": timer,
		"timer_w1": timer + Vector3i.RIGHT,
		"timer_cell": timer + Vector3i.RIGHT * 2,
		"timer_w2": timer + Vector3i.RIGHT * 3,
		"timer_lamp": timer + Vector3i.RIGHT * 4,
		"act_cell": act,
		"late_sw": late,
		"late_w": late + Vector3i.RIGHT,
		"late_lamp": late + Vector3i.RIGHT * 2,
		"ack1": base + Vector3i(-36, 16, 4),
		"ack2": base + Vector3i(-38, 16, 4),
		"ack3": base + Vector3i(-40, 16, 4),
		"ack4": base + Vector3i(-42, 16, 4),
		"ack5": base + Vector3i(-44, 16, 4),
		"ack6": base + Vector3i(-46, 16, 4),
		"cut_cell": base + Vector3i(-48, 16, 4),
	}

func _place_device(item_id: String, cell: Vector3i) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return player.PlaceSelectedBlockAt(cell)

func _place_wires(item_id: String, cells: Array) -> bool:
	player.ClearMainInventory()
	if item_id != "Wire":
		player.GiveItem(item_id, 1)
		player.GiveItem("Wire", 32)
		if not player.SelectItemById(item_id):
			return false
	else:
		player.GiveItem("Wire", 32)
		if not player.SelectItemById("Wire"):
			return false
	for cell in cells:
		if not player.PlaceSelectedBlockAt(cell):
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
	_build_anchors()
	var wiring = world.Wiring
	var rig_sw: Vector3i = a["rig_sw"]
	var rig_w1: Vector3i = a["rig_w1"]
	var rig_lamp: Vector3i = a["rig_lamp"]
	var gate: Vector3i = a["gate"]
	var gate_lamp1: Vector3i = a["gate_lamp1"]
	var gate_lamp2: Vector3i = a["gate_lamp2"]
	var gate_sw1: Vector3i = a["gate_sw1"]
	var gate_sw2: Vector3i = a["gate_sw2"]
	var gate_out1: Vector3i = a["gate_out1"]
	var gate_out2: Vector3i = a["gate_out2"]
	var gate_out_lamp: Vector3i = a["gate_out_lamp"]
	var client_sw: Vector3i = a["client_sw"]
	var client_w: Vector3i = a["client_w"]
	var client_lamp: Vector3i = a["client_lamp"]
	var secret: Vector3i = a["secret"]
	var client_only: Vector3i = a["client_only"]
	var timer_sw: Vector3i = a["timer_sw"]
	var timer_w1: Vector3i = a["timer_w1"]
	var timer_cell: Vector3i = a["timer_cell"]
	var timer_w2: Vector3i = a["timer_w2"]
	var timer_lamp: Vector3i = a["timer_lamp"]
	var act_cell: Vector3i = a["act_cell"]
	var late_sw: Vector3i = a["late_sw"]
	var late_w: Vector3i = a["late_w"]
	var late_lamp: Vector3i = a["late_lamp"]
	var ack1: Vector3i = a["ack1"]
	var ack2: Vector3i = a["ack2"]
	var ack3: Vector3i = a["ack3"]
	var ack4: Vector3i = a["ack4"]
	var ack5: Vector3i = a["ack5"]
	var ack6: Vector3i = a["ack6"]
	var cut_cell: Vector3i = a["cut_cell"]

	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return net.WiringSnapshotPacketsReceived >= 1, 120.0,
			"Client did not receive initial wiring snapshot."):
		return

	# Phase A: mirror host red rig topology and pulse result.
	if not await _wait_until(func(): return wiring.HasDeviceAt(rig_sw, "Switch") and wiring.HasWire(rig_sw, 0) and wiring.HasWire(rig_w1, 0) and wiring.HasWire(rig_lamp, 0) and wiring.HasDeviceAt(rig_lamp, "LogicGateLamp_Off") and wiring.GetDeviceStateAt(rig_sw) and wiring.GetDeviceStateAt(rig_lamp) and wiring.GetDevicePulseCount(rig_lamp) >= 1 and net.WiringOperationPacketsReceived >= 3 and net.WiringStatePacketsReceived >= 1, 120.0,
			"Client did not mirror host rig topology/pulse."):
		return

	# Client builds its own red rig via Player placement; host validates/broadcasts.
	var ops_before := int(net.WiringOperationRequestsSent)
	if not _place_device("Switch", client_sw):
		return fail("Client failed to place client switch.")
	if not _place_wires("Wire", [client_w, client_lamp]):
		return fail("Client failed to place client red wires.")
	if not _place_device("LogicGateLamp_Off", client_lamp):
		return fail("Client failed to place client lamp.")
	if not wiring.HasDeviceAt(client_sw, "Switch") or not wiring.HasWire(client_lamp, 0) or not wiring.HasDeviceAt(client_lamp, "LogicGateLamp_Off"):
		return fail("Client local optimistic topology missing.")
	if net.WiringOperationRequestsSent < ops_before + 4:
		return fail("Client topology did not send 4 wiring operation requests.")
	if not await _wait_until(func(): return net.WiringOperationAcceptancesReceived >= 4, 120.0,
			"Host never accepted client wiring topology ops (accept=%d)." % net.WiringOperationAcceptancesReceived):
		return
	if not wiring.HasDeviceAt(client_sw, "Switch") or not wiring.HasWire(client_w, 0) or not wiring.HasWire(client_lamp, 0):
		return fail("Client topology diverged after acceptance.")
	var pulse_before := int(net.WiringPulseRequestsSent)
	if wiring.TriggerAtColor(client_sw, 0) <= 0:
		return fail("Client failed to dispatch wiring pulse request.")
	if net.WiringPulseRequestsSent < pulse_before + 1:
		return fail("Client pulse request did not increment counter.")
	if not await _wait_until(func(): return wiring.GetDeviceStateAt(client_lamp) and wiring.GetDevicePulseCount(client_lamp) >= 1, 120.0,
			"Client never received host-authoritative client rig pulse state."):
		return
	if not await _place_wires("Wire", [ack1]):
		return fail("Client failed to place ack1 wire.")

	# Phase B: mirror AND gate topology, intermediate blue state, then final green state.
	if not await _wait_until(func(): return wiring.HasDeviceAt(gate, "LogicGate_AND") and wiring.HasDeviceAt(gate_lamp1, "LogicGateLamp_Off") and wiring.HasDeviceAt(gate_lamp2, "LogicGateLamp_Off") and wiring.HasDeviceAt(gate_sw1, "Switch") and wiring.HasDeviceAt(gate_sw2, "Switch") and wiring.HasDeviceAt(gate_out_lamp, "LogicGateLamp_Off") and wiring.HasWire(gate_sw1, 1) and wiring.HasWire(gate_lamp1, 1) and wiring.HasWire(gate_sw2, 2) and wiring.HasWire(gate_lamp2, 2) and wiring.HasWire(gate, 0) and wiring.HasWire(gate_out_lamp, 0), 120.0,
			"Client did not mirror AND gate topology."):
		return
	if not await _wait_until(func(): return wiring.GetDeviceStateAt(gate_lamp1) and not wiring.GetDeviceStateAt(gate_lamp2) and not wiring.GetDeviceStateAt(gate) and not wiring.GetDeviceStateAt(gate_out_lamp) and wiring.GetDevicePulseCount(gate_lamp1) >= 1, 120.0,
			"Client did not mirror AND gate intermediate blue state."):
		return
	if not await _place_wires("Wire", [ack2]):
		return fail("Client failed to place ack2 wire.")
	if not await _wait_until(func(): return wiring.GetDeviceStateAt(gate_lamp1) and wiring.GetDeviceStateAt(gate_lamp2) and wiring.GetDeviceStateAt(gate) and wiring.GetDeviceStateAt(gate_out_lamp) and wiring.GetDeviceFireCount(gate) >= 1 and wiring.GetDevicePulseCount(gate_lamp2) >= 1, 120.0,
			"Client did not mirror AND gate final green state."):
		return
	if not await _place_wires("Wire", [ack3]):
		return fail("Client failed to place ack3 wire.")

	# Phase C: host raw secret wire causes duplicate placement rejection + snapshot rollback/refund.
	if not await _wait_until(func(): return not wiring.GetDeviceStateAt(rig_sw) and not wiring.GetDeviceStateAt(rig_lamp) and wiring.GetDevicePulseCount(rig_lamp) >= 2, 120.0,
			"Client did not mirror host rig second pulse before duplicate test."):
		return
	player.ClearMainInventory()
	player.GiveItem("Wire", 1)
	if not player.SelectItemById("Wire"):
		return fail("Client could not select Wire for duplicate attempt.")
	if not player.PlaceSelectedBlockAt(secret):
		return fail("Client optimistic duplicate wire placement failed locally.")
	if int(player.CountInventoryItem("Wire")) != 0:
		return fail("Client duplicate attempt did not consume Wire before rejection.")
	if not await _wait_until(func(): return net.WiringOperationRejectionsReceived >= 1 and wiring.HasWire(secret, 0) and int(player.CountInventoryItem("Wire")) == 1, 120.0,
			"Client duplicate wire was not rejected/refunded/synced (rej=%d has=%s wire=%d)." % [net.WiringOperationRejectionsReceived, str(wiring.HasWire(secret, 0)), int(player.CountInventoryItem("Wire"))]):
		return
	if not await _place_wires("Wire", [ack4]):
		return fail("Client failed to place ack4 wire.")

	# Phase D: mirror timer initial state, then host fire/off; client must never advance timers locally.
	if not await _wait_until(func(): return wiring.HasDeviceAt(timer_sw, "Switch") and wiring.HasDeviceAt(timer_cell, "Timer1Second") and wiring.HasDeviceAt(timer_lamp, "LogicGateLamp_Off") and wiring.HasWire(timer_w1, 0) and wiring.HasWire(timer_cell, 0) and wiring.HasWire(timer_w2, 0) and wiring.HasWire(timer_lamp, 0) and wiring.GetDeviceStateAt(timer_cell) and wiring.GetDeviceStateAt(timer_lamp), 120.0,
			"Client did not mirror timer topology/initial pulse state."):
		return
	if not await _wait_until(func(): return not wiring.GetDeviceStateAt(timer_lamp) and wiring.GetDevicePulseCount(timer_lamp) >= 2 and not wiring.GetDeviceStateAt(timer_cell), 120.0,
			"Client did not mirror host timer fire/disable state."):
		return
	if int(wiring.TimerFires) != 0:
		return fail("Client locally advanced timers during multiplayer (TimerFires=%d)." % int(wiring.TimerFires))
	if not await _place_wires("Wire", [ack5]):
		return fail("Client failed to place ack5 wire.")

	# Phase E: actuator block and client-origin Actuation Rod operation.
	if not await _wait_until(func(): return world.GetVoxelModel(act_cell) != 0 and wiring.HasDeviceAt(act_cell, "Actuator"), 120.0,
			"Client never received actuator block/device."):
		return
	player.ClearMainInventory()
	player.GiveItem("ActuationRod", 1)
	if not player.SelectItemById("ActuationRod"):
		return fail("Client could not select ActuationRod.")
	var op_before := int(net.WiringOperationRequestsSent)
	if not player.PlaceSelectedBlockAt(act_cell):
		return fail("Client ActuationRod placement failed.")
	if net.WiringOperationRequestsSent < op_before + 1:
		return fail("Client ActuationRod did not send rod operation request.")
	if not await _wait_until(func(): return wiring.IsCellInactive(act_cell) and wiring.GetDeviceStateAt(act_cell) and world.GetVoxelModel(act_cell) == 0, 120.0,
			"Client did not mirror host actuator toggle."):
		return
	if not await _place_wires("Wire", [ack6]):
		return fail("Client failed to place ack6 wire.")

	# Client wire placement + WireCutter path is accepted by host and converges.
	if not await _place_wires("Wire", [cut_cell]):
		return fail("Client failed to place cut-table wire.")
	if not wiring.HasAnyWire(cut_cell):
		return fail("Client cut-table wire missing before cut.")
	player.ClearMainInventory()
	player.GiveItem("WireCutter", 1)
	if not player.SelectItemById("WireCutter"):
		return fail("Client could not select WireCutter.")
	if not player.PlaceSelectedBlockAt(cut_cell):
		return fail("Client WireCutter placement failed.")
	if wiring.HasAnyWire(cut_cell):
		return fail("Client WireCutter did not remove local wire.")
	if not await _wait_until(func(): return net.WiringOperationAcceptancesReceived >= 12, 120.0,
			"Host did not accept client wire cutter operation (accept=%d)." % net.WiringOperationAcceptancesReceived):
		return

	# Phase F: local-only wire is cleared by rejoin snapshot, which also restores late topology/state.
	if not wiring.PlaceWireColor(client_only, 3):
		return fail("Client failed to place local-only wire before disconnect.")
	await process_frame
	net.Disconnect()
	await create_timer(0.8).timeout
	err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("RejoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client rejoin handshake/world info did not complete."):
		return
	if not await _wait_until(func(): return net.WiringSnapshotPacketsReceived >= 1, 120.0,
			"Client did not receive rejoin wiring snapshot."):
		return
	if not await _wait_until(func(): return not wiring.HasAnyWire(client_only) and not wiring.HasAnyWire(cut_cell) and wiring.HasDeviceAt(late_sw, "Switch") and wiring.HasWire(late_sw, 0) and wiring.HasWire(late_w, 0) and wiring.HasWire(late_lamp, 0) and wiring.HasDeviceAt(late_lamp, "LogicGateLamp_Off") and wiring.GetDeviceStateAt(late_sw) and wiring.GetDeviceStateAt(late_lamp) and wiring.GetDeviceStateAt(gate_lamp1) and wiring.GetDeviceStateAt(gate_lamp2) and wiring.GetDeviceStateAt(gate) and wiring.GetDeviceStateAt(gate_out_lamp) and wiring.GetDeviceFireCount(gate) >= 1 and not wiring.GetDeviceStateAt(rig_sw) and not wiring.GetDeviceStateAt(rig_lamp) and wiring.GetDevicePulseCount(rig_lamp) >= 2 and wiring.GetDeviceStateAt(client_lamp) and wiring.GetDevicePulseCount(client_lamp) >= 1 and not wiring.GetDeviceStateAt(timer_lamp) and wiring.GetDevicePulseCount(timer_lamp) >= 2 and not wiring.GetDeviceStateAt(timer_cell) and wiring.IsCellInactive(act_cell) and wiring.GetDeviceStateAt(act_cell) and world.GetVoxelModel(act_cell) == 0 and wiring.HasWire(secret, 0), 120.0,
			"Rejoin wiring snapshot did not restore host topology/states."):
		return
	if int(wiring.TimerFires) != 0:
		return fail("Client timer counter changed before rejoin verification.")
	print("MP_WIRING_CLIENT_OK")
	await create_timer(0.9).timeout
	if is_instance_valid(net):
		net.Disconnect()
	await create_timer(0.4).timeout
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_WIRING_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
