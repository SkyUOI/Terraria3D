extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const TOMBSTONES := [
	"Tombstone", "GraveMarker", "CrossGraveMarker", "Headstone", "Gravestone",
	"Obelisk", "RichGravestone1",
]

const BANNER_ICONS := {
	"SalamanderBanner": 3391,
	"GiantShellyBanner": 3392,
	"CrawdadBanner": 3393,
}

const BANNER_INGREDIENTS := {
	"SalamanderBanner": ["GiantShellyBanner", "CrawdadBanner"],
	"GiantShellyBanner": ["SalamanderBanner", "CrawdadBanner"],
	"CrawdadBanner": ["SalamanderBanner", "GiantShellyBanner"],
}

const NPC_SPECIAL_CATEGORIES := {
	"Guide": "Guide",
	"Merchant": "Merchant",
	"Nurse": "Nurse",
	"ArmsDealer": "ArmsDealer",
	"Dryad": "Dryad",
	"Demolitionist": "Demolitionist",
	"Clothier": "Clothier",
	"GoblinTinkerer": "GoblinTinkerer",
	"Wizard": "Wizard",
	"Mechanic": "Mechanic",
	"Truffle": "Truffle",
	"Steampunker": "Steampunker",
	"DyeTrader": "DyeTrader",
	"PartyGirl": "PartyGirl",
	"Cyborg": "Cyborg",
	"Painter": "Painter",
	"WitchDoctor": "WitchDoctor",
	"Pirate": "Pirate",
	"Stylist": "Stylist",
	"Angler": "Angler",
	"TaxCollector": "TaxCollector",
	"Tavernkeep": "Bartender",
	"BartenderUnconscious": "Bartender",
	"Golfer": "Golfer",
	"BestiaryGirl": "BestiaryGirl",
	"Princess": "Princess",
	"SantaClaus": "Santa",
	"TravellingMerchant": "TravellingMerchant",
	"SkeletonMerchant": "SkeletonMerchant",
}

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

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
	for enemy in get_tree().get_nodes_in_group("enemy"):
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
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _build_graveyard_platform(world: Node, player: CharacterBody3D) -> Vector3i:
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-6, 5, -10)
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = world.GetBlockModel("Stone")
	for x in range(origin.x - 2, origin.x + 32):
		for z in range(origin.z - 1, origin.z + 2):
			tool.set_voxel(Vector3i(x, origin.y - 1, z), stone)
			for y in range(0, 8):
				tool.set_voxel(Vector3i(x, origin.y + y, z), 0)
	await get_tree().process_frame
	return origin

func _place_furniture(player: CharacterBody3D, item_id: String, anchor: Vector3i) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message(
		"Could not place " + item_id + " at " + str(anchor)).is_true()

func _park_all_npcs_far(player: CharacterBody3D) -> void:
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false

func _find_npc(type_id: String) -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _close_ui(ui: Control) -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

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

func test_graveyard_banners_registered_localized_and_craftable() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ecto := _tr("Legacy.LegacyInterface.124")
	var workbench_name := _tr("Items.ItemName.WorkBench")
	assert_bool(ecto != "Legacy.LegacyInterface.124" and not ecto.is_empty()).is_true()

	for item_id in BANNER_ICONS:
		var icon_id := int(BANNER_ICONS[item_id])
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % icon_id)).override_failure_message(
			"Missing banner icon PNG for " + str(item_id)).is_true()
		assert_object(load("res://resources/images/Item_%d.png" % icon_id)).override_failure_message(
			"Banner icon PNG failed to load for " + str(item_id)).is_not_null()
		var name_key := "Items.ItemName." + str(item_id)
		var translated := _tr(name_key)
		assert_bool(translated != name_key and not translated.is_empty() and not translated.contains("{$")).override_failure_message(
			"Missing localized banner name for " + str(item_id)).is_true()
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Banner item not registered: " + str(item_id)).is_equal(1)
		var requirement := str(player.RecipeRequirementText(str(item_id)))
		assert_bool(requirement.contains(ecto)).override_failure_message(
			str(item_id) + " recipe must require Ecto Mist: " + requirement).is_true()
		assert_bool(requirement.contains(workbench_name)).override_failure_message(
			str(item_id) + " recipe must use the mapped Loom/WorkBench station: " + requirement).is_true()
		player.ClearMainInventory()

	for result_id in BANNER_INGREDIENTS:
		var ingredients: Array = BANNER_INGREDIENTS[result_id]
		var first_id := str(ingredients[0])
		var second_id := str(ingredients[1])
		player.ClearMainInventory()
		player.GiveItem(first_id, 1)
		player.GiveItem(second_id, 1)
		assert_bool(player.CraftItem(str(result_id))).override_failure_message(
			str(result_id) + " must not craft outside a graveyard").is_false()
		assert_int(int(player.CountInventoryItem(first_id))).is_equal(1)
		assert_int(int(player.CountInventoryItem(second_id))).is_equal(1)
		assert_bool(player.CraftItemInGraveyardForTest(str(result_id))).override_failure_message(
			str(result_id) + " should craft from the other two banners inside Ecto Mist").is_true()
		assert_int(int(player.CountInventoryItem(str(result_id)))).is_equal(1)
		assert_int(int(player.CountInventoryItem(first_id))).is_equal(0)
		assert_int(int(player.CountInventoryItem(second_id))).is_equal(0)
		player.ClearMainInventory()

	await Helper.dispose_world(self, world)

