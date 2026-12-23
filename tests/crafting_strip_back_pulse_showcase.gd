extends SceneTree

# Rendered Vulkan showcase for UI-CRAFTING-STRIP-BACK-PULSE-VANILLA-PARITY:
# 01: Open inventory crafting strip at inventoryBack byte 180: focused recipe
#     Inventory_Back14 white, non-focused recipe + ingredient slots Inventory_Back4
#     modulated (180,180,180,180)/255.
# 02: Same strip at mid-pulse byte 219.
# 03: Same strip at peak byte 240 (invDir flipped).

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

func _bg(node_name: String) -> TextureRect:
	var node := ui.find_child(node_name, true, false) as Control
	return node.find_child("Bg", true, false) as TextureRect if node != null else null

func _strip_matches(byte_value: int) -> bool:
	var focus := _bg("CraftSlot_0")
	var next := _bg("CraftSlot_1")
	var ing := _bg("Ingredient_0")
	var ex := byte_value / 255.0
	var pulse := Color(ex, ex, ex, ex)
	return focus != null and next != null and ing != null \
		and str(focus.texture.resource_path).ends_with("Inventory_Back14.png") \
		and str(next.texture.resource_path).ends_with("Inventory_Back4.png") \
		and str(ing.texture.resource_path).ends_with("Inventory_Back4.png") \
		and focus.modulate.is_equal_approx(Color.WHITE) \
		and next.modulate.is_equal_approx(pulse) \
		and ing.modulate.is_equal_approx(pulse)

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
	ui.visible = true
	player.ClearMainInventory()
	player.GiveItem("Wood", 250)
	player.GiveItem("StoneBlock", 50)
	player.GiveItem("Torch", 20)
	player.SelectHotbarSlot(9)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.set_process(false)
	ui.RefreshAllHud()
	await process_frame

	# 01: trough 180.
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(1.0 / 60.0)
	var low_ok: bool = ui.InventoryBackByteForTest == 180 and _strip_matches(180)
	await shot("01_crafting_strip_back_trough_180")

	# 02: mid pulse 219 (+200 ticks from 180).
	ui.AdvanceInventoryPulseForTest(200.0 / 60.0)
	var mid_ok: bool = ui.InventoryBackByteForTest == 219 and _strip_matches(219)
	await shot("02_crafting_strip_back_mid_219")

	# 03: peak 240.
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(302.0 / 60.0)
	var high_ok: bool = ui.InventoryBackByteForTest == 240 and _strip_matches(240)
	await shot("03_crafting_strip_back_peak_240")

	print("Crafting strip back pulse showcase complete: low=%s mid=%s high=%s" % [
		str(low_ok), str(mid_ok), str(high_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if low_ok and mid_ok and high_ok else 1)
