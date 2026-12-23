extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-WILD-FLORA-HARVEST:
# 01: JungleGrass diorama with wild SkyBlueFlower and new JungleRose cutout plants
#     (vanilla Tiles_3 color 20 and Tiles_61 frame 108..126 source textures).
# 02: Real cut harvesting (SkyBlueFlower self drop, JungleRose 1/20 roll, Sickle Hay)
#     shown in inventory with original Item_1109 / Item_208 icons and tooltip.
# 03: JungleRose equipped as vanilla face accessory (Acc_Face_8) on the 3D player.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var free_cam: Camera3D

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

	# Build a small JungleGrass diorama in front of the player.
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-4, 0, -5)
	var row_z := origin.z + 1
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(origin.x - 4, origin.y - 2, origin.z - 4), Vector3(17, 9, 12))):
			break
		await physics_frame
	var jungle_grass := int(world.GetBlockModel("JungleGrass"))
	var mud := int(world.GetBlockModel("Mud"))
	for x in range(origin.x - 3, origin.x + 12):
		for z in range(origin.z - 3, origin.z + 5):
			for y in range(origin.y, origin.y + 4):
				var wall_cell := Vector3i(x, y, origin.z - 3)
				tool.set_voxel(Vector3i(x, y, z), mud if (z == origin.z - 3 and y <= origin.y + 2) else 0)
			tool.set_voxel(Vector3i(x, origin.y - 1, z), jungle_grass)
	var sky_model := int(world.GetBlockModel("SkyBlueFlower"))
	var rose_model := int(world.GetBlockModel("JungleRose"))
	var sky_cell := Vector3i(origin.x + 1, origin.y, row_z)
	var rose_miss := Vector3i(origin.x + 3, origin.y, row_z)
	var rose_hit := Vector3i(origin.x + 5, origin.y, row_z)
	var rose_sickle := Vector3i(origin.x + 7, origin.y, row_z)
	for cell in [sky_cell, rose_miss, rose_hit, rose_sickle]:
		tool.set_voxel(cell, 0)
	tool.set_voxel(sky_cell, sky_model)
	tool.set_voxel(rose_miss, rose_model)
	tool.set_voxel(rose_hit, rose_model)
	tool.set_voxel(rose_sickle, rose_model)
	tool = null

	free_cam = Camera3D.new()
	free_cam.fov = 46.0
	free_cam.near = 0.05
	world.add_child(free_cam)
	free_cam.current = true
	var center_local := Vector3(origin.x + 4.0, origin.y + 0.55, row_z)
	free_cam.fov = 52.0
	free_cam.global_position = world.Terrain.to_global(Vector3(origin.x + 4.0, origin.y + 1.65, row_z + 5.2))
	free_cam.look_at(world.Terrain.to_global(center_local), Vector3.UP)
	var lamp := OmniLight3D.new()
	lamp.light_color = Color(1.0, 0.94, 0.82)
	lamp.light_energy = 1.5
	lamp.omni_range = 9.0
	lamp.shadow_enabled = false
	world.add_child(lamp)
	lamp.global_position = world.Terrain.to_global(Vector3(origin.x + 4.0, origin.y + 2.4, row_z + 2.4))
	player.visible = false
	ui.visible = false
	await create_timer(1.8).timeout
	for _i in range(20):
		await process_frame
	for _i in range(400):
		await physics_frame
	await create_timer(1.2).timeout
	await shot("01_wild_flora_diorama")

	# Real gameplay cutting via Player.MineVoxelAt, preserving vanilla 1/20 and Sickle rules.
	player.ClearMainInventory()
	player.PlantSeedRollOverrideForTest = 1
	player.SickleHayRollOverrideForTest = -1
	player.JungleRoseRollOverrideForTest = -1
	var sky_ok: bool = bool(player.MineVoxelAt(sky_cell, false)) \
		and int(player.CountInventoryItem("SkyBlueFlower")) == 1 \
		and int(player.CountInventoryItem("Seed")) == 0 \
		and int(player.CountInventoryItem("Hay")) == 0
	player.JungleRoseRollOverrideForTest = 17
	var miss_ok: bool = bool(player.MineVoxelAt(rose_miss, false)) \
		and int(player.CountInventoryItem("JungleRose")) == 0
	player.JungleRoseRollOverrideForTest = 0
	var hit_ok: bool = bool(player.MineVoxelAt(rose_hit, false)) \
		and int(player.CountInventoryItem("JungleRose")) == 1
	player.GiveItem("Sickle", 1)
	player.SelectItemById("Sickle")
	player.SickleHayRollOverrideForTest = 0
	player.JungleRoseRollOverrideForTest = 0
	var sickle_ok: bool = bool(player.MineVoxelAt(rose_sickle, false)) \
		and int(player.CountInventoryItem("JungleRose")) == 2 \
		and int(player.CountInventoryItem("Hay")) == 1
	var harvest_ok: bool = sky_ok and miss_ok and hit_ok and sickle_ok

	# 02: inventory with harvested items; hover JungleRose to show original Item_208 icon/tooltip.
	ui.visible = true
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(302.0 / 60.0)
	await _hover("InvSlot_1")
	await shot("02_wild_flora_inventory_jungle_rose")
	var tip := ui.find_child("Tooltip", true, false) as Control
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	var rose_name := _tr("Items.ItemName.JungleRose")
	var tooltip_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(rose_name)
	var icons_ok: bool = _icon_path("InvSlot_0").ends_with("Item_1109.png") \
		and _icon_path("InvSlot_1").ends_with("Item_208.png") \
		and _icon_path("InvSlot_2").ends_with("Item_1786.png") \
		and _icon_path("InvSlot_3").ends_with("Item_208.png") \
		and _icon_path("InvSlot_4").ends_with("Item_1727.png")

	# 03: close inventory, equip JungleRose (fa=8 face accessory) and render the player front.
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	await process_frame
	var equip_ok: bool = bool(player.EquipAccessory("JungleRose")) \
		and int(player.CountInventoryItem("JungleRose")) == 1
	player.visible = true
	player.SetThirdPersonView(true)
	player.PlayerModel.visible = true
	player.RefreshAppearance()
	var p := player.global_position
	free_cam.fov = 38.0
	free_cam.global_position = p + Vector3(0.0, 1.15, 5.6)
	free_cam.look_at(p + Vector3(0.0, 0.65, 0.0), Vector3.UP)
	lamp.global_position = p + Vector3(1.0, 2.0, 2.5)
	lamp.light_energy = 1.2
	ui.visible = false
	await create_timer(0.7).timeout
	for _i in range(12):
		await process_frame
	await shot("03_jungle_rose_equipped_player")

	print("Wild flora showcase complete: sky=%s miss=%s hit=%s sickle=%s tooltip=%s icons=%s equip=%s" % [
		str(sky_ok), str(miss_ok), str(hit_ok), str(sickle_ok), str(tooltip_ok), str(icons_ok), str(equip_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if harvest_ok and tooltip_ok and icons_ok and equip_ok else 1)
