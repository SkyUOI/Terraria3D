extends SceneTree

# Host half of WIRING-MP-SYNC: host-authoritative wiring topology,
# pulses, logic gates, timers, actuators, rejection rollback and snapshots.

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

func run_host():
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
	var client_lamp: Vector3i = a["client_lamp"]
	var secret: Vector3i = a["secret"]
	var timer_sw: Vector3i = a["timer_sw"]
	var timer_w1: Vector3i = a["timer_w1"]
	var timer_cell: Vector3i = a["timer_cell"]
	var timer_w2: Vector3i = a["timer_w2"]
	var timer_lamp: Vector3i = a["timer_lamp"]
	var act_cell: Vector3i = a["act_cell"]
	var cut_cell: Vector3i = a["cut_cell"]
	var late_sw: Vector3i = a["late_sw"]
	var late_w: Vector3i = a["late_w"]
	var late_lamp: Vector3i = a["late_lamp"]

	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_WIRING_HOST_READY")
	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return

	# Phase A: host builds a red switch -> wire -> logic-gate-lamp circuit via Player placement.
	if not _place_device("Switch", rig_sw):
		return fail("Host failed to place rig switch.")
	if not _place_wires("Wire", [rig_w1, rig_lamp]):
		return fail("Host failed to place rig red wires.")
	if not _place_device("LogicGateLamp_Off", rig_lamp):
		return fail("Host failed to place rig lamp.")
	if wiring.TriggerAtColor(rig_sw, 0) <= 0:
		return fail("Host rig pulse did not trigger.")
	if not wiring.GetDeviceStateAt(rig_sw) or not wiring.GetDeviceStateAt(rig_lamp):
		return fail("Host rig switch/lamp state invalid after pulse.")
	if wiring.GetDevicePulseCount(rig_lamp) != 1:
		return fail("Host rig lamp pulse count expected 1, got %d." % wiring.GetDevicePulseCount(rig_lamp))
	if net.WiringOperationPacketsSent < 3:
		return fail("Host did not broadcast rig topology operations.")
	if net.WiringStatePacketsSent < 1:
		return fail("Host did not broadcast rig pulse state.")

	# Wait for client topology (3 ops) + client pulse #1 + client ack1 (op #4).
	if not await _wait_until(func(): return net.WiringOperationRequestsReceived >= 5 and net.WiringPulseRequestsReceived >= 1 and wiring.GetDeviceStateAt(client_lamp) and wiring.HasDeviceAt(a["client_sw"], "Switch"), 120.0,
			"Host never received client wiring topology/pulse/ack1 (ops=%d pulses=%d)." % [net.WiringOperationRequestsReceived, net.WiringPulseRequestsReceived]):
		return

	# Phase B: host builds AND gate topology via Player placement and fires blue -> intermediate state.
	if not _place_device("LogicGate_AND", gate):
		return fail("Host failed to place AND gate.")
	if not _place_device("LogicGateLamp_Off", gate_lamp1) or not _place_device("LogicGateLamp_Off", gate_lamp2):
		return fail("Host failed to place gate lamps.")
	if not _place_device("Switch", gate_sw1) or not _place_device("Switch", gate_sw2):
		return fail("Host failed to place gate switches.")
	if not _place_device("LogicGateLamp_Off", gate_out_lamp):
		return fail("Host failed to place gate output lamp.")
	if not _place_wires("BlueWrench", [gate_sw1, gate_sw1 + Vector3i.RIGHT, gate_sw1 + Vector3i.RIGHT * 2, gate_lamp1]):
		return fail("Host failed to place blue gate wires.")
	if not _place_wires("GreenWrench", [gate_sw2, gate_sw2 + Vector3i.RIGHT, gate_sw2 + Vector3i.RIGHT * 2, gate_lamp2]):
		return fail("Host failed to place green gate wires.")
	if not _place_wires("Wire", [gate, gate_out1, gate_out2, gate_out_lamp]):
		return fail("Host failed to place red gate output wires.")
	if not wiring.HasWire(gate_sw1, 1) or not wiring.HasWire(gate_sw2, 2) or not wiring.HasWire(gate, 0):
		return fail("Host gate colored wires missing.")
	if wiring.TriggerAtColor(gate_sw1, 1) <= 0:
		return fail("Host blue gate pulse did not trigger.")
	if not wiring.GetDeviceStateAt(gate_lamp1) or wiring.GetDeviceStateAt(gate_lamp2) or wiring.GetDeviceStateAt(gate):
		return fail("Host AND gate intermediate state expected lamp1 on, lamp2/off gate off.")
	if wiring.GetDeviceStateAt(gate_out_lamp):
		return fail("Host AND gate output lamp should stay off with one input.")
	if not await _wait_until(func(): return net.WiringOperationRequestsReceived >= 6, 120.0,
			"Client never acked blue gate intermediate state."):
		return

	if wiring.TriggerAtColor(gate_sw2, 2) <= 0:
		return fail("Host green gate pulse did not trigger.")
	if not wiring.GetDeviceStateAt(gate_lamp1) or not wiring.GetDeviceStateAt(gate_lamp2) or not wiring.GetDeviceStateAt(gate):
		return fail("Host AND gate should be on after both inputs.")
	if not wiring.GetDeviceStateAt(gate_out_lamp):
		return fail("Host AND gate output lamp should turn on after both inputs.")
	if wiring.GetDeviceFireCount(gate) != 1:
		return fail("Host AND gate should fire once, got %d." % wiring.GetDeviceFireCount(gate))
	if not await _wait_until(func(): return net.WiringOperationRequestsReceived >= 7, 120.0,
			"Client never acked green gate final state."):
		return

	# Phase C: raw host-only wire; host pulses rig off to signal client duplicate attempt.
	if not wiring.PlaceWireColor(secret, 0):
		return fail("Host failed to place raw secret wire.")
	if wiring.TriggerAtColor(rig_sw, 0) <= 0:
		return fail("Host second rig pulse did not trigger.")
	if wiring.GetDeviceStateAt(rig_lamp):
		return fail("Host second rig pulse should toggle rig lamp off.")
	# Client duplicate wire request is rejected (#7); then client ack4 (#8).
	if not await _wait_until(func(): return net.WiringOperationRejectionsSent >= 1 and net.WiringOperationRequestsReceived >= 9, 120.0,
			"Host did not reject duplicate wire and receive ack4 (rej=%d ops=%d)." % [net.WiringOperationRejectionsSent, net.WiringOperationRequestsReceived]):
		return
	if not wiring.HasWire(secret, 0):
		return fail("Host lost its raw secret wire after rejection.")

	# Phase D: timer topology + pulse; host advances timer and mirrors state.
	if not _place_device("Switch", timer_sw):
		return fail("Host failed to place timer switch.")
	if not _place_device("Timer1Second", timer_cell):
		return fail("Host failed to place 1s timer.")
	if not _place_device("LogicGateLamp_Off", timer_lamp):
		return fail("Host failed to place timer lamp.")
	if not _place_wires("Wire", [timer_w1, timer_cell, timer_w2, timer_lamp]):
		return fail("Host failed to place timer wires.")
	if wiring.TriggerAtColor(timer_sw, 0) <= 0:
		return fail("Host timer pulse did not trigger.")
	if not wiring.GetDeviceStateAt(timer_cell) or not wiring.GetDeviceStateAt(timer_lamp):
		return fail("Host timer/lamp should be on after initial pulse.")
	if not await _wait_until(func(): return wiring.TimerFires >= 1 and not wiring.GetDeviceStateAt(timer_lamp), 120.0,
			"Host timer never fired and toggled lamp off."):
		return
	# Disable timer deterministically after one fire so client verification is not raced by the next cycle.
	wiring.SetDeviceState(timer_cell, false)
	net.NotifyHostWiringStateChanged()
	if not await _wait_until(func(): return net.WiringOperationRequestsReceived >= 10, 120.0,
			"Client never acked timer fire state."):
		return

	# Phase E: actuator + block; host mirrors client Actuation Rod operation.
	if not _place_device("StoneBlock", act_cell):
		return fail("Host failed to place actuator block.")
	await process_frame
	if not _place_device("Actuator", act_cell):
		return fail("Host failed to place actuator.")
	if not await _wait_until(func(): return wiring.IsCellInactive(act_cell) and wiring.GetDeviceStateAt(act_cell) and net.WiringOperationRequestsReceived >= 12, 120.0,
			"Host never applied client rod or received ack6 (inactive=%s ops=%d)." % [str(wiring.IsCellInactive(act_cell)), net.WiringOperationRequestsReceived]):
		return
	if world.GetVoxelModel(act_cell) != 0:
		return fail("Host actuated block voxel should be air.")
	if not await _wait_until(func(): return net.WiringOperationRequestsReceived >= 14 and not wiring.HasAnyWire(cut_cell), 120.0,
			"Host never applied client wire cutter (ops=%d)." % net.WiringOperationRequestsReceived):
		return

	# Phase F: client disconnects, host adds late topology + pulse, rejoin snapshot restores it.
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0, "Client did not disconnect."):
		return
	if not _place_device("Switch", late_sw):
		return fail("Host failed to place late switch.")
	if not _place_wires("Wire", [late_w, late_lamp]):
		return fail("Host failed to place late wires.")
	if not _place_device("LogicGateLamp_Off", late_lamp):
		return fail("Host failed to place late lamp.")
	if wiring.TriggerAtColor(late_sw, 0) <= 0 or not wiring.GetDeviceStateAt(late_lamp):
		return fail("Host late pulse did not activate late lamp.")
	if net.WiringSnapshotPacketsSent < 1:
		return fail("Host did not send initial wiring snapshot.")
	if not await _wait_until(func(): return net.ServerHelloCount >= 2 and net.RemotePlayerCount >= 1, 120.0,
			"Client did not rejoin host."):
		return
	if not await _wait_until(func(): return net.WiringSnapshotPacketsSent >= 2, 120.0,
			"Host did not send rejoin wiring snapshot."):
		return
	if not await _wait_until(func(): return net.RemotePlayerCount == 0, 120.0, "Client did not finish rejoin verification."):
		return
	print("MP_WIRING_HOST_OK states=%d snapshots=%d" % [net.WiringStatePacketsSent, net.WiringSnapshotPacketsSent])
	await create_timer(0.8).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_WIRING_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
