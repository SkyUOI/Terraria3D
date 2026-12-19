extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-ZOOLOGIST-SHOP-LEATHER-WHIP-SOURCE-BATCH:
# - Vanilla Zoologist / BestiaryGirl (NPC 633): EntityType, NPC_633 23-frame sheet,
#   Portrait_BestiaryGirl (vanilla Portrait_Zoologista), NPC_Head_26 bestiary icon,
#   Town.BestiaryGirlNames.Name_1 and localised greeting/mood.
# - Vanilla Chest.SetupShop case 23 stock order across Bestiary completion thresholds,
#   night/moonPhase 0, hardmode/blood moon, Solar Pillar/Plantera, party and pricing,
#   including the removed-recipe Leather Whip (BlandWhip 4672) source.
# - Real Bestiary completion report path smoke check and Forest/space happiness pricing.

const TOWN_NPC := {
	"sprite": "NPC_633", "frames": 23, "portrait": "Portrait_BestiaryGirl.png",
	"name_key": "Town.BestiaryGirlNames.Name_1", "head": "NPC_Head_26.png",
}

const BASE_PRICES := {
	"BallOfFuseWire": 500000,
	"CritterShampoo": 100000,
	"DarkHorseSaddle": 250000,
	"DeadCellsSwarmGrenade": 100000,
	"DiggingMoleMinecart": 500000,
	"DogEars": 30000,
	"DogTail": 30000,
	"DontHurtCrittersBook": 50000,
	"FairyGlowstick": 75,
	"FullMoonSqueakyToy": 300000,
	"JoustingLance": 60000,
	"KiteCrawltipede": 20000,
	"KiteKoi": 20000,
	"LeatherWhip": 50000,
	"LicenseBunny": 50000,
	"LicenseCat": 50000,
	"LicenseDog": 50000,
	"LightningCarrot": 500000,
	"MajesticHorseSaddle": 250000,
	"MolluskWhistle": 200000,
	"MoonGlobe": 30000,
	"MudBud": 500000,
	"PaintedHorseSaddle": 250000,
	"PaintingKaguya": 10000,
	"RabbitOrder": 150000,
	"SquirrelHook": 20000,
	"TeleportationPylonVictory": 1000000,
	"TheWerewolf": 10000,
	"TreeGlobe": 30000,
	"VanityTreeSakuraSeed": 10000,
	"VanityTreeYellowWillowSeed": 10000,
	"WorldGlobe": 30000,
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

func _open_shop(ui: Control, player: CharacterBody3D, npc_id: String, park: bool = true) -> bool:
	await _close_ui(ui)
	if park:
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

func _zoologist_stock(pct: float, day: bool, hardmode: bool, bloodmoon: bool,
		solar: bool, plantera: bool, party: bool, fairy: bool) -> Array:
	var s: Array = []
	if fairy:
		s.append("FairyGlowstick")
	s.append("DontHurtCrittersBook")
	if not day:
		s.append("TheWerewolf")
	if pct >= 0.45:
		s.append("PaintingKaguya")
	if pct >= 0.1:
		s.append("SquirrelHook")
	if pct >= 0.03:
		s.append("LeatherWhip")
	s.append("LicenseCat")
	if pct >= 0.25:
		s.append("LicenseDog")
	if pct >= 0.45:
		s.append("LicenseBunny")
	if pct >= 0.3:
		s.append("VanityTreeSakuraSeed")
	if pct >= 0.3:
		s.append("VanityTreeYellowWillowSeed")
	if solar:
		s.append("KiteCrawltipede")
	if pct >= 0.1:
		s.append("KiteKoi")
	if pct >= 0.3:
		s.append("CritterShampoo")
	if pct >= 0.25:
		s.append("MolluskWhistle")
	if pct >= 0.3:
		s.append("PaintedHorseSaddle")
	if pct >= 0.3:
		s.append("MajesticHorseSaddle")
	if pct >= 0.3:
		s.append("DarkHorseSaddle")
	if pct >= 0.3 and hardmode:
		s.append("JoustingLance")
	if pct >= 0.25:
		s.append("DiggingMoleMinecart")
	if pct >= 0.4:
		s.append("RabbitOrder")
	if hardmode and bloodmoon:
		s.append("FullMoonSqueakyToy")
	if plantera:
		s.append("MudBud")
	if pct >= 0.5:
		s.append("TreeGlobe")
	if pct >= 0.5:
		s.append("WorldGlobe")
	if pct >= 0.5:
		s.append("MoonGlobe")
	if pct >= 0.5:
		s.append("LightningCarrot")
	if pct >= 0.7:
		s.append("BallOfFuseWire")
	if pct >= 1.0:
		s.append("TeleportationPylonVictory")
	if party:
		s.append("DeadCellsSwarmGrenade")
	s.append("DogEars")
	s.append("DogTail")
	return s

func test_zoologist_npc_sprite_portrait_head_and_dialog() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	await _close_ui(ui)
	var npc := _find_npc("BestiaryGirl")
	assert_object(npc).override_failure_message("BestiaryGirl/Zoologist town NPC should spawn").is_not_null()
	if npc == null:
		await Helper.dispose_world(self, world)
		return
	var expected_name := str(TranslationServer.translate(str(TOWN_NPC["name_key"])))
	assert_bool(expected_name != "" and expected_name != str(TOWN_NPC["name_key"])).is_true()
	assert_str(str(npc.GivenName)).override_failure_message(
		"Zoologist should use vanilla BestiaryGirlNames.Name_1").is_equal(expected_name)
	var sprite = npc.get_node("Hd2dSprite")
	assert_str(str(sprite.SpriteName)).override_failure_message("Zoologist should use NPC_633").is_equal("NPC_633")
	assert_int(int(sprite.TotalFrames)).override_failure_message("Zoologist should use 23 frames").is_equal(23)
	for asset_path in [
		"res://resources/images/NPC_633.png",
		"res://resources/images/TownNPCs/Portraits/Portrait_BestiaryGirl.png",
		"res://resources/images/NPC_Head_26.png",
	]:
		assert_object(load(asset_path)).override_failure_message("Missing asset " + asset_path).is_not_null()
	_park_all_npcs_far(player)
	var talked := await _talk_to(ui, player, "BestiaryGirl")
	assert_object(talked).override_failure_message("Could not talk to Zoologist").is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(ui.IsTalking).is_true()
	assert_str(str(ui.find_child("NpcName", true, false).text)).is_equal(expected_name)
	var portrait = ui.find_child("Portrait", true, false)
	assert_object(portrait.texture).is_not_null()
	if portrait.texture != null:
		assert_str(portrait.texture.resource_path.get_file()).is_equal("Portrait_BestiaryGirl.png")
	var greeting := str(ui.find_child("Speech", true, false).text)
	assert_bool(not greeting.is_empty() and not greeting.contains("Greeting") and not greeting.contains("Main.Terraria3D.Town.")).override_failure_message(
		"Zoologist greeting not localized (got %s)" % greeting).is_true()
	assert_object(ui.find_child("Shop", true, false)).override_failure_message(
		"Zoologist missing Shop action").is_not_null()
	var mood_btn = ui.find_child("Mood", true, false)
	assert_object(mood_btn).override_failure_message("Zoologist missing Mood action").is_not_null()
	if mood_btn != null:
		mood_btn.emit_signal("pressed")
		await get_tree().process_frame
		var mood_text := str(ui.find_child("Speech", true, false).text)
		assert_bool(not mood_text.is_empty() and not mood_text.contains("TownNPCMood")).override_failure_message(
			"Zoologist mood line not localized (got %s)" % mood_text).is_true()
	await Helper.dispose_world(self, world)

func test_zoologist_stock_thresholds_leather_whip_purchase_and_happiness() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	# Housed in Forest (Like 0.94) alone (LoveSpace 0.95) -> 0.89.
	_park_all_npcs_far(player)
	var zoologist := _find_npc("BestiaryGirl")
	assert_object(zoologist).is_not_null()
	if zoologist != null:
		zoologist.HomePosition = player.global_position + Vector3(1.7, 0.0, -2.0)
		zoologist.global_position = zoologist.HomePosition
		zoologist.HasMovedIn = true
		world.WorldEvents.BestiaryCompletionOverrideForTest = 0.0
		if await _open_shop(ui, player, "BestiaryGirl", false):
			assert_bool(absf(float(ui.CurrentShopPriceMultiplier) - 0.89) < 0.001).override_failure_message(
				"Housed Zoologist in Forest should be 0.89, got %s" % str(ui.CurrentShopPriceMultiplier)).is_true()
			await _assert_shop(ui, _zoologist_stock(0.0, true, false, false, false, false, false, false), "Zoologist 0%")
			await _close_ui(ui)

	# 3% unlocks the Leather Whip (vanilla BlandWhip 4672) source.
	world.WorldEvents.BestiaryCompletionOverrideForTest = 0.031
	assert_bool(await _open_shop(ui, player, "BestiaryGirl")).is_true()
	await _assert_shop(ui, _zoologist_stock(0.031, true, false, false, false, false, false, false), "Zoologist 3%")
	await _buy_slot(ui, player, 1, "LeatherWhip")
	await _close_ui(ui)

	world.WorldEvents.BestiaryCompletionOverrideForTest = 0.11
	assert_bool(await _open_shop(ui, player, "BestiaryGirl")).is_true()
	await _assert_shop(ui, _zoologist_stock(0.11, true, false, false, false, false, false, false), "Zoologist 11%")
	await _close_ui(ui)

	world.WorldEvents.BestiaryCompletionOverrideForTest = 0.5
	assert_bool(await _open_shop(ui, player, "BestiaryGirl")).is_true()
	await _assert_shop(ui, _zoologist_stock(0.5, true, false, false, false, false, false, false), "Zoologist 50%")
	await _close_ui(ui)

	# Night moonPhase 0 adds The Werewolf before the progressive stock.
	world.WorldEvents.BestiaryCompletionOverrideForTest = 0.031
	world.DayCycleNode.SetMinutes(60.0)
	assert_bool(await _open_shop(ui, player, "BestiaryGirl")).is_true()
	await _assert_shop(ui, _zoologist_stock(0.031, false, false, false, false, false, false, false), "Zoologist night 3%")
	await _close_ui(ui)

	# Real Bestiary completion report path: a fresh world with only the Zoologist chat
	# (one discovered entry) stays below the 3% threshold and stocks the base items.
	world.WorldEvents.BestiaryCompletionOverrideForTest = -1.0
	world.DayCycleNode.SetMinutes(600.0)
	assert_bool(await _open_shop(ui, player, "BestiaryGirl")).is_true()
	assert_str(str(ui.ShopItemAt(0))).override_failure_message(
		"Real Bestiary report should stock DontHurtCrittersBook first").is_equal("DontHurtCrittersBook")
	assert_bool(int(ui.ShopStockCount) >= 4).is_true()
	await _close_ui(ui)
	await Helper.dispose_world(self, world)

func test_zoologist_stock_hardmode_events_and_party() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	world.WorldEvents.BestiaryCompletionOverrideForTest = 1.0
	world.WorldEvents.HardmodeOverrideForTest = 1
	world.MarkBossDefeated("SolarPillar")
	world.MarkBossDefeated("Plantera")
	world.WorldEvents.StartBloodMoon()
	assert_bool(await _open_shop(ui, player, "BestiaryGirl")).override_failure_message(
		"Could not open Zoologist at 100%").is_true()
	await _assert_shop(ui, _zoologist_stock(1.0, false, true, true, true, true, false, false),
		"Zoologist 100% hardmode blood moon")
	await _close_ui(ui)

	world.WorldEvents.EndBloodMoon()
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.BestiaryCompletionOverrideForTest = 0.5
	assert_bool(world.WorldEvents.StartParty()).is_true()
	assert_bool(await _open_shop(ui, player, "BestiaryGirl")).is_true()
	await _assert_shop(ui, _zoologist_stock(0.5, true, true, false, true, true, true, false),
		"Zoologist 50% day party")
	await _close_ui(ui)
	world.WorldEvents.ToggleParty()
	world.WorldEvents.HardmodeOverrideForTest = -1
	world.WorldEvents.BestiaryCompletionOverrideForTest = -1.0
	await Helper.dispose_world(self, world)
