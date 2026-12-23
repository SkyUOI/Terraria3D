extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLD-HALLOWEEN-SEASONAL-TOWN-STOCK:
# Vanilla Main.halloween (Oct 10 - Nov 1) seasonal town-shop stock:
# ArmsDealer NurseHat/Shirt/Pants; Dryad DryadCoverings/Loincloth; Clothier
# GuyFawkesMask/Jacket/Pants; Wizard WizardsHat; Steampunker Goggles;
# DyeTrader Turban/Robe; Cyborg Helmet/Shirt/Pants; WitchDoctor Cauldron.

const HALLOWEEN_ITEMS := {
	"ArmsDealer": ["NurseHat", "NurseShirt", "NursePants"],
	"Dryad": ["DryadCoverings", "DryadLoincloth"],
	"Clothier": ["GuyFawkesMask", "ClothierJacket", "ClothierPants"],
	"Wizard": ["WizardsHat"],
	"Steampunker": ["SteampunkGoggles"],
	"DyeTrader": ["DyeTraderTurban", "DyeTraderRobe"],
	"Cyborg": ["CyborgHelmet", "CyborgShirt", "CyborgPants"],
	"WitchDoctor": ["Cauldron"],
}

var world: Node
var player: CharacterBody3D
var ui: Control

func _spawn_world() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = Helper.spawn_world(self)
	get_tree().current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.DayCycleNode.SetMoonPhaseForTest(0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

func _find_npc(type_id: String) -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and not npc.is_queued_for_deletion() and str(npc.TypeId) == type_id:
			return npc
	return null

func _close_ui() -> void:
	if ui.PlayerInventoryOpen or ui.IsTalking or ui.ShopOpen:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _open_shop(type_id: String) -> bool:
	await _close_ui()
	var target := _find_npc(type_id)
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and npc != target:
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false
	if target == null:
		return false
	target.velocity = Vector3.ZERO
	if target.has_node("Ai"):
		target.get_node("Ai").set_physics_process(false)
	target.set_physics_process(false)
	target.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(target.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return false
	var button = ui.find_child("Shop", true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return bool(ui.ShopOpen)

func _stock() -> Array:
	var result: Array = []
	for i in range(int(ui.ShopStockCount)):
		result.append(str(ui.ShopItemAt(i)))
	return result

func _buy_item(item_id: String) -> void:
	var slot := -1
	for i in range(int(ui.ShopStockCount)):
		if str(ui.ShopItemAt(i)) == item_id:
			slot = i
			break
	assert_int(slot).override_failure_message("Shop slot missing for purchase " + item_id).is_greater_equal(0)
	if slot < 0:
		return
	player.ClearMainInventory()
	player.SetCoinPurseCopper(10000000)
	var before := int(player.TotalCopperCoins)
	var price := int(ui.ShopPriceAt(slot))
	assert_bool(ui.TryBuyShopSlotIntoInventory(slot)).override_failure_message(
		"Could not buy " + item_id).is_true()
	assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
		"Purchase did not add " + item_id).is_equal(1)
	assert_int(int(player.TotalCopperCoins)).override_failure_message(
		"Purchase price mismatch for " + item_id).is_equal(before - price)

func _expect_shop(type_id: String, label: String) -> Array:
	var opened := await _open_shop(type_id)
	assert_bool(opened).override_failure_message("Could not open %s (%s)" % [type_id, label]).is_true()
	if not opened:
		return []
	return _stock()

func test_halloween_off_hides_all_seasonal_stock() -> void:
	await _spawn_world()
	world.HalloweenSeasonOverrideForTest = 0
	for type_id in HALLOWEEN_ITEMS:
		var stock := await _expect_shop(type_id, "halloween off")
		for id in HALLOWEEN_ITEMS[type_id]:
			assert_bool(stock.has(id)).override_failure_message(
				"%s must not stock %s outside Halloween: %s" % [type_id, id, str(stock)]).is_false()
		await _close_ui()
	await Helper.dispose_world(self, world)

func test_halloween_on_adds_vanilla_order_and_items_are_purchasable() -> void:
	await _spawn_world()
	world.HalloweenSeasonOverrideForTest = 1

	# ArmsDealer case 2: Nurse costume is the tail of the stock list.
	var arms := await _expect_shop("ArmsDealer", "halloween on")
	for id in ["NurseHat", "NurseShirt", "NursePants"]:
		assert_bool(arms.has(id)).override_failure_message("ArmsDealer missing " + id).is_true()
		await _buy_item(id)
	assert_str(str(arms[arms.size() - 3])).is_equal("NurseHat")
	assert_str(str(arms[arms.size() - 2])).is_equal("NurseShirt")
	assert_str(str(arms[arms.size() - 1])).is_equal("NursePants")
	await _close_ui()

	# Dryad case 3: Dryad outfit immediately before DayBloomPlanterBox.
	var dryad := await _expect_shop("Dryad", "halloween on")
	for id in ["DryadCoverings", "DryadLoincloth"]:
		assert_bool(dryad.has(id)).override_failure_message("Dryad missing " + id).is_true()
		await _buy_item(id)
	var dryad_idx := dryad.find("DryadCoverings")
	assert_bool(dryad_idx >= 0 and dryad[dryad_idx + 1] == "DryadLoincloth" and
		dryad[dryad_idx + 2] == "DayBloomPlanterBox").override_failure_message(
		"Dryad Halloween order mismatch: %s" % str(dryad)).is_true()
	await _close_ui()

	# Clothier case 5: mask before hardmode block; jacket/pants before party/end.
	var clothier := await _expect_shop("Clothier", "halloween on")
	for id in ["GuyFawkesMask", "ClothierJacket", "ClothierPants"]:
		assert_bool(clothier.has(id)).override_failure_message("Clothier missing " + id).is_true()
		await _buy_item(id)
	var mask_idx := clothier.find("GuyFawkesMask")
	assert_bool(mask_idx >= 0 and clothier[mask_idx + 1] == "ClothierJacket" and
		clothier[mask_idx + 2] == "ClothierPants").override_failure_message(
		"Clothier Halloween order mismatch: %s" % str(clothier)).is_true()
	await _close_ui()

	# Wizard case 7 and Steampunker case 11: seasonal pieces end the stock.
	var wizard := await _expect_shop("Wizard", "halloween on")
	assert_str(str(wizard[wizard.size() - 1])).is_equal("WizardsHat")
	await _buy_item("WizardsHat")
	await _close_ui()
	var steampunker := await _expect_shop("Steampunker", "halloween on")
	assert_str(str(steampunker[steampunker.size() - 1])).is_equal("SteampunkGoggles")
	await _buy_item("SteampunkGoggles")
	await _close_ui()

	# DyeTrader case 12: turban/robe after EasterBlock, before SilverDye.
	var dye := await _expect_shop("DyeTrader", "halloween on")
	for id in ["DyeTraderTurban", "DyeTraderRobe"]:
		assert_bool(dye.has(id)).override_failure_message("DyeTrader missing " + id).is_true()
		await _buy_item(id)
	var dye_idx := dye.find("DyeTraderTurban")
	assert_bool(dye_idx >= 0 and dye[dye_idx + 1] == "DyeTraderRobe" and
		dye[dye_idx + 2] == "SilverDye").override_failure_message(
		"DyeTrader Halloween order mismatch: %s" % str(dye)).is_true()
	await _close_ui()

	# Cyborg case 14: costume between RetroMonolith and ToyBreakerBlock.
	var cyborg := await _expect_shop("Cyborg", "halloween on")
	for id in ["CyborgHelmet", "CyborgShirt", "CyborgPants"]:
		assert_bool(cyborg.has(id)).override_failure_message("Cyborg missing " + id).is_true()
		await _buy_item(id)
	var cyborg_idx := cyborg.find("CyborgHelmet")
	assert_bool(cyborg_idx >= 0 and cyborg[cyborg_idx + 1] == "CyborgShirt" and
		cyborg[cyborg_idx + 2] == "CyborgPants").override_failure_message(
		"Cyborg Halloween order mismatch: %s" % str(cyborg)).is_true()
	await _close_ui()

	# WitchDoctor case 16: Cauldron is the final seasonal stock entry.
	var witch := await _expect_shop("WitchDoctor", "halloween on")
	assert_str(str(witch[witch.size() - 1])).is_equal("Cauldron")
	await _buy_item("Cauldron")
	await _close_ui()

	world.HalloweenSeasonOverrideForTest = 0
	await Helper.dispose_world(self, world)
