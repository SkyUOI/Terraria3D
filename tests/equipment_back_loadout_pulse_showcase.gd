extends SceneTree

# Rendered Vulkan showcase for UI-EQUIPMENT-BACK-LOADOUT-PULSE-VANILLA-PARITY:
# 01: Loadout 0 at inventoryBack byte 180: Equip/Vanity/Dye columns Inventory_Back13
#     tinted by LoadoutSlotColors[0] * 180/255; Utility/UtilityDye use Back3/Back12 * pulse.
# 02: Loadout 1 at peak byte 240 (cyan/indigo/blue column tints).
# 03: Loadout 2 at peak byte 240 (pink/purple column tints).

const LOADOUT_COLORS := [
	[[50, 106, 64], [46, 106, 98], [45, 85, 105]],
	[[35, 106, 126], [50, 89, 140], [57, 70, 128]],
	[[122, 63, 83], [104, 46, 85], [84, 37, 87]],
]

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

func _tint(loadout: int, column: int, byte_value: int) -> Color:
	var c: Array = LOADOUT_COLORS[loadout][column]
	var p := byte_value / 255.0
	return Color(c[0] / 255.0 * p, c[1] / 255.0 * p, c[2] / 255.0 * p, p)

func _state_ok(loadout: int, byte_value: int) -> bool:
	var ex := byte_value / 255.0
	var pulse := Color(ex, ex, ex, ex)
	return _bg("EquipSlot_0").modulate.is_equal_approx(_tint(loadout, 0, byte_value)) \
		and _bg("EquipSlot_7").modulate.is_equal_approx(_tint(loadout, 0, byte_value)) \
		and _bg("VanitySlot_0").modulate.is_equal_approx(_tint(loadout, 1, byte_value)) \
		and _bg("DyeSlot_0").modulate.is_equal_approx(_tint(loadout, 2, byte_value)) \
		and _bg("Utility_0").modulate.is_equal_approx(pulse) \
		and _bg("UtilityDye_0").modulate.is_equal_approx(pulse) \
		and str(_bg("EquipSlot_0").texture.resource_path).ends_with("Inventory_Back13.png") \
		and str(_bg("Utility_0").texture.resource_path).ends_with("Inventory_Back3.png") \
		and str(_bg("UtilityDye_0").texture.resource_path).ends_with("Inventory_Back12.png")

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
	player.GiveItem("IronHelmet", 1)
	player.GiveItem("IronChainmail", 1)
	player.GiveItem("IronGreaves", 1)
	player.SelectHotbarSlot(9)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.set_process(false)
	player.ChangeLoadout(0)
	ui.RefreshAllHud()
	await process_frame

	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(1.0 / 60.0)
	var low_ok: bool = ui.InventoryBackByteForTest == 180 and _state_ok(0, 180)
	await shot("01_equipment_loadout0_trough_180")

	player.ChangeLoadout(1)
	ui.ResetInventoryPulseForTest()
	ui.AdvanceInventoryPulseForTest(302.0 / 60.0)
	ui.RefreshAllHud()
	await process_frame
	var mid_ok: bool = ui.InventoryBackByteForTest == 240 and _state_ok(1, 240)
	await shot("02_equipment_loadout1_peak_240")

	player.ChangeLoadout(2)
	ui.RefreshAllHud()
	await process_frame
	var high_ok: bool = ui.InventoryBackByteForTest == 240 and _state_ok(2, 240)
	await shot("03_equipment_loadout2_peak_240")

	print("Equipment back loadout pulse showcase complete: low=%s mid=%s high=%s" % [
		str(low_ok), str(mid_ok), str(high_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if low_ok and mid_ok and high_ok else 1)
