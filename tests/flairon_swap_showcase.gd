extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-FLAIRON-FLAIROON-SWAP:
# 01: Inventory with FlaironFlail (Flairon, Item_5526) selected for tooltip.
# 02: Real inventory right-click toggles FlaironFlail -> Flairon (Flairoon Item_2611)
#     with its vanilla tooltip.
# 03: Closed hotbar with Flairoon selected, firing its Projectile_404 flail in-world.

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

func _push_click(pos: Vector2, button: int) -> void:
	_push_motion(pos)
	for pressed in [true, false]:
		var ev := InputEventMouseButton.new()
		ev.position = pos
		ev.global_position = pos
		ev.button_index = button
		ev.pressed = pressed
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
	ui.visible = true
	player.ClearMainInventory()
	player.GiveItem("FlaironFlail", 1)
	player.SelectHotbarSlot(0)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover("InvSlot_0")
	await shot("01_flairon_flail_inventory_tooltip")
	var tip := ui.find_child("Tooltip", true, false) as Control
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	var tip1_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(_tr("Items.ItemName.FlaironFlail"))

	# Real right-click toggle on slot 0 -> Flairon (Flairoon).
	var slot := ui.find_child("InvSlot_0", true, false) as Control
	_push_click(slot.get_global_rect().get_center(), MOUSE_BUTTON_RIGHT)
	await process_frame
	await process_frame
	var toggled_ok: bool = int(player.CountInventoryItem("Flairon")) == 1 \
		and int(player.CountInventoryItem("FlaironFlail")) == 0
	await _hover("InvSlot_0")
	await shot("02_flairoon_inventory_tooltip")
	var tip2_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(_tr("Items.ItemName.Flairon"))

	# 03: Closed hotbar, Flairoon selected and firing Projectile_404 in world.
	ui.SetPlayerInventoryOpen(false)
	player.SelectItemById("Flairon")
	ui.RefreshAllHud()
	for _i in range(40):
		ui.StepHotbarAnimationForTest(1.0 / 60.0)
	ui.RefreshAllHud()
	await process_frame
	await process_frame
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var yoyo = player.ActiveYoyo
	await create_timer(0.12).timeout
	if yoyo != null and is_instance_valid(yoyo):
		yoyo.set_physics_process(false)
	var flail_ok: bool = yoyo != null and is_instance_valid(yoyo) \
		and str(yoyo.SpriteName) == "Projectile_404" and bool(yoyo.IsFlail)
	await shot("03_flairoon_projectile_404_hotbar")
	var title := ui.find_child("TopTitle", true, false) as Label
	var hotbar_ok: bool = title != null and title.text.contains(_tr("Items.ItemName.Flairon")) \
		and int(player.CountInventoryItem("Flairon")) == 1

	print("Flairon swap showcase complete: tip1=%s toggled=%s tip2=%s flail=%s hotbar=%s" % [
		str(tip1_ok), str(toggled_ok), str(tip2_ok), str(flail_ok), str(hotbar_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if tip1_ok and toggled_ok and tip2_ok and flail_ok and hotbar_ok else 1)
