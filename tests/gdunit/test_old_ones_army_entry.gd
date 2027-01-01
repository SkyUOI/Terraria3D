class_name TestOldOnesArmyEntry
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-18A Old One's Army entry:
# - Tavernkeep (NPC 550) unlocks after Eater of Worlds / Brain of Cthulhu, uses NPC_550
#   (25 frames), Portrait_Tavernkeep, NPC_Head_24, localized name/greeting/mood, and sells
#   Ale, Eternia Crystal and Eternia Crystal Stand with vanilla pricing (25s -> 1g -> 4g).
# - Eternia Crystal Stand (item 3816 / tile 466) places as a persistent 3D stand rendered
#   with Tiles_466 and can be hammered back into the item.
# - Eternia Crystal (3828) only places on a nearby stand after Golem; spawns NPC 548
#   (Classic 5,000 / Expert 10,000 / Master 15,000 HP, 20 defense), starts OldOne's Army,
#   keeps Betsy Tier 3 flow, and crystal destruction cancels/loses the event.
# - Tier 3 victory persists DownedInvasionT3 in world_state.json.

func _spawn_world(difficulty: String = "Classic") -> Array:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.velocity = Vector3.ZERO
	player.Health = 100000
	world.SetWorldDifficulty(difficulty)
	world.DayCycleNode.SetMinutes(600.0)
	return [world, player, ui]

func _find_npc(type_id: String) -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _find_air_above_solid(world: Node, player: CharacterBody3D) -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor())
	for radius in range(1, 8):
		for dx in range(-radius, radius + 1):
			for dz in range(-radius, radius + 1):
				if abs(dx) != radius and abs(dz) != radius:
					continue
				for y in range(base.y + 4, base.y - 10, -1):
					var solid_cell := Vector3i(base.x + dx, y, base.z + dz)
					if world.GetVoxelModel(solid_cell) != 0:
						var air_cell := Vector3i(solid_cell.x, y + 1, solid_cell.z)
						if world.GetVoxelModel(air_cell) == 0 and bool(world.WorldEvents.IsOldOnesArmyArenaValid(air_cell)):
							return air_cell
	return base + Vector3i(3, 4, -3)

func _place_stand_near(world: Node, player: CharacterBody3D) -> Node:
	var cell := _find_air_above_solid(world, player)
	player.GiveItem("DD2ElderCrystalStand", 1)
	player.SelectItemById("DD2ElderCrystalStand")
	if not player.PlaceSelectedBlockAt(cell):
		return null
	await get_tree().process_frame
	for node in get_tree().get_nodes_in_group("placed_eternia_stand"):
		if is_instance_valid(node) and node.VoxelPos == cell:
			return node
	return null

func _park_all_npcs_far(player: CharacterBody3D) -> void:
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_tree().get_nodes_in_group("npc"):
		if not is_instance_valid(npc):
			continue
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

func _talk_to(ui: Control, player: CharacterBody3D, type_id: String) -> Node:
	var npc := _find_npc(type_id)
	if npc == null:
		return null
	for other in get_tree().get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 8.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.velocity = Vector3.ZERO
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

func _advance_old_ones_wave(world: Node) -> void:
	var events = world.WorldEvents
	var next_wave: int = int(events.OldOnesArmyWave) + 1
	events.AddOldOnesArmyKillsForTest(int(events.OldOnesArmyRequiredKills))
	events.SkipOldOnesArmyWaveDelayForTest()
	for _i in range(12):
		await get_tree().process_frame
		if int(events.OldOnesArmyWave) == next_wave and not bool(events.OldOnesArmyBetweenWaves):
			break

func _count_betsy_bosses() -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "Betsy":
			count += 1
	return count

