extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-TRAVELLINGMERCHANT-DYNAMIC-SHOP-BATCH:
# - Vanilla TravellingMerchant (NPC 368): NPC_368 26-frame sprite, Portrait_TravellingMerchant,
#   NPC_Head_21, Town.TravelingMerchantNames.Abraham, localized greeting/Shop/Mood and the
#   ShopHelper early return (price multiplier 1.0, empty mood report).
# - Vanilla Chest.SetupShop case 19 + SetupTravelShop dynamic stock for fixed seeds, pair extras,
#   hardmode/expert conditions, Palworld carried-item armor pair, caching and purchase.

const BASE_PRICES := {
	"ActuationAccessory": 100000,
	"BedazzledNectar": 1000000,
	"BirdieRattle": 500000,
	"BlueDynastyShingles": 50,
	"BlueEgg": 250000,
	"CrimsonCloak": 50000,
	"DiamondRing": 2000000,
	"DynastyWood": 50,
	"HeroesFromAnotherWorld": 25000,
	"KargohsSummon": 5000,
	"LifeformAnalyzer": 50000,
	"LincolnsHood": 10000,
	"LincolnsHoodie": 10000,
	"LincolnsPants": 10000,
	"PalworldPalMetalArmorBody": 50000,
	"PalworldPalMetalArmorLegs": 50000,
	"PrettyPinkDressPants": 200000,
	"PrettyPinkDressSkirt": 200000,
	"PrettyPinkRibbon": 150000,
	"RedDynastyShingles": 50,
	"Sake": 500,
	"SteampunkCup": 5000,
	"StickmanVsTerrTerr": 5000,
	"Stopwatch": 50000,
	"SunshineofIsrapony": 5000,
	"TigerSkin": 10000,
	"WaterGun": 15000,
}

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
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
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _park_all_npcs_far(player: CharacterBody3D) -> void:
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false

func _close_ui(ui: Control) -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _find_npc(type_id: String) -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _talk_to(ui: Control, player: CharacterBody3D, type_id: String) -> Node:
	var npc := _find_npc(type_id)
	if npc == null:
		return null
	for other in get_tree().get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 8.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.velocity = Vector3.ZERO
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return null
	return npc

func _emit_named(ui: Control, node_name: String) -> bool:
	var button = ui.find_child(node_name, true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return true

func _open_shop(ui: Control, player: CharacterBody3D, npc_id: String) -> bool:
	await _close_ui(ui)
	_park_all_npcs_far(player)
	if await _talk_to(ui, player, npc_id) == null:
		return false
	if not await _emit_named(ui, "Shop"):
		return false
	return bool(ui.ShopOpen)

func _round_half_even(value: float) -> int:
	var lo := int(floor(value))
	var frac := value - float(lo)
	if absf(frac - 0.5) < 0.000001:
		return lo if lo % 2 == 0 else lo + 1
	return int(floor(value + 0.5))

func _assert_shop(ui: Control, expected: Array, label: String) -> void:
	var count := 0
	for i in range(40):
		if not str(ui.ShopItemAt(i)).is_empty():
			count += 1
	assert_int(count).override_failure_message(label + " stock size mismatch").is_equal(expected.size())
	for i in range(expected.size()):
		var actual := str(ui.ShopItemAt(i))
		assert_bool(actual == str(expected[i])).override_failure_message(
			"%s slot %d: expected %s, got %s" % [label, i, str(expected[i]), actual]).is_true()
	var adj := float(ui.CurrentShopPriceMultiplier)
	assert_bool(absf(adj - 1.0) < 0.0001).override_failure_message(
		label + " TravellingMerchant price adjustment must be 1.0, got %.3f" % adj).is_true()
	for i in range(expected.size()):
		var item_id := str(ui.ShopItemAt(i))
		assert_bool(BASE_PRICES.has(item_id)).override_failure_message(
			label + " missing vanilla base price for " + item_id).is_true()
		if not BASE_PRICES.has(item_id):
			continue
		var expected_price := maxi(1, _round_half_even(float(int(BASE_PRICES[item_id])) * adj))
		var actual_price := int(ui.ShopPriceAt(i))
		assert_int(actual_price).override_failure_message(
			"%s slot %d %s price mismatch (adj %.3f)" % [label, i, item_id, adj]).is_equal(expected_price)

func _buy_slot(ui: Control, player: CharacterBody3D, slot: int, item_id: String) -> void:
	player.ClearMainInventory()
	player.SetCoinPurseCopper(100000)
	var price := int(ui.ShopPriceAt(slot))
	assert_bool(ui.TryBuyShopSlotIntoInventory(slot)).override_failure_message(
		"Shop slot %d %s should be purchasable" % [slot, item_id]).is_true()
	assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
		"Purchase did not add " + item_id).is_equal(1)
	assert_int(int(player.TotalCopperCoins)).override_failure_message(
		item_id + " purchase should spend slot price").is_equal(100000 - price)
	player.ClearMainInventory()

