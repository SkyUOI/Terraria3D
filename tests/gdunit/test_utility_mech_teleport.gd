extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
	world.get_node("SpawnManager/SpawnTimer").stop()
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
	return [world, player, ui]

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	get_tree().root.push_input(motion, true)

func _assert_near_spawn(player: CharacterBody3D, label: String) -> void:
	assert_bool(absf(player.global_position.x - 0.25) < 0.9 and absf(player.global_position.z - 0.25) < 0.9).override_failure_message(
		"%s expected near spawn x/z 0.25, got %s" % [label, str(player.global_position)]).is_true()

func test_utility_mech_accessories_wire_grid_tooltips_and_teleports() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()

	# Toolbelt (+1 placement block) and Toolbox (+1 placement and tool block).
	assert_bool(absf(float(player.PlacementRangeBonusBlocks)) < 0.001).is_true()
	assert_bool(absf(float(player.ToolRangeBonusBlocks)) < 0.001).is_true()
	player.GiveItem("Toolbelt", 1)
	assert_bool(player.EquipAccessory("Toolbelt")).is_true()
	assert_bool(absf(float(player.PlacementRangeBonusBlocks) - 1.0) < 0.001).override_failure_message(
		"Toolbelt should add +1 placement block").is_true()
	assert_bool(absf(float(player.ToolRangeBonusBlocks)) < 0.001).is_true()
	player.GiveItem("Toolbox", 1)
	assert_bool(player.EquipAccessory("Toolbox")).is_true()
	assert_bool(absf(float(player.PlacementRangeBonusBlocks) - 2.0) < 0.001).override_failure_message(
		"Toolbelt+Toolbox should add +2 placement blocks").is_true()
	assert_bool(absf(float(player.ToolRangeBonusBlocks) - 1.0) < 0.001).override_failure_message(
		"Toolbox should add +1 tool range block").is_true()
	player.SpecialEquip.ClearAccessoriesForTest()
	assert_bool(absf(float(player.PlacementRangeBonusBlocks)) < 0.001).is_true()
	player.ClearMainInventory()

	# Carried Mechanical Ruler / Ruler / Mechanical Lens activation (inventory includes carried).
	assert_bool(player.RulerGridActive).is_false()
	assert_bool(player.RulerLineActive).is_false()
	assert_bool(player.InfoAccMechShowWires).is_false()
	player.GiveItem("LaserRuler", 1)
	assert_bool(player.RulerGridActive).is_true()
	assert_bool(player.RulerLineActive).is_false()
	player.ClearMainInventory()
	player.GiveItem("MechanicalLens", 1)
	assert_bool(player.InfoAccMechShowWires).is_true()
	assert_bool(player.RulerGridActive).is_false()
	player.ClearMainInventory()
	player.GiveItem("Ruler", 1)
	assert_bool(player.RulerLineActive).is_true()
	player.ClearMainInventory()

	# Mechanical Lens improves WiringSystem wire vision; removed lens returns baseline.
	var player_voxel: Vector3 = world.Terrain.to_local(player.global_position)
	var wire_cell := Vector3i(player_voxel.floor() + Vector3(1.0, 4.0, 1.0))
	assert_bool(world.Wiring.PlaceWire(wire_cell)).is_true()
	ui.RefreshMechanicalHudForTest()
	assert_bool(world.Wiring.WireVisionEnhanced).is_false()
	assert_bool(absf(float(world.Wiring.WireVisualScale) - 1.0) < 0.001).is_true()
	player.GiveItem("MechanicalLens", 1)
	ui.RefreshMechanicalHudForTest()
	assert_bool(world.Wiring.WireVisionEnhanced).override_failure_message(
		"Mechanical Lens should enhance wire vision").is_true()
	assert_bool(absf(float(world.Wiring.WireVisualScale) - 1.45) < 0.001).is_true()
	player.ClearMainInventory()
	ui.RefreshMechanicalHudForTest()
	assert_bool(world.Wiring.WireVisionEnhanced).is_false()
	assert_bool(absf(float(world.Wiring.WireVisualScale) - 1.0) < 0.001).is_true()

	# Mechanical Ruler grid overlay: 13x13 cells = 26 lines / 52 vertices on target face.
	player.GiveItem("LaserRuler", 1)
	player.SetRulerGridTargetForTest(Vector3i(player_voxel.floor() + Vector3(0.0, 2.0, 0.0)), Vector3i.UP)
	ui.RefreshMechanicalHudForTest()
	var grid = ui.RulerGridOverlayNode
	assert_object(grid).is_not_null()
	if grid != null:
		assert_bool(grid.visible).override_failure_message("Ruler grid should be visible").is_true()
		assert_int(int(grid.GridLineCount)).is_equal(26)
		assert_int(int(grid.GridVertexCount)).is_equal(52)
		assert_bool(absf(float(grid.GridCellSize) - 0.5) < 0.001).is_true()
		assert_int(int(grid.TargetNormal.y)).is_equal(1)
	player.ClearRulerGridTargetForTest()
	player.ClearMainInventory()
	ui.RefreshMechanicalHudForTest()
	if grid != null:
		assert_bool(grid.visible).is_false()
		assert_int(int(grid.GridVertexCount)).is_equal(0)

	# Shellphone right-click destination cycle: Home->Ocean->Underworld->Spawn->Home.
	player.ClearMainInventory()
	player.GiveItem("Shellphone", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	assert_bool(player.UseAlternateItem()).is_true()
	assert_str(player.SelectedItemIdForTest).is_equal("ShellphoneOcean")
	assert_str(player.LastShellphoneVariant).is_equal("ShellphoneOcean")
	player.UseAlternateItem()
	assert_str(player.SelectedItemIdForTest).is_equal("ShellphoneHell")
	player.UseAlternateItem()
	assert_str(player.SelectedItemIdForTest).is_equal("ShellphoneSpawn")
	player.UseAlternateItem()
	assert_str(player.SelectedItemIdForTest).is_equal("Shellphone")
	assert_int(int(player.ShellphoneCycles)).is_equal(4)
	player.ClearMainInventory()
	player.GiveItem("ShellphoneDummy", 1)
	player.SelectHotbarSlot(0)
	player.UseAlternateItem()
	assert_str(player.SelectedItemIdForTest).is_equal("Shellphone")
	assert_int(int(player.ShellphoneCycles)).is_equal(5)

	# Shellphone tooltip expands vanilla {InputTrigger_ToggleOrOpen} to Right Click.
	player.ClearMainInventory()
	player.GiveItem("Shellphone", 1)
	player.SelectHotbarSlot(0)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.RefreshAllHud()
	await get_tree().process_frame
	var slot := ui.find_child("InvSlot_0", true, false) as Control
	assert_object(slot).is_not_null()
	if slot != null:
		_push_motion(slot.get_global_rect().get_center())
		await get_tree().process_frame
		await get_tree().process_frame
		var tooltip := ui.find_child("Tooltip", true, false) as Control
		var tip_text := str((ui.find_child("TooltipText", true, false) as Label).text)
		assert_bool(tooltip.is_visible_in_tree()).override_failure_message(
			"Shellphone inventory tooltip should appear").is_true()
		assert_bool(tip_text.contains(_tr("Main.Controls.RightClick"))).override_failure_message(
			"Shellphone tooltip missing Right Click: " + tip_text).is_true()
		assert_bool(tip_text.contains("{")).override_failure_message(
			"Shellphone tooltip still has unresolved placeholder: " + tip_text).is_false()
		assert_bool(tip_text.contains(_tr("Items.ItemTooltip.Shellphone").split("\n")[0])).is_true()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame

	# Cell Phone: 90-tick use animation, teleports at itemTime == useTime/2 (45 ticks).
	player.ClearMainInventory()
	player.GiveItem("CellPhone", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.global_position += Vector3(28.0, 6.0, 18.0)
	var cell_start: Vector3 = player.global_position
	player.UseSelectedItem()
	assert_bool(player.PendingRecallItemUse).is_true()
	assert_int(int(player.CellPhoneUses)).is_equal(0)
	assert_bool(player.global_position.distance_to(cell_start) < 0.01).is_true()
	player.AdvanceRecallItemUseForTest(0.5)
	assert_bool(player.PendingRecallItemUse).is_true()
	assert_int(int(player.CellPhoneUses)).is_equal(0)
	assert_bool(player.global_position.distance_to(cell_start) < 0.01).is_true()
	player.AdvanceRecallItemUseForTest(0.3)
	assert_int(int(player.CellPhoneUses)).is_equal(1)
	assert_int(int(player.CountInventoryItem("CellPhone"))).is_equal(1)
	_assert_near_spawn(player, "CellPhone")
	assert_bool(float(player.UseCooldownRemaining) > 0.5).is_true()

	# Shellphone Home / Spawn / Dummy all recall to spawn and increment counter.
	for item_id in ["Shellphone", "ShellphoneSpawn", "ShellphoneDummy"]:
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		player.SelectHotbarSlot(0)
		await get_tree().process_frame
		player.global_position += Vector3(20.0, 4.0, 12.0)
		var before := int(player.ShellphoneUses)
		player.UseSelectedItem()
		assert_bool(player.PendingRecallItemUse).is_true()
		player.AdvanceRecallItemUseForTest(0.8)
		assert_int(int(player.ShellphoneUses)).is_equal(before + 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).is_equal(1)
		_assert_near_spawn(player, str(item_id))

	# Magic Conch / Shellphone (Ocean) teleport into the macro-world ocean band.
	player.ClearMainInventory()
	player.GiveItem("MagicConch", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.global_position += Vector3(-30.0, 0.0, 15.0)
	player.UseSelectedItem()
	player.AdvanceRecallItemUseForTest(0.8)
	assert_int(int(player.MagicConchUses)).is_equal(1)
	assert_bool(player.IsInOceanBiome).override_failure_message(
		"Magic Conch destination should be in ocean band, pos=%s" % str(player.global_position)).is_true()
	assert_bool(player.IsInUnderworldLayer).is_false()
	player.ClearMainInventory()
	player.GiveItem("ShellphoneOcean", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	var shell_before_ocean := int(player.ShellphoneUses)
	player.UseSelectedItem()
	player.AdvanceRecallItemUseForTest(0.8)
	assert_int(int(player.ShellphoneUses)).is_equal(shell_before_ocean + 1)
	assert_bool(player.IsInOceanBiome).is_true()

	# Demon Conch / Shellphone (Underworld) teleport into the Underworld depth layer.
	player.ClearMainInventory()
	player.GiveItem("DemonConch", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	player.AdvanceRecallItemUseForTest(0.8)
	assert_int(int(player.DemonConchUses)).is_equal(1)
	assert_bool(player.IsInUnderworldLayer).override_failure_message(
		"Demon Conch destination should be in Underworld layer, pos=%s" % str(player.global_position)).is_true()
	assert_bool(player.IsInOceanBiome).is_false()
	player.ClearMainInventory()
	player.GiveItem("ShellphoneHell", 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	var shell_before_hell := int(player.ShellphoneUses)
	player.UseSelectedItem()
	player.AdvanceRecallItemUseForTest(0.8)
	assert_int(int(player.ShellphoneUses)).is_equal(shell_before_hell + 1)
	assert_bool(player.IsInUnderworldLayer).is_true()

	player.ClearMainInventory()
	await Helper.dispose_world(self, world)