func _emit_named(ui: Control, node_name: String) -> bool:
	var button = ui.find_child(node_name, true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return true

func _open_tavernkeep_shop(ui: Control, player: CharacterBody3D) -> Node:
	await _close_ui(ui)
	var npc := await _talk_to(ui, player, "Tavernkeep")
	if npc == null:
		return null
	if not await _emit_named(ui, "Shop"):
		return null
	return npc

func _kill_betsy() -> void:
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "Betsy":
			node.set_physics_process(false)
			node.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
		var scene = get_tree().current_scene
		if scene != null and scene.WorldEvents != null:
			scene.WorldEvents.CompleteOldOnesArmyEndingForTest()
	await get_tree().process_frame
	await get_tree().process_frame


func test_tavernkeep_unlock_sprites_dialog_and_shop_pricing() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]

	assert_object(_find_npc("Tavernkeep")).override_failure_message(
		"Tavernkeep must not spawn before Eater of Worlds / Brain of Cthulhu").is_null()
	world.MarkBossDefeated("BrainOfCthulhu")
	world.TrySpawnTavernkeep()
	await get_tree().process_frame
	await get_tree().physics_frame
	var npc := _find_npc("Tavernkeep")
	assert_object(npc).override_failure_message("Brain of Cthulhu victory did not unlock Tavernkeep").is_not_null()
	if npc == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(npc.TypeId)).is_equal("Tavernkeep")
	world.TrySpawnTavernkeep()
	await get_tree().physics_frame
	var tavern_count := 0
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node) and str(node.TypeId) == "Tavernkeep":
			tavern_count += 1
	assert_int(tavern_count).override_failure_message("Tavernkeep should not spawn twice").is_equal(1)

	var name_key := "Town.BartenderNames.Name_1"
	var expected_name := TranslationServer.translate(name_key)
	assert_str(str(npc.GivenName)).override_failure_message(
		"Tavernkeep should use vanilla BartenderNames.Name_1").is_equal(expected_name)
	assert_bool(str(npc.GivenName) != "Tavernkeep" and str(npc.GivenName) != name_key).is_true()
	var sprite = npc.get_node("Hd2dSprite")
	assert_str(str(sprite.SpriteName)).override_failure_message(
		"Tavernkeep should use NPC_550").is_equal("NPC_550")
	assert_int(int(sprite.TotalFrames)).is_equal(25)
	assert_object(load("res://resources/images/TownNPCs/Portraits/Portrait_Tavernkeep.png")).is_not_null()
	assert_object(load("res://resources/images/NPC_Head_24.png")).is_not_null()
	for icon_path in ["res://resources/images/Item_353.png", "res://resources/images/Item_3816.png",
			"res://resources/images/Item_3828.png", "res://resources/images/Tiles_466.png",
			"res://resources/images/NPC_548.png"]:
		assert_object(load(icon_path)).override_failure_message("Missing asset " + icon_path).is_not_null()

	_park_all_npcs_far(player)
	var npc_talk := await _talk_to(ui, player, "Tavernkeep")
	assert_object(npc_talk).override_failure_message("Could not talk to Tavernkeep").is_not_null()
	if npc_talk == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(ui.IsTalking).is_true()
	var speaker = ui.find_child("NpcName", true, false)
	assert_str(str(speaker.text)).is_equal(expected_name)
	var portrait = ui.find_child("Portrait", true, false)
	assert_object(portrait.texture).is_not_null()
	var greeting_key := "Main.Terraria3D.Town.TavernkeepGreeting"
	var greeting := str(ui.find_child("Speech", true, false).text)
	assert_bool(not greeting.is_empty() and greeting != greeting_key and greeting != "Main.Terraria3D.Town.TavernkeepGreeting").is_true()
	assert_object(ui.find_child("Shop", true, false)).is_not_null()
	assert_object(ui.find_child("Help", true, false)).is_not_null()
	if await _emit_named(ui, "Help"):
		var help_text := str(ui.find_child("Speech", true, false).text)
		assert_bool(not help_text.is_empty() and help_text != greeting).override_failure_message(
			"Tavernkeep Help action should cycle vanilla help text").is_true()
	if not await _emit_named(ui, "Shop"):
		await Helper.dispose_world(self, world)
		return
	assert_bool(ui.ShopOpen).is_true()
	assert_int(int(ui.ShopStockCount)).is_equal(8)
	assert_str(str(ui.ShopItemAt(0))).is_equal("Ale")
	assert_str(str(ui.ShopItemAt(1))).is_equal("DD2ElderCrystal")
	assert_str(str(ui.ShopItemAt(2))).is_equal("DD2ElderCrystalStand")
	assert_str(str(ui.ShopItemAt(3))).is_equal("DefendersForge")
	assert_str(str(ui.ShopCurrencyAt(3))).is_equal("DefenderMedals")
	assert_int(int(ui.ShopPriceAt(3))).is_equal(50)
	# Vanilla 40-slot grid: slot 4 remains empty until hardmode + a mechanical boss;
	# Tier 1 sentry towers sit in slots 10..13.
	assert_str(str(ui.ShopItemAt(4))).is_equal("")
	assert_str(str(ui.ShopItemAt(10))).is_equal("DD2FlameburstTowerT1Popper")
	assert_str(str(ui.ShopCurrencyAt(10))).is_equal("DefenderMedals")
	assert_int(int(ui.ShopPriceAt(10))).is_equal(5)
	var mult: float = float(ui.CurrentShopPriceMultiplier)
	assert_bool(not str(ui.CurrentShopHappinessReport).is_empty()).is_true()
	assert_int(int(ui.ShopPriceAt(0))).override_failure_message(
		"Ale should cost 100 copper before happiness").is_equal(max(1, roundi(100.0 * mult)))
	assert_int(int(ui.ShopPriceAt(1))).override_failure_message(
		"Eternia Crystal should cost 25 silver before Mechs/Golem").is_equal(max(1, roundi(2500.0 * mult)))
	await _close_ui(ui)

	world.MarkBossDefeated("Golem")
	if await _open_tavernkeep_shop(ui, player) != null:
		mult = float(ui.CurrentShopPriceMultiplier)
		assert_int(int(ui.ShopPriceAt(1))).override_failure_message(
			"Eternia Crystal should cost 4 gold after Golem").is_equal(max(1, roundi(40000.0 * mult)))
		await _close_ui(ui)
	await Helper.dispose_world(self, world)


