class_name TestOldOnesArmySentries
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-18D Old One's Army core:
# - Etherian Mana (3822) starter drops (5 x 2), wave kill drops, and purge when event ends.
# - Tavernkeep Defender Medal currency shop progression (Forge + T1/T2/T3 sentry towers) and
#   Defender's Forge (item 3813 / tile 463) placement + 40-slot storage + Tiles_463 visual.
# - All 12 sentry tower items (Flameburst/Ballista/Lightning Aura/Explosive Trap T1-T3),
#   placement cost of 10 Etherian Mana while defending an Eternia Crystal, lifetime, and combat.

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
	return Helper.ensure_town_npc(get_tree(), type_id)

func _find_air_above_solid(world: Node, player: CharacterBody3D, need_arena: bool = false) -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor())
	for radius in range(1, 9):
		for dx in range(-radius, radius + 1):
			for dz in range(-radius, radius + 1):
				if abs(dx) != radius and abs(dz) != radius:
					continue
				for y in range(base.y + 5, base.y - 12, -1):
					var solid_cell := Vector3i(base.x + dx, y, base.z + dz)
					if world.GetVoxelModel(solid_cell) != 0:
						var air_cell := Vector3i(solid_cell.x, y + 1, solid_cell.z)
						if world.GetVoxelModel(air_cell) != 0:
							continue
						if need_arena and not bool(world.WorldEvents.IsOldOnesArmyArenaValid(air_cell)):
							continue
						return air_cell
	return base + Vector3i(3, 4, -3)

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

func _place_stand_and_start(world: Node, player: CharacterBody3D) -> Array:
	var cell := _find_air_above_solid(world, player, true)
	player.GiveItem("DD2ElderCrystalStand", 1)
	player.SelectItemById("DD2ElderCrystalStand")
	if not player.PlaceSelectedBlockAt(cell):
		return [null, null]
	await get_tree().process_frame
	player.GiveItem("DD2ElderCrystal", 1)
	player.SelectItemById("DD2ElderCrystal")
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().physics_frame
	var crystals := get_tree().get_nodes_in_group("eternia_crystal")
	return [null, crystals[0] if crystals.size() == 1 else null]

func _count_dropped(item_id: String) -> int:
	var total := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and str(d.ItemId) == item_id:
			total += int(d.Amount)
	return total

