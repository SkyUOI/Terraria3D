extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _reset_state() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)

func _spawn_world() -> Array:
	_reset_state()
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 20
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _base_cell(world: Node, player: CharacterBody3D, x_offset: int = 0) -> Vector3i:
	var local: Vector3 = world.Terrain.to_local(player.global_position)
	return Vector3i(floori(local.x) + x_offset, floori(local.y) + 14, floori(local.z))

func _cell_world(world: Node, cell: Vector3i) -> Vector3:
	return world.Terrain.to_global(Vector3(cell) + Vector3.ONE * 0.5)

func _place_item_for_test(player: CharacterBody3D, item_id: String, cell: Vector3i) -> bool:
	if player.CountInventoryItem(item_id) < 1:
		player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return bool(player.PlaceSelectedBlockAt(cell))

func test_four_color_branches_wrenches_and_cutters() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var base := _base_cell(world, player, 0)

	# Shared switch: red branch to +X, blue branch to +Z, crossing green circuit on one red cell.
	var sw := base
	wiring.AddDeviceColored(sw, "Switch", 0)
	wiring.PlaceWireColor(sw, 1)
	var red_lamp := sw + Vector3i.RIGHT * 4
	var blue_lamp := sw + Vector3i.BACK * 4
	var green_lamp := sw + Vector3i.RIGHT * 2 + Vector3i.BACK * 3
	for step in [1, 2, 3]:
		wiring.PlaceWireColor(sw + Vector3i.RIGHT * step, 0)
	for step in [1, 2, 3]:
		wiring.PlaceWireColor(sw + Vector3i.BACK * step, 1)
	wiring.AddDeviceColored(red_lamp, "Lamp", 0)
	wiring.AddDeviceColored(blue_lamp, "Lamp", 1)
	var crossing := sw + Vector3i.RIGHT * 2
	assert_bool(wiring.PlaceWireColor(crossing, 2)).is_true()
	for step in [1, 2]:
		wiring.PlaceWireColor(crossing + Vector3i.BACK * step, 2)
	wiring.AddDeviceColored(green_lamp, "Lamp", 2)
	assert_int(int(wiring.GetWireColorMask(crossing))).is_equal(5)

	assert_bool(wiring.TriggerAtColor(sw, 1) > 0).is_true()
	assert_bool(wiring.GetDeviceStateAt(blue_lamp)).is_true()
	assert_bool(wiring.GetDeviceStateAt(red_lamp)).is_false()
	assert_bool(wiring.GetDeviceStateAt(green_lamp)).is_false()
	var red_pulses := int(wiring.GetDevicePulseCount(red_lamp))
	var green_pulses := int(wiring.GetDevicePulseCount(green_lamp))

	assert_bool(wiring.TriggerAtColor(sw, 0) > 0).is_true()
	assert_bool(wiring.GetDeviceStateAt(red_lamp)).is_true()
	assert_bool(wiring.GetDeviceStateAt(blue_lamp)).is_true()
	assert_bool(wiring.GetDeviceStateAt(green_lamp)).is_false()
	assert_int(int(wiring.GetDevicePulseCount(green_lamp))).is_equal(green_pulses)

	# Full TriggerAt fires every color present on the source tile (red + blue), not green.
	assert_bool(wiring.TriggerAt(sw) > 0).is_true()
	assert_bool(wiring.GetDeviceStateAt(red_lamp)).is_false()
	assert_bool(wiring.GetDeviceStateAt(blue_lamp)).is_false()
	assert_bool(wiring.GetDeviceStateAt(green_lamp)).is_false()
	assert_int(int(wiring.GetDevicePulseCount(red_lamp))).is_equal(red_pulses + 2)
	assert_int(int(wiring.GetDevicePulseCount(green_lamp))).is_equal(green_pulses)

	# Wrench tools consume Wire items and place the matching wire color.
	var tool_base := base + Vector3i(0, 4, 0)
	var tool_cells := [tool_base, tool_base + Vector3i.RIGHT, tool_base + Vector3i.RIGHT * 2,
		tool_base + Vector3i.RIGHT * 3]
	player.ClearMainInventory()
	player.GiveItem("Wire", 10)
	var expected_wire := 10
	for entry in [["BlueWrench", 1], ["GreenWrench", 2], ["YellowWrench", 3], ["Wrench", 0]]:
		var item_id: String = entry[0]
		var color: int = entry[1]
		var cell: Vector3i = tool_cells[color]
		player.GiveItem(item_id, 1)
		assert_bool(player.SelectItemById(item_id)).override_failure_message(
			"Wrench missing from inventory: " + item_id).is_true()
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"Wrench should place wire: " + item_id).is_true()
		assert_bool(wiring.HasWire(cell, color)).is_true()
		assert_bool(wiring.HasWire(cell, (color + 1) % 4)).is_false()
		expected_wire -= 1
		assert_int(player.CountInventoryItem("Wire")).is_equal(expected_wire)
		# Duplicate wire at the same cell is rejected and consumes nothing.
		if color == 1:
			var before_wire := int(player.CountInventoryItem("Wire"))
			assert_bool(player.PlaceSelectedBlockAt(cell)).is_false()
			assert_int(player.CountInventoryItem("Wire")).is_equal(before_wire)

	# Multicolor wrench cycles Red -> Blue -> Green -> Yellow, consuming one Wire each.
	var multi_base := tool_base + Vector3i.RIGHT * 6
	player.ClearMainInventory()
	player.GiveItem("Wire", 8)
	player.GiveItem("MulticolorWrench", 1)
	player.SelectItemById("MulticolorWrench")
	player.SetMulticolorWrenchColorForTest(0)
	for color in range(4):
		var cell := multi_base + Vector3i.RIGHT * color
		assert_bool(player.PlaceSelectedBlockAt(cell)).is_true()
		assert_bool(wiring.HasWire(cell, color)).is_true()
	assert_int(player.CountInventoryItem("Wire")).is_equal(4)

	# Wire Cutter removes all colored wires from a cell; empty cell returns false.
	var cut_cell := multi_base + Vector3i.BACK
	wiring.PlaceWireColor(cut_cell, 0)
	wiring.PlaceWireColor(cut_cell, 2)
	player.ClearMainInventory()
	player.GiveItem("WireCutter", 1)
	player.SelectItemById("WireCutter")
	assert_bool(player.PlaceSelectedBlockAt(cut_cell)).is_true()
	assert_int(int(wiring.GetWireColorMask(cut_cell))).is_equal(0)
	assert_bool(player.PlaceSelectedBlockAt(cut_cell)).is_false()

	await Helper.dispose_world(self, world)

