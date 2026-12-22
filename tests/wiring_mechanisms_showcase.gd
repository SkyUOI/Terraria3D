extends SceneTree

# Rendered Vulkan showcase for MECH-WIRING-LOGIC-TELEPORTER:
# 01: Four independent colored wire lines (Red/Blue/Green/Yellow) with Switch/Lever/Detonator
#     sources and lit lamps.
# 02: Logic gates with stacked lamps, faulty lamp, red output pulse, timer, wire bulb and
#     an active pressure plate.
# 03: Bidirectional teleporter pair, inlet/outlet liquid pumps, actuated stone blocks and the
#     full trap row (dart/super dart/flame/spiky/spear/venom dart/snowball/geyser/landmine/explosives).
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var wiring
var ui: Control
var cam: Camera3D
var origin: Vector3i
var floor_top := Vector3.ZERO

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func fit_camera_z(base_z: float) -> float:
	var viewport_size: Vector2 = root.size
	var aspect := viewport_size.x / maxf(viewport_size.y, 1.0)
	return base_z * maxf(1.0, 1.85 / aspect)

func cell(dx: int, dy: int, dz: int) -> Vector3i:
	return origin + Vector3i(dx, dy, dz)

func cell_world(c: Vector3i) -> Vector3:
	return scene.Terrain.to_global(Vector3(c) + Vector3.ONE * 0.5)

func setup_world() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	wiring = world.Wiring
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.set_process(false)
	world.FluidSystem.set_physics_process(false)
	await create_timer(1.2).timeout

	var terrain = world.Terrain
	var p_local: Vector3 = terrain.to_local(player.global_position)
	var floor_x := int(floor(p_local.x))
	var floor_y := int(floor(p_local.y)) + 40
	var floor_z := int(floor(p_local.z))
	player.global_position = terrain.to_global(Vector3(floor_x, floor_y + 2.85, floor_z + 3))
	await create_timer(4.0).timeout
	for _i in range(20):
		await process_frame
	var tool = terrain.get_voxel_tool()
	tool.value = int(scene.GetBlockModel("GrayBrick"))
	tool.do_box(Vector3i(floor_x - 15, floor_y - 3, floor_z - 14), Vector3i(floor_x + 15, floor_y, floor_z + 12))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 15, floor_y + 1, floor_z - 14), Vector3i(floor_x + 15, floor_y + 20, floor_z + 12))
	await create_timer(2.5).timeout
	for _i in range(20):
		await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	origin = Vector3i(floor_x, floor_y + 1, floor_z)
	player.global_position = floor_top + Vector3(0.0, 1.0, -6.0)
	player.velocity = Vector3.ZERO
	player.visible = false
	player.ClearMainInventory()
	for item_id in ["Wire", "Wrench", "BlueWrench", "GreenWrench", "YellowWrench",
		"MulticolorWrench", "WireCutter", "Actuator", "LogicGate_AND", "Teleporter"]:
		player.GiveItem(item_id, 999 if item_id == "Wire" else 1)
	player.SelectItemById("Wire")
	ui.RefreshAllHud()

	var fill := OmniLight3D.new()
	fill.light_color = Color(1.0, 0.93, 0.82)
	fill.light_energy = 1.35
	fill.omni_range = 24.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 4.0, 1.5)

	cam = Camera3D.new()
	cam.fov = 50.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = floor_top + Vector3(0.0, 2.65, fit_camera_z(-5.15))
	cam.look_at(floor_top + Vector3(0.0, 0.62, 1.55), Vector3.UP)
	await create_timer(0.8).timeout
	for _i in range(12):
		await process_frame

func build_four_color_lines() -> void:
	wiring.ClearAll()
	await process_frame
	await process_frame
	var sources := [["Switch", 0], ["Lever", 1], ["Detonator", 2], ["Switch", 3]]
	for color in range(4):
		var dz := color * 2
		var source_type: String = sources[color][0]
		var left := cell(-7, 0, dz)
		var right := cell(7, 0, dz)
		wiring.AddDeviceColored(left, source_type, color)
		for dx in range(-6, 7):
			wiring.PlaceWireColor(cell(dx, 0, dz), color)
		wiring.AddDeviceColored(right, "Lamp", color)
		wiring.TriggerAtColor(left, color)
	await process_frame
	await process_frame