func _free_enemies() -> void:
	for enemy in get_tree().get_nodes_in_group("dd2_enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame

func test_tavernkeep_defender_medal_shop_and_defenders_forge() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]

	world.MarkBossDefeated("BrainOfCthulhu")
	world.TrySpawnTavernkeep()
	await get_tree().process_frame
	await get_tree().physics_frame
	_park_all_npcs_far(player)
	assert_object(await _open_tavernkeep_shop(ui, player)).override_failure_message(
		"Could not open Tavernkeep shop").is_not_null()
	if ui.ShopOpen:
		assert_int(int(ui.ShopStockCount)).is_equal(8)
		assert_str(str(ui.ShopItemAt(0))).is_equal("Ale")
		assert_str(str(ui.ShopCurrencyAt(0))).is_equal("coins")
		assert_str(str(ui.ShopItemAt(3))).is_equal("DefendersForge")
		assert_str(str(ui.ShopCurrencyAt(3))).is_equal("DefenderMedals")
		assert_int(int(ui.ShopPriceAt(3))).is_equal(50)
		var t1_ids := [
			"DD2FlameburstTowerT1Popper", "DD2BallistraTowerT1Popper",
			"DD2ExplosiveTrapT1Popper", "DD2LightningAuraT1Popper",
		]
		for i in range(4):
			assert_str(str(ui.ShopItemAt(10 + i))).is_equal(t1_ids[i])
			assert_str(str(ui.ShopCurrencyAt(10 + i))).is_equal("DefenderMedals")
			assert_int(int(ui.ShopPriceAt(10 + i))).is_equal(5)
		assert_str(str(ui.ShopItemAt(4))).is_equal("")
		assert_str(str(ui.ShopItemAt(14))).is_equal("")

		# Defender Medal purchases do not touch coins, and fail when medals are short.
		player.ClearMainInventory()
		var coins_before: int = int(player.TotalCopperCoins)
		player.GiveItem("DefenderMedal", 5)
		assert_bool(bool(ui.TryBuyShopSlotIntoInventory(10))).override_failure_message(
			"Buying a T1 tower with 5 medals should succeed").is_true()
		assert_int(int(player.CountInventoryItem("DD2FlameburstTowerT1Popper"))).is_equal(1)
		assert_int(int(player.CountInventoryItem("DefenderMedal"))).is_equal(0)
		assert_int(int(player.TotalCopperCoins)).is_equal(coins_before)
		assert_bool(bool(ui.TryBuyShopSlotIntoInventory(10))).override_failure_message(
			"Buying a T1 tower with 0 medals must fail").is_false()
		assert_int(int(player.CountInventoryItem("DD2FlameburstTowerT1Popper"))).is_equal(1)

		# Defender's Forge costs 50 medals.
		player.GiveItem("DefenderMedal", 49)
		assert_bool(bool(ui.TryBuyShopSlotIntoInventory(3))).is_false()
		player.GiveItem("DefenderMedal", 1)
		assert_bool(bool(ui.TryBuyShopSlotIntoInventory(3))).override_failure_message(
			"Buying Defender's Forge with 50 medals should succeed").is_true()
		assert_int(int(player.CountInventoryItem("DefendersForge"))).is_equal(1)
		assert_int(int(player.CountInventoryItem("DefenderMedal"))).is_equal(0)
	await _close_ui(ui)

	# Hardmode + mechanical boss unlocks the four Tier 1 armor sets (15 medals)
	# in slots 4-6/14-16/24-26/34-36 and Tier 2 towers in slots 20-23.
	var progress = world.get_node_or_null("WorldProgress")
	if progress != null:
		progress.ApplyHardmodeNow()
	world.MarkBossDefeated("TheDestroyer")
	if await _open_tavernkeep_shop(ui, player) != null:
		assert_int(int(ui.ShopStockCount)).is_equal(24)
		assert_str(str(ui.ShopItemAt(4))).is_equal("SquireGreatHelm")
		assert_str(str(ui.ShopItemAt(14))).is_equal("ApprenticeHat")
		assert_str(str(ui.ShopItemAt(24))).is_equal("HuntressWig")
		assert_str(str(ui.ShopItemAt(34))).is_equal("MonkBrows")
		assert_str(str(ui.ShopCurrencyAt(14))).is_equal("DefenderMedals")
		assert_int(int(ui.ShopPriceAt(14))).is_equal(15)
		assert_str(str(ui.ShopItemAt(20))).is_equal("DD2FlameburstTowerT2Popper")
		assert_str(str(ui.ShopCurrencyAt(20))).is_equal("DefenderMedals")
		assert_int(int(ui.ShopPriceAt(20))).is_equal(15)
		# Buy an Apprentice's Hat with medals.
		player.GiveItem("DefenderMedal", 15)
		assert_bool(bool(ui.TryBuyShopSlotIntoInventory(14))).is_true()
		assert_int(int(player.CountInventoryItem("ApprenticeHat"))).is_equal(1)
		assert_int(int(player.CountInventoryItem("DefenderMedal"))).is_equal(0)
		await _close_ui(ui)
	# Golem adds Tier 3 towers in slots 30-33 and Tier 3 armor sets in
	# slots 7-9/17-19/27-29/37-39; all 40 slots are filled.
	world.MarkBossDefeated("Golem")
	if await _open_tavernkeep_shop(ui, player) != null:
		assert_int(int(ui.ShopStockCount)).is_equal(40)
		assert_str(str(ui.ShopItemAt(7))).is_equal("SquireAltHead")
		assert_str(str(ui.ShopItemAt(17))).is_equal("ApprenticeAltHead")
		assert_str(str(ui.ShopItemAt(27))).is_equal("HuntressAltHead")
		assert_str(str(ui.ShopItemAt(37))).is_equal("MonkAltHead")
		assert_str(str(ui.ShopCurrencyAt(7))).is_equal("DefenderMedals")
		assert_int(int(ui.ShopPriceAt(7))).is_equal(50)
		assert_str(str(ui.ShopItemAt(30))).is_equal("DD2FlameburstTowerT3Popper")
		assert_str(str(ui.ShopCurrencyAt(30))).is_equal("DefenderMedals")
		assert_int(int(ui.ShopPriceAt(30))).is_equal(60)
		await _close_ui(ui)

	# Defender's Forge placement (vanilla 3x4) renders Tiles_463 and provides 40-slot storage.
	player.ClearMainInventory()
	var forge_base := Vector3i((player.global_position / 0.5).floor()) + Vector3i(2, 1, 2)
	var forge_tool = world.Terrain.get_voxel_tool()
	var forge_stone: int = world.GetBlockModel("Stone")
	for x in range(-1, 2):
		for y in range(-1, 5):
			forge_tool.set_voxel(forge_base + Vector3i(x, y, 0),
				forge_stone if y == -1 else 0)
	await get_tree().process_frame
	var cell := forge_base
	player.GiveItem("DefendersForge", 1)
	assert_bool(player.SelectItemById("DefendersForge")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
		"Defender's Forge should place on an empty cell").is_true()
	await get_tree().process_frame
	var forge = null
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and str(node.ChestKey) == "DefendersForge" and node.VoxelPos == cell:
			forge = node
			break
	assert_object(forge).override_failure_message("Placed Defender's Forge missing").is_not_null()
	if forge != null:
		assert_str(str(forge.DisplayName)).is_equal(
			str(TranslationServer.translate("Items.ItemName.DefendersForge")))
		var quad = forge.get_node_or_null("DefendersForgeQuad")
		assert_object(quad).is_not_null()
		if quad != null and quad.material_override != null:
			assert_object(quad.material_override.albedo_texture).is_not_null()
		ui.OpenChest(forge)
		await get_tree().process_frame
		assert_bool(ui.PlayerInventoryOpen).override_failure_message(
			"Defender's Forge should open the 40-slot storage UI").is_true()
		ui.SetPlayerInventoryOpen(false)
		await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_etherian_mana_starter_drops_enemy_drops_and_purge() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var events = world.WorldEvents
	player.ClearMainInventory()
	var started: Array = await _place_stand_and_start(world, player)
	var crystal: Node = started[1]
	assert_object(crystal).override_failure_message("Crystal did not spawn").is_not_null()
	if crystal == null:
		await Helper.dispose_world(self, world)
		return
	# Vanilla DropStarterCrystals: five 2-stacks (10 total) next to the crystal.
	assert_int(_count_dropped("DD2EnergyCrystal") + int(player.CountInventoryItem("DD2EnergyCrystal"))).override_failure_message(
		"Old One's Army should drop 5 x 2 starter Etherian Mana").is_equal(10)
	for _i in range(16):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Old One's Army wave progress HUD should be visible").is_true()
	assert_bool(str(ui.InvasionProgressTitleText) != "Main.DungeonDefenders2.InvasionProgressTitle").is_true()
	assert_bool(str(ui.InvasionProgressWaveText).contains("1")).override_failure_message(
		"Wave HUD should show wave 1: %s" % str(ui.InvasionProgressWaveText)).is_true()
	assert_bool(str(ui.InvasionProgressWaveText).contains("%")).is_true()

	# Enemy deaths during the event drive the wave quota and drop Etherian Mana.
	var first = events.SpawnDd2EnemyForTest(552, crystal.global_position + Vector3(1.0, 0.0, 0.0))
	assert_object(first).is_not_null()
	if first != null:
		first.set_physics_process(false)
		first.Health.Kill()
		await get_tree().process_frame
	assert_int(int(events.EtherianManaQuota)).is_equal(20)
	var before: int = _count_dropped("DD2EnergyCrystal") + int(player.CountInventoryItem("DD2EnergyCrystal"))
	var second = events.SpawnDd2EnemyForTest(552, crystal.global_position + Vector3(1.0, 0.0, 0.0))
	assert_object(second).is_not_null()
	if second != null:
		second.set_physics_process(false)
		second.Health.Kill()
		await get_tree().process_frame
	var after: int = _count_dropped("DD2EnergyCrystal") + int(player.CountInventoryItem("DD2EnergyCrystal"))
	assert_int(int(events.EtherianManaDropped)).override_failure_message(
		"Second wave kill should cross the wave 1 Etherian Mana quota").is_equal(1)
	assert_int(after).is_equal(before + 1)
	await get_tree().process_frame
	assert_bool(float(ui.InvasionProgressFraction) > 0.0).override_failure_message(
		"Wave HUD progress fill should advance with kills").is_true()

	# Leftover Etherian Mana is purged once the event stops.
	var mana_before_purge: int = int(player.CountInventoryItem("DD2EnergyCrystal"))
	player.GiveItem("DD2EnergyCrystal", 7)
	assert_int(int(player.CountInventoryItem("DD2EnergyCrystal"))).is_equal(mana_before_purge + 7)
	crystal.TakeDamage(999999, Vector3.ZERO)
	events.CompleteOldOnesArmyEndingForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(str(events.ActiveInvasion)).is_equal("")
	assert_int(int(player.CountInventoryItem("DD2EnergyCrystal"))).override_failure_message(
		"Etherian Mana should be purged from the inventory when no invasion is active").is_equal(0)
	for _i in range(20):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Wave progress HUD should hide after the event ends").is_false()
	await Helper.dispose_world(self, world)

