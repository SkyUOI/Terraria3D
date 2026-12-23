extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-VINEROPE-CORDAGE-HARVEST:
# 01: JungleGrass diorama with new Vines cutout plants (original Tiles_52 sprites).
# 02: Inventory with CordageGuide (original Item_3068 icon) tooltip after cutting
#     Vines with CordageGuide equipped produced VineRope 2996 stacks.
# 03: Inventory showing VineRope (original Item_2996 icon) tooltip and stack count.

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
	var ev := InputEventMouseMotion.new()
	ev.position = pos
	ev.global_position = pos
	root.push_input(ev, true)

func _hover(node_name: String) -> void:
	var node := ui.find_child(node_name, true, false) as Control
	if node == null:
		return
	_push_motion(node.get_global_rect().get_center())
	await process_frame
	await process_frame

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _icon_path(slot_name: String) -> String:
	var slot := ui.find_child(slot_name, true, false) as Control
	if slot == null:
		return ""
	var icon := slot.find_child("Icon", true, false) as TextureRect
	if icon == null or icon.texture == null:
		return ""
	return str(icon.texture.resource_path)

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
	player.Health = 400
	player.HealthMax = 400
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-5, 0, -5)
	var row_z := origin.z + 1
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(origin.x - 3, origin.y - 2, origin.z - 4), Vector3(19, 9, 12))):
			break
		await physics_frame
	var jungle_grass := int(world.GetBlockModel("JungleGrass"))
	var mud := int(world.GetBlockModel("Mud"))
	for x in range(origin.x - 2, origin.x + 14):
		for z in range(origin.z - 3, origin.z + 5):
			for y in range(origin.y, origin.y + 4):
				tool.set_voxel(Vector3i(x, y, z), mud if (z == origin.z - 3 and y <= origin.y + 2) else 0)
			tool.set_voxel(Vector3i(x, origin.y - 1, z), jungle_grass)
	var vines_model := int(world.GetBlockModel("Vines"))
	var vine_cells: Array = []
	for i in range(5):
		var cell := Vector3i(origin.x + 1 + i * 3, origin.y, row_z)
		tool.set_voxel(cell, vines_model)
		vine_cells.append(cell)
	tool = null

	var cam := Camera3D.new()
	cam.fov = 50.0
	cam.near = 0.05
	world.add_child(cam)
	cam.current = true
	cam.global_position = world.Terrain.to_global(Vector3(origin.x + 7.0, origin.y + 1.55, row_z + 5.2))
	cam.look_at(world.Terrain.to_global(Vector3(origin.x + 7.0, origin.y + 0.5, row_z)), Vector3.UP)
	var lamp := OmniLight3D.new()
	lamp.light_color = Color(1.0, 0.96, 0.84)
	lamp.light_energy = 1.5
	lamp.omni_range = 10.0
	lamp.shadow_enabled = false
	world.add_child(lamp)
	lamp.global_position = world.Terrain.to_global(Vector3(origin.x + 7.0, origin.y + 2.4, row_z + 2.5))
	player.visible = false
	ui.visible = false
	await create_timer(1.8).timeout
	for _i in range(20):
		await process_frame
	for _i in range(400):
		await physics_frame
	await create_timer(1.2).timeout
	await shot("01_vines_diorama")

	# Real cut path: no guide => no rope even roll 0; with guide roll 1 fails, roll 0 succeeds.
	player.ClearMainInventory()
	player.PlantSeedRollOverrideForTest = 1
	player.SickleHayRollOverrideForTest = -1
	player.JungleRoseRollOverrideForTest = -1
	player.VineCordageRollOverrideForTest = 0
	var no_guide_ok: bool = bool(player.MineVoxelAt(vine_cells[0], false)) \
		and int(player.CountInventoryItem("VineRope")) == 0
	player.GiveItem("CordageGuide", 2)
	var select_ok: bool = bool(player.SelectItemById("CordageGuide"))
	player.VineCordageRollOverrideForTest = 1
	var guide_miss_ok: bool = bool(player.MineVoxelAt(vine_cells[1], false)) \
		and int(player.CountInventoryItem("VineRope")) == 0
	var equip_ok: bool = bool(player.EquipAccessory("CordageGuide"))
	var guide_equip_ok: bool = equip_ok and int(player.CountInventoryItem("CordageGuide")) == 1
	player.VineCordageRollOverrideForTest = 0
	var guide_hit_a: bool = bool(player.MineVoxelAt(vine_cells[2], false)) \
		and int(player.CountInventoryItem("VineRope")) == 1
	var guide_hit_b: bool = bool(player.MineVoxelAt(vine_cells[3], false)) \
		and int(player.CountInventoryItem("VineRope")) == 2
	var harvest_ok: bool = select_ok and no_guide_ok and guide_miss_ok and guide_equip_ok and guide_hit_a and guide_hit_b

	# 02: inventory with CordageGuide tooltip (slot 1) and VineRope stack (slot 0).
	ui.visible = true
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(302.0 / 60.0)
	await _hover("InvSlot_1")
	await shot("02_cordage_guide_inventory_tooltip")
	var tip := ui.find_child("Tooltip", true, false) as Control
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	var tip_guide_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(_tr("Items.ItemName.CordageGuide"))
	var icons_ok: bool = _icon_path("InvSlot_1").ends_with("Item_3068.png") \
		and _icon_path("InvSlot_0").ends_with("Item_2996.png")

	# 03: VineRope tooltip and stack count.
	await _hover("InvSlot_0")
	await shot("03_vine_rope_inventory_tooltip")
	var tip_rope_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(_tr("Items.ItemName.VineRope"))

	print("Vine rope cordage showcase complete: no_guide=%s guide_miss=%s equip=%s hit_a=%s hit_b=%s tip_guide=%s tip_rope=%s icons=%s" % [
		str(no_guide_ok), str(guide_miss_ok), str(guide_equip_ok), str(guide_hit_a), str(guide_hit_b),
		str(tip_guide_ok), str(tip_rope_ok), str(icons_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if harvest_ok and tip_guide_ok and tip_rope_ok and icons_ok else 1)
