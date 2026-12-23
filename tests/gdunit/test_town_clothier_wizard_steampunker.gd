extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-CLOTHIER-WIZARD-STEAMPUNKER-SHOP-BATCH:
# - Vanilla Clothier (54), Wizard (108), Steampunker (178): EntityType, vanilla 23-frame
#   sheets NPC_54/NPC_108/NPC_178, Portraits, bestiary heads 7/10/13, localized names,
#   greetings and mood lines.
# - Vanilla Chest.SetupShop cases 5/7/11: exact stock order, condition branches and prices.
# - Happiness biome/relationship additions and the Wand of Sparking shallow-chest source.

const CLOTHIER_DEFAULT := [
	"BlackThread", "PinkThread", "SummerHat", "PlumbersShirt", "PlumbersPants",
	"FamiliarShirt", "FamiliarPants", "FamiliarWig", "TaxCollectorHat", "TaxCollectorSuit",
	"TaxCollectorPants", "PlacePainting", "PaintingRPlace2023",
]
const CLOTHIER_NIGHT := [
	"BlackThread", "PinkThread", "PlumbersShirt", "PlumbersPants",
	"WhiteTuxedoShirt", "WhiteTuxedoPants", "FamiliarShirt", "FamiliarPants",
	"FamiliarWig", "TaxCollectorHat", "TaxCollectorSuit", "TaxCollectorPants",
	"PlacePainting", "PaintingRPlace2023",
]
const CLOTHIER_BLOOD := [
	"BlackThread", "PinkThread", "PlumbersShirt", "PlumbersPants",
	"WhiteTuxedoShirt", "WhiteTuxedoPants", "FamiliarShirt", "FamiliarPants",
	"FamiliarWig", "MimeMask", "FallenTuxedoShirt", "FallenTuxedoPants",
	"TaxCollectorHat", "TaxCollectorSuit", "TaxCollectorPants",
	"PlacePainting", "PaintingRPlace2023",
]
const CLOTHIER_PARTY := [
	"BlackThread", "PinkThread", "SummerHat", "PlumbersShirt", "PlumbersPants",
	"FamiliarShirt", "FamiliarPants", "FamiliarWig", "TaxCollectorHat", "TaxCollectorSuit",
	"TaxCollectorPants", "PartyBundleOfBalloonsAccessory", "PartyBalloonAnimal",
	"FlowerBoyHat", "FlowerBoyShirt", "FlowerBoyPants", "PlacePainting", "PaintingRPlace2023",
]
const WIZARD_DEFAULT := [
	"CrystalBall", "IceRod", "GreaterManaPotion", "Bell", "Harp", "SpellTome",
	"Book", "MusicBox", "EmptyDropper",
]
const WIZARD_BLOODMOON_HARDMODE := [
	"CrystalBall", "IceRod", "GreaterManaPotion", "Bell", "Harp", "SpellTome",
	"Book", "MusicBox", "EmptyDropper", "DeadCellsKillingDeck",
]

const TOWN_NPCS := {
	"Clothier": {
		"sprite": "NPC_54", "frames": 23, "portrait": "Portrait_Clothier.png",
		"name_key": "Town.ClothierNames.Sebastian", "head": "NPC_Head_7.png",
	},
	"Wizard": {
		"sprite": "NPC_108", "frames": 23, "portrait": "Portrait_Wizard.png",
		"name_key": "Town.WizardNames.Dalamar", "head": "NPC_Head_10.png",
	},
	"Steampunker": {
		"sprite": "NPC_178", "frames": 23, "portrait": "Portrait_Steampunker.png",
		"name_key": "Town.SteampunkerNames.Whitney", "head": "NPC_Head_13.png",
	},
}