func test_dd2_sentry_tower_catalog_and_mana_cost() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var expected := [
		["DD2FlameburstTowerT1Popper", "Flameburst", 1, 17, 7, "Projectile_663"],
		["DD2FlameburstTowerT2Popper", "Flameburst", 2, 42, 9, "Projectile_665"],
		["DD2FlameburstTowerT3Popper", "Flameburst", 3, 88, 9, "Projectile_667"],
		["DD2BallistraTowerT1Popper", "Ballista", 1, 30, 6, "Projectile_677"],
		["DD2BallistraTowerT2Popper", "Ballista", 2, 74, 6, "Projectile_678"],
		["DD2BallistraTowerT3Popper", "Ballista", 3, 156, 6, "Projectile_679"],
		["DD2LightningAuraT1Popper", "LightningAura", 1, 4, 6, "Projectile_688"],
		["DD2LightningAuraT2Popper", "LightningAura", 2, 11, 6, "Projectile_689"],
		["DD2LightningAuraT3Popper", "LightningAura", 3, 34, 8, "Projectile_690"],
		["DD2ExplosiveTrapT1Popper", "ExplosiveTrap", 1, 24, 4, "Projectile_691"],
		["DD2ExplosiveTrapT2Popper", "ExplosiveTrap", 2, 59, 4, "Projectile_692"],
		["DD2ExplosiveTrapT3Popper", "ExplosiveTrap", 3, 126, 4, "Projectile_693"],
	]
	var pos: Vector3 = player.global_position + Vector3(2.0, 0.0, 0.0)
	for row in expected:
		var tower = player.SpawnDd2SentryTowerAt(str(row[0]), int(row[3]), pos)
		assert_object(tower).override_failure_message("Could not spawn " + str(row[0])).is_not_null()
		if tower != null:
			assert_str(str(tower.Kind)).is_equal(str(row[1]))
			assert_int(int(tower.Tier)).is_equal(int(row[2]))
			assert_int(int(tower.BaseDamage)).is_equal(int(row[3]))
			assert_int(int(tower.TotalFrames)).is_equal(int(row[4]))
			assert_str(str(tower.SpriteName)).is_equal(str(row[5]))
			assert_int(int(tower.LifetimeTicksRemaining)).is_greater_equal(35999)
			assert_object(load("res://resources/images/%s.png" % str(row[5]))).is_not_null()
		# New tower replaces the previous one because base sentry cap is 1.
		await get_tree().process_frame
	player.ClearMainInventory()
	for node in get_tree().get_nodes_in_group("dd2_sentry"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame

	# Defending an Eternia Crystal costs 10 Etherian Mana per placed tower;
	# the staff itself is reusable, and placement is blocked without 10 mana.
	var started: Array = await _place_stand_and_start(world, player)
	assert_object(started[1]).is_not_null()
	player.ClearMainInventory()
	player.GiveItem("DD2EnergyCrystal", 10)
	player.GiveItem("DD2FlameburstTowerT1Popper", 1)
	assert_bool(player.SelectItemById("DD2FlameburstTowerT1Popper")).is_true()
	var summoned_before: int = int(player.Dd2TowersSummoned)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("DD2EnergyCrystal"))).override_failure_message(
		"Placing a sentry tower during Old One's Army should cost 10 Etherian Mana").is_equal(0)
	assert_int(int(player.Dd2TowersSummoned)).is_equal(summoned_before + 1)
	assert_int(int(player.CountInventoryItem("DD2FlameburstTowerT1Popper"))).is_equal(1)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.Dd2TowersSummoned)).override_failure_message(
		"Placing a tower without 10 Etherian Mana must not summon another tower").is_equal(summoned_before + 1)
	await Helper.dispose_world(self, world)

