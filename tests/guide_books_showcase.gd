extends SceneTree

# Rendered Vulkan showcase for ITEM-GUIDE-BOOKS.
# 01 Active Guide books + inactive variants in inventory; active Critter Companionship tooltip.
# 02 Inventory right-click toggles pair forms; inactive Critter Companionship tooltip.
# 03 Right-click Combo book back to active; active Peaceful Coexistence tooltip.
# Run: bash scripts/capture-game.sh guide-books tests/guide_books_showcase.gd 1280x720

const ITEMS := [
	"DontHurtCrittersBook",
	"DontHurtNatureBook",
	"DontHurtComboBook",
	"DontHurtCrittersBookInactive",
	"DontHurtNatureBookInactive",
	"DontHurtComboBookInactive",
]

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var world: Node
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

func _right_click_slot(slot_name: String) -> void:
	var slot := ui.find_child(slot_name, true, false) as Control
	if slot == null:
		return
	var pos := slot.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	root.push_input(motion, true)
	for pressed in [true, false]:
		var ev := InputEventMouseButton.new()
		ev.position = pos
		ev.global_position = pos
		ev.button_index = MOUSE_BUTTON_RIGHT
		ev.pressed = pressed
		root.push_input(ev, true)
	await process_frame
	await process_frame

func run() -> void:
	var scene_node = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene_node.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene_node)
	current_scene = scene_node
	scene = scene_node
	world = scene_node
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	var floor_frames := 0
	for _i in range(1800):
		await physics_frame
		if player.Enable and player.is_on_floor():
			floor_frames += 1
			if floor_frames >= 15:
				break
		else:
			floor_frames = 0
	print("Guide books showcase player settled at %s enable=%s on_floor=%s" % [
		str(player.global_position), str(bool(player.Enable)), str(bool(player.is_on_floor()))])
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

	# Put books in slots 1..6 so hotbar slot 0 stays empty and the hand viewmodel is hidden.
	for i in range(ITEMS.size()):
		player.SetMainSlotForTest(i + 1, str(ITEMS[i]), 1, 0)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame

	# 01 Active Critter Companionship tooltip.
	await _hover_control(ui.find_child("InvSlot_1", true, false))
	await shot("01_active_critter_book_tooltip")
	var tip_active = ui.find_child("Tooltip", true, false)
	var visible1: bool = tip_active != null and tip_active.visible and tip_active.is_visible_in_tree()

	# 02 Right-click the three active books to toggle all to inactive.
	for slot in [1, 2, 3]:
		await _right_click_slot("InvSlot_%d" % slot)
	await _hover_control(ui.find_child("InvSlot_1", true, false))
	await shot("02_inactive_critter_book_tooltip")
	var tip_inactive = ui.find_child("Tooltip", true, false)
	var visible2: bool = tip_inactive != null and tip_inactive.visible and tip_inactive.is_visible_in_tree()

	# 03 Right-click the Combo slot back to active; show active Peaceful Coexistence tooltip.
	await _right_click_slot("InvSlot_3")
	await _hover_control(ui.find_child("InvSlot_3", true, false))
	await shot("03_active_combo_book_tooltip")
	var tip_combo = ui.find_child("Tooltip", true, false)
	var visible3: bool = tip_combo != null and tip_combo.visible and tip_combo.is_visible_in_tree()

	print("Guide books showcase complete: tooltips=%s/%s/%s active=%s/%s" % [
		str(visible1), str(visible2), str(visible3),
		str(bool(player.DontHurtCrittersActive)), str(bool(player.DontHurtNatureActive))])
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
