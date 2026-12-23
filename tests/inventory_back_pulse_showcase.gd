extends SceneTree

# Rendered Vulkan showcase for UI-INVENTORY-BACK-PULSE-VANILLA-PARITY:
# 01: Inventory open at invAlpha trough 180 -> inventoryBack (180,180,180,180).
# 02: Mid-pulse invAlpha 219.999 -> byte-truncated inventoryBack (219,219,219,219).
# 03: Peak invAlpha 240 -> inventoryBack (240,240,240,240) and invDir flipped to -1.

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

func _all_backs_match(byte_value: int) -> bool:
	var ex := byte_value / 255.0
	var expected := Color(ex, ex, ex, ex)
	for node_name in ["InvSlot_0", "InvSlot_9", "InvSlot_10", "InvSlot_25", "InvSlot_49",
			"CoinSlot_0", "CoinSlot_3", "AmmoSlot_0", "AmmoSlot_3", "TrashSlot"]:
		var bg := _bg(node_name)
		if bg == null or not bg.modulate.is_equal_approx(expected):
			return false
	return true

func _texture_ok() -> bool:
	var s0 := _bg("InvSlot_0")
	var s10 := _bg("InvSlot_10")
	return s0 != null and s10 != null \
		and str(s0.texture.resource_path).ends_with("Inventory_Back9.png") \
		and str(s10.texture.resource_path).ends_with("Inventory_Back.png")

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
	player.GiveItem("Torch", 99)
	player.GiveItem("CopperPickaxe", 1)
	player.GiveItem("DirtBlock", 50)
	player.GiveItem("StoneBlock", 20)
	player.SelectHotbarSlot(9)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.set_process(false)
	ui.RefreshAllHud()
	await process_frame

	# 01: trough 180 after the first InterfaceLogic2 tick.
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(1.0 / 60.0)
	var low_ok: bool = absf(ui.InventoryAlphaForTest - 180.0) < 0.01 \
		and ui.InventoryBackByteForTest == 180 and ui.InventoryDirectionForTest == 1 \
		and _all_backs_match(180) and _texture_ok()
	await shot("01_inventory_back_trough_180")

	# 02: +200 ticks -> 219.9994, byte truncates to 219.
	ui.AdvanceInventoryPulseForTest(200.0 / 60.0)
	var mid_ok: bool = absf(ui.InventoryAlphaForTest - 219.999) < 0.05 \
		and ui.InventoryBackByteForTest == 219 and ui.InventoryDirectionForTest == 1 \
		and _all_backs_match(219)
	await shot("02_inventory_back_mid_219")

	# 03: reset + 302 ticks -> peak 240.0 with invDir flipped to -1, byte 240.
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(302.0 / 60.0)
	var high_ok: bool = absf(ui.InventoryAlphaForTest - 240.0) < 0.01 \
		and ui.InventoryBackByteForTest == 240 and ui.InventoryDirectionForTest == -1 \
		and _all_backs_match(240)
	await shot("03_inventory_back_peak_240")

	print("Inventory back pulse showcase complete: low=%s mid=%s high=%s" % [
		str(low_ok), str(mid_ok), str(high_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if low_ok and mid_ok and high_ok else 1)
