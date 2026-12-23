extends SceneTree

# Rendered Vulkan showcase for ITEM-STUB-BEENADE-TYPO-SOURCE:
# 01: Inventory with the vanilla recipe ingredients Grenade + Bee Wax and Bee Wax tooltip.
# 02: Crafted Beenade (Item_1130) in the live inventory with its vanilla tooltip.
# 03: Closed hotbar/inventory? Selected Beenade stack x25 in the hotbar with icon/stack/title.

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
	player.SelectHotbarSlot(9)
	await create_timer(1.0).timeout
	await process_frame

	player.ClearMainInventory()
	player.GiveItem("Grenade", 1)
	player.GiveItem("BeeWax", 1)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	ui.RefreshAllHud()
	await _hover("InvSlot_1")
	await shot("01_benade_recipe_ingredients_grenade_beewax")
	var tip := ui.find_child("Tooltip", true, false) as Control
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	var ingredient_tip_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(_tr("Items.ItemName.BeeWax"))

	var craft_ok: bool = bool(player.CraftItemInGraveyardForTest("Beenade")) \
		and int(player.CountInventoryItem("Beenade")) == 1 \
		and int(player.CountInventoryItem("Beeenade")) == 0 \
		and int(player.CountInventoryItem("Grenade")) == 0 \
		and int(player.CountInventoryItem("BeeWax")) == 0
	ui.RefreshAllHud()
	await process_frame
	await _hover("InvSlot_0")
	await shot("02_crafted_beenade_inventory_tooltip")
	var beenade_tip_ok: bool = tip != null and tip.visible and tip_text != null \
		and tip_text.text.contains(_tr("Items.ItemName.Beenade"))

	# 03: closed hotbar with a stack of 25 Beenades selected (icon Item_1130, stack count).
	player.ClearMainInventory()
	player.GiveItem("Beenade", 25)
	player.SelectHotbarSlot(0)
	ui.SetPlayerInventoryOpen(false)
	ui.RefreshAllHud()
	for _i in range(40):
		ui.StepHotbarAnimationForTest(1.0 / 60.0)
	ui.RefreshAllHud()
	await process_frame
	await process_frame
	await shot("03_beenade_selected_hotbar_stack")
	var title := ui.find_child("TopTitle", true, false) as Label
	var selected_ok: bool = title != null and title.text.contains(_tr("Items.ItemName.Beenade")) \
		and int(player.CountInventoryItem("Beenade")) == 25

	print("Beenade showcase complete: ingredient_tip=%s craft=%s tooltip=%s hotbar=%s" % [
		str(ingredient_tip_ok), str(craft_ok), str(beenade_tip_ok), str(selected_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ingredient_tip_ok and craft_ok and beenade_tip_ok and selected_ok else 1)