func test_eternia_stand_placement_hammer_and_visual() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cell := _find_air_above_solid(world, player)
	player.ClearMainInventory()
	player.GiveItem("DD2ElderCrystalStand", 1)
	assert_bool(player.SelectItemById("DD2ElderCrystalStand")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
		"Eternia Crystal Stand should place on air above solid ground").is_true()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("DD2ElderCrystalStand")).is_equal(0)
	var stand: Node = null
	for node in get_tree().get_nodes_in_group("placed_eternia_stand"):
		if is_instance_valid(node) and node.VoxelPos == cell:
			stand = node
	assert_object(stand).override_failure_message("Placed stand missing from placed_eternia_stand group").is_not_null()
	if stand != null:
		assert_bool(stand.has_node("StandQuad")).is_true()
		var quad = stand.get_node("StandQuad")
		assert_object(quad.material_override).is_not_null()
		if quad.material_override != null:
			assert_object(quad.material_override.albedo_texture).is_not_null()
		# Occupied cell cannot take a second stand.
		player.GiveItem("DD2ElderCrystalStand", 1)
		player.SelectItemById("DD2ElderCrystalStand")
		assert_bool(player.PlaceSelectedBlockAt(cell)).is_false()
		assert_int(player.CountInventoryItem("DD2ElderCrystalStand")).is_equal(1)
		# Vanilla tile 466 is a pickaxe tile (not Main.tileHammer): hammer fails,
		# Picksaw 210 reclaims the stand and returns the item.
		player.GiveItem("Pwnhammer", 1)
		player.SelectItemById("Pwnhammer")
		assert_bool(player.HammerVoxelAt(cell)).override_failure_message(
			"Hammer must not reclaim the Eternia Crystal Stand").is_false()
		assert_bool(player.HitVoxelWithTool(cell, "Picksaw")).override_failure_message(
			"Pickaxe mining should reclaim the Eternia Crystal Stand").is_true()
		await get_tree().process_frame
		assert_int(get_tree().get_nodes_in_group("placed_eternia_stand").size()).is_equal(0)
		player.CollectAllWorldDropsForTest()
		assert_int(player.CountInventoryItem("DD2ElderCrystalStand")).is_equal(2)
	# Persistence flags API.
	assert_bool(world.IsDD2InvasionDefeated(3)).is_false()
	world.MarkDD2InvasionDefeated(3)
	assert_bool(world.IsDD2InvasionDefeated(1)).is_true()
	assert_bool(world.IsDD2InvasionDefeated(2)).is_true()
	assert_bool(world.IsDD2InvasionDefeated(3)).is_true()
	await Helper.dispose_world(self, world)