const BASE_PRICES := {
	"BallaHat": 10000,
	"Bell": 10000,
	"BlackThread": 10000,
	"BlendOMatic": 100000,
	"Book": 1500,
	"Clentaminator": 2000000,
	"Cog": 700,
	"ConveyorBeltLeft": 500,
	"ConveyorBeltRight": 500,
	"CrystalBall": 100000,
	"DeadCellsKillingDeck": 200000,
	"DirtSolution": 1500,
	"EmptyDropper": 100,
	"FallenTuxedoPants": 250000,
	"FallenTuxedoShirt": 250000,
	"FamiliarPants": 10000,
	"FamiliarShirt": 10000,
	"FamiliarWig": 10000,
	"FleshCloningVaat": 100000,
	"FlowerBoyHat": 30000,
	"FlowerBoyPants": 30000,
	"FlowerBoyShirt": 30000,
	"GreaterManaPotion": 500,
	"GreenSolution": 1500,
	"GangstaHat": 10000,
	"Harp": 10000,
	"IceRod": 500000,
	"LesionStation": 100000,
	"LogicGateLamp_Faulty": 20000,
	"LogicGateLamp_Off": 1000,
	"LogicGateLamp_On": 1000,
	"LogicGate_AND": 20000,
	"LogicGate_NAND": 20000,
	"LogicGate_NOR": 20000,
	"LogicGate_NXOR": 20000,
	"LogicGate_OR": 20000,
	"LogicGate_XOR": 20000,
	"MimeMask": 20000,
	"MusicBox": 100000,
	"PaintingRPlace2023": 10000,
	"PartyBalloonAnimal": 20000,
	"PartyBundleOfBalloonsAccessory": 20000,
	"PinkThread": 10000,
	"PlacePainting": 10000,
	"PlumbersPants": 250000,
	"PlumbersShirt": 250000,
	"PurpleSolution": 1500,
	"RedSolution": 1500,
	"SandSolution": 1500,
	"SnowSolution": 1500,
	"SpellTome": 50000,
	"StaticHook": 500000,
	"SteampunkBoiler": 100000,
	"SteampunkHat": 15000,
	"SteampunkMinecart": 100000,
	"SteampunkPants": 15000,
	"SteampunkShirt": 15000,
	"SteampunkWings": 3000000,
	"SummerHat": 10000,
	"TaxCollectorHat": 30000,
	"TaxCollectorPants": 30000,
	"TaxCollectorSuit": 30000,
	"WhiteTuxedoPants": 250000,
	"WhiteTuxedoShirt": 250000,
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

func _world_is_crimson(ui: Control, player: CharacterBody3D) -> bool:
	var opened := await _open_shop(ui, player, "Dryad")
	var crimson := opened and str(ui.ShopItemAt(12)) == "CrimsonPlanterBox"
	if opened:
		await _close_ui(ui)
	return crimson

func _steampunker_stock(crimson: bool, hardmode: bool, golem: bool, trio: bool,
		bloodmoon: bool, moonlord: bool) -> Array:
	var s: Array = ["Clentaminator", "SteampunkHat", "SteampunkShirt", "SteampunkPants"]
	if golem:
		s.append("SteampunkWings")
	if hardmode:
		s.append("StaticHook")
	s.append_array([
		"LogicGate_AND", "LogicGate_OR", "LogicGate_XOR", "LogicGate_NAND",
		"LogicGate_NOR", "LogicGate_NXOR", "LogicGateLamp_On", "LogicGateLamp_Off",
		"LogicGateLamp_Faulty", "ConveyorBeltLeft", "ConveyorBeltRight", "BlendOMatic",
	])
	if trio:
		s.append("SteampunkBoiler")
	s.append("FleshCloningVaat" if crimson else "LesionStation")
	if bloodmoon:
		s.append("RedSolution" if crimson else "PurpleSolution")
	else:
		s.append("GreenSolution")
	if moonlord:
		s.append_array(["SandSolution", "SnowSolution", "DirtSolution"])
	if hardmode:
		s.append_array(["Cog", "SteampunkMinecart"])
	return s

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

func test_town_npc_sprites_portraits_names_and_dialogs() -> void:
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
		for asset_path in [
			"res://resources/images/%s.png" % str(cfg["sprite"]),
			"res://resources/images/TownNPCs/Portraits/%s" % str(cfg["portrait"]),
			"res://resources/images/%s" % str(cfg["head"]),
		]:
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
		assert_bool(not greeting.is_empty() and not greeting.contains("Greeting") and not greeting.contains("Main.Terraria3D.Town.")).override_failure_message(
			type_id + " greeting not localized (got %s)" % greeting).is_true()
		assert_object(ui.find_child("Shop", true, false)).override_failure_message(
			type_id + " missing Shop action").is_not_null()
		var mood_btn = ui.find_child("Mood", true, false)
		assert_object(mood_btn).override_failure_message(type_id + " missing Mood action").is_not_null()
		if mood_btn != null:
			mood_btn.emit_signal("pressed")
			await get_tree().process_frame
			var mood_text := str(ui.find_child("Speech", true, false).text)
			assert_bool(not mood_text.is_empty() and not mood_text.contains("TownNPCMood")).override_failure_message(
				type_id + " mood line not localized (got %s)" % mood_text).is_true()
	await Helper.dispose_world(self, world)

func test_clothier_stock_conditions_and_purchase() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	world.DayCycleNode.SetMinutes(600.0)
	assert_bool(await _open_shop(ui, player, "Clothier")).override_failure_message(
		"Could not open Clothier").is_true()
	await _assert_shop(ui, CLOTHIER_DEFAULT, "Clothier day")
	await _buy_slot(ui, player, 0, "BlackThread")
	await _close_ui(ui)

	world.DayCycleNode.SetMinutes(60.0)
	assert_bool(await _open_shop(ui, player, "Clothier")).is_true()
	await _assert_shop(ui, CLOTHIER_NIGHT, "Clothier night")
	await _close_ui(ui)

	world.WorldEvents.StartBloodMoon()
	assert_bool(await _open_shop(ui, player, "Clothier")).is_true()
	await _assert_shop(ui, CLOTHIER_BLOOD, "Clothier blood moon night")
	await _close_ui(ui)
	world.WorldEvents.EndBloodMoon()
	world.DayCycleNode.SetMinutes(600.0)

	assert_bool(world.WorldEvents.StartParty()).is_true()
	assert_bool(await _open_shop(ui, player, "Clothier")).is_true()
	await _assert_shop(ui, CLOTHIER_PARTY, "Clothier party day")
	await _close_ui(ui)
	world.WorldEvents.ToggleParty()
	await Helper.dispose_world(self, world)

func test_wizard_stock_and_hardmode_blood_moon() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(await _open_shop(ui, player, "Wizard")).override_failure_message(
		"Could not open Wizard").is_true()
	await _assert_shop(ui, WIZARD_DEFAULT, "Wizard default")
	await _buy_slot(ui, player, 6, "Book")
	await _close_ui(ui)

	world.WorldEvents.HardmodeOverrideForTest = 1
	assert_bool(await _open_shop(ui, player, "Wizard")).is_true()
	await _assert_shop(ui, WIZARD_DEFAULT, "Wizard hardmode no blood moon")
	await _close_ui(ui)

	world.WorldEvents.StartBloodMoon()
	assert_bool(await _open_shop(ui, player, "Wizard")).is_true()
	await _assert_shop(ui, WIZARD_BLOODMOON_HARDMODE, "Wizard hardmode blood moon")
	await _close_ui(ui)
	world.WorldEvents.EndBloodMoon()
	world.WorldEvents.HardmodeOverrideForTest = -1
	await Helper.dispose_world(self, world)

func test_steampunker_stock_world_evil_and_progression() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var crimson := await _world_is_crimson(ui, player)
	assert_bool(await _open_shop(ui, player, "Steampunker")).override_failure_message(
		"Could not open Steampunker").is_true()
	await _assert_shop(ui, _steampunker_stock(crimson, false, false, false, false, false), "Steampunker default")
	await _buy_slot(ui, player, 13, "ConveyorBeltLeft")
	await _close_ui(ui)

	world.MarkBossDefeated("Golem")
	assert_bool(await _open_shop(ui, player, "Steampunker")).is_true()
	await _assert_shop(ui, _steampunker_stock(crimson, false, true, false, false, false), "Steampunker Golem")
	await _close_ui(ui)

	world.WorldEvents.HardmodeOverrideForTest = 1
	world.MarkBossDefeated("EyeOfCthulhu")
	world.MarkBossDefeated("EaterOfWorlds")
	world.MarkBossDefeated("Skeletron")
	assert_bool(await _open_shop(ui, player, "Steampunker")).is_true()
	await _assert_shop(ui, _steampunker_stock(crimson, true, true, true, false, false),
		"Steampunker hardmode Golem trio")
	await _close_ui(ui)

	world.WorldEvents.StartBloodMoon()
	assert_bool(await _open_shop(ui, player, "Steampunker")).is_true()
	await _assert_shop(ui, _steampunker_stock(crimson, true, true, true, true, false),
		"Steampunker blood moon solutions")
	await _close_ui(ui)

	world.MarkBossDefeated("MoonLord")
	assert_bool(await _open_shop(ui, player, "Steampunker")).is_true()
	await _assert_shop(ui, _steampunker_stock(crimson, true, true, true, true, true),
		"Steampunker Moon Lord solutions")
	await _close_ui(ui)
	world.WorldEvents.EndBloodMoon()
	world.WorldEvents.HardmodeOverrideForTest = -1
	await Helper.dispose_world(self, world)

func test_happiness_relationships_and_wand_of_sparking_source() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	_park_all_npcs_far(player)
	var clothier := _find_npc("Clothier")
	var mechanic := _find_npc("Mechanic")
	assert_object(clothier).is_not_null()
	assert_object(mechanic).is_not_null()
	if clothier != null and mechanic != null:
		clothier.HomePosition = player.global_position + Vector3(1.7, 0.0, -2.0)
		clothier.global_position = clothier.HomePosition
		clothier.HasMovedIn = true
		if await _open_shop(ui, player, "Clothier", false):
			assert_bool(absf(float(ui.CurrentShopPriceMultiplier) - 0.95) < 0.001).override_failure_message(
				"Housed Clothier alone should be 0.95, got %s" % str(ui.CurrentShopPriceMultiplier)).is_true()
			await _close_ui(ui)
		mechanic.HomePosition = clothier.HomePosition + Vector3(1.5, 0.0, 0.0)
		mechanic.global_position = mechanic.HomePosition
		mechanic.HasMovedIn = true
		if await _open_shop(ui, player, "Clothier", false):
			assert_bool(absf(float(ui.CurrentShopPriceMultiplier) - 1.06) < 0.001).override_failure_message(
				"Clothier + hated Mechanic should be 1.06, got %s" % str(ui.CurrentShopPriceMultiplier)).is_true()
			assert_bool(not str(ui.CurrentShopHappinessReport).is_empty()).is_true()
			await _close_ui(ui)

	_park_all_npcs_far(player)
	var wizard := _find_npc("Wizard")
	var steampunker := _find_npc("Steampunker")
	assert_object(wizard).is_not_null()
	assert_object(steampunker).is_not_null()
	if wizard != null and steampunker != null:
		wizard.HomePosition = player.global_position + Vector3(1.7, 0.0, -2.0)
		wizard.global_position = wizard.HomePosition
		wizard.HasMovedIn = true
		steampunker.HomePosition = wizard.HomePosition + Vector3(1.5, 0.0, 0.0)
		steampunker.global_position = steampunker.HomePosition
		steampunker.HasMovedIn = true
		if await _open_shop(ui, player, "Steampunker", false):
			assert_bool(absf(float(ui.CurrentShopPriceMultiplier) - 1.01) < 0.001).override_failure_message(
				"Steampunker + disliked Wizard should be 1.01, got %s" % str(ui.CurrentShopPriceMultiplier)).is_true()
			await _close_ui(ui)

	var chests := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node):
			chests[str(node.ChestKey)] = node
	assert_bool(chests.has("Adventure")).override_failure_message("Missing starter Adventure chest").is_true()
	if chests.has("Adventure"):
		assert_bool(chests["Adventure"].CountItem("WandOfSparking") >= 1).override_failure_message(
			"Starter chest should include Wand of Sparking shallow-chest source").is_true()
	await Helper.dispose_world(self, world)