func test_actuators_toggle_solid_blocks_and_rod() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var base := _base_cell(world, player, 0)
	var tool = world.Terrain.get_voxel_tool()
	var stone_model: int = world.GetBlockModel("Stone")

	# Switch -> red wire -> actuator attached to a stone block.
	var sw := base
	var act := base + Vector3i.RIGHT * 3
	tool.set_voxel(act, stone_model)
	assert_int(int(world.GetVoxelModel(act))).is_equal(stone_model)
	wiring.AddDeviceColored(sw, "Switch", 0)
	wiring.PlaceWireColor(sw + Vector3i.RIGHT, 0)
	wiring.PlaceWireColor(sw + Vector3i.RIGHT * 2, 0)
	wiring.AddDeviceColored(act, "Actuator", 0)

	assert_bool(wiring.TriggerAtColor(sw, 0) > 0).is_true()
	assert_bool(wiring.IsCellInactive(act)).override_failure_message(
		"Actuated block should become inactive").is_true()
	assert_int(int(world.GetVoxelModel(act))).is_equal(0)
	assert_int(int(wiring.ActuatorToggleCount)).is_equal(1)
	assert_bool(wiring.GetDeviceStateAt(act)).is_true()
	# Inactive tile keeps a dimmed translucent ghost visual matching the stored block.
	assert_bool(wiring.HasInactiveVisual(act)).is_true()
	assert_int(int(wiring.InactiveVisualCount)).is_equal(1)
	var ghost = wiring.GetInactiveVisualForTest(act)
	assert_object(ghost).override_failure_message("inactive block ghost visual missing").is_not_null()
	if ghost != null:
		assert_bool(bool(ghost.visible)).is_true()
		assert_object(ghost.mesh).is_not_null()
		assert_bool(ghost.global_position.is_equal_approx(_cell_world(world, act))).override_failure_message(
			"cube ghost should be centered on the cell").is_true()
		var ghost_mat = ghost.material_override as ShaderMaterial
		assert_object(ghost_mat).override_failure_message(
			"inactive ghost should use block_inactive ShaderMaterial").is_not_null()
		if ghost_mat != null:
			assert_str(ghost_mat.shader.resource_path).is_equal("res://src/block_inactive.gdshader")
			assert_float(float(ghost_mat.get_shader_parameter("inactive_tint"))).is_equal_approx(0.4, 0.001)
			assert_float(float(ghost_mat.get_shader_parameter("inactive_alpha"))).is_equal_approx(0.62, 0.001)
			assert_object(ghost_mat.get_shader_parameter("atlas")).override_failure_message(
				"ghost shader must sample the terrain block atlas").is_not_null()
			assert_bool(bool(ghost_mat.get_shader_parameter("light_volume_enabled"))).override_failure_message(
				"ghost shader must receive terrain light volume").is_true()
			assert_bool(bool(ghost_mat.get_shader_parameter("biome_tint_enabled"))).override_failure_message(
				"ghost shader must receive biome tint map").is_true()
			assert_object(ghost_mat.get_shader_parameter("biome_tint_map")).is_not_null()

	assert_bool(wiring.TriggerAtColor(sw, 0) > 0).is_true()
	assert_bool(wiring.IsCellInactive(act)).is_false()
	assert_int(int(world.GetVoxelModel(act))).is_equal(stone_model)
	assert_int(int(wiring.ActuatorToggleCount)).is_equal(2)
	assert_bool(wiring.GetDeviceStateAt(act)).is_false()
	assert_bool(wiring.HasInactiveVisual(act)).is_false()
	assert_int(int(wiring.InactiveVisualCount)).is_equal(0)
	assert_object(wiring.get_node_or_null("InactiveTileGhost_%d_%d_%d" % [act.x, act.y, act.z])).is_null()

	# Actuation Rod toggles all nearby actuators without wiring a pulse.
	var rod_cell := base + Vector3i.LEFT * 4
	var rod_cell2 := base + Vector3i.LEFT * 4 + Vector3i.FORWARD
	tool.set_voxel(rod_cell, stone_model)
	tool.set_voxel(rod_cell2, stone_model)
	wiring.AddDevice(rod_cell, "Actuator")
	wiring.AddDevice(rod_cell2, "Actuator")
	player.ClearMainInventory()
	player.GiveItem("ActuationRod", 1)
	player.SelectItemById("ActuationRod")
	assert_bool(player.PlaceSelectedBlockAt(rod_cell)).is_true()
	assert_bool(wiring.IsCellInactive(rod_cell)).is_true()
	assert_bool(wiring.IsCellInactive(rod_cell2)).is_true()
	assert_int(int(wiring.InactiveBlockCount)).is_equal(2)
	assert_bool(player.PlaceSelectedBlockAt(rod_cell)).is_true()
	assert_bool(wiring.IsCellInactive(rod_cell)).is_false()
	assert_bool(wiring.IsCellInactive(rod_cell2)).is_false()
	assert_int(int(wiring.InactiveBlockCount)).is_equal(0)

	# Leave both rod cells inactive, verify inactive tiles reject block placement,
	# and persist their stored models in world_state.json.
	assert_bool(player.PlaceSelectedBlockAt(rod_cell)).is_true()
	assert_bool(wiring.IsCellInactive(rod_cell)).is_true()
	assert_bool(wiring.IsCellInactive(rod_cell2)).is_true()
	player.ClearMainInventory()
	player.GiveItem("StoneBlock", 1)
	assert_bool(player.SelectItemById("StoneBlock")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(rod_cell)).override_failure_message(
		"block placement must be blocked on an inactive tile").is_false()
	world.SaveAllState()
	await get_tree().process_frame
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var parsed = JSON.parse_string(FileAccess.get_file_as_string(state_path))
	var saved_inactive := {}
	if parsed is Dictionary:
		for entry in parsed.get("InactiveBlocks", []):
			saved_inactive[Vector3i(int(entry.get("X", 0)), int(entry.get("Y", 0)), int(entry.get("Z", 0)))] = int(entry.get("Model", 0))
	assert_int(int(saved_inactive.get(rod_cell, -1))).override_failure_message(
		"Saved InactiveBlocks JSON missing rod_cell stored model").is_equal(stone_model)
	assert_int(int(saved_inactive.get(rod_cell2, -1))).override_failure_message(
		"Saved InactiveBlocks JSON missing rod_cell2 stored model").is_equal(stone_model)

	await Helper.dispose_world(self, world)
	var reloaded: Node = Helper.spawn_world(self)
	get_tree().current_scene = reloaded
	var reloaded_player: CharacterBody3D = reloaded.get_node("Player")
	assert_bool(await Helper.wait_for_player_floor(self, reloaded_player)).is_true()
	var reloaded_wiring = reloaded.Wiring
	assert_bool(reloaded_wiring.IsCellInactive(rod_cell)).override_failure_message(
		"Inactive rod cell must restore on world load").is_true()
	assert_bool(reloaded_wiring.IsCellInactive(rod_cell2)).is_true()
	assert_int(int(reloaded.GetVoxelModel(rod_cell))).is_equal(0)
	assert_int(int(reloaded_wiring.GetInactiveStoredModel(rod_cell))).is_equal(stone_model)
	assert_bool(reloaded_wiring.HasDeviceAt(rod_cell, "Actuator")).is_true()
	assert_bool(reloaded_wiring.GetDeviceStateAt(rod_cell)).is_true()
	assert_bool(reloaded_wiring.HasInactiveVisual(rod_cell)).is_true()
	assert_int(int(reloaded_wiring.InactiveVisualCount)).is_equal(
		int(reloaded_wiring.InactiveBlockCount))
	assert_int(reloaded_wiring.ActuateNear(rod_cell, 1)).is_greater(0)
	assert_bool(reloaded_wiring.IsCellInactive(rod_cell)).is_false()
	assert_bool(reloaded_wiring.HasInactiveVisual(rod_cell)).is_false()
	assert_int(int(reloaded_wiring.InactiveVisualCount)).is_equal(0)
	assert_int(int(reloaded.GetVoxelModel(rod_cell))).override_failure_message(
		"reactivating after reload must restore the stored block model").is_equal(stone_model)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	await Helper.dispose_world(self, reloaded)

