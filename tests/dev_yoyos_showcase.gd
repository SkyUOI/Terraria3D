extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-DEV-YOYOS:
# 01: Inventory with Red's Throw (RedsYoyo Item_3287) and Valkyrie Yoyo (Item_3288),
#     Red's Throw tooltip.
# 02: Valkyrie Yoyo tooltip in the same live inventory.
# 03: Closed hotbar with Valkyrie Yoyo selected firing Projectile_551 in world.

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
	player.GiveItem("RedsYoyo", 1)
	player.GiveItem("ValkyrieYoyo", 1)
	player.SelectHotbarSlot(9)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover("InvSlot_0")
	await shot("01_reds_throw_tooltip")
	var tip := ui.find_child("Tooltip", true, false) as Control
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	var red_tip_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(_tr("Items.ItemName.RedsYoyo"))
	await _hover("InvSlot_1")
	await shot("02_valkyrie_yoyo_tooltip")
	var valk_tip_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(_tr("Items.ItemName.ValkyrieYoyo"))

	ui.SetPlayerInventoryOpen(false)
	var selected_ok: bool = bool(player.SelectItemById("ValkyrieYoyo"))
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
	var proc_ok: bool = selected_ok and yoyo != null and is_instance_valid(yoyo) \
		and str(yoyo.SpriteName) == "Projectile_551" \
		and bool(yoyo.HoverWhileHeld)
	await shot("03_valkyrie_yoyo_projectile_551_hotbar")
	print("Dev yoyos showcase complete: red_tip=%s valk_tip=%s projectile=%s" % [
		str(red_tip_ok), str(valk_tip_ok), str(proc_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if red_tip_ok and valk_tip_ok and proc_ok else 1)