func test_town_npcs_do_not_consume_enemy_spawn_cap() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	world.get_node("SpawnManager/SpawnTimer").stop()
	var pos: Vector3 = player.global_position + Vector3(6.0, 1.0, 6.0)
	for i in range(5):
		world.SpawnManager.SpawnMinion("GreenSlime", pos)
		await get_tree().process_frame
		var found := false
		for enemy in get_tree().get_nodes_in_group("enemy"):
			if is_instance_valid(enemy) and str(enemy.TypeId) == "GreenSlime":
				found = true
				enemy.queue_free()
				break
		assert_bool(found).override_failure_message(
			"Town NPCs must not consume enemy spawn cap slot %d" % i).is_true()
		await get_tree().process_frame
		await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_clothier_taxcollector_and_frost_legion_stock() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	world.DayCycleNode.SetMinutes(600.0)

	world.MarkFrostLegionDefeated()
	assert_bool(await _open_shop(ui, player, "Clothier")).override_failure_message(
		"Could not open Clothier (frost day)").is_true()
	var frost_day: Array = CLOTHIER_DEFAULT.duplicate()
	frost_day.insert(frost_day.find("PlacePainting"), "BallaHat")
	await _assert_shop(ui, frost_day, "Clothier frost day")
	await _close_ui(ui)

	world.DayCycleNode.SetMinutes(60.0)
	assert_bool(await _open_shop(ui, player, "Clothier")).is_true()
	var frost_night: Array = CLOTHIER_NIGHT.duplicate()
	frost_night.insert(frost_night.find("PlacePainting"), "GangstaHat")
	await _assert_shop(ui, frost_night, "Clothier frost night")
	await _close_ui(ui)

	# Removing the town Tax Collector removes TaxCollectorHat/Suit/Pants.
	var tax := _find_npc("TaxCollector")
	assert_object(tax).override_failure_message("TaxCollector should spawn").is_not_null()
	if tax != null:
		tax.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	world.DayCycleNode.SetMinutes(600.0)
	assert_bool(await _open_shop(ui, player, "Clothier")).is_true()
	var without_tax: Array = []
	for id in frost_day:
		if not str(id).begins_with("TaxCollector"):
			without_tax.append(id)
	await _assert_shop(ui, without_tax, "Clothier frost day without TaxCollector")
	await _close_ui(ui)
	await Helper.dispose_world(self, world)