func build_logic_gate_scene() -> void:
	wiring.ClearAll()
	await process_frame
	await process_frame
	# Left AND gate: blue/green switches feed two stacked lamps; red wire feeds output lamp.
	wiring.AddDeviceColored(cell(-6, 1, 3), "Switch", 1)
	for dx in [-5, -4]:
		wiring.PlaceWireColor(cell(dx, 1, 3), 1)
	wiring.AddDeviceColored(cell(-6, 2, 3), "Switch", 2)
	for dx in [-5, -4]:
		wiring.PlaceWireColor(cell(dx, 2, 3), 2)
	wiring.AddDeviceColored(cell(-3, 0, 3), "LogicGate_AND", 0)
	wiring.AddDeviceColored(cell(-3, 1, 3), "LogicGateLamp_Off", 1)
	wiring.AddDeviceColored(cell(-3, 2, 3), "LogicGateLamp_Off", 2)
	for dx in [-2, -1]:
		wiring.PlaceWireColor(cell(dx, 0, 3), 0)
	wiring.AddDeviceColored(cell(0, 0, 3), "Lamp", 0)
	wiring.TriggerAtColor(cell(-6, 1, 3), 1)
	wiring.TriggerAtColor(cell(-6, 2, 3), 2)

	# Right OR gate: pre-lit lamp plus one feed lamp and a faulty purple lamp on top.
	wiring.AddDeviceColored(cell(4, 0, 3), "LogicGate_OR", 0)
	wiring.AddDeviceColored(cell(4, 1, 3), "LogicGateLamp_On", 1)
	wiring.AddDeviceColored(cell(4, 2, 3), "LogicGateLamp_Off", 2)
	wiring.AddDeviceColored(cell(4, 3, 3), "LogicGateLamp_Faulty", 3)
	wiring.PlaceWireColor(cell(4, 3, 3), 3)
	wiring.AddDeviceColored(cell(7, 2, 3), "Switch", 2)
	for dx in [6, 5]:
		wiring.PlaceWireColor(cell(dx, 2, 3), 2)
	for dx in [5, 6]:
		wiring.PlaceWireColor(cell(dx, 0, 3), 0)
	wiring.AddDeviceColored(cell(7, 0, 3), "Lamp", 0)
	wiring.TriggerAtColor(cell(7, 2, 3), 2)

	# Foreground timer -> wire bulb -> lamp, and pressure plate -> lamp while occupied.
	wiring.AddDeviceColored(cell(-7, 0, 0), "Switch", 0)
	for dx in [-6, -5]:
		wiring.PlaceWireColor(cell(dx, 0, 0), 0)
	wiring.AddDeviceColored(cell(-4, 0, 0), "Timer1Second", 0)
	for dx in [-3, -2]:
		wiring.PlaceWireColor(cell(dx, 0, 0), 0)
	wiring.AddDeviceColored(cell(-1, 0, 0), "WireBulb", 0)
	for dx in [0, 1]:
		wiring.PlaceWireColor(cell(dx, 0, 0), 0)
	wiring.AddDeviceColored(cell(2, 0, 0), "Lamp", 0)
	wiring.TriggerAtColor(cell(-7, 0, 0), 0)

	wiring.AddDeviceColored(cell(4, 0, 0), "RedPressurePlate", 0)
	wiring.PlaceWireColor(cell(5, 0, 0), 0)
	wiring.AddDeviceColored(cell(6, 0, 0), "Lamp", 0)
	player.global_position = cell_world(cell(4, 0, 0))
	wiring.AdvanceMechanismsForTest(0.05)
	await process_frame
	await process_frame

func build_teleporter_pump_actuator_scene() -> void:
	player.global_position = floor_top + Vector3(0.0, 1.0, -6.0)
	wiring.ClearAll()
	await process_frame
	await process_frame
	# Teleporter pair (left) with switch and red wire.
	wiring.AddDeviceColored(cell(-8, 0, 2), "Switch", 0)
	wiring.AddDeviceColored(cell(-7, 0, 2), "Teleporter", 0)
	for dx in [-6, -5, -4]:
		wiring.PlaceWireColor(cell(dx, 0, 2), 0)
	wiring.AddDeviceColored(cell(-3, 0, 2), "Teleporter", 0)
	# Inlet/Outlet pumps (right) on the same color circuit.
	wiring.AddDeviceColored(cell(3, 0, 2), "Switch", 0)
	wiring.AddDeviceColored(cell(4, 0, 2), "InletPump", 0)
	for dx in [5, 6, 7]:
		wiring.PlaceWireColor(cell(dx, 0, 2), 0)
	wiring.AddDeviceColored(cell(8, 0, 2), "OutletPump", 0)
	wiring.TriggerAtColor(cell(3, 0, 2), 0)
	wiring.TriggerAtColor(cell(-8, 0, 2), 0)
	# Two stone blocks with actuators (center); the left block is switched inactive.
	var tool = scene.Terrain.get_voxel_tool()
	var stone_model: int = scene.GetBlockModel("Stone")
	var active_cell := cell(0, 0, 2)
	var inactive_cell := cell(1, 0, 2)
	tool.set_voxel(active_cell, stone_model)
	tool.set_voxel(inactive_cell, stone_model)
	wiring.AddDevice(active_cell, "Actuator")
	wiring.AddDeviceColored(inactive_cell, "Actuator", 0)
	wiring.AddDeviceColored(cell(-1, 0, 2), "Switch", 0)
	for c in [cell(-1, 0, 3), cell(0, 0, 3), cell(1, 0, 3)]:
		wiring.PlaceWireColor(c, 0)
	wiring.TriggerAtColor(cell(-1, 0, 2), 0)
	await process_frame
	await process_frame

func build_trap_scene() -> void:
	wiring.ClearAll()
	await process_frame
	await process_frame
	var trap_types := ["DartTrap", "SuperDartTrap", "FlameTrap", "SpikyBallTrap", "SpearTrap",
		"VenomDartTrap", "SnowballLauncher", "GeyserTrap", "LandMine", "Explosives"]
	for i in range(10):
		var dx := -9 + i * 2
		wiring.AddDeviceColored(cell(dx, 0, 2), trap_types[i], 0)
	for dx in range(-9, 10):
		wiring.PlaceWireColor(cell(dx, 0, 3), 0)
	await process_frame
	await process_frame

func run() -> void:
	await setup_world()
	await build_four_color_lines()
	await shot("01_four_color_wire_circuits")
	await build_logic_gate_scene()
	await shot("02_logic_gates_faulty_lamp_timer_plate")
	await build_teleporter_pump_actuator_scene()
	await shot("03_teleporters_pumps_actuators")
	await build_trap_scene()
	await shot("04_trap_row_and_wires")
	print("Wiring mechanisms showcase complete: wires=%d devices=%d" % [
		int(wiring.WireCount), int(wiring.DeviceCount)])
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
