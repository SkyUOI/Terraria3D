extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-DROP-SOURCES-ZOMBIE-GOLEM-MIMIC:
# 01: SpiffoPlush / MobiusStrip / Mace in inventory with MobiusStrip tooltip.
# 02: Seeded GolemBossBag open grants MobiusStrip (vanilla 1/6 bag source).

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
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

func _hover_control(control: Control) -> void:
	if control == null:
		return
	var pos := control.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)
	await process_frame
	await process_frame

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	scene = world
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
	ui.visible = true
	await create_timer(1.5).timeout
	await process_frame

	player.ClearMainInventory()
	for item_id in ["SpiffoPlush", "MobiusStrip", "Mace", "ShinyStone", "BeetleHusk", "Picksaw"]:
		player.GiveItem(item_id, 1)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_1", true, false))
	await shot("01_stub_drop_items")
	var tip = ui.find_child("Tooltip", true, false)
	var tip_ok: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	seed(20261223)
	var acquired := false
	for _i in range(120):
		player.ClearMainInventory()
		player.GiveItem("GolemBossBag", 1)
		player.SelectItemById("GolemBossBag")
		player.UseSelectedItem()
		await process_frame
		if int(player.CountInventoryItem("MobiusStrip")) > 0:
			acquired = true
			player.GiveItem("SpiffoPlush", 1)
			player.GiveItem("Mace", 1)
			break
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_0", true, false))
	await shot("02_golem_bag_mobius_strip")
	print("Stub drop sources showcase complete: tooltip=%s golem_bag_mobius=%s" % [str(tip_ok), str(acquired)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if tip_ok and acquired else 1)