func test_travellingmerchant_sprite_portrait_name_head_and_dialog() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	await _close_ui(ui)
	var npc := _find_npc("TravellingMerchant")
	assert_object(npc).override_failure_message("Missing town NPC TravellingMerchant").is_not_null()
	if npc == null:
		await Helper.dispose_world(self, world)
		return
	var expected_name := str(TranslationServer.translate("Town.TravelingMerchantNames.Abraham"))
	assert_bool(expected_name != "" and expected_name != "Town.TravelingMerchantNames.Abraham").is_true()
	assert_str(str(npc.GivenName)).override_failure_message(
		"TravellingMerchant should use Town.TravelingMerchantNames.Abraham").is_equal(expected_name)
	var sprite = npc.get_node("Hd2dSprite")
	assert_str(str(sprite.SpriteName)).override_failure_message("TravellingMerchant sprite mismatch").is_equal("NPC_368")
	assert_int(int(sprite.TotalFrames)).override_failure_message("TravellingMerchant frame count mismatch").is_equal(26)
	for asset_path in [
		"res://resources/images/NPC_368.png",
		"res://resources/images/TownNPCs/Portraits/Portrait_TravellingMerchant.png",
		"res://resources/images/NPC_Head_21.png",
	]:
		assert_object(load(asset_path)).override_failure_message("Missing asset " + asset_path).is_not_null()
	_park_all_npcs_far(player)
	await _close_ui(ui)
	var talked := await _talk_to(ui, player, "TravellingMerchant")
	assert_object(talked).override_failure_message("Could not talk to TravellingMerchant").is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(ui.IsTalking).is_true()
	assert_str(str(ui.find_child("NpcName", true, false).text)).is_equal(expected_name)
	var portrait = ui.find_child("Portrait", true, false)
	assert_object(portrait.texture).override_failure_message("TravellingMerchant missing portrait").is_not_null()
	if portrait.texture != null:
		assert_str(portrait.texture.resource_path.get_file()).is_equal("Portrait_TravellingMerchant.png")
	var greeting := str(ui.find_child("Speech", true, false).text)
	var raw_greeting_key: String = "Main.Terraria3D.Town.TravellingMerchantGreeting"
	assert_bool(not greeting.is_empty() and greeting != raw_greeting_key and not greeting.begins_with("Main.Terraria3D.Town.")).override_failure_message(
		"TravellingMerchant greeting not localized (got %s)" % greeting).is_true()
	assert_object(ui.find_child("Shop", true, false)).override_failure_message(
		"TravellingMerchant missing Shop action").is_not_null()
	var mood_btn = ui.find_child("Mood", true, false)
	assert_object(mood_btn).override_failure_message("TravellingMerchant missing Mood action").is_not_null()
	if mood_btn != null:
		mood_btn.emit_signal("pressed")
		await get_tree().process_frame
		var mood_text := str(ui.find_child("Speech", true, false).text)
		assert_bool(not mood_text.is_empty() and not mood_text.contains("TownNPCMood") and not mood_text.begins_with("Town.")).override_failure_message(
			"TravellingMerchant mood line not localized (got %s)" % mood_text).is_true()
	await Helper.dispose_world(self, world)