func test_actuator_deactivation_rules_match_vanilla() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var base := _base_cell(world, player, 0)
	var tool = world.Terrain.get_voxel_tool()

	# Non-solid blocks (platform tileSolid=false) cannot be deactivated.
	var platform_cell := base + Vector3i.RIGHT * 4
	tool.set_voxel(platform_cell, int(world.GetBlockModel("WoodPlatform")))
	wiring.AddDeviceColored(platform_cell, "Actuator", 0)
	wiring.ActuateNear(platform_cell, 0)
	assert_bool(wiring.IsCellInactive(platform_cell)).override_failure_message(
		"platform must not deactivate").is_false()
	assert_bool(wiring.HasInactiveVisual(platform_cell)).is_false()
	assert_str(str(world.GetVoxelBlockId(platform_cell))).is_equal("WoodPlatform")
	assert_bool(wiring.GetDeviceStateAt(platform_cell)).is_false()

	# Solid Stone still deactivates.
	var stone_cell := base + Vector3i.RIGHT * 5
	tool.set_voxel(stone_cell, int(world.GetBlockModel("Stone")))
	wiring.AddDeviceColored(stone_cell, "Actuator", 0)
	wiring.ActuateNear(stone_cell, 0)
	assert_bool(wiring.IsCellInactive(stone_cell)).is_true()
	assert_int(int(world.GetVoxelModel(stone_cell))).is_equal(0)
	assert_bool(wiring.HasInactiveVisual(stone_cell)).is_true()
	wiring.ActuateNear(stone_cell, 0)
	assert_bool(wiring.IsCellInactive(stone_cell)).is_false()
	assert_bool(wiring.HasInactiveVisual(stone_cell)).is_false()
	assert_int(int(world.GetVoxelModel(stone_cell))).is_equal(int(world.GetBlockModel("Stone")))

	# Shaped block keeps its wedge mesh in the inactive ghost visual.
	var slope_cell := base + Vector3i.RIGHT * 6
	var slope_model: int = int(world.GetBlockModel("Stone", 2))
	tool.set_voxel(slope_cell, slope_model)
	wiring.AddDeviceColored(slope_cell, "Actuator", 0)
	wiring.ActuateNear(slope_cell, 0)
	assert_bool(wiring.IsCellInactive(slope_cell)).is_true()
	var slope_ghost = wiring.GetInactiveVisualForTest(slope_cell)
	assert_object(slope_ghost).is_not_null()
	if slope_ghost != null:
		assert_bool(slope_ghost.mesh is ArrayMesh).override_failure_message(
			"slope ghost should use the shaped ArrayMesh, not a cube box").is_true()
		assert_bool(slope_ghost.global_position.is_equal_approx(
			world.Terrain.to_global(Vector3(slope_cell)))).override_failure_message(
			"shape ghost must be placed at the voxel cell origin").is_true()
	wiring.ActuateNear(slope_cell, 0)
	assert_int(int(world.GetVoxelModel(slope_cell))).is_equal(slope_model)

	await Helper.dispose_world(self, world)

