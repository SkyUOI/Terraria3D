extends SceneTree

# Rendered Vulkan showcase for ITEM-PLAYER-VOICE-OVERRIDES.
# 01 Inventory icons + Whoopie Cushion tooltip (Item 215).
# 02 Inventory icons + Cat Chime tooltip (voice item 5502 flavor text).
# 03 Voice accessories equipped in functional accessory slots alongside inventory items.
# Run: bash scripts/capture-game.sh player-voice tests/player_voice_showcase.gd 1280x720

const ALL_VOICE_ITEMS := [
	"WhoopieCushion",
	"PlayerVoiceCowbellItem",
	"PlayerVoiceChickenFeetItem",
	"PlayerVoiceFrogItem",
	"PlayerVoiceGoatItem",
	"PlayerVoiceRetroItem",
	"PlayerVoiceCatItem",
	"PlayerVoiceDogItem",
	"PlayerVoiceTurkeyItem",
	"PlayerVoiceGoblinItem",
	"PlayerVoiceCrowItem",
	"PlayerVoiceBalloonItem",
	"PlayerVoiceUndeadItem",
	"PlayerVoiceVampireItem",
	"PlayerVoiceFairyItem",
]

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, delay_seconds: float = 0.35) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(delay_seconds).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var size := DisplayServer.window_get_size()
	root.get_texture().get_image().save_png(
		output.path_join("%s_%dx%d.png" % [file_name, size.x, size.y]))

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

func _fill_inventory(items: Array, count: int = 1) -> void:
	player.ClearMainInventory()
	for item_id in items:
		player.GiveItem(str(item_id), count)

func _hover_slot_shot(hover_slot: int, file_name: String) -> bool:
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_%d" % hover_slot, true, false))
	await shot(file_name)
	var tip = ui.find_child("Tooltip", true, false)
	var visible_now: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	return visible_now

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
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
	player.Health = 100000
	player.HealthMax = 100000
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame

	# 01 All 15 voice items in inventory, Whoopie Cushion tooltip.
	_fill_inventory(ALL_VOICE_ITEMS)
	var tip1: bool = await _hover_slot_shot(0, "01_whoopie_cushion_tooltip")

	# 02 Same inventory page, Cat Chime tooltip with vanilla flavor quote.
	_fill_inventory(ALL_VOICE_ITEMS)
	var tip2: bool = await _hover_slot_shot(6, "02_cat_chime_tooltip")

	# 03 Equip five voice accessories in functional accessory slots and show them beside inventory.
	player.ClearEquippedGear()
	_fill_inventory(ALL_VOICE_ITEMS, 2)
	player.GiveItem("PlayerVoiceCowbellItem", 1)
	player.GiveItem("PlayerVoiceCatItem", 1)
	player.GiveItem("PlayerVoiceDogItem", 1)
	player.GiveItem("PlayerVoiceBalloonItem", 1)
	player.GiveItem("PlayerVoiceFairyItem", 1)
	for item_id in ["PlayerVoiceCowbellItem", "PlayerVoiceCatItem", "PlayerVoiceDogItem",
			"PlayerVoiceBalloonItem", "PlayerVoiceFairyItem"]:
		player.EquipAccessory(str(item_id))
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_2", true, false))
	await shot("03_equipped_voice_accessories")

	var override_slot := int(player.CurrentVoiceOverride)
	print("Player voice showcase complete: tooltips=%s/%s override=%d" % [
		str(tip1), str(tip2), override_slot])
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