func test_dd2_tower_combat_aura_ballista_flameburst_and_trap() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var base: Vector3 = player.global_position
	# Elevate above natural spawn hills and forest tree canopies so sentry projectiles have unobstructed line-of-sight.
	var tower_pos := base + Vector3(0.0, 14.0, 0.0)

	# Lightning Aura T1: 4 damage, 100% defense penetration (Goblin defense 14 -> 4 HP).
	var enemy1 = events.SpawnDd2EnemyForTest(552, tower_pos + Vector3(1.5, 0.0, 0.0))
	assert_object(enemy1).is_not_null()
	if enemy1 != null:
		enemy1.set_physics_process(false)
		var tower1 = player.SpawnDd2SentryTowerAt("DD2LightningAuraT1Popper", 4, tower_pos)
		assert_object(tower1).is_not_null()
		for _i in range(4):
			await get_tree().physics_frame
		assert_int(int(enemy1.Health.CurrentHealth)).override_failure_message(
			"Lightning Aura should pierce defense and deal 4 ±15%% unmitigated damage").is_between(25, 27)
		if tower1 != null:
			assert_int(int(tower1.AttackCount)).is_greater_equal(1)
		enemy1.queue_free()
	await _free_enemies()

	# Flameburst T1: fires Projectile_664 fireball and damages the target.
	var enemy2 = events.SpawnDd2EnemyForTest(552, tower_pos + Vector3(8.0, 0.0, 0.0))
	assert_object(enemy2).is_not_null()
	if enemy2 != null:
		enemy2.set_physics_process(false)
		var tower2 = player.SpawnDd2SentryTowerAt("DD2FlameburstTowerT1Popper", 17, tower_pos)
		assert_object(tower2).is_not_null()
		if tower2 != null:
			tower2.PrimeForTest()
			for _i in range(90):
				await get_tree().physics_frame
				if int(tower2.AttackCount) >= 1:
					break
			assert_int(int(tower2.ProjectilesFired)).override_failure_message(
				"Flameburst tower did not fire").is_greater_equal(1)
		for _i in range(120):
			await get_tree().physics_frame
			if int(enemy2.Health.CurrentHealth) < 30:
				break
		assert_int(int(enemy2.Health.CurrentHealth)).override_failure_message(
			"Flameburst fireball should damage the goblin").is_less(30)
		enemy2.queue_free()
	await _free_enemies()

	# Ballista T1: fast piercing bolt (30 damage).
	var enemy3 = events.SpawnDd2EnemyForTest(552, tower_pos + Vector3(8.0, 0.0, 0.0))
	assert_object(enemy3).is_not_null()
	if enemy3 != null:
		enemy3.set_physics_process(false)
		var tower3 = player.SpawnDd2SentryTowerAt("DD2BallistraTowerT1Popper", 30, tower_pos)
		assert_object(tower3).is_not_null()
		if tower3 != null:
			tower3.PrimeForTest()
			for _i in range(60):
				await get_tree().physics_frame
				if int(tower3.AttackCount) >= 1:
					break
			assert_int(int(tower3.ProjectilesFired)).override_failure_message(
				"Ballista tower did not fire").is_greater_equal(1)
		for _i in range(120):
			await get_tree().physics_frame
			if int(enemy3.Health.CurrentHealth) < 30:
				break
		assert_int(int(enemy3.Health.CurrentHealth)).override_failure_message(
			"Ballista bolt should damage the goblin").is_less(30)
		enemy3.queue_free()
	await _free_enemies()

	# Explosive Trap T1: detects an enemy in its box and explodes (24 damage).
	var enemy4 = events.SpawnDd2EnemyForTest(552, tower_pos + Vector3(1.5, 0.0, 0.0))
	assert_object(enemy4).is_not_null()
	if enemy4 != null:
		enemy4.set_physics_process(false)
		var tower4 = player.SpawnDd2SentryTowerAt("DD2ExplosiveTrapT1Popper", 24, tower_pos)
		assert_object(tower4).is_not_null()
		for _i in range(30):
			await get_tree().physics_frame
			if int(enemy4.Health.CurrentHealth) < 30:
				break
		assert_int(int(enemy4.Health.CurrentHealth)).override_failure_message(
			"Explosive Trap should damage a nearby goblin").is_less(30)
		if tower4 != null:
			assert_int(int(tower4.AttackCount)).is_greater_equal(1)
		enemy4.queue_free()
	await Helper.dispose_world(self, world)