func test_logic_gates_truth_tables_and_faulty_lamp() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var base := _base_cell(world, player, 0)

	# Six-gate truth table (vanilla CheckLogicGate).
	var cases := {
		"LogicGate_AND": [[0, 2, false], [1, 2, false], [2, 2, true], [0, 0, false]],
		"LogicGate_OR": [[0, 2, false], [1, 2, true], [2, 2, true]],
		"LogicGate_NAND": [[0, 2, true], [1, 2, true], [2, 2, false]],
		"LogicGate_NOR": [[0, 2, true], [1, 2, false], [2, 2, false]],
		"LogicGate_XOR": [[0, 2, false], [1, 2, true], [2, 2, false]],
		"LogicGate_NXOR": [[0, 2, true], [1, 2, false], [2, 2, true]],
	}
	for gate_type in cases:
		for row in cases[gate_type]:
			var on: int = row[0]
			var total: int = row[1]
			var expected: bool = row[2]
			assert_bool(bool(wiring.EvaluateGateForTest(str(gate_type), on, total))).override_failure_message(
				"%s on=%d total=%d expected %s" % [str(gate_type), on, total, str(expected)]).is_equal(expected)

	# Functional AND gate: lamps stacked above the gate.
	# Blue wire feeds lamp1 from sw1; green wire feeds lamp2 from sw2; red wire is the gate output.
	var gate := base
	var lamp1 := gate + Vector3i.UP
	var lamp2 := gate + Vector3i.UP * 2
	var sw1 := gate + Vector3i.LEFT * 3 + Vector3i.UP
	var sw2 := gate + Vector3i.LEFT * 3 + Vector3i.UP * 2
	var out_lamp := gate + Vector3i.RIGHT * 3
	wiring.AddDeviceColored(gate, "LogicGate_AND", 0)
	wiring.AddDeviceColored(lamp1, "LogicGateLamp_Off", 1)
	wiring.AddDeviceColored(lamp2, "LogicGateLamp_Off", 2)
	wiring.AddDeviceColored(out_lamp, "Lamp", 0)
	wiring.PlaceWireColor(gate + Vector3i.RIGHT, 0)
	wiring.PlaceWireColor(gate + Vector3i.RIGHT * 2, 0)
	wiring.AddDeviceColored(sw1, "Switch", 1)
	wiring.PlaceWireColor(gate + Vector3i.LEFT * 2 + Vector3i.UP, 1)
	wiring.PlaceWireColor(gate + Vector3i.LEFT + Vector3i.UP, 1)
	wiring.AddDeviceColored(sw2, "Switch", 2)
	wiring.PlaceWireColor(gate + Vector3i.LEFT * 2 + Vector3i.UP * 2, 2)
	wiring.PlaceWireColor(gate + Vector3i.LEFT + Vector3i.UP * 2, 2)

	assert_bool(wiring.TriggerAtColor(sw1, 1) > 0).is_true()
	assert_bool(wiring.GetDeviceStateAt(lamp1)).is_true()
	assert_bool(wiring.GetDeviceStateAt(lamp2)).is_false()
	assert_bool(wiring.GetDeviceStateAt(gate)).is_false()
	assert_bool(wiring.GetDeviceStateAt(out_lamp)).is_false()
	assert_int(int(wiring.GetLogicLastOnCount(gate))).is_equal(1)
	assert_int(int(wiring.GetLogicLastTotalCount(gate))).is_equal(2)
	assert_int(int(wiring.GetDeviceFireCount(gate))).is_equal(0)

	assert_bool(wiring.TriggerAtColor(sw2, 2) > 0).is_true()
	assert_bool(wiring.GetDeviceStateAt(lamp2)).is_true()
	assert_bool(wiring.GetDeviceStateAt(gate)).override_failure_message(
		"AND gate should turn on when both lamps are lit").is_true()
	assert_bool(wiring.GetDeviceStateAt(out_lamp)).override_failure_message(
		"Gate transition off->on should pulse its red output wire").is_true()
	assert_int(int(wiring.GetDeviceFireCount(gate))).is_equal(1)
	assert_int(int(wiring.LogicPulses)).is_greater_equal(1)

	# Turning one input off turns the gate off without firing the output again.
	assert_bool(wiring.TriggerAtColor(sw1, 1) > 0).is_true()
	assert_bool(wiring.GetDeviceStateAt(lamp1)).is_false()
	assert_bool(wiring.GetDeviceStateAt(gate)).is_false()
	assert_bool(wiring.GetDeviceStateAt(out_lamp)).is_true()
	assert_int(int(wiring.GetDeviceFireCount(gate))).is_equal(1)

	# Faulty lamp column: regular lamps below an On/Off pair + wired top faulty lamp.
	var fgate := base + Vector3i.FORWARD * 6
	var flamp_on := fgate + Vector3i.UP
	var flamp_off := fgate + Vector3i.UP * 2
	var flamp_faulty := fgate + Vector3i.UP * 3
	var fsw := fgate + Vector3i.LEFT * 3 + Vector3i.UP * 3
	var fout := fgate + Vector3i.RIGHT * 2
	wiring.AddDeviceColored(fgate, "LogicGate_OR", 0)
	wiring.AddDeviceColored(flamp_on, "LogicGateLamp_On", 1)
	wiring.AddDeviceColored(flamp_off, "LogicGateLamp_Off", 2)
	wiring.AddDeviceColored(flamp_faulty, "LogicGateLamp_Faulty", 3)
	wiring.AddDeviceColored(fout, "Lamp", 0)
	wiring.PlaceWireColor(fgate + Vector3i.RIGHT, 0)
	wiring.AddDeviceColored(fsw, "Switch", 3)
	wiring.PlaceWireColor(fgate + Vector3i.LEFT * 2 + Vector3i.UP * 3, 3)
	wiring.PlaceWireColor(fgate + Vector3i.LEFT + Vector3i.UP * 3, 3)
	wiring.SetLogicRandomSeedForTest(1234)

	for _i in range(20):
		wiring.TriggerAtColor(fsw, 3)
	assert_bool(wiring.IsFaultyLampAt(flamp_faulty)).is_true()
	assert_str(str(wiring.GetDeviceTypeAt(flamp_faulty))).is_equal("LogicGateLamp_Faulty")
	assert_bool(wiring.GetDeviceStateAt(flamp_faulty)).is_false()
	assert_int(int(wiring.GetLogicLastOnCount(fgate))).is_equal(1)
	assert_int(int(wiring.GetLogicLastTotalCount(fgate))).is_equal(2)
	assert_int(int(wiring.FaultyGateEvaluations)).is_greater_equal(20)
	var faulty_pulses := int(wiring.GetDeviceFireCount(fgate))
	assert_int(faulty_pulses).override_failure_message(
		"Faulty lamp pulses should produce probabilistic gate outputs, got %d" % faulty_pulses).is_greater(0)
	assert_int(faulty_pulses).is_less(20)

	await Helper.dispose_world(self, world)

