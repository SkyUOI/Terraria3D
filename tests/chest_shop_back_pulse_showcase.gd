extends SceneTree

# Rendered Vulkan showcase for UI-SHOP-REFORGE-SLOT-CONTEXT-TEXTURES:
# 01: Open IceChest slots at inventoryBack byte 180 (trough): ChestSlot backgrounds
#     Inventory_Back2 (vanilla ItemSlot.Draw context 4/32) modulated (180,..)/255.
# 02: Open Merchant shop at inventoryBack byte 180: ShopSlot backgrounds
#     Inventory_Back6 (vanilla Main.cs shop context 15) modulated (180,..)/255.
# 03: Same shop at peak byte 240: ShopSlot backgrounds (240,..)/255.
# 04: Goblin Tinkerer reforge slot at byte 180: ReforgeSlot background
#     Inventory_Back4 (vanilla reforge context 5) modulated (180,..)/255.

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

func _gray(byte_value: int) -> Color:
	var v := byte_value / 255.0
	return Color(v, v, v, v)

func _slot_bg(name: String) -> TextureRect:
	var slot := ui.find_child(name, true, false) as Control
	if slot == null:
		return null
	return slot.find_child("Bg", true, false) as TextureRect

func _slot_ok(name: String, byte_value: int, texture_name: String) -> bool:
	var bg := _slot_bg(name)
	if bg == null:
		return false
	if not str(bg.texture.resource_path).ends_with(texture_name):
		return false
	return bg.modulate.is_equal_approx(_gray(byte_value))

func _slots_ok(prefix: String, indices: Array, byte_value: int, texture_name: String) -> bool:
	for idx in indices:
		var bg := _slot_bg("%s_%d" % [prefix, int(idx)])
		if bg == null:
			return false
		if not str(bg.texture.resource_path).ends_with(texture_name):
			return false
		if not bg.modulate.is_equal_approx(_gray(byte_value)):
			return false
	return true

func _open_merchant_shop() -> bool:
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await process_frame
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	var merchant: Node = null
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if str(npc.TypeId) == "Merchant":
				merchant = npc
			else:
				npc.global_position = far
				npc.HomePosition = far
				npc.HasMovedIn = false
	if merchant == null:
		return false
	merchant.velocity = Vector3.ZERO
	if merchant.has_node("Ai"):
		merchant.get_node("Ai").set_physics_process(false)
	merchant.set_physics_process(false)
	merchant.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await physics_frame
	await physics_frame
	player.SetThirdPersonView(false)
	var camera := root.get_camera_3d()
	camera.look_at(merchant.global_position + Vector3.UP * 0.35)
	await process_frame
	await process_frame
	var center := root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return false
	var button := ui.find_child("Shop", true, false) as BaseButton
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await process_frame
	await process_frame
	return bool(ui.ShopOpen)

func _open_goblin_reforge() -> bool:
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await process_frame
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	var goblin: Node = null
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if str(npc.TypeId) == "GoblinTinkerer":
				goblin = npc
			else:
				npc.global_position = far
				npc.HomePosition = far
				npc.HasMovedIn = false
	if goblin == null:
		return false
	goblin.velocity = Vector3.ZERO
	if goblin.has_node("Ai"):
		goblin.get_node("Ai").set_physics_process(false)
	goblin.set_physics_process(false)
	goblin.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await physics_frame
	await physics_frame
	player.SetThirdPersonView(false)
	var camera := root.get_camera_3d()
	camera.look_at(goblin.global_position + Vector3.UP * 0.35)
	await process_frame
	await process_frame
	var center := root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return false
	var button := ui.find_child("Reforge", true, false) as BaseButton
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await process_frame
	await process_frame
	return bool(ui.ReforgeOpen)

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
	await create_timer(1.0).timeout

	# Place and open an IceChest with a few items.
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 3, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in 2:
		for z in 2:
			for y in range(-1, 2):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
	for x in 2:
		for z in 2:
			tool.set_voxel(anchor + Vector3i(x, -1, z), world.GetBlockModel("Stone"))
	player.ClearMainInventory()
	player.GiveItem("IceChest", 1)
	player.SelectItemById("IceChest")
	var placed: bool = bool(player.PlaceSelectedBlockAt(anchor))
	var chest = get_nodes_in_group("storage_chests").back() if not get_nodes_in_group("storage_chests").is_empty() else null
	if chest != null:
		chest.AddItem("CopperPickaxe", 1, 0)
		chest.AddItem("Torch", 24, 0)
		chest.AddItem("LesserHealingPotion", 3, 0)
		chest.AddItem("Wood", 40, 0)
		ui.OpenChest(chest)
		await process_frame
		await process_frame
	ui.set_process(false)
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(1.0 / 60.0)
	var chest_ok: bool = placed and ui.InventoryBackByteForTest == 180 \
		and _slots_ok("ChestSlot", [0, 9, 39], 180, "Inventory_Back2.png")
	await shot("01_chest_slots_pulse_180")

	# Open Merchant shop, pulse trough 180 then peak 240.
	ui.set_process(true)
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	var shop_opened := await _open_merchant_shop()
	if shop_opened:
		ui.set_process(false)
		ui.RefreshAllHud()
		await process_frame
		ui.ResetInventoryPulseForTest()
		ui.AdvanceInventoryPulseForTest(1.0 / 60.0)
	var shop_180: bool = shop_opened and ui.InventoryBackByteForTest == 180 \
		and _slots_ok("ShopSlot", [0, 9, 39], 180, "Inventory_Back6.png")
	await shot("02_shop_slots_pulse_180")
	if shop_opened:
		ui.ResetInventoryPulseForTest()
		ui.AdvanceInventoryPulseForTest(302.0 / 60.0)
	var shop_240: bool = shop_opened and ui.InventoryBackByteForTest == 240 \
		and _slots_ok("ShopSlot", [0, 9, 39], 240, "Inventory_Back6.png")
	await shot("03_shop_slots_pulse_240")

	# Open Goblin Tinkerer reforge panel and verify vanilla context-5 Inventory_Back4 + pulse.
	ui.set_process(true)
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	var reforge_opened := await _open_goblin_reforge()
	if reforge_opened:
		ui.set_process(false)
		ui.RefreshAllHud()
		await process_frame
		ui.ResetInventoryPulseForTest()
		ui.AdvanceInventoryPulseForTest(1.0 / 60.0)
	var reforge_180: bool = reforge_opened and ui.InventoryBackByteForTest == 180 \
		and _slot_ok("ReforgeSlot", 180, "Inventory_Back4.png")
	await shot("04_reforge_slot_pulse_180")

	print("Chest/shop/back/reforge texture showcase complete: chest=%s shop_open=%s shop180=%s shop240=%s reforge=%s" % [
		str(chest_ok), str(shop_opened), str(shop_180), str(shop_240), str(reforge_180)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if chest_ok and shop_180 and shop_240 and reforge_180 else 1)