func test_travellingmerchant_dynamic_stock_prices_purchase_and_stability() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	world.TravelShopSeedOverrideForTest = 777
	world.ResetTravelShopForTest()
	assert_bool(await _open_shop(ui, player, "TravellingMerchant")).override_failure_message(
		"Could not open TravellingMerchant shop").is_true()
	var expected_default: Array = [
		"SteampunkCup", "ActuationAccessory", "BedazzledNectar", "LifeformAnalyzer", "KargohsSummon",
	]
	await _assert_shop(ui, expected_default, "TravellingMerchant seed 777 default")
	await _buy_slot(ui, player, 0, "SteampunkCup")
	await _close_ui(ui)
	# Reopening keeps the same visit stock.
	assert_bool(await _open_shop(ui, player, "TravellingMerchant")).is_true()
	await _assert_shop(ui, expected_default, "TravellingMerchant seed 777 reopened")
	await _close_ui(ui)
	# Changing the seed rolls a new visit stock; pair extras follow their base item.
	world.TravelShopSeedOverrideForTest = 12345
	assert_bool(await _open_shop(ui, player, "TravellingMerchant")).is_true()
	var expected_pairs: Array = [
		"Sake", "DiamondRing", "PrettyPinkRibbon", "PrettyPinkDressSkirt", "PrettyPinkDressPants",
		"LincolnsHood", "LincolnsHoodie", "LincolnsPants", "WaterGun", "TigerSkin", "SunshineofIsrapony",
	]
	await _assert_shop(ui, expected_pairs, "TravellingMerchant seed 12345 paired groups")
	await Helper.dispose_world(self, world)

func test_travellingmerchant_hardmode_expert_and_palworld_bonus() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	world.TravelShopSeedOverrideForTest = 777
	world.WorldEvents.HardmodeOverrideForTest = 1
	world.ResetTravelShopForTest()
	assert_bool(await _open_shop(ui, player, "TravellingMerchant")).is_true()
	var expected_hard: Array = [
		"CrimsonCloak", "BirdieRattle", "DynastyWood", "RedDynastyShingles", "BlueDynastyShingles",
		"Stopwatch", "StickmanVsTerrTerr",
	]
	await _assert_shop(ui, expected_hard, "TravellingMerchant seed 777 hardmode")
	await _close_ui(ui)
	world.WorldEvents.HardmodeOverrideForTest = -1
	world.SetWorldDifficulty("Expert")
	world.ResetTravelShopForTest()
	assert_bool(await _open_shop(ui, player, "TravellingMerchant")).is_true()
	var expected_expert: Array = [
		"SteampunkCup", "ActuationAccessory", "BedazzledNectar", "LifeformAnalyzer",
		"BlueEgg", "HeroesFromAnotherWorld",
	]
	await _assert_shop(ui, expected_expert, "TravellingMerchant seed 777 expert")
	await _close_ui(ui)
	world.SetWorldDifficulty("Classic")
	player.ClearMainInventory()
	player.GiveItem("PalworldDigtoise", 1)
	world.ResetTravelShopForTest()
	assert_bool(await _open_shop(ui, player, "TravellingMerchant")).is_true()
	var expected_bonus: Array = [
		"PalworldPalMetalArmorBody", "PalworldPalMetalArmorLegs",
		"SteampunkCup", "ActuationAccessory", "BedazzledNectar", "LifeformAnalyzer", "KargohsSummon",
	]
	await _assert_shop(ui, expected_bonus, "TravellingMerchant seed 777 Palworld case19 bonus")
	await _buy_slot(ui, player, 0, "PalworldPalMetalArmorBody")
	await _close_ui(ui)
	# Armor pieces do not trigger the carried companion condition; reopen shows base stock.
	assert_bool(await _open_shop(ui, player, "TravellingMerchant")).is_true()
	await _assert_shop(ui, expected_default_list(), "TravellingMerchant seed 777 no Palworld trigger")
	await Helper.dispose_world(self, world)

func expected_default_list() -> Array:
	return ["SteampunkCup", "ActuationAccessory", "BedazzledNectar", "LifeformAnalyzer", "KargohsSummon"]