func test_teleporters_pumps_timers_plates_and_traps() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var base := _base_cell(world, player, 0)

	# Bidirectional teleport pads on one red circuit.
	var sw := base
	var pad_a := base + Vector3i.RIGHT * 2
	var pad_b := base + Vector3i.RIGHT * 5
	wiring.AddDeviceColored(sw, "Switch", 0)
	wiring.PlaceWireColor(base + Vector3i.RIGHT, 0)
	wiring.AddDeviceColored(pad_a, "Teleporter", 0)
	wiring.PlaceWireColor(pad_a + Vector3i.RIGHT, 0)
	wiring.PlaceWireColor(pad_a + Vector3i.RIGHT * 2, 0)
	wiring.AddDeviceColored(pad_b, "Teleporter", 0)
	var a_world := _cell_world(world, pad_a)
	var b_world := _cell_world(world, pad_b)
	player.global_position = a_world + Vector3.UP
	assert_bool(wiring.TriggerAtColor(sw, 0) > 0).is_true()
	assert_float(player.global_position.distance_to(b_world + Vector3.UP)).override_failure_message(
		"Teleporter pad A should send player to pad B, got %s vs %s" % [str(player.global_position), str(b_world + Vector3.UP)]).is_less(0.25)
	assert_int(int(wiring.TeleportCount)).is_equal(1)
	assert_bool(wiring.TriggerAtColor(sw, 0) > 0).is_true()
	assert_float(player.global_position.distance_to(a_world + Vector3.UP)).override_failure_message(
		"Teleporter pad B should send player back to pad A").is_less(0.25)
	assert_int(int(wiring.TeleportCount)).is_equal(2)

	# Non-boss entities standing on a pad teleport too.
	player.global_position = _cell_world(world, base + Vector3i.FORWARD * 6)
	world.SpawnManager.SpawnMinion("BlueSlime", a_world + Vector3.UP)
	await get_tree().process_frame
	var pad_enemy = null
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "BlueSlime":
			pad_enemy = node
	if pad_enemy != null:
		pad_enemy.set_physics_process(false)
		pad_enemy.global_position = a_world + Vector3.UP
		wiring.TriggerAtColor(sw, 0)
		assert_float(pad_enemy.global_position.distance_to(b_world + Vector3.UP)).override_failure_message(
			"Teleporter should move entities from pad A to pad B").is_less(0.3)
		assert_int(int(wiring.TeleportCount)).is_equal(3)
		pad_enemy.queue_free()
		await get_tree().process_frame

	# Liquid pumps: inlet extracts simulated water and outlet fills its cell on the same pulse.
	var pump_base := base + Vector3i.BACK * 5
	var psw := pump_base
	var inlet := pump_base + Vector3i.RIGHT * 2
	var outlet := pump_base + Vector3i.RIGHT * 5
	wiring.AddDeviceColored(psw, "Switch", 0)
	wiring.PlaceWireColor(pump_base + Vector3i.RIGHT, 0)
	wiring.AddDeviceColored(inlet, "InletPump", 0)
	wiring.PlaceWireColor(inlet + Vector3i.RIGHT, 0)
	wiring.PlaceWireColor(inlet + Vector3i.RIGHT * 2, 0)
	wiring.AddDeviceColored(outlet, "OutletPump", 0)
	world.FluidSystem.set_physics_process(false)
	var inlet_world := _cell_world(world, inlet)
	var outlet_world := _cell_world(world, outlet)
	assert_bool(world.FluidSystem.AddSimulationSource(inlet_world, 1, 5)).is_true()
	assert_int(int(world.FluidSystem.GetSimulationLevelAt(inlet_world))).is_equal(5)
	assert_bool(wiring.TriggerAtColor(psw, 0) > 0).is_true()
	assert_int(int(world.FluidSystem.GetSimulationLevelAt(outlet_world))).override_failure_message(
		"Inlet pump should fill outlet cell").is_equal(5)
	assert_int(int(world.FluidSystem.GetSimulationLevelAt(inlet_world))).is_equal(0)
	assert_int(int(wiring.PumpTransferEvents)).is_equal(1)
	assert_int(int(wiring.PumpTransferredLevels)).is_equal(5)
	# Outlet partially full only receives capacity and remaining fluid stays at the inlet.
	assert_bool(world.FluidSystem.AddSimulationSource(inlet_world, 1, 3)).is_true()
	world.FluidSystem.SetSimulationCell(outlet, 1, 7)
	wiring.TriggerAtColor(psw, 0)
	assert_int(int(world.FluidSystem.GetSimulationLevelAt(outlet_world))).is_equal(8)
	assert_int(int(world.FluidSystem.GetSimulationLevelAt(inlet_world))).is_equal(2)
	assert_int(int(wiring.PumpTransferredLevels)).is_equal(6)
	world.FluidSystem.SetSimulationCell(outlet, 0, 0)
	wiring.TriggerAtColor(psw, 0)
	assert_int(int(world.FluidSystem.GetSimulationLevelAt(inlet_world))).is_equal(0)
	assert_int(int(world.FluidSystem.GetSimulationLevelAt(outlet_world))).is_equal(2)

	# 1 Second Timer toggles ON from a switch, fires its wire every 60 ticks, and toggles OFF.
	var timer_base := base + Vector3i.FORWARD * 5
	var tsw := timer_base
	var timer := timer_base + Vector3i.RIGHT * 2
	var tlamp := timer_base + Vector3i.RIGHT * 4
	wiring.AddDeviceColored(tsw, "Switch", 0)
	wiring.PlaceWireColor(timer_base + Vector3i.RIGHT, 0)
	wiring.AddDeviceColored(timer, "Timer1Second", 0)
	wiring.PlaceWireColor(timer + Vector3i.RIGHT, 0)
	wiring.AddDeviceColored(tlamp, "Lamp", 0)
	var timer_fires_before := int(wiring.TimerFires)
	wiring.TriggerAtColor(tsw, 0)
	assert_bool(wiring.GetDeviceStateAt(timer)).override_failure_message(
		"Pulsing timer wire should toggle timer on").is_true()
	assert_bool(wiring.GetDeviceStateAt(tlamp)).is_true()
	assert_float(float(wiring.GetTimerRemainingTicks(timer))).is_equal_approx(60.0, 0.5)
	wiring.AdvanceMechanismsForTest(1.02)
	assert_int(int(wiring.TimerFires)).is_greater_equal(timer_fires_before + 1)
	assert_bool(wiring.GetDeviceStateAt(tlamp)).is_false()
	var after_one := int(wiring.TimerFires)
	wiring.AdvanceMechanismsForTest(1.02)
	assert_int(int(wiring.TimerFires)).is_greater_equal(after_one + 1)
	assert_bool(wiring.GetDeviceStateAt(tlamp)).is_true()
	wiring.TriggerAtColor(tsw, 0)
	assert_bool(wiring.GetDeviceStateAt(timer)).is_false()
	var stopped_at := int(wiring.TimerFires)
	wiring.AdvanceMechanismsForTest(3.0)
	assert_int(int(wiring.TimerFires)).is_equal(stopped_at)
	assert_bool(wiring.GetDeviceStateAt(timer)).is_false()

	# Pressure plate toggles its wire while occupied and releases when the player steps off.
	var plate_base := base + Vector3i.BACK * 9
	var plate := plate_base
	var plate_lamp := plate_base + Vector3i.RIGHT * 2
	wiring.AddDeviceColored(plate, "RedPressurePlate", 0)
	wiring.PlaceWireColor(plate_base + Vector3i.RIGHT, 0)
	wiring.AddDeviceColored(plate_lamp, "Lamp", 0)
	var plate_world := _cell_world(world, plate)
	var pulses_before := int(wiring.PressurePlatePulses)
	player.global_position = plate_world
	wiring.AdvanceMechanismsForTest(0.05)
	assert_int(int(wiring.PressurePlatePulses)).is_equal(pulses_before + 1)
	assert_bool(wiring.GetDeviceStateAt(plate)).is_true()
	assert_bool(wiring.GetDeviceStateAt(plate_lamp)).is_true()
	wiring.AdvanceMechanismsForTest(0.05)
	assert_int(int(wiring.PressurePlatePulses)).is_equal(pulses_before + 1)
	player.global_position = plate_world + Vector3(3.0, 0.0, 0.0)
	wiring.AdvanceMechanismsForTest(0.05)
	assert_bool(wiring.GetDeviceStateAt(plate)).is_false()
	assert_int(int(wiring.PressurePlatePulses)).is_equal(pulses_before + 1)
	player.global_position = plate_world
	wiring.AdvanceMechanismsForTest(0.05)
	assert_int(int(wiring.PressurePlatePulses)).is_equal(pulses_before + 2)
	assert_bool(wiring.GetDeviceStateAt(plate_lamp)).is_false()

	# Every trap type spawns a projectile with vanilla damage/speed and cooldown/single-use behavior.
	var specs := {
		"DartTrap": [20, 12.0, 200, false],
		"SuperDartTrap": [40, 12.0, 200, false],
		"FlameTrap": [40, 5.0, 200, false],
		"SpikyBallTrap": [40, 4.0, 300, false],
		"SpearTrap": [60, 8.0, 90, false],
		"VenomDartTrap": [30, 12.0, 200, false],
		"SnowballLauncher": [35, 10.0, 60, false],
		"GeyserTrap": [20, 8.0, 200, false],
		"LandMine": [250, 0.0, 0, true],
		"Explosives": [500, 0.0, 0, true],
	}
	var trap_index := 0
	for trap_type in specs:
		var spec: Array = specs[trap_type]
		var trap_base := base + Vector3i.UP * 2 + Vector3i.RIGHT * (trap_index * 5) + Vector3i.FORWARD * 10
		trap_index += 1
		var t_sw := trap_base
		var trap := trap_base + Vector3i.RIGHT * 2
		wiring.AddDeviceColored(t_sw, "Switch", 0)
		wiring.PlaceWireColor(trap_base + Vector3i.RIGHT, 0)
		wiring.AddDeviceColored(trap, str(trap_type), 0)
		var before_count := get_tree().get_nodes_in_group("magic_projectile").size()
		assert_bool(wiring.TriggerAtColor(t_sw, 0) > 0).is_true()
		await get_tree().process_frame
		var after_list := get_tree().get_nodes_in_group("magic_projectile")
		assert_int(after_list.size()).override_failure_message(
			"%s should spawn one trap projectile" % str(trap_type)).is_equal(before_count + 1)
		assert_int(int(wiring.GetDeviceLastProjectileDamage(trap))).is_equal(int(spec[0]))
		assert_int(int(wiring.LastTrapDamage)).is_equal(int(spec[0]))
		var expected_speed := float(spec[1]) * 0.03125 * 60.0
		assert_float(float(wiring.LastTrapSpeed)).is_equal_approx(expected_speed, 0.01)
		if after_list.size() > 0:
			var proj = after_list.back()
			if trap_type == "GeyserTrap":
				assert_float(float(proj.Velocity.y)).is_greater(0.0)
			assert_int(int(proj.Damage)).is_equal(int(spec[0]))
			proj.queue_free()
		await get_tree().process_frame
		# Immediate second pulse respects trap cooldown / single-use.
		wiring.TriggerAtColor(t_sw, 0)
		await get_tree().process_frame
		assert_int(int(wiring.GetDeviceFireCount(trap))).is_equal(1)
		if bool(spec[3]):
			assert_bool(wiring.IsCellDisabled(trap)).is_true()
		else:
			wiring.AdvanceMechanismsForTest(float(int(spec[2])) / 60.0 + 0.1)
			wiring.TriggerAtColor(t_sw, 0)
			assert_int(int(wiring.GetDeviceFireCount(trap))).is_equal(2)
			for p in get_tree().get_nodes_in_group("magic_projectile"):
				if is_instance_valid(p):
					p.queue_free()
			await get_tree().process_frame

	await Helper.dispose_world(self, world)

