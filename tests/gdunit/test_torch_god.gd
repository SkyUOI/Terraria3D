class_name TestTorchGod
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-20C Torch God (vanilla Player.TryRecalculatingTorchLuck / TorchAttack /
# Projectile 949 AI_184_BadTorchLuck / Item 5043 Torch God's Favor):
# - TorchGodsFavor item/icon/localization, Buff_80 Blackout HUD icon, biome torch item icons,
#   torch swap UI toggle (Extra_211) + achievement unlock.
# - Trigger rules: >100 lit torches in 40 tiles, underground, no Favor in inventory, cooldown 0,
#   biome torches not yet unlocked.
# - 21-tick attack cycle, torch extinguish/relight, hostile Projectile_949 speed/damage scaling
#   (Journey 20 / Classic 40 / Expert 80 / Master 120), completion drop after >=95 attacks,
#   early interruption (surface/death) without Favor.
# - PlacedTorch biome styles, item icon mapping, lighting colors and unlit visuals.

func _spawn_world() -> Array:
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
	player.HealthMax = 100000
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	return [world, player, ui]

func _make_torch(world: Node, pos: Vector3, style: int = 0):
	var torch = load("res://src/PlacedTorch.cs").new()
	torch.TorchStyle = style
	torch.position = pos
	torch.add_to_group("placed_torch")
	world.add_child(torch)
	return torch

func _spawn_torch_cluster(world: Node, center: Vector3, count: int) -> Array:
	var torches: Array = []
	for i in range(count):
		var x := float(i % 11 - 5) * 0.42
		var z := float((i / 11) % 11 - 5) * 0.42
		var y := float(i / 121) * 0.35
		torches.append(_make_torch(world, center + Vector3(x, y, z), 0))
	return torches

func _count_lit_torches() -> int:
	var lit := 0
	for node in get_tree().get_nodes_in_group("placed_torch"):
		if is_instance_valid(node) and bool(node.IsLit):
			lit += 1
	return lit

func _count_unlit_torches() -> int:
	var unlit := 0
	for node in get_tree().get_nodes_in_group("placed_torch"):
		if is_instance_valid(node) and not bool(node.IsLit):
			unlit += 1
	return unlit

func _count_dropped(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func _clear_group(group: String) -> void:
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame

func _group_nodes(group: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out

func test_torch_god_favor_item_assets_localization_ui_and_achievement() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var torch_god = world.TorchGod

	for asset in ["Item_5043.png", "Buff_80.png", "Extra_211.png"]:
		assert_bool(ResourceLoader.exists("res://resources/images/" + asset)).override_failure_message(
			"Missing Torch God runtime asset: " + asset).is_true()
	var torch_icon_ids := {
		0: 8, 7: 433, 9: 974, 13: 3004, 16: 4383, 18: 4385, 19: 4386, 20: 4387, 21: 4388, 22: 5293, 23: 5353,
	}
	for style in torch_icon_ids:
		var item_id := str(torch_god.StyleItemIdForTest(int(style)))
		assert_bool(item_id != "").override_failure_message("No item icon id for torch style %d" % int(style)).is_true()
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(torch_icon_ids[int(style)]))).override_failure_message(
			"Missing biome torch icon for style %d (%s)" % [int(style), item_id]).is_true()

	# Registration / localized item text and Buff_80 / achievement strings.
	player.ClearMainInventory()
	player.GiveItem("TorchGodsFavor", 1)
	assert_int(player.CountInventoryItem("TorchGodsFavor")).override_failure_message(
		"TorchGodsFavor item is not registered").is_equal(1)
	assert_bool(player.SelectItemById("TorchGodsFavor")).is_true()
	TranslationServer.set_locale("en-US")
	assert_str(str(TranslationServer.translate("Items.ItemName.TorchGodsFavor"))).is_equal("Torch God's Favor")
	assert_str(str(TranslationServer.translate("Items.ItemTooltip.TorchGodsFavor"))).is_equal(
		"Unlocks an ability toggle to the left of the inventory\nWhen enabled normal torches change according to your biome")
	TranslationServer.set_locale("zh-Hans")
	assert_str(str(TranslationServer.translate("Items.ItemName.TorchGodsFavor"))).is_equal("火把神的恩宠")
	assert_bool(str(TranslationServer.translate("Game.BuffName.Blackout")) != "Game.BuffName.Blackout").is_true()
	assert_bool(str(TranslationServer.translate("Game.BuffDescription.Blackout")) != "Game.BuffDescription.Blackout").is_true()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in ["Main.Terraria3D.Achievement.GAIN_TORCH_GODS_FAVOR.Name",
				"Main.Terraria3D.Achievement.GAIN_TORCH_GODS_FAVOR.Description"]:
			var text := str(TranslationServer.translate(key))
			assert_bool(text != key and not text.is_empty()).override_failure_message(
				"Missing achievement localization %s in %s" % [key, locale]).is_true()
	TranslationServer.set_locale("en-US")

	# Blackout buff has authentic Buff_80 icon and appears in the HUD buff bar.
	player.ApplyBuff("Blackout", 5.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("Blackout")).is_true()
	assert_bool(int(ui.VisibleBuffSlotCount) >= 1).override_failure_message(
		"Blackout should use the Buff_80 HUD buff slot").is_true()
	player.RemoveBuff("Blackout")

	# Before consuming the Favor, the swap toggle is hidden and no unlock is present.
	assert_bool(player.UnlockedBiomeTorches).is_false()
	assert_bool(bool(ui.TorchSwapButtonVisible)).is_false()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_bool(player.UnlockedBiomeTorches).override_failure_message(
		"Using Torch God's Favor should unlock biome torches").is_true()
	assert_bool(player.UsingBiomeTorches).override_failure_message(
		"Using Torch God's Favor should enable biome torch swapping").is_true()
	assert_int(player.CountInventoryItem("TorchGodsFavor")).override_failure_message(
		"Torch God's Favor should be consumed on use").is_equal(0)
	assert_bool(player.IsAchievementUnlocked("GAIN_TORCH_GODS_FAVOR")).override_failure_message(
		"Torch God achievement should unlock").is_true()
	assert_bool(bool(ui.TorchSwapButtonVisible)).override_failure_message(
		"Biome torch swap toggle should appear after unlocking").is_true()
	assert_int(int(ui.TorchSwapButtonFrame)).is_equal(1)
	assert_bool(player.VerifyTorchGodSaveRoundTripForTest("torch_god_roundtrip_test")).override_failure_message(
		".plr save/load should preserve UnlockedBiomeTorches and UsingBiomeTorches").is_true()

	# The UI toggle flips UsingBiomeTorches and Extra_211 frame 1 <-> 0.
	assert_bool(bool(ui.ToggleBiomeTorchSwap())).is_false()
	assert_bool(player.UsingBiomeTorches).is_false()
	assert_int(int(ui.TorchSwapButtonFrame)).is_equal(0)
	assert_bool(bool(ui.ToggleBiomeTorchSwap())).is_true()
	assert_bool(player.UsingBiomeTorches).is_true()
	assert_int(int(ui.TorchSwapButtonFrame)).is_equal(1)

	# Using a second Favor after unlock must not consume it.
	player.GiveItem("TorchGodsFavor", 1)
	assert_bool(player.SelectItemById("TorchGodsFavor")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("TorchGodsFavor")).is_equal(1)

	await Helper.dispose_world(self, world)

func test_torch_god_trigger_rules_and_torch_scan() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var torch_god = world.TorchGod
	torch_god.set_physics_process(false)
	player.set_physics_process(false)

	var surface_pos: Vector3 = player.global_position
	assert_bool(torch_god.IsPlayerUnderground(player)).override_failure_message(
		"Player standing on the surface should not count as underground").is_false()
	var underground_pos := surface_pos + Vector3(0.0, -10.0, 0.0)
	player.global_position = underground_pos
	assert_bool(torch_god.IsPlayerUnderground(player)).override_failure_message(
		"Player moved 10 m down should be underground").is_true()

	# Ignore decorative world-structure torches so the scan count is exact for this world.
	await _clear_group("placed_torch")
	# 100 lit torches do not trigger; the 101st triggers vanilla >100 threshold.
	_spawn_torch_cluster(world, underground_pos, 100)
	torch_god.ResetForTest()
	assert_bool(torch_god.ScanForTest()).is_false()
	assert_int(int(torch_god.NearbyTorchCount)).override_failure_message(
		"Trigger scan should count 100 lit torches within 40 tiles").is_equal(100)
	assert_bool(torch_god.IsEventActive).is_false()
	_make_torch(world, underground_pos + Vector3(0.0, 1.2, 0.0), 0)
	assert_bool(torch_god.ScanForTest()).override_failure_message(
		"101 lit torches underground should anger the Torch God").is_true()
	assert_int(int(torch_god.NearbyTorchCount)).is_equal(101)
	assert_bool(torch_god.IsEventActive).is_true()

	# A Favor in the main inventory suppresses the trigger.
	torch_god.ResetForTest()
	player.ClearMainInventory()
	player.GiveItem("TorchGodsFavor", 1)
	assert_bool(torch_god.ScanForTest()).override_failure_message(
		"Having Torch God's Favor in inventory must prevent retriggering").is_false()
	assert_bool(torch_god.IsEventActive).is_false()
	player.ClearMainInventory()
	assert_bool(torch_god.ScanForTest()).is_true()
	torch_god.ResetForTest()

	# Surface position suppresses the trigger even with 101 torches nearby.
	player.global_position = surface_pos
	assert_bool(torch_god.ScanForTest()).is_false()
	assert_bool(torch_god.IsEventActive).is_false()
	player.global_position = underground_pos

	# RelightTorches sets the 3600-tick cooldown that suppresses immediate retrigger.
	torch_god.ResetForTest()
	torch_god.StartEventForTest()
	torch_god.AdvanceTicksForTest(1, false)
	torch_god.EndEventEarlyForTest()
	assert_int(int(torch_god.TorchGodCooldownTicks)).is_equal(3600)
	assert_int(_count_unlit_torches()).is_equal(0)
	assert_bool(torch_god.ScanForTest()).is_false()
	assert_bool(torch_god.IsEventActive).is_false()

	# Once Torch God's Favor is consumed, the event never retriggers.
	player.ClearMainInventory()
	player.GiveItem("TorchGodsFavor", 1)
	player.SelectItemById("TorchGodsFavor")
	player.UseSelectedItem()
	assert_bool(player.UnlockedBiomeTorches).is_true()
	torch_god.ResetForTest()
	assert_bool(torch_god.ScanForTest()).is_false()
	assert_bool(torch_god.IsEventActive).is_false()

	await Helper.dispose_world(self, world)

func test_torch_god_attacks_projectile_damage_scaling_and_favor_drop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var torch_god = world.TorchGod
	torch_god.set_physics_process(false)
	player.set_physics_process(false)
	await _clear_group("placed_torch")
	var surface_pos: Vector3 = player.global_position
	var underground_pos := surface_pos + Vector3(0.0, -10.0, 0.0)
	player.global_position = underground_pos
	var torches := _spawn_torch_cluster(world, underground_pos, 101)
	assert_int(torches.size()).is_equal(101)

	# First attack happens on the 21st active tick (torchFunTimer > 20).
	torch_god.ResetForTest()
	torch_god.StartEventForTest()
	torch_god.AdvanceTicksForTest(20, true)
	assert_int(int(torch_god.NumberOfTorchAttacksMade)).is_equal(0)
	assert_int(_group_nodes("torch_god_projectile").size()).is_equal(0)
	torch_god.AdvanceTicksForTest(1, true)
	assert_int(int(torch_god.NumberOfTorchAttacksMade)).is_equal(1)
	assert_int(_count_unlit_torches()).override_failure_message(
		"One torch should be extinguished per attack").is_equal(1)
	assert_int(int(torch_god.UnlitTorchCount)).is_equal(1)
	var projectiles: Array = _group_nodes("torch_god_projectile")
	assert_int(projectiles.size()).override_failure_message(
		"Each Torch God attack should spawn one Projectile 949 flame").is_equal(1)
	if projectiles.size() == 1:
		var proj = projectiles[0]
		assert_int(int(proj.Damage)).override_failure_message(
			"Classic Torch God flame damage should be 40").is_equal(40)
		assert_int(int(proj.TrailSampleCount)).is_equal(8)
		assert_bool(bool(proj.TileCollide)).is_false()
		assert_float(float(proj.TravelRemaining)).is_greater(0.0)
		assert_bool(bool(proj.HasImpacted)).is_false()

	# The flame flies to the player and deals 40 contact damage (defense 0).
	# Neutralize incoming Main.DamageVar so the exact 40 Classic damage is observable.
	player.IncomingDamageVarianceRollOverrideForTest = 0
	var hp_before: int = int(player.Health)
	var deadline := Engine.get_physics_frames() + 180
	while Engine.get_physics_frames() < deadline and int(player.Health) >= hp_before:
		await get_tree().physics_frame
	var dealt: int = hp_before - int(player.Health)
	assert_int(dealt).override_failure_message(
		"Torch God projectile 949 should deal 40 Classic damage (got %d)" % dealt).is_equal(40)
	deadline = Engine.get_physics_frames() + 120
	while Engine.get_physics_frames() < deadline and _group_nodes("torch_god_projectile").size() > 0:
		await get_tree().physics_frame
	assert_int(_group_nodes("torch_god_projectile").size()).is_equal(0)

	# HostileProjectileDamageMultiplier: Expert 80, Master 120, Journey 20.
	for entry in [["Expert", 80], ["Master", 120], ["Journey", 20], ["Classic", 40]]:
		await _clear_group("torch_god_projectile")
		world.SetWorldDifficulty(str(entry[0]))
		torch_god.ResetForTest()
		torch_god.StartEventForTest()
		torch_god.AdvanceTicksForTest(21, true)
		var scaled := _group_nodes("torch_god_projectile")
		assert_int(scaled.size()).override_failure_message(
			"Expected a Torch God projectile on %s" % str(entry[0])).is_equal(1)
		if scaled.size() > 0:
			assert_int(int(scaled[0].Damage)).override_failure_message(
				"Torch God projectile damage mismatch on %s" % str(entry[0])).is_equal(int(entry[1]))
		for p in scaled:
			p.queue_free()
		await get_tree().process_frame
	world.SetWorldDifficulty("Classic")
	await _clear_group("torch_god_projectile")
	await _clear_group("dropped_item")

	# Finishing all 101 torches (>=95 attacks) relights them and drops Torch God's Favor.
	player.ClearMainInventory()
	torch_god.ResetForTest()
	torch_god.StartEventForTest()
	torch_god.AdvanceTicksForTest(21 * 100, false)
	assert_int(int(torch_god.NumberOfTorchAttacksMade)).is_equal(100)
	torch_god.AdvanceTicksForTest(21, false)
	assert_int(int(torch_god.NumberOfTorchAttacksMade)).is_equal(101)
	assert_bool(torch_god.IsEventActive).is_true()
	torch_god.AdvanceTicksForTest(21, false)
	assert_bool(torch_god.IsEventActive).override_failure_message(
		"Torch God event should finish once no lit torches remain").is_false()
	assert_int(int(torch_god.NumberOfTorchAttacksMade)).is_equal(101)
	assert_int(int(torch_god.LastEventAttackCount)).is_equal(101)
	assert_bool(torch_god.LastEventGrantedFavor).is_true()
	assert_int(int(torch_god.CompletedEventCount)).is_equal(1)
	assert_int(int(torch_god.TorchGodCooldownTicks)).is_equal(3600)
	assert_int(_count_unlit_torches()).is_equal(0)
	assert_int(_count_lit_torches()).is_equal(101)
	assert_int(_count_dropped("TorchGodsFavor")).override_failure_message(
		"Surviving >=95 Torch God attacks should drop Torch God's Favor").is_equal(1)
	assert_bool(torch_god.ScanForTest()).is_false()

	# Interrupting after 10 attacks (surface/death EndOngoingTorchGodEvent) relights but grants no Favor.
	await _clear_group("dropped_item")
	player.ClearMainInventory()
	torch_god.ResetForTest()
	torch_god.StartEventForTest()
	torch_god.AdvanceTicksForTest(21 * 10, false)
	assert_int(_count_unlit_torches()).is_equal(10)
	torch_god.EndEventEarlyForTest()
	assert_bool(torch_god.IsEventActive).is_false()
	assert_bool(torch_god.LastEventGrantedFavor).is_false()
	assert_int(_count_unlit_torches()).is_equal(0)
	assert_int(_count_dropped("TorchGodsFavor")).is_equal(0)

	# Moving above the surface ends the active event on the next tick without Favor.
	torch_god.ResetForTest()
	player.global_position = underground_pos
	torch_god.StartEventForTest()
	torch_god.AdvanceTicksForTest(21 * 5, false)
	assert_int(_count_unlit_torches()).is_equal(5)
	player.global_position = surface_pos
	torch_god.AdvanceTicksForTest(1, false)
	assert_bool(torch_god.IsEventActive).is_false()
	assert_bool(torch_god.LastEventGrantedFavor).is_false()
	assert_int(_count_unlit_torches()).is_equal(0)
	assert_int(_count_dropped("TorchGodsFavor")).is_equal(0)

	await Helper.dispose_world(self, world)

func test_biome_torch_styles_icons_lighting_and_toggle_placement() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var torch_god = world.TorchGod
	torch_god.set_physics_process(false)
	await _clear_group("placed_torch")
	var expected_biomes := {
		"Forest": 0, "Snow": 9, "Desert": 16, "Jungle": 21,
		"Corruption": 18, "Crimson": 19, "Hallow": 20, "Aether": 23,
	}
	for biome in expected_biomes:
		assert_int(int(torch_god.StyleForBiomeForTest(str(biome)))).override_failure_message(
			"Biome torch style mismatch for %s" % str(biome)).is_equal(int(expected_biomes[biome]))
	# The central spawn area is Forest, so the same -> Torch style mapping applies there.
	assert_int(int(torch_god.ResolveBiomeStyleAtForTest(player.global_position))).is_equal(0)

	# PlacedTorch renders sculpted 3D dual-state biome torch models (lit shaft+Flame / unlit off_mesh)
	# and authentic vanilla TorchID light colors.
	var torch = _make_torch(world, player.global_position + Vector3(-1.4, 0.0, 0.0), 9)
	assert_bool(torch != null).is_true()
	assert_bool(torch.IsLit).is_true()
	assert_bool(bool(torch.Has3DModel)).is_true()
	assert_bool(bool(torch.HasOffMesh)).is_true()
	assert_str(str(torch.IconItemId)).is_equal("IceTorch")
	var ice_color: Color = torch.LightColor
	assert_float(ice_color.b).is_greater(ice_color.r)
	var model = torch.get_node("TorchPivot/TorchModel")
	assert_bool(model is MeshInstance3D and model.mesh is ArrayMesh).is_true()
	assert_str(str(model.mesh.resource_name)).is_equal("IceTorch")
	assert_int(int(model.mesh.get_surface_count())).is_equal(2)
	torch.SetLit(false)
	assert_bool(torch.IsLit).is_false()
	assert_str(str(model.mesh.resource_name)).is_equal("IceTorchOff")
	assert_int(int(model.mesh.get_surface_count())).is_equal(1)
	torch.SetTorchStyle(16)
	assert_str(str(torch.IconItemId)).is_equal("DesertTorch")
	assert_str(str(model.mesh.resource_name)).is_equal("DesertTorchOff")
	assert_float(torch.LightColor.r).is_greater(torch.LightColor.g)
	torch.SetLit(true)
	assert_bool(torch.IsLit).is_true()
	assert_str(str(model.mesh.resource_name)).is_equal("DesertTorch")
	assert_int(int(model.mesh.get_surface_count())).is_equal(2)

	# Before unlocking Favor, placing normal Torches always uses style 0.
	var local: Vector3 = world.Terrain.to_local(player.global_position)
	var base := Vector3i(int(floor(local.x)), int(floor(local.y)), int(floor(local.z)))
	var place_at := Vector3i(base.x + 2, base.y, base.z)
	for dy in range(0, 20):
		var cell := Vector3i(base.x + 2, base.y + dy, base.z)
		if world.GetVoxelModel(cell) == 0:
			place_at = cell
			break
	player.ClearMainInventory()
	player.GiveItem("Torch", 2)
	assert_bool(player.SelectItemById("Torch")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(place_at)).override_failure_message(
		"Failed to place Torch before unlock").is_true()
	var placed_before: Array = []
	for node in get_tree().get_nodes_in_group("placed_torch"):
		if is_instance_valid(node) and node != torch:
			placed_before.append(node)
	assert_int(placed_before.size()).is_equal(1)
	if placed_before.size() == 1:
		assert_int(int(placed_before[0].TorchStyle)).is_equal(0)

	# After using Favor in Forest, placement still resolves to style 0 (swap active, biome=Forest).
	player.GiveItem("TorchGodsFavor", 1)
	assert_bool(player.SelectItemById("TorchGodsFavor")).is_true()
	player.UseSelectedItem()
	assert_bool(player.UnlockedBiomeTorches).is_true()
	assert_bool(player.UsingBiomeTorches).is_true()
	var place_at_2 := place_at + Vector3i(1, 0, 0)
	for dx in range(0, 8):
		var cell2 := place_at + Vector3i(dx + 1, 0, 0)
		if world.GetVoxelModel(cell2) == 0:
			place_at_2 = cell2
			break
	assert_bool(player.SelectItemById("Torch")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(place_at_2)).override_failure_message(
		"Failed to place Torch after unlocking biome swap").is_true()
	var newest = null
	for node in get_tree().get_nodes_in_group("placed_torch"):
		if is_instance_valid(node) and node != torch and node not in placed_before:
			newest = node
	assert_bool(newest != null).override_failure_message("Second placed Torch not found").is_true()
	if newest != null:
		assert_int(int(newest.TorchStyle)).override_failure_message(
			"Forest biome torch placement should use standard Torch style 0").is_equal(0)
		assert_bool(str(newest.IconItemId) == "Torch").is_true()

	await Helper.dispose_world(self, world)
