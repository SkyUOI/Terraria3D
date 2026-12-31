extends SceneTree

# Use a disposable XDG_DATA_HOME. Set SCREENSHOT_DIR for rendered checks.
var output := OS.get_environment("SCREENSHOT_DIR")
var player: CharacterBody3D
var ui: Control
var failed := false

func _initialize() -> void:
	call_deferred("run")

func shot(file: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await create_timer(0.24).timeout
	await RenderingServer.frame_post_draw
	check(root.get_texture().get_image().save_png(output.path_join(file + ".png")) == OK, file)

func check(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error("HUD check failed: " + message)

func click(point: Vector2, button := MOUSE_BUTTON_LEFT, shift := false) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	root.push_input(motion, true)
	await process_frame
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.global_position = point
		event.button_index = button
		event.pressed = down
		event.shift_pressed = shift
		root.push_input(event, true)
		await process_frame
	await process_frame

func widget(id: String) -> Control:
	return ui.find_child(id, true, false)

func press(id: String, button := MOUSE_BUTTON_LEFT, shift := false) -> void:
	await process_frame
	var node := widget(id)
	if node == null or not node.is_visible_in_tree():
		check(false, "Missing control " + id)
		return
	await click(node.get_global_rect().get_center(), button, shift)

func bounds(id: String) -> Rect2:
	var node := widget(id)
	if node == null:
		check(false, id + " is missing")
		return Rect2()
	return node.get_global_rect()

func verify_layout() -> void:
	var view := root.get_visible_rect()
	var grid_origin := bounds("InvSlot_0")
	var ui_scale := grid_origin.size.x / 44.2
	for i in 50:
		var cell := bounds("InvSlot_%d" % i)
		var expected := Vector2(20 + i % 10 * 47.6, 20 + floori(i / 10.0) * 47.6).floor() * ui_scale
		check(view.encloses(cell) and cell.position.distance_to(expected) < 1.8, "Inventory geometry %d" % i)
		if i % 10 > 0:
			check(not cell.intersects(bounds("InvSlot_%d" % (i-1))), "Overlapping inventory cells")
	for key in ["EquipSlot_7", "DefenseBadge", "Loadout_2", "VanillaSettingsButton", "CornerMap",
			"CraftGridToggle", "TrashSlot", "AmmoSlot_3", "CoinSlot_3", "SortInventory"]:
		check(view.encloses(bounds(key)), "%s out of viewport %s" % [key, view.size])
	check(not bounds("CornerMap").intersects(bounds("EquipSlot_0")), "Map overlaps helmet")
	check(not bounds("VanillaSettingsButton").intersects(bounds("EquipSlot_7")), "Settings overlaps accessories")
	check(not bounds("HotbarLock").intersects(bounds("InvSlot_0")), "Lock overlaps slot 1")
	check(not widget("CraftSlot_0").visible, "No recipes should mean no empty output slot")

func test_inventory() -> void:
	await press("BestiaryButton")
	check(widget("Bestiary").visible, "Bestiary must open")
	await press("Entry_Guide")
	await shot("02c_bestiary")
	ui.HandleEscape()
	await press("EmoteButton")
	await press("Emote_0")
	check(not ui.PlayerInventoryOpen and widget("EmoteBubble").visible, "Emote bubble")
	await shot("02d_emote")
	ui.SetPlayerInventoryOpen(true)
	await press("VanillaSettingsButton")
	check(widget("InGameSettingsModal").visible, "Settings opens")
	await shot("02a_settings")
	for page in [1, 2, 3, 0]:
		await press("Category_%d" % page)
	await press("Category_4")
	check(widget("InGameKeybindsView") != null, "Keybinds submenu must open")
	await press("KeybindsBackButton")
	await press("Category_5")
	check(widget("InGameAchievementsView") != null, "Achievements submenu must open")
	await press("AchievementsBackButton")
	ui.HandleEscape()
	check(ui.PlayerInventoryOpen and not widget("InGameSettingsModal").visible, "Escape returns to inventory")
	var map := widget("MinimapWidget")
	check(map.VisitedCells > 0, "Exploration grid is empty")
	var original_zoom: float = map.MapZoom
	await press("ZoomIn")
	check(map.MapZoom > original_zoom, "Zoom in")
	await press("Reset")
	check(is_equal_approx(map.MapZoom, original_zoom), "Reset zoom")
	await press("MapMode_1")
	check(not map.CornerVisible, "Map style off")
	await press("MapMode_3")
	check(map.MapStyle == 2 and widget("OverlayMap").visible, "Map overlay")
	await press("MapMode_2")
	await press("MapMode_0")
	check(map.FullscreenOpen and not ui.PlayerInventoryOpen, "Map should replace inventory")
	await shot("02b_world_map")
	await press("CloseMap")
	check(not map.FullscreenOpen, "Close map")
	ui.SetPlayerInventoryOpen(true)
	await press("InvSlot_0")
	check(player.CountInventoryItem("CopperShortsword") == 0, "Pick up from hotbar")
	await press("CoinSlot_0")
	await press("AmmoSlot_0")
	await press("EquipSlot_0")
	await press("TrashSlot")
	check(not widget("CursorHeldItem").visible, "Trash must take the item")
	await press("TrashSlot")
	await press("InvSlot_0")
	check(player.CountInventoryItem("CopperShortsword") == 1, "Restore from trash")
	ui.SetPlayerInventoryOpen(false)
	player.SelectHotbarSlot(2)
	await create_timer(0.17).timeout
	check(bounds("InvSlot_2").size.x > bounds("InvSlot_0").size.x, "Selected hotbar slot must grow")
	check(not bounds("InvSlot_2").intersects(bounds("InvSlot_3")), "Selected hotbar slot overlaps next cell")
	player.SelectHotbarSlot(0)

func test_equipment_and_crafting() -> void:
	await press("Loadout_1")
	check(player.ActiveLoadout == 1 and player.EffectiveDefense == 0, "Switch loadout")
	await press("Loadout_0")
	check(player.ActiveLoadout == 0 and player.EffectiveDefense == 16, "Restore loadout")
	await press("EquipSlot_0")
	await press("EquipSlot_2")
	await press("EquipSlot_0")
	check(player.EffectiveDefense == 16, "Armor cannot occupy wrong body slot")
	var recipe: String = ui.FocusedRecipe
	var key_before: int = player.SelectedSlot
	await press("CraftSlot_0", MOUSE_BUTTON_WHEEL_DOWN)
	check(ui.FocusedRecipe != recipe, "Recipe wheel down")
	check(player.SelectedSlot == key_before, "Wheel on a recipe switched the hotbar")
	await press("CraftSlot_0", MOUSE_BUTTON_WHEEL_UP)
	check(ui.FocusedRecipe == recipe, "Recipe wheel up")
	var count: int = player.CountInventoryItem(recipe)
	await press("CraftSlot_0", MOUSE_BUTTON_LEFT, true)
	check(player.CountInventoryItem(recipe) > count, "Shift-craft into inventory")
	await press("CraftGridToggle")
	check(widget("RecipePanel").visible, "Open recipe grid")
	await shot("03b_recipe_grid")
	await press("CloseRecipePanel")
	check(not widget("RecipePanel").visible, "Close recipe grid")

func test_status_hud() -> void:
	# Quick-Mana and Quick-Buff hotkeys/consumables.
	player.Mana = 0
	player.GiveItem("LesserManaPotion", 1)
	var mana_before: int = player.Mana
	check(player.QuickMana(), "QuickMana failed without a mana potion")
	check(player.Mana > mana_before, "QuickMana did not restore mana")
	check(player.CountInventoryItem("LesserManaPotion") == 0, "QuickMana did not consume the potion")
	check(player.HasBuff("ManaSickness"), "QuickMana did not apply Mana Sickness")
	var buff_potions := ["RegenerationPotion", "SwiftnessPotion", "IronskinPotion", "ManaRegenerationPotion"]
	for id in buff_potions:
		player.GiveItem(id, 1)
	check(player.QuickBuff(), "QuickBuff did not consume beneficial buff potions")
	for buff_id in ["Regeneration", "Swiftness", "Ironskin", "ManaRegeneration"]:
		check(player.HasBuff(buff_id), "QuickBuff missing buff " + buff_id)
	for id in buff_potions:
		check(player.CountInventoryItem(id) == 0, "QuickBuff did not consume " + id)
	check(not player.QuickBuff(), "QuickBuff consumed items with all buffs already active")
	player.ApplyBuff("Poisoned", 10.0)
	player.Breath = 80.0
	await process_frame
	await process_frame
	check(ui.VisibleBreathBubbleCount > 0, "Underwater breath bubbles are not visible")
	check(ui.VisibleBuffSlotCount >= 5, "Buff/debuff icon bar missing active slots")
	check(bounds("BuffIcon_0").size.x > 0 and bounds("BuffIcon_0").size.y > 0, "Buff icon has no size")
	check(not bounds("BuffIcon_0").intersects(bounds("InvSlot_0")), "Buff bar overlaps hotbar")
	var view := root.get_visible_rect()
	for i in ui.VisibleBuffSlotCount:
		check(view.encloses(bounds("BuffIcon_%d" % i)), "Buff icon %d out of viewport" % i)
		check(widget("BuffIcon_%d" % i).find_child("Time", true, false) != null, "Buff timer label missing")
	check(widget("BuffIcon_0").find_child("Time", true, false).text != "", "Buff timer text empty")
	for i in ui.VisibleBreathBubbleCount:
		check(view.encloses(bounds("BreathBubble_%d" % i)), "Breath bubble %d out of viewport" % i)

	# World status/chat feed reacts to authoritative world event transitions with
	# the exact vanilla LegacyMisc.8 line (weather/rain transitions do not print chat).
	var events = current_scene.WorldEvents
	var cycle = current_scene.DayCycleNode
	var saved_minutes: float = cycle.Minutes
	var feed_before: int = ui.StatusFeedCount
	events.SetRain(true)
	events.SetRain(false)
	await process_frame
	await process_frame
	check(ui.StatusFeedCount == feed_before, "Rain must not print a non-vanilla chat line")
	events.StartBloodMoon()
	await process_frame
	await process_frame
	check(ui.StatusFeedCount > feed_before, "Status feed did not receive Blood Moon message")
	var blood_moon_text := str(TranslationServer.translate("Legacy.LegacyMisc.8"))
	var blood_moon_found := false
	for i in range(feed_before, ui.StatusFeedCount):
		if str(ui.StatusFeedText(i)) == blood_moon_text:
			blood_moon_found = true
			break
	check(blood_moon_found, "Blood Moon chat line must use Legacy.LegacyMisc.8")
	var newest = widget("StatusLine_%d" % (ui.StatusFeedCount - 1))
	check(newest != null and newest.visible and not str(newest.text).is_empty(), "Newest status feed line is not visible")
	check(view.encloses(bounds("StatusLine_%d" % (ui.StatusFeedCount - 1))), "Status feed line out of viewport")
	events.EndBloodMoon()
	cycle.SetMinutes(saved_minutes)

	# Buff hover tooltip + right-click cancel (debuffs must stay).
	var icon0: Control = widget("BuffIcon_0")
	var motion := InputEventMouseMotion.new()
	motion.position = icon0.get_global_rect().get_center()
	motion.global_position = motion.position
	root.push_input(motion, true)
	await process_frame
	await process_frame
	check(widget("BuffTooltip").visible, "Buff tooltip did not appear on hover")
	await press("BuffIcon_0", MOUSE_BUTTON_RIGHT)
	await process_frame
	check(player.HasBuff("ManaSickness"), "Right-click canceled non-cancelable Mana Sickness")
	await press("BuffIcon_1", MOUSE_BUTTON_RIGHT)
	await process_frame
	check(not player.HasBuff("Regeneration"), "Right-click did not cancel the first cancelable buff")
	await press("BuffIcon_4", MOUSE_BUTTON_RIGHT)
	await process_frame
	check(player.HasBuff("Poisoned"), "Right-click canceled a non-cancelable debuff")
	await shot("08_status_buff_breath")

func target_npc(id: String) -> CharacterBody3D:
	var target: CharacterBody3D = null
	for npc in get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.velocity = Vector3.ZERO
		if npc.TypeId == id:
			target = npc
		else:
			npc.global_position = player.global_position + Vector3(40, 0, 0)
	if target == null:
		return null
	target.global_position = player.global_position + Vector3(1.7, 0, -2.0)
	await physics_frame
	await physics_frame
	return target

func test_town() -> void:
	var camera := root.get_camera_3d()
	var guide := await target_npc("Guide")
	check(guide != null, "Guide missing")
	if guide == null:
		return
	var initial_health: int = guide.get_node("Health").CurrentHealth
	var wall := StaticBody3D.new()
	var collision := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(3.0, 4.0, 0.2)
	collision.shape = box
	wall.add_child(collision)
	current_scene.add_child(wall)
	wall.global_position = guide.global_position.lerp(player.global_position, 0.5)
	await physics_frame
	await physics_frame
	check(not player.CanTalkTo(guide), "Cannot talk through a wall")
	wall.queue_free()
	await physics_frame
	await physics_frame
	var screen := camera.unproject_position(guide.global_position)
	# With the inventory open a click in free space should hit the visible NPC.
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	check(player.NpcAtScreenPoint(screen) == guide, "Guide raycast")
	await click(screen)
	check(ui.IsTalking and widget("NpcChat").visible, "Clicking guide did not start chat")
	check(initial_health == guide.get_node("Health").CurrentHealth, "Click injured the guide")
	if ui.IsTalking:
		await shot("05_guide")
		var before: String = widget("Speech").text
		await press("Help")
		check(widget("Speech").text != before, "Help must change the message")
		await shot("05b_help")
		await press("Housing")
		await shot("05c_housing")
		await press("Craft")
		check(widget("RecipePanel").is_visible_in_tree(), "Guide crafting")
		await press("InvSlot_3", MOUSE_BUTTON_RIGHT)
		check(ui.RecipeResultCount > 0, "No matching guide recipes")
		await shot("05d_lookup")
		ui.HandleEscape()
		check(not ui.IsTalking and not ui.PlayerInventoryOpen, "Exit from guide")
	ui.SetPlayerInventoryOpen(false)
	guide.global_position += Vector3(12, 0, 0)
	await physics_frame
	check(not player.CanTalkTo(guide), "Out-of-range guide must not be interactive")
	var merchant := await target_npc("Merchant")
	if merchant == null:
		check(false, "Merchant missing")
		return
	var old_rotation := camera.global_rotation
	camera.look_at(merchant.global_position)
	await physics_frame
	await process_frame
	var target: Node = player.NpcAtScreenPoint(root.get_visible_rect().size * 0.5)
	if target != merchant:
		print("Merchant pick mismatch ", target, " actual ", merchant.global_position, " camera ", camera.global_position, " LOS ", player.CanTalkTo(merchant), " avatar ", player.global_position)
	check(target == merchant, "Merchant raycast")
	await click(root.get_visible_rect().size * 0.5, MOUSE_BUTTON_RIGHT)
	check(ui.IsTalking and not ui.ShopOpen, "Merchant must offer dialogue first")
	if ui.IsTalking:
		await shot("06a_merchant")
		await press("Shop")
		check(ui.ShopOpen and ui.PlayerInventoryOpen, "Shop and inventory should open together")
		await shot("06_shop")
		check(not player.BuyItem("UnknownProduct", 1), "No purchase of an unknown item")
		check(not player.BuyItem("Torch", -50), "No purchase for a negative price")
		var purse: int = player.TotalCopperCoins
		var torches: int = player.CountInventoryItem("Torch")
		var torch_price: int = ui.ShopPriceAt(6)
		check(torch_price > 0, "Torch price missing")
		check(ui.find_child("PriceRate", true, false).text != "", "Shop price rate missing")
		await press("ShopSlot_6")
		check(player.TotalCopperCoins == purse - torch_price, "Torch price")
		ui.HandleEscape()
		check(player.CountInventoryItem("Torch") == torches + 1, "Purchase lost on close")
		check(not ui.IsTalking and not ui.ShopOpen, "Shop did not close")
	merchant.global_position += Vector3(12, 0, 0)
	camera.global_rotation = old_rotation
	ui.SetPlayerInventoryOpen(false)

func run() -> void:
	if DisplayServer.get_name() == "headless":
		root.size = Vector2i(1536, 900)
	var scene = load("res://src/main.tscn").instantiate()
	root.add_child(scene)
	current_scene = scene
	player = current_scene.get_node("Player")
	ui = current_scene.get_node("MainGameUI")
	if DisplayServer.get_name() == "headless":
		player.get_node("VoxelViewer").requires_visuals = false
	for i in 900:
		await physics_frame
		if player.is_on_floor():
			break
	check(player.is_on_floor(), "Player spawn")
	player.SetThirdPersonView(true)
	await create_timer(0.35).timeout
	await shot("01_hotbar")
	ui.SetPlayerInventoryOpen(true)
	await shot("02_inventory")
	verify_layout()
	await test_inventory()
	ui.SetPlayerInventoryOpen(false)
	for id in ["GoldHelmet", "GoldChainmail", "GoldGreaves"]:
		player.GiveItem(id, 1)
		player.EquipSelectedArmor(id)
	for id in ["HermesBoots", "CloudInABottle", "BandOfRegeneration"]:
		player.GiveItem(id, 1)
		player.EquipAccessory(id)
	var supplies := {"Wood":60, "Gel":25, "StoneBlock":40, "IronBar":30, "GoldBar":30, "Torch":20,
		"WoodenArrow":120, "LesserHealingPotion":10, "GoldCoin":4, "SilverCoin":38, "CopperCoin":75}
	for id in supplies:
		player.GiveItem(id, supplies[id])
	var origin := Vector3i((player.global_position / 0.5).floor())
	var station_tool = current_scene.Terrain.get_voxel_tool()
	var station_stone: int = current_scene.GetBlockModel("Stone")
	for sx in range(-3, 9):
		station_tool.set_voxel(origin + Vector3i(sx, 0, -4), station_stone)
		for sy in range(5):
			station_tool.set_voxel(origin + Vector3i(sx, 1 + sy, -4), 0)
	await process_frame
	var station_anchors := [Vector3i(-2, 1, -4), Vector3i(2, 1, -4), Vector3i(6, 1, -4)]
	for i in 3:
		var station: String = ["WorkBench", "Furnace", "IronAnvil"][i]
		player.GiveItem(station, 1)
		player.SelectItemById(station)
		player.PlaceSelectedBlockAt(origin + station_anchors[i])
	ui.SetPlayerInventoryOpen(true)
	await press("InvSlot_9")
	await press("AmmoSlot_0")
	await shot("03_equipped")
	await test_equipment_and_crafting()
	var chests := get_nodes_in_group("placed_chest")
	check(not chests.is_empty(), "No starter chest")
	if not chests.is_empty():
		ui.OpenChest(chests[0])
		await shot("04_chest")
	ui.SetPlayerInventoryOpen(false)
	player.SelectHotbarSlot(1)
	# Deterministically run the vanilla 20 s daytime town-arrival check so Merchant
	# is present for the town dialogue/shop checks regardless of frame timing.
	current_scene.AdvanceTownNpcArrivalsForTest(20.0)
	await process_frame
	await test_town()
	player.GiveItem("ClothierVoodooDoll", 1)
	player.SelectItemById("ClothierVoodooDoll")
	player.UseSelectedItem()
	await create_timer(0.15).timeout
	var bosses := get_nodes_in_group("boss")
	check(not bosses.is_empty(), "Skeletron did not spawn")
	if not bosses.is_empty():
		bosses[0].TakeDamage(620, Vector3.ZERO, 0.0, 0)
	await shot("07_boss")
	await process_frame
	await process_frame
	var bar := widget("BossHealthBar")
	check(bar.visible and bounds("BossHealthBar").end.y < root.get_visible_rect().end.y, "Boss bar position")
	if not bosses.is_empty():
		var hp = bosses[0].get_node("Health")
		var expected := floori(456.0 * hp.CurrentHealth / hp.MaxHealth) & ~1
		check(bar.FillWidth == expected and expected > 0 and expected < 456, "Boss bar must track actual damage")
		bosses[0].queue_free()
		await process_frame
		await process_frame
		check(not bar.visible, "Health bar remained after boss vanished")
	await test_status_hud()
	current_scene.queue_free()
	await create_timer(0.2).timeout
	if not failed:
		print("HUD layout and interaction checks passed.")
	quit(1 if failed else 0)