func test_wiring_device_item_placement_and_save_colors() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var base := _base_cell(world, player, 0)
	var items := ["Switch", "LogicGate_AND", "Timer1Second", "InletPump", "DartTrap", "Teleporter"]
	player.ClearMainInventory()
	for item_id in items:
		player.GiveItem(str(item_id), 1)
	for i in range(items.size()):
		var item_id: String = items[i]
		var c := base + Vector3i.RIGHT * i
		assert_bool(player.SelectItemById(item_id)).is_true()
		assert_bool(player.PlaceSelectedBlockAt(c)).override_failure_message(
			"Player should place wiring device item: " + item_id).is_true()
		assert_bool(wiring.HasDeviceAt(c, item_id)).is_true()
		assert_int(player.CountInventoryItem(item_id)).is_equal(0)
	# Legacy Switch auto-wires Red; new devices do not create phantom wire grids.
	assert_bool(wiring.HasWire(base, 0)).is_true()
	assert_bool(wiring.HasAnyWire(base + Vector3i.RIGHT)).is_false()
	wiring.PlaceWireColor(base + Vector3i.RIGHT, 1)
	wiring.PlaceWireColor(base + Vector3i.RIGHT * 2, 2)
	wiring.PlaceWireColor(base + Vector3i.RIGHT * 3, 3)

	world.SaveAllState()
	await get_tree().process_frame
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	assert_bool(FileAccess.file_exists(state_path)).is_true()
	if FileAccess.file_exists(state_path):
		var parsed = JSON.parse_string(FileAccess.get_file_as_string(state_path))
		assert_object(parsed).is_not_null()
		if parsed is Dictionary:
			var colors := {}
			for entry in parsed.get("Wires", []):
				colors[int(entry.get("Color", 0))] = true
				if entry.has("X") and int(entry["X"]) == base.x and entry.has("Y") and int(entry["Y"]) == base.y and entry.has("Z") and int(entry["Z"]) == base.z:
					pass
			for color in range(4):
				assert_bool(colors.has(color)).override_failure_message(
					"Saved Wires JSON missing wire color %d" % color).is_true()
			var device_types := {}
			for entry in parsed.get("WiringDevices", []):
				device_types[str(entry.get("DeviceType", ""))] = true
			for item_id in items:
				assert_bool(device_types.has(str(item_id))).override_failure_message(
					"Saved WiringDevices JSON missing " + str(item_id)).is_true()
	await Helper.dispose_world(self, world)