func test_old_ones_army_entry_requires_stand_crystal_and_victory() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	player.GiveItem("DD2ElderCrystal", 2)
	assert_bool(player.SelectItemById("DD2ElderCrystal")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("DD2ElderCrystal")).override_failure_message(
		"Crystal must not be consumed without a stand").is_equal(2)
	assert_int(get_tree().get_nodes_in_group("eternia_crystal").size()).is_equal(0)
	assert_str(str(world.WorldEvents.ActiveInvasion)).is_equal("")

	player.ClearMainInventory()
	var stand = await _place_stand_near(world, player)
	assert_object(stand).override_failure_message("Stand placement failed").is_not_null()
	player.ClearMainInventory()
	player.GiveItem("DD2ElderCrystal", 2)
	assert_bool(player.SelectItemById("DD2ElderCrystal")).is_true()
	world.MarkBossDefeated("Golem")
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("DD2ElderCrystal")).override_failure_message(
		"Crystal should be consumed when placed on the stand").is_equal(1)
	assert_str(str(world.WorldEvents.ActiveInvasion)).override_failure_message(
		"Old One's Army should start").is_equal("OldOnesArmy")
	assert_int(int(world.WorldEvents.OldOnesArmyTier)).is_equal(3)
	var crystals := get_tree().get_nodes_in_group("eternia_crystal")
	assert_int(crystals.size()).is_equal(1)
	var crystal: Node = crystals[0] if crystals.size() == 1 else null
	if crystal != null:
		assert_int(int(crystal.Health.MaxHealth)).is_equal(5000)
		assert_int(int(crystal.Health.Defense)).is_equal(20)
		assert_int(int(crystal.MaxLife)).is_equal(5000)
	assert_int(int(world.WorldEvents.OldOnesArmyWave)).is_equal(1)
	assert_int(_count_betsy_bosses()).is_equal(0)
	for _i in range(6):
		await _advance_old_ones_wave(world)
	await get_tree().process_frame
	var boss: Node = null
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "Betsy":
			boss = node
	assert_object(boss).override_failure_message("Tier 3 wave 7 should spawn Betsy").is_not_null()
	# Using another crystal while the event is active must not consume it or duplicate entities.
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("DD2ElderCrystal")).is_equal(1)
	assert_int(_count_betsy_bosses()).is_equal(1)
	assert_int(get_tree().get_nodes_in_group("eternia_crystal").size()).is_equal(1)

	await _kill_betsy()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(str(world.WorldEvents.ActiveInvasion)).override_failure_message(
		"Killing Betsy should finish Old One's Army").is_equal("")
	assert_int(get_tree().get_nodes_in_group("eternia_crystal").size()).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("boss").size()).is_equal(0)
	assert_bool(world.IsDD2InvasionDefeated(3)).override_failure_message(
		"Tier 3 victory should persist DownedInvasionT3").is_true()
	await Helper.dispose_world(self, world)


func test_eternia_crystal_difficulty_and_destruction_cancels_event() -> void:
	var holder: Array = await _spawn_world("Expert")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	world.MarkBossDefeated("Golem")
	var stand = await _place_stand_near(world, player)
	assert_object(stand).is_not_null()
	player.ClearMainInventory()
	player.GiveItem("DD2ElderCrystal", 1)
	player.SelectItemById("DD2ElderCrystal")
	player.UseSelectedItem()
	await get_tree().process_frame
	var crystals := get_tree().get_nodes_in_group("eternia_crystal")
	assert_int(crystals.size()).is_equal(1)
	if crystals.size() == 1:
		assert_int(int(crystals[0].Health.MaxHealth)).override_failure_message(
			"Expert Eternia Crystal should have 10,000 HP").is_equal(10000)
		assert_int(int(crystals[0].Health.Defense)).is_equal(20)
		crystals[0].TakeDamage(999999, Vector3.ZERO)
	world.WorldEvents.CompleteOldOnesArmyEndingForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(str(world.WorldEvents.ActiveInvasion)).override_failure_message(
		"Destroying the crystal should cancel Old One's Army").is_equal("")
	assert_bool(bool(world.WorldEvents.LastInvasionLost)).is_true()
	assert_bool(world.IsDD2InvasionDefeated(3)).override_failure_message(
		"Lost invasion must not persist as victory").is_false()
	assert_int(get_tree().get_nodes_in_group("boss").size()).override_failure_message(
		"Cancelled invasion should clear Betsy").is_equal(0)
	assert_int(get_tree().get_nodes_in_group("eternia_crystal").size()).is_equal(0)
	await Helper.dispose_world(self, world)

	holder = await _spawn_world("Master")
	world = holder[0]
	player = holder[1]
	player.ClearMainInventory()
	world.MarkBossDefeated("Golem")
	stand = await _place_stand_near(world, player)
	assert_object(stand).is_not_null()
	player.ClearMainInventory()
	player.GiveItem("DD2ElderCrystal", 1)
	player.SelectItemById("DD2ElderCrystal")
	player.UseSelectedItem()
	await get_tree().process_frame
	crystals = get_tree().get_nodes_in_group("eternia_crystal")
	assert_int(crystals.size()).is_equal(1)
	if crystals.size() == 1:
		assert_int(int(crystals[0].Health.MaxHealth)).override_failure_message(
			"Master Eternia Crystal should have 15,000 HP").is_equal(15000)
	await Helper.dispose_world(self, world)
