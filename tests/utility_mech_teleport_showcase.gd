extends SceneTree

# Rendered Vulkan showcase for COM-UTILITY-MECH-TELEPORT-BATCH:
# 01 Mechanical Ruler 3D grid + Mechanical Lens enhanced wires (+ Ruler measure readout).
# 02 Inventory: Toolbelt/Toolbox/Mechanical Ruler/Mechanical Lens/Cell Phone/Shellphone tooltip.
# 03 Shellphone tooltip with expanded Right Click destination toggle text.
# 04 Magic Conch teleport into macro-world ocean band.
# 05 Demon Conch teleport into the Underworld depth layer.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	root.push_input(motion, true)

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _ground_cell(world_node: Node, world_pos: Vector3) -> Vector3i:
	var local: Vector3 = world_node.Terrain.to_local(world_pos)
	var cell := Vector3i(local.floor())
	for _i in range(24):
		if world_node.GetVoxelBlockId(cell) != "Air":
			return cell
		cell += Vector3i.DOWN
	return Vector3i(local.floor())

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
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
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(2.0).timeout
	await process_frame

	# Equip Toolbelt + Toolbox to verify live range bonus while also showing item icons.
	player.ClearMainInventory()
	player.GiveItem("Toolbelt", 1)
	player.GiveItem("Toolbox", 1)
	player.EquipAccessory("Toolbelt")
	player.EquipAccessory("Toolbox")
	var placement_bonus := float(player.PlacementRangeBonusBlocks)
	var tool_bonus := float(player.ToolRangeBonusBlocks)

	# Aim camera at the ground ahead, then place a row of wires on top of it.
	var camera := root.get_camera_3d()
	var forward := -camera.global_basis.z
	var flat := Vector3(forward.x, 0.0, forward.z)
	if flat.length() < 0.01:
		flat = Vector3.FORWARD
	flat = flat.normalized()
	var aim_point := player.global_position + flat * 3.2 + Vector3.DOWN * 1.0
	camera.look_at(aim_point, Vector3.UP)
	await process_frame
	await process_frame
	var ground_cell := _ground_cell(world, aim_point)
	var wire_offsets := [
		Vector3i(1, 1, 0), Vector3i(2, 1, 0), Vector3i(3, 1, 0),
		Vector3i(1, 1, 1), Vector3i(2, 1, 1), Vector3i(2, 1, -1),
	]
	for offset in wire_offsets:
		world.Wiring.PlaceWire(ground_cell + offset)

	# Carry the three mechanical/ruler items and show the 3D grid + wire vision.
	player.GiveItem("LaserRuler", 1)
	player.GiveItem("MechanicalLens", 1)
	player.GiveItem("Ruler", 1)
	player.SetRulerGridTargetForTest(ground_cell, Vector3i.UP)
	ui.RefreshMechanicalHudForTest()
	await process_frame
	await process_frame
	ui.RefreshMechanicalHudForTest()
	var grid = ui.RulerGridOverlayNode
	var grid_ok: bool = grid != null and grid.visible and int(grid.GridVertexCount) == 52 \
		and int(grid.GridLineCount) == 26 and absf(float(grid.GridCellSize) - 0.5) < 0.001
	var wire_ok: bool = bool(world.Wiring.WireVisionEnhanced) \
		and absf(float(world.Wiring.WireVisualScale) - 1.45) < 0.001
	var flags_ok: bool = bool(player.RulerGridActive) and bool(player.RulerLineActive) \
		and bool(player.InfoAccMechShowWires)
	var ruler_label := ui.find_child("RulerDistance", true, false) as Label
	var ruler_label_ok: bool = ruler_label != null and ruler_label.visible \
		and not str(ruler_label.text).is_empty()
	print("UtilityMech setup: placement_bonus=%.1f tool_bonus=%.1f grid=%s wires=%s flags=%s ruler_label=%s (%s)" % [
		placement_bonus, tool_bonus, str(grid_ok), str(wire_ok), str(flags_ok),
		str(ruler_label_ok), str(ruler_label.text) if ruler_label != null else ""])
	await shot("01_mechanical_ruler_grid_and_wire_vision")

	# Inventory tooltips: Mechanical Ruler and Shellphone (expanded Right Click text).
	player.ClearRulerGridTargetForTest()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearMainInventory()
	var items := ["Toolbelt", "LaserRuler", "MechanicalLens", "CellPhone", "Shellphone"]
	for item_id in items:
		player.GiveItem(str(item_id), 1)
	player.SelectHotbarSlot(0)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	var slot1 := ui.find_child("InvSlot_1", true, false) as Control
	var tip1_text := ""
	var tip1_ok := false
	if slot1 != null:
		_push_motion(slot1.get_global_rect().get_center())
		await process_frame
		await process_frame
		ui.RefreshAllHud()
		await process_frame
		var tip1 := ui.find_child("Tooltip", true, false) as Control
		tip1_text = str((ui.find_child("TooltipText", true, false) as Label).text)
		tip1_ok = tip1 != null and tip1.is_visible_in_tree() \
			and tip1_text.contains(_tr("Items.ItemName.LaserRuler")) \
			and tip1_text.contains(_tr("Items.ItemTooltip.LaserRuler"))
	await shot("02_mechanical_items_inventory_tooltip")
	print("UtilityMech inventory tooltip=%s text=%s" % [str(tip1_ok), tip1_text.replace("\n", " | ")])

	var slot4 := ui.find_child("InvSlot_4", true, false) as Control
	var tip2_text := ""
	var tip2_ok := false
	if slot4 != null:
		_push_motion(slot4.get_global_rect().get_center())
		await process_frame
		await process_frame
		ui.RefreshAllHud()
		await process_frame
		var tip2 := ui.find_child("Tooltip", true, false) as Control
		tip2_text = str((ui.find_child("TooltipText", true, false) as Label).text)
		tip2_ok = tip2 != null and tip2.is_visible_in_tree() \
			and tip2_text.contains(_tr("Items.ItemName.Shellphone")) \
			and tip2_text.contains(_tr("Main.Controls.RightClick")) \
			and not tip2_text.contains("{")
	await shot("03_shellphone_tooltip")
	print("UtilityMech shellphone tooltip=%s text=%s" % [str(tip2_ok), tip2_text.replace("\n", " | ")])
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	await process_frame

	# Reset camera orientation for travel screenshots.
	camera.rotation = Vector3.ZERO
	player.ClearMainInventory()
	player.GiveItem("MagicConch", 1)
	player.SelectHotbarSlot(0)
	await process_frame
	player.UseSelectedItem()
	await process_frame
	await create_timer(1.8).timeout
	await process_frame
	var ocean_ok: bool = bool(player.IsInOceanBiome) and int(player.MagicConchUses) == 1
	await shot("04_magic_conch_ocean_teleport")
	print("UtilityMech ocean=%s pos=%s" % [str(ocean_ok), str(player.global_position)])

	player.ClearMainInventory()
	player.GiveItem("DemonConch", 1)
	player.SelectHotbarSlot(0)
	await process_frame
	player.UseSelectedItem()
	await process_frame
	await create_timer(1.8).timeout
	await process_frame
	var underworld_ok: bool = bool(player.IsInUnderworldLayer) and int(player.DemonConchUses) == 1
	await shot("05_demon_conch_underworld_teleport")
	print("UtilityMech underworld=%s pos=%s" % [str(underworld_ok), str(player.global_position)])

	print("Utility mech showcase complete: setup=%s tip_ruler=%s tip_shell=%s ocean=%s underworld=%s" % [
		str(grid_ok and wire_ok and flags_ok and ruler_label_ok and absf(placement_bonus - 2.0) < 0.001 and absf(tool_bonus - 1.0) < 0.001),
		str(tip1_ok), str(tip2_ok), str(ocean_ok), str(underworld_ok)])
	world.queue_free()
	await create_timer(1.0).timeout
	quit(0 if grid_ok and wire_ok and flags_ok and ruler_label_ok and tip1_ok and tip2_ok and ocean_ok and underworld_ok and absf(placement_bonus - 2.0) < 0.001 and absf(tool_bonus - 1.0) < 0.001 else 1)