func test_actuator_support_above_blocks_deactivation() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var base := _base_cell(world, player, 0)
	var tool = world.Terrain.get_voxel_tool()
	var stone_model: int = world.GetBlockModel("Stone")

	# Tree trunk directly above prevents deactivating a different block below.
	var trunk_below := base + Vector3i(-4, 0, 0)
	var trunk_cell := trunk_below + Vector3i.UP
	tool.set_voxel(trunk_below, stone_model)
	tool.set_voxel(trunk_cell, int(world.GetBlockModel("Trunk")))
	wiring.AddDeviceColored(trunk_below, "Actuator", 0)
	wiring.ActuateNear(trunk_below, 0)
	assert_bool(wiring.IsCellInactive(trunk_below)).override_failure_message(
		"tree trunk above must block DeActive").is_false()
	assert_int(int(world.GetVoxelModel(trunk_below))).is_equal(stone_model)
	tool.set_voxel(trunk_cell, 0)
	wiring.ActuateNear(trunk_below, 0)
	assert_bool(wiring.IsCellInactive(trunk_below)).is_true()

	# Placed LihzahrdAltar station above (vanilla PreventsActuationUnder tile 237)
	# also blocks DeActive until removed.
	var station_below := base + Vector3i(-6, 0, 0)
	var station_cell := station_below + Vector3i.UP
	tool.set_voxel(station_below, stone_model)
	tool.set_voxel(station_cell, 0)
	var station: Node = player.AddLihzahrdAltarStationForTest(station_cell)
	await get_tree().process_frame
	assert_object(station).is_not_null()
	wiring.AddDeviceColored(station_below, "Actuator", 0)
	wiring.ActuateNear(station_below, 0)
	assert_bool(wiring.IsCellInactive(station_below)).override_failure_message(
		"placed station above must block DeActive").is_false()
	var station_right_below := station_below + Vector3i.RIGHT
	tool.set_voxel(station_right_below, stone_model)
	wiring.AddDeviceColored(station_right_below, "Actuator", 0)
	wiring.ActuateNear(station_right_below, 0)
	assert_bool(wiring.IsCellInactive(station_right_below)).override_failure_message(
		"multi-cell station offset column above must block DeActive").is_false()
	station.queue_free()
	await get_tree().process_frame
	wiring.ActuateNear(station_below, 0)
	assert_bool(wiring.IsCellInactive(station_below)).is_true()

	await Helper.dispose_world(self, world)


func test_actuator_support_matches_inactive_pylons_and_furniture_footprints() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var tool = world.Terrain.get_voxel_tool()
	var stone_model: int = world.GetBlockModel("Stone")
	var base := _base_cell(world, player, 0)
	var area := base + Vector3i(-10, 4, 10)
	for x in range(-5, 14):
		for y in range(-2, 8):
			for z in range(-1, 2):
				tool.set_voxel(area + Vector3i(x, y, z), 0)

	# Vanilla Trees (tile 5) and Cactus (tile 80) are non-solid and cannot be
	# toggled inactive even though 3D uses solid voxel collision for them.
	var trunk_below := area
	var trunk_cell := trunk_below + Vector3i.UP
	var trunk_model: int = world.GetBlockModel("Trunk")
	tool.set_voxel(trunk_below, stone_model)
	tool.set_voxel(trunk_cell, trunk_model)
	wiring.AddDeviceColored(trunk_cell, "Actuator", 0)
	wiring.ActuateNear(trunk_cell, 0)
	assert_bool(wiring.IsCellInactive(trunk_cell)).override_failure_message(
		"tree trunk must not deactivate").is_false()
	assert_int(int(tool.get_voxel(trunk_cell))).is_equal(trunk_model)
	var cactus_cell := area + Vector3i(-2, 0, 0)
	var cactus_model: int = world.GetBlockModel("CactusBlock")
	tool.set_voxel(cactus_cell, cactus_model)
	wiring.AddDeviceColored(cactus_cell, "Actuator", 0)
	wiring.ActuateNear(cactus_cell, 0)
	assert_bool(wiring.IsCellInactive(cactus_cell)).override_failure_message(
		"cactus must not deactivate").is_false()
	assert_int(int(tool.get_voxel(cactus_cell))).is_equal(cactus_model)

	# Vanilla inactive tiles keep active()==true. An inactive tree trunk above must
	# still block DeActive of the block below until the inactive record is cleared.
	wiring.AddDeviceColored(trunk_below, "Actuator", 0)
	wiring.RestoreInactiveBlock(trunk_cell, trunk_model)
	assert_bool(wiring.IsCellInactive(trunk_cell)).is_true()
	assert_bool(wiring.HasInactiveVisual(trunk_cell)).is_true()
	wiring.ActuateNear(trunk_below, 0)
	assert_bool(wiring.IsCellInactive(trunk_below)).override_failure_message(
		"inactive tree trunk above must still block DeActive").is_false()
	wiring.ClearInactiveBlock(trunk_cell)
	assert_bool(wiring.IsCellInactive(trunk_cell)).is_false()
	assert_bool(wiring.HasInactiveVisual(trunk_cell)).is_false()
	wiring.ActuateNear(trunk_below, 0)
	assert_bool(wiring.IsCellInactive(trunk_below)).override_failure_message(
		"clearing the inactive trunk above should allow DeActive").is_true()

	# Pylon tile 597 occupies a 3x4 footprint and blocks every column above it.
	var pylon_cell := area + Vector3i(4, 2, 0)
	var pylon_under := pylon_cell + Vector3i.RIGHT + Vector3i.DOWN
	tool.set_voxel(pylon_under, stone_model)
	wiring.AddDeviceColored(pylon_under, "Actuator", 0)
	var pylon = load("res://src/PlacedPylon.cs").new()
	pylon.PylonType = "Purity"
	pylon.VoxelPos = pylon_cell
	world.add_child(pylon)
	await get_tree().process_frame
	wiring.ActuateNear(pylon_under, 0)
	assert_bool(wiring.IsCellInactive(pylon_under)).override_failure_message(
		"pylon footprint above must block DeActive").is_false()
	pylon.queue_free()
	await get_tree().process_frame
	wiring.ActuateNear(pylon_under, 0)
	assert_bool(wiring.IsCellInactive(pylon_under)).is_true()

	# HatRack (tile 475) blocks across its 3x4 footprint.
	var hat_anchor := area + Vector3i(8, 0, 0)
	for dx in range(-1, 2):
		tool.set_voxel(hat_anchor + Vector3i(dx, -1, 0), stone_model)
		for dy in range(0, 4):
			tool.set_voxel(hat_anchor + Vector3i(dx, dy, 0), 0)
	await get_tree().process_frame
	assert_bool(_place_item_for_test(player, "HatRack", hat_anchor)).override_failure_message(
		"HatRack should place on its 3-wide floor").is_true()
	await get_tree().process_frame
	var hat_under := hat_anchor + Vector3i.RIGHT + Vector3i.DOWN
	wiring.AddDeviceColored(hat_under, "Actuator", 0)
	wiring.ActuateNear(hat_under, 0)
	assert_bool(wiring.IsCellInactive(hat_under)).override_failure_message(
		"HatRack tile 475 footprint above must block DeActive").is_false()

	# Ordinary furniture above (WoodenTable tile 14) is not PreventsActuationUnder
	# and does not fail CanKillTile, so it must not block deactivation below.
	var table_anchor := area + Vector3i(11, 0, 0)
	for dx in range(-1, 2):
		tool.set_voxel(table_anchor + Vector3i(dx, -1, 0), stone_model)
		for dy in range(0, 2):
			tool.set_voxel(table_anchor + Vector3i(dx, dy, 0), 0)
	await get_tree().process_frame
	assert_bool(_place_item_for_test(player, "WoodenTable", table_anchor)).override_failure_message(
		"WoodenTable should place on its 3-wide floor").is_true()
	await get_tree().process_frame
	var table_under := table_anchor + Vector3i.DOWN
	wiring.AddDeviceColored(table_under, "Actuator", 0)
	wiring.ActuateNear(table_under, 0)
	assert_bool(wiring.IsCellInactive(table_under)).override_failure_message(
		"ordinary table above must not block DeActive").is_true()

	await Helper.dispose_world(self, world)


