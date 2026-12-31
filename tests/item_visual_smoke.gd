extends SceneTree

# Use disposable XDG_DATA_HOME with Test.wld. SCREENSHOT_DIR enables Vulkan captures.
var ui: Control
var player: CharacterBody3D
var failed := false

func _initialize() -> void:
	call_deferred("run")

func check(ok: bool, message: String) -> void:
	if not ok:
		failed = true
		push_error(message)

func widget(id: String) -> Control:
	return ui.find_child(id, true, false)

func shot(id: String) -> void:
	var dir := OS.get_environment("SCREENSHOT_DIR")
	if not dir.is_empty() and DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		check(root.get_texture().get_image().save_png(dir.path_join(id + ".png")) == OK, id)

func point(pos: Vector2, click := false) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)
	await process_frame
	await process_frame
	if click:
		for down in [true, false]:
			var event := InputEventMouseButton.new()
			event.button_index = MOUSE_BUTTON_LEFT
			event.pressed = down
			event.position = pos
			event.global_position = pos
			root.push_input(event, true)
			await process_frame
	await process_frame

func press(id: String) -> void:
	await point(widget(id).get_global_rect().get_center(), true)

func run() -> void:
	if DisplayServer.get_name() == "headless":
		root.size = Vector2i(1536, 900)
	var scene = load("res://src/main.tscn").instantiate()
	root.add_child(scene)
	current_scene = scene
	player = scene.Player
	ui = scene.get_node("MainGameUI")
	for i in 900:
		await physics_frame
		if player.is_on_floor():
			break
	check(player.is_on_floor(), "Spawn failed")
	player.SetThirdPersonView(true)
	await create_timer(0.25).timeout
	# Vanilla starter NPCs are Guide (+ Dungeon Old Man); spawn the Merchant
	# explicitly for this isolated click-to-talk and shop regression.
	var has_merchant := false
	for npc in get_nodes_in_group("npc"):
		if npc.TypeId == "Merchant":
			has_merchant = true
			break
	if not has_merchant:
		scene.SpawnTownNpcInstanceForTest("Merchant", player.global_position + Vector3(-2, 0, 0))
		await process_frame
	# Keep other wandering characters away from the line of sight under test.
	for npc in get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.global_position = player.global_position + Vector3(8, 0, -3)
	for id in ["Wood", "Gel", "Torch", "GoldCoin", "SilverCoin", "CopperCoin"]:
		player.GiveItem(id, 999 if id == "Wood" else 12)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var wood := widget("InvSlot_3")
	await point(wood.get_global_rect().get_center())
	check(wood.get_node("Amount").text == "999", "Wrong stack amount")
	check(wood.get_global_rect().encloses(wood.get_node("Amount").get_global_rect()), "Stack clipped")
	check(widget("Tooltip").is_visible_in_tree() and widget("TooltipText").text.contains("999"), "Stack tooltip")
	check(root.get_visible_rect().encloses(widget("Tooltip").get_global_rect()), "Tooltip outside screen")
	await shot("wood")
	await press("CraftGridToggle")
	var all: int = ui.RecipeResultCount
	await press("FilterFurniture")
	check(ui.RecipeResultCount > 0 and ui.RecipeResultCount < all, "Furniture filter")
	await shot("furniture")
	await press("FilterTools")
	check(ui.RecipeResultCount == 0, "Filter exclusivity")
	await press("FilterTools")
	check(ui.RecipeResultCount == all, "Clear filter")
	await press("CloseRecipePanel")
	for id in ["Guide", "Merchant"]:
		var found := false
		for npc in get_nodes_in_group("npc"):
			if npc.TypeId != id:
				continue
			found = true
			npc.global_position = player.global_position + Vector3(1.7, 0, -2)
			await physics_frame
			await physics_frame
			var pos := root.get_camera_3d().unproject_position(npc.global_position)
			check(player.NpcAtScreenPoint(pos) == npc, "NPC target " + id)
			await point(pos, true)
			check(ui.IsTalking, "Click to talk " + id)
			await shot(id)
			if id == "Guide":
				await press("Help")
				await shot("advice")
				ui.HandleEscape()
				npc.global_position += Vector3(10, 0, 0)
				ui.SetPlayerInventoryOpen(true)
			else:
				await press("Shop")
				check(ui.ShopOpen, "Open shop")
				var torch_price: int = ui.ShopPriceAt(6)
				check(torch_price > 0, "Torch price missing")
				await point(widget("ShopSlot_6").get_global_rect().get_center())
				check(widget("TooltipPrice").is_visible_in_tree() and widget("TooltipPrice").text.contains(str(torch_price)), "Torch price")
				check(widget("Value_3").text == "12", "Purse copper")
				await shot("buy")
				await point(widget("InvSlot_4").get_global_rect().get_center())
				check(widget("TooltipPrice").is_visible_in_tree() and widget("TooltipPrice").text.contains("12"), "Gel sale price")
				await shot("sell")
		check(found, "Missing NPC " + id)
	scene.queue_free()
	await create_timer(0.4).timeout
	if not failed:
		print("Stack bounds, tooltips, recipe filters, NPC clicks and shop prices passed.")
	quit(1 if failed else 0)