func test_graveyard_shader_music_spawns_critters_and_special_dialogue() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var graveyard = world.Graveyard
	var spawner = world.SpawnManager
	var cycle = world.DayCycleNode
	var anchor_base := await _build_graveyard_platform(world, player)

	# Activate the graveyard (7 tombstones = 28 tiles) and advance the vanilla intensity.
	for i in range(7):
		await _place_furniture(player, str(TOMBSTONES[i]), anchor_base + Vector3i(i * 2, 0, 0))
	graveyard.RefreshNow()
	graveyard.AdvanceVisualForTest(2.0)
	assert_bool(bool(graveyard.ZoneActive)).is_true()
	# 28 tiles -> VisualIntensity (28-16)/20 = 0.6 -> FilterProgress Lerp(0,0.75,0.6) = 0.45.
	assert_float(float(graveyard.FilterProgress)).is_equal_approx(0.45, 0.001)

	# SceneState.UpdateGraveyard screen filter contract: target position, progress, intensity 1.2.
	var material = graveyard.FilterMaterialForTest
	assert_object(material).is_not_null()
	if material != null:
		assert_str(str(material.shader.resource_name)).is_equal("GraveyardMistShader")
		assert_float(float(material.get_shader_parameter("intensity"))).is_equal_approx(1.2, 0.001)
		assert_float(float(material.get_shader_parameter("progress"))).is_equal_approx(0.45, 0.001)
		var target_pos: Vector2 = material.get_shader_parameter("target_position")
		assert_bool(target_pos.is_equal_approx(graveyard.FilterTargetPosition)).is_true()
		assert_bool(graveyard.FilterTargetPosition.x >= 0.0 and graveyard.FilterTargetPosition.x <= 1.0).is_true()
		assert_bool(graveyard.FilterTargetPosition.y >= 0.0 and graveyard.FilterTargetPosition.y <= 1.0).is_true()
		assert_bool(material.shader.code.contains("uniform float intensity")).is_true()
		assert_bool(material.shader.code.contains("uniform vec2 target_position")).is_true()
	var filter_layer = graveyard.get_node("GraveyardFilterLayer") as CanvasLayer
	assert_int(filter_layer.layer).is_equal(-2)

	# Normal music selection: MusicID.Graveyard (53) while in the graveyard, day track after leaving.
	cycle.set_process(false)
	cycle.TimeFrozen = true
	cycle.SetMinutes(600.0)
	cycle._process(0.5)
	assert_int(int(cycle.ActiveMusicIndex)).is_equal(53)
	var graveyard_track: AudioStreamPlayer = null
	for child in cycle.get_children():
		if child is AudioStreamPlayer and child.stream != null and str(child.stream.resource_path) == "res://resources/music/Music_53.ogg":
			graveyard_track = child
	assert_object(graveyard_track).override_failure_message("DayCycle did not create Music_53 track").is_not_null()
	if graveyard_track != null:
		assert_bool(graveyard_track.stream.loop).is_true()
		assert_str(str(graveyard_track.bus)).is_equal("Music")
	# Exact vanilla surface graveyard pool weights (averaged across moon phases).
	var day_weights: Dictionary = spawner.GetSpawnPoolWeightsForMode("Graveyard", false, 0, false)
	var night_weights: Dictionary = spawner.GetSpawnPoolWeightsForMode("Graveyard", true, 0, false)
	var hard_day_weights: Dictionary = spawner.GetSpawnPoolWeightsForMode("Graveyard", false, 0, true)
	var hard_night_weights: Dictionary = spawner.GetSpawnPoolWeightsForMode("Graveyard", true, 0, true)
	for required_id in ["Zombie", "DemonEye", "Raven", "TorchZombie", "MaggotZombie",
			"Ghost", "MossZombie", "TheGroom", "TheBride"]:
		assert_bool(day_weights.has(required_id)).override_failure_message(
			"Graveyard day pool missing " + str(required_id)).is_true()
		assert_bool(night_weights.has(required_id)).override_failure_message(
			"Graveyard night pool missing " + str(required_id)).is_true()
	assert_bool(not day_weights.has("GreenSlime") and not day_weights.has("BlueSlime")).override_failure_message(
		"Normal graveyard pool must not fabricate daytime forest slimes").is_true()
	assert_float(float(day_weights["Raven"])).is_equal_approx(1.0 / 12.0, 0.002)
	assert_float(float(day_weights["Ghost"])).is_equal_approx((11.0 / 12.0) * (1.0 / 30.0), 0.002)
	assert_bool(float(day_weights["Zombie"]) > float(day_weights["DemonEye"])).is_true()
	assert_bool(float(day_weights["DemonEye"]) > float(day_weights["Raven"])).is_true()
	assert_bool(float(day_weights["Zombie"]) > float(hard_day_weights["Zombie"])).is_true()
	assert_bool(hard_day_weights.has("HoppinJack") and hard_day_weights.has("WanderingEye")).is_true()
	assert_bool(not hard_day_weights.has("Werewolf") and not hard_day_weights.has("PossessedArmor")).override_failure_message(
		"Hardmode graveyard day must not use night-only Werewolf/Possessed Armor").is_true()
	assert_bool(hard_night_weights.has("HoppinJack") and hard_night_weights.has("WanderingEye")).is_true()
	assert_bool(hard_night_weights.has("PossessedArmor") and hard_night_weights.has("Werewolf")).override_failure_message(
		"Hardmode graveyard night must include Possessed Armor and Werewolf").is_true()
	assert_bool(float(hard_night_weights["PossessedArmor"]) > float(hard_night_weights["Werewolf"]) and
		float(hard_night_weights["Werewolf"]) > 0.01).is_true()
	assert_float(1.0 / float(day_weights["Raven"]) * float(hard_night_weights["HoppinJack"])).is_equal_approx(1.06, 0.08)

	# Friendly graveyard critters: 1/10 surface roll (Maggot/Rat 50/50) + town NPC boost.
	_park_all_npcs_far(player)
	spawner.MaxSpawns = 100
	spawner.SafeZoneRadius = 3.0
	spawner.SpawnHorizontalRange = 18.0
	spawner.SpawnVerticalRange = 30.0
	spawner.SetGraveyardFriendlyRollQueueForTest([0, 0])
	spawner.AttemptSpawnForTest()
	assert_bool(bool(spawner.LastSpawnWasFriendlyCritter)).override_failure_message(
		"Graveyard 1/10 roll 0 should spawn a friendly critter").is_true()
	assert_str(str(spawner.LastAttemptSpawnTypeId)).is_equal("Maggot")
	var critters := get_tree().get_nodes_in_group("graveyard_critters")
	assert_int(critters.size()).is_equal(1)
	var maggot = critters[0]
	assert_str(str(maggot.TypeId)).is_equal("Maggot")
	assert_int(int(maggot.ContactDamage)).is_equal(0)
	assert_int(int(maggot.Health.MaxHealth)).is_equal(5)
	assert_int(int(maggot.Health.Defense)).is_equal(0)
	assert_bool(bool(maggot.IsDead)).is_false()
	assert_float(float(maggot.MoveSpeed)).is_greater(0.0)

	spawner.SetGraveyardFriendlyRollQueueForTest([0, 1])
	spawner.AttemptSpawnForTest()
	assert_bool(bool(spawner.LastSpawnWasFriendlyCritter)).is_true()
	assert_str(str(spawner.LastAttemptSpawnTypeId)).is_equal("Rat")
	assert_int(get_tree().get_nodes_in_group("graveyard_critters").size()).is_equal(2)

	# Failed friendly roll falls through to the normal hostile pool.
	spawner.SetGraveyardFriendlyRollQueueForTest([1])
	spawner.AttemptSpawnForTest()
	assert_bool(bool(spawner.LastSpawnWasFriendlyCritter)).is_false()
	assert_int(get_tree().get_nodes_in_group("graveyard_critters").size()).is_equal(2)

	# A nearby town NPC adds the vanilla 1/9 spawnFriendly branch (still 50/50 Maggot/Rat).
	var guide := _find_npc("Guide")
	assert_object(guide).is_not_null()
	if guide != null:
		guide.global_position = player.global_position + Vector3(2.0, 0.0, -2.0)
		spawner.SetGraveyardFriendlyRollQueueForTest([0, 0])
		spawner.AttemptSpawnForTest()
		assert_bool(bool(spawner.LastSpawnWasFriendlyCritter)).override_failure_message(
			"Nearby town NPC should allow the graveyard spawnFriendly branch").is_true()
		assert_int(get_tree().get_nodes_in_group("graveyard_critters").size()).is_equal(3)
	spawner.SetGraveyardFriendlyRollQueueForTest(null)

	# Vanilla NPC.HasSpecialEventText graveyard lines: all 28 categories localized and mapped.
	for type_id in NPC_SPECIAL_CATEGORIES:
		var category := str(NPC_SPECIAL_CATEGORIES[type_id])
		for line_index in [1, 2]:
			var key := str(ui.GraveyardSpecialTextKeyForTest(str(type_id), int(line_index)))
			var expected_key := "Town.%sSpecialText.Graveyard%d" % [category, int(line_index)]
			assert_str(key).override_failure_message("Key mismatch for " + str(type_id)).is_equal(expected_key)
			var translated := _tr(key)
			assert_bool(translated != key and not translated.is_empty() and not translated.contains("{$")).override_failure_message(
				"Missing graveyard special text for " + key).is_true()
	assert_str(str(ui.GraveyardSpecialTextKeyForTest("OldMan", 1))).is_empty()
	assert_str(str(ui.GraveyardSpecialTextKeyForTest("TownCat", 1))).is_empty()

	# Live conversation: 1/3 graveyard branch overrides the greeting; roll 1/2 keeps normal greeting.
	_park_all_npcs_far(player)
	await _close_ui(ui)
	ui.GraveyardSpecialTextRollOverrideForTest = 0
	ui.GraveyardSpecialTextLineOverrideForTest = 1
	assert_object(await _talk_to(ui, player, "Guide")).override_failure_message(
		"Could not talk to Guide in graveyard").is_not_null()
	assert_str(str(ui.find_child("Speech", true, false).text)).is_equal(_tr("Town.GuideSpecialText.Graveyard1"))
	await _close_ui(ui)

	ui.GraveyardSpecialTextRollOverrideForTest = 0
	ui.GraveyardSpecialTextLineOverrideForTest = 2
	assert_object(await _talk_to(ui, player, "Painter")).override_failure_message(
		"Could not talk to Painter in graveyard").is_not_null()
	assert_str(str(ui.find_child("Speech", true, false).text)).is_equal(_tr("Town.PainterSpecialText.Graveyard2"))
	await _close_ui(ui)

	ui.GraveyardSpecialTextRollOverrideForTest = 1
	ui.GraveyardSpecialTextLineOverrideForTest = 1
	assert_object(await _talk_to(ui, player, "Guide")).is_not_null()
	var normal_guide := _tr("Legacy.LegacyDialog.174").replace("{PlayerName}", str(player.PlayerName)).replace("{InventoryKey}", "Esc")
	assert_str(str(ui.find_child("Speech", true, false).text)).is_equal(normal_guide)
	await _close_ui(ui)

	ui.GraveyardSpecialTextRollOverrideForTest = 0
	ui.GraveyardSpecialTextLineOverrideForTest = 1
	assert_object(await _talk_to(ui, player, "OldMan")).is_not_null()
	assert_str(str(ui.find_child("Speech", true, false).text)).is_equal(_tr("Main.Terraria3D.Town.OldManGreeting"))
	await _close_ui(ui)
	ui.GraveyardSpecialTextRollOverrideForTest = -1
	ui.GraveyardSpecialTextLineOverrideForTest = -1

	# Leaving the graveyard restores the ordinary day track (Music_53 fades out).
	var saved_position := player.global_position
	player.global_position = saved_position + Vector3(1000.0, 0.0, 0.0)
	await get_tree().process_frame
	graveyard.RefreshNow()
	cycle._process(4.0)
	assert_int(int(cycle.ActiveMusicIndex)).is_equal(0)
	player.global_position = saved_position
	await get_tree().process_frame

	await Helper.dispose_world(self, world)