func test_inactive_record_self_heals_when_voxel_replaced() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var base := _base_cell(world, player, 0)
	var tool = world.Terrain.get_voxel_tool()
	var stone_model: int = world.GetBlockModel("Stone")
	var cell := base
	tool.set_voxel(cell, stone_model)
	assert_bool(wiring.AddDeviceColored(cell, "Actuator", 0)).is_true()
	wiring.ActuateNear(cell, 0)
	assert_bool(wiring.IsCellInactive(cell)).is_true()
	assert_bool(wiring.HasInactiveVisual(cell)).is_true()
	# Simulate an external/local voxel edit that supersedes the inactive record.
	tool.set_voxel(cell, stone_model)
	assert_bool(wiring.IsCellInactive(cell)).override_failure_message(
		"non-zero voxel should lazily clear stale inactive state").is_false()
	assert_int(int(wiring.InactiveBlockCount)).is_equal(0)
	assert_bool(wiring.HasInactiveVisual(cell)).is_false()
	await Helper.dispose_world(self, world)

func test_actuator_direct_voxel_edits_notify_block_changes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var base := _base_cell(world, player, 0)
	var tool = world.Terrain.get_voxel_tool()
	var moss = world.MossSystem
	var ore_model: int = int(world.GetBlockModel("MythrilOre"))
	assert_int(ore_model).is_greater(0)
	var sw := base
	var act := base + Vector3i.RIGHT * 3
	tool.set_voxel(act, ore_model)
	wiring.AddDeviceColored(sw, "Switch", 0)
	wiring.PlaceWireColor(sw + Vector3i.RIGHT, 0)
	wiring.PlaceWireColor(sw + Vector3i.RIGHT * 2, 0)
	wiring.AddDeviceColored(act, "Actuator", 0)

	# ToggleActuatedBlock deactivation/re-activation must advance BlockChangeVersion.
	var version_before: int = int(moss.BlockChangeVersion)
	assert_bool(wiring.TriggerAtColor(sw, 0) > 0).is_true()
	assert_bool(wiring.IsCellInactive(act)).is_true()
	assert_int(int(world.GetVoxelModel(act))).is_equal(0)
	assert_int(int(moss.BlockChangeVersion)).override_failure_message(
		"Actuator deactivation should notify MossSystem block changes").is_greater(version_before)
	version_before = int(moss.BlockChangeVersion)
	assert_bool(wiring.TriggerAtColor(sw, 0) > 0).is_true()
	assert_bool(wiring.IsCellInactive(act)).is_false()
	assert_int(int(world.GetVoxelModel(act))).is_equal(ore_model)
	assert_int(int(moss.BlockChangeVersion)).override_failure_message(
		"Actuator re-activation should notify MossSystem block changes").is_greater(version_before)

	# Network snapshot clear restores inactive blocks through direct SetVoxel.
	assert_bool(wiring.TriggerAtColor(sw, 0) > 0).is_true()
	assert_bool(wiring.IsCellInactive(act)).is_true()
	version_before = int(moss.BlockChangeVersion)
	wiring.ClearDevicesAndInactiveForNetworkSnapshot()
	assert_int(int(world.GetVoxelModel(act))).is_equal(ore_model)
	assert_bool(wiring.IsCellInactive(act)).is_false()
	assert_int(int(moss.BlockChangeVersion)).override_failure_message(
		"Snapshot inactive restore should notify MossSystem block changes").is_greater(version_before)

	# RestoreInactiveBlock and ClearAll both write direct voxels and must notify.
	var inactive_cell := base + Vector3i.LEFT * 3
	tool.set_voxel(inactive_cell, ore_model)
	version_before = int(moss.BlockChangeVersion)
	wiring.RestoreInactiveBlock(inactive_cell, ore_model)
	assert_int(int(world.GetVoxelModel(inactive_cell))).is_equal(0)
	assert_bool(wiring.IsCellInactive(inactive_cell)).is_true()
	assert_int(int(moss.BlockChangeVersion)).override_failure_message(
		"RestoreInactiveBlock should notify MossSystem block changes").is_greater(version_before)
	version_before = int(moss.BlockChangeVersion)
	wiring.ClearAll()
	assert_int(int(world.GetVoxelModel(inactive_cell))).is_equal(ore_model)
	assert_bool(wiring.IsCellInactive(inactive_cell)).is_false()
	assert_int(int(moss.BlockChangeVersion)).override_failure_message(
		"ClearAll inactive restore should notify MossSystem block changes").is_greater(version_before)
	await Helper.dispose_world(self, world)

