extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-SICKLE-HAY-DROP:
# 01: Sickle selected on hotbar in front of TallGrass/YellowMarigold/SkyBlueFlower and Cobweb.
# 02: Real Sickle cuts drop Hay x1 / x2 (and 0 from Cobweb), inventory tooltip for Hay x3.
# 03: Sickle item tooltip in inventory alongside the collected Hay stack.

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

func _voxel_at(cell: Vector3i) -> int:
	var tool = world.Terrain.get_voxel_tool()
	return int(tool.get_voxel(cell))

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
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	world.Graveyard.AbigailGrowthEnabledForTest = false
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-3, 0, -6)
	var tall := origin + Vector3i(1, 0, 1)
	var marigold := origin + Vector3i(3, 0, 1)
	var blue := origin + Vector3i(5, 0, 1)
	var web := origin + Vector3i(3, 0, 3)
	var grass: int = world.GetBlockModel("Grass")
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(origin.x - 1, origin.y - 1, origin.z - 1), Vector3(7, 5, 6))):
			break
		await physics_frame
	for x in range(origin.x - 1, origin.x + 7):
		for z in range(origin.z - 1, origin.z + 5):
			for y in range(0, 8):
				tool.set_voxel(Vector3i(x, origin.y + y, z), 0)
			tool.set_voxel(Vector3i(x, origin.y - 1, z), grass)
	tool.set_voxel(tall, world.GetBlockModel("TallGrass"))
	tool.set_voxel(marigold, world.GetBlockModel("YellowMarigold"))
	tool.set_voxel(blue, world.GetBlockModel("SkyBlueFlower"))
	tool.set_voxel(web, world.GetBlockModel("CobwebBlock"))
	tool = null

	var cam := Camera3D.new()
	cam.fov = 44.0
	cam.near = 0.05
	world.add_child(cam)
	var center: Vector3 = world.Terrain.to_global(Vector3(origin.x + 3.0, origin.y + 0.4, origin.z + 1.0))
	cam.global_position = world.Terrain.to_global(Vector3(origin.x + 3.0, origin.y + 2.0, origin.z + 7.0))
	cam.look_at(center, Vector3.UP)
	cam.current = true
	var fill := OmniLight3D.new()
	fill.light_color = Color(1.0, 0.97, 0.9)
	fill.light_energy = 1.8
	fill.omni_range = 8.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = center + Vector3(0.0, 1.0, 1.5)
	player.visible = false

	player.ClearMainInventory()
	player.GiveItem("Sickle", 1)
	player.SelectItemById("Sickle")
	await create_timer(1.8).timeout
	for _i in range(20):
		await process_frame
	for _i in range(500):
		await physics_frame
	await shot("01_sickle_and_plants")

	# Real Sickle cuts: TallGrass roll0 -> 1 Hay, YellowMarigold roll1 -> 2 Hay,
	# CobwebBlock roll0 -> 0 Hay.
	player.SickleHayRollOverrideForTest = 0
	var cut_tall := bool(player.MineVoxelAt(tall, false))
	player.SickleHayRollOverrideForTest = 1
	var cut_marigold := bool(player.MineVoxelAt(marigold, false))
	var before_web: int = int(player.CountInventoryItem("Hay"))
	player.SickleHayRollOverrideForTest = 0
	var cut_web := bool(player.MineVoxelAt(web, false))
	var hay_count: int = int(player.CountInventoryItem("Hay"))
	var web_ok: bool = cut_web and hay_count == before_web
	player.SickleHayRollOverrideForTest = -1
	var rules_ok: bool = cut_tall and cut_marigold and hay_count == 3 and web_ok

	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover("InvSlot_1")
	await shot("02_sickle_cut_hay_inventory")
	var tip := ui.find_child("Tooltip", true, false) as Control
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	var hay_tip_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(str(TranslationServer.translate("Items.ItemName.Hay")))
	await _hover("InvSlot_0")
	await shot("03_sickle_tooltip_with_hay")
	var sickle_tip_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(str(TranslationServer.translate("Items.ItemName.Sickle")))

	print("Sickle Hay showcase complete: rules=%s tall=%s marigold=%s web_zero=%s hay=%d hay_tip=%s sickle_tip=%s" % [
		str(rules_ok), str(cut_tall), str(cut_marigold), str(web_ok), hay_count,
		str(hay_tip_ok), str(sickle_tip_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if rules_ok and hay_tip_ok and sickle_tip_ok else 1)
