extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-SKELETONMERCHANT-ANGLER-TAXCOLLECTOR-BATCH:
# - Vanilla SkeletonMerchant (NPC 453, case 20 rotating stock), Angler (NPC 369) and
#   TaxCollector (NPC 441): vanilla sprites/portraits/names/heads/greetings/moods.
# - SkeletonMerchant condition branches incl. FlareGun SpelunkerFlare, hardmode Gradient
#   (40000 copper), mech MagicString, blood moon SlapHand and night MagicLantern.

const TOWN_NPCS := {
	"SkeletonMerchant": {
		"sprite": "NPC_453", "frames": 26, "portrait": "Portrait_SkeletonMerchant.png",
		"name_key": "Town.SkeletonMerchantNames.Skellington", "head": "",
	},
	"Angler": {
		"sprite": "NPC_369", "frames": 23, "portrait": "Portrait_Angler.png",
		"name_key": "Town.AnglerNames.Bobby", "head": "NPC_Head_22.png",
	},
	"TaxCollector": {
		"sprite": "NPC_441", "frames": 25, "portrait": "Portrait_TaxCollector.png",
		"name_key": "Town.TaxCollectorNames.McKinly", "head": "NPC_Head_23.png",
	},
}

const BASE_PRICES := {
	"BlueCounterweight": 50000,
	"Bomb": 300,
	"BoneArrow": 15,
	"BoneTorch": 100,
	"Gradient": 40000,
	"MagicLantern": 100000,
	"MagicString": 1000000,
	"Rope": 10,
	"SlapHand": 250000,
	"SpelunkerFlare": 150,
	"SpelunkerGlowstick": 150,
	"StrangeBrew": 500,
	"Torch": 50,
	"WoodenBoomerang": 10000,
	"YoYoGlove": 500000,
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

func _skeleton_stock(day: bool, hardmode: bool, mech: bool, bloodmoon: bool, flaregun: bool) -> Array:
	var s: Array = ["WoodenBoomerang", "StrangeBrew", "SpelunkerGlowstick"]
	if flaregun:
		s.append("SpelunkerFlare")
	s.append_array(["BoneTorch", "BoneArrow", "BlueCounterweight", "Bomb", "Rope"])
	if hardmode:
		s.append_array(["Gradient", "YoYoGlove"])
		if mech:
			s.append("MagicString")
		if bloodmoon:
			s.append("SlapHand")
	if not day:
		s.append("MagicLantern")
	return s

func test_sat_sprites_portraits_names_and_dialogs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	await _close_ui(ui)
	for type_id in TOWN_NPCS:
		var cfg: Dictionary = TOWN_NPCS[type_id]
		var npc := _find_npc(type_id)
		assert_object(npc).override_failure_message("Missing town NPC " + type_id).is_not_null()
		if npc == null:
			continue
		var expected_name := str(TranslationServer.translate(str(cfg["name_key"])))
		assert_bool(expected_name != "" and expected_name != str(cfg["name_key"])).is_true()
		assert_str(str(npc.GivenName)).override_failure_message(
			type_id + " should use " + str(cfg["name_key"])).is_equal(expected_name)
		var sprite = npc.get_node("Hd2dSprite")
		assert_str(str(sprite.SpriteName)).override_failure_message(
			type_id + " sprite mismatch").is_equal(str(cfg["sprite"]))
		assert_int(int(sprite.TotalFrames)).override_failure_message(
			type_id + " frame count mismatch").is_equal(int(cfg["frames"]))
		var assets: Array = [
			"res://resources/images/%s.png" % str(cfg["sprite"]),
			"res://resources/images/TownNPCs/Portraits/%s" % str(cfg["portrait"]),
		]
		if str(cfg["head"]) != "":
			assets.append("res://resources/images/%s" % str(cfg["head"]))
		for asset_path in assets:
			assert_object(load(asset_path)).override_failure_message("Missing asset " + asset_path).is_not_null()
	_park_all_npcs_far(player)
	for type_id in TOWN_NPCS:
		var cfg: Dictionary = TOWN_NPCS[type_id]
		await _close_ui(ui)
		var talked := await _talk_to(ui, player, type_id)
		assert_object(talked).override_failure_message("Could not talk to " + type_id).is_not_null()
		if talked == null:
			continue
		assert_bool(ui.IsTalking).is_true()
		var expected_name := str(TranslationServer.translate(str(cfg["name_key"])))
		assert_str(str(ui.find_child("NpcName", true, false).text)).is_equal(expected_name)
		var portrait = ui.find_child("Portrait", true, false)
		assert_object(portrait.texture).override_failure_message(type_id + " missing portrait").is_not_null()
		if portrait.texture != null:
			assert_str(portrait.texture.resource_path.get_file()).is_equal(str(cfg["portrait"]))
		var greeting := str(ui.find_child("Speech", true, false).text)
		var raw_greeting_key: String = "Main.Terraria3D.Town." + str(type_id) + "Greeting"
		assert_bool(not greeting.is_empty() and greeting != raw_greeting_key and not greeting.begins_with("Main.Terraria3D.Town.")).override_failure_message(
			type_id + " greeting not localized (got %s)" % greeting).is_true()
		if type_id == "SkeletonMerchant":
			assert_object(ui.find_child("Shop", true, false)).override_failure_message(
				"SkeletonMerchant missing Shop action").is_not_null()
		else:
			var shop_btn = ui.find_child("Shop", true, false)
			assert_bool(shop_btn == null or not shop_btn.is_visible_in_tree()).override_failure_message(
				type_id + " must not expose an invented Shop action").is_true()
		var mood_btn = ui.find_child("Mood", true, false)
		if type_id == "SkeletonMerchant":
			# Vanilla ShopHelper.ProcessMood early-returns for NPC 453: no Mood action.
			assert_bool(mood_btn == null or not mood_btn.is_visible_in_tree()).override_failure_message(
				"SkeletonMerchant must not expose a Mood action").is_true()
		else:
			assert_object(mood_btn).override_failure_message(type_id + " missing Mood action").is_not_null()
			if mood_btn != null:
				mood_btn.emit_signal("pressed")
				await get_tree().process_frame
				var mood_text := str(ui.find_child("Speech", true, false).text)
				assert_bool(not mood_text.is_empty() and not mood_text.contains("TownNPCMood")).override_failure_message(
					type_id + " mood line not localized (got %s)" % mood_text).is_true()
	await Helper.dispose_world(self, world)

func test_skeletonmerchant_stock_conditions_and_purchase() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(await _open_shop(ui, player, "SkeletonMerchant")).override_failure_message(
		"Could not open SkeletonMerchant").is_true()
	assert_bool(absf(float(ui.CurrentShopPriceMultiplier) - 1.0) < 0.0001).override_failure_message(
		"SkeletonMerchant price adjustment must remain 1.0 (vanilla ProcessMood early return)").is_true()
	await _assert_shop(ui, _skeleton_stock(true, false, false, false, false), "SkeletonMerchant default")
	await _buy_slot(ui, player, 0, "WoodenBoomerang")
	await _close_ui(ui)

	world.WorldEvents.HardmodeOverrideForTest = 1
	world.MarkBossDefeated("TheDestroyer")
	player.GiveItem("FlareGun", 1)
	world.WorldEvents.StartBloodMoon()
	assert_bool(await _open_shop(ui, player, "SkeletonMerchant")).is_true()
	await _assert_shop(ui, _skeleton_stock(false, true, true, true, true),
		"SkeletonMerchant hardmode mech blood moon FlareGun")
	await _close_ui(ui)
	world.WorldEvents.EndBloodMoon()
	world.WorldEvents.HardmodeOverrideForTest = -1
	await Helper.dispose_world(self, world)
