extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for CONSUMABLE-PERMANENT-BOOSTERS (vanilla 1.4.6.2):
# - LifeFruit 1291: +5 max life only while 400 <= statLifeMax < 500 (max 500), useTime 30.
# - Vital/Aegis Crystal 5337: lifeRegenTime += 0.2/tick (natural regen accrual x1.2).
# - Aegis Fruit 5338: statDefense += 4 (permanent across loadouts).
# - Arcane Crystal 5339: mana regen += statManaMax2 / 50 in vanilla formula.
# - Galaxy Pearl 5340: luck += 0.03.
# - Gummy Worm 5341: fishingSkill += 3.
# - Ambrosia 5342: pickSpeed -= 0.05; tileSpeed/wallSpeed += 0.05.
# - Artisan Loaf 5326: crafting station tile range += 4 tiles (2.0 world units).
# All shimmer items useTime 45; Artisan Loaf DefaultToFood useTime 17; repeat use rejects without consume.

const PERMANENT_ITEMS := ["LifeFruit", "AegisCrystal", "AegisFruit", "ArcaneCrystal",
	"GalaxyPearl", "GummyWorm", "Ambrosia", "ArtisanLoaf"]
const SHIMMER_ITEMS := ["AegisCrystal", "AegisFruit", "ArcaneCrystal",
	"GalaxyPearl", "GummyWorm", "Ambrosia"]

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.DayCycleNode.SetMoonPhaseForTest(2)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	if bool(world.WorldEvents.IsBloodMoon):
		world.WorldEvents.EndBloodMoon()
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetPermanentBoostersForTest()
	player.ResetUseCooldownForTest()
	player.ResetShinyStoneStateForTest()
	player.HealthMax = 100
	player.Health = 100
	player.ManaMax = 20
	player.Mana = 20
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _select_item(player: CharacterBody3D, item_id: String, amount: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, amount)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"SelectItemById failed for " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _use_item(player: CharacterBody3D, item_id: String, amount: int = 1) -> void:
	_select_item(player, item_id, amount)
	player.UseSelectedItem()
	await get_tree().process_frame

func _assert_repeat_use_rejected(player: CharacterBody3D, item_id: String) -> void:
	_select_item(player, item_id, 1)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem(item_id)).override_failure_message(
		item_id + " must not be consumed on repeat use").is_equal(1)

func test_metadata_and_life_fruit_rules() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	for item_id in PERMANENT_ITEMS:
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_bool(player.SelectItemById(str(item_id))).is_true()
		assert_int(int(player.SelectedItemCategoryForTest)).override_failure_message(
			item_id + " must be ItemCategory.Consumable (4)").is_equal(4)
		assert_bool(bool(player.SelectedItemIsConsumableForTest)).override_failure_message(
			item_id + " must set isConsumable").is_true()
		assert_int(int(player.SelectedItemMaxStackForTest)).is_equal(999)

	# Life Fruit cannot be used before 400 max life.
	player.HealthMax = 300
	player.Health = 300
	await _use_item(player, "LifeFruit", 2)
	assert_int(player.CountInventoryItem("LifeFruit")).override_failure_message(
		"Life Fruit below 400 max life must not be consumed").is_equal(2)
	assert_int(player.HealthMax).is_equal(300)
	assert_int(player.Health).is_equal(300)

	# At 400 max life: +5 max/current life, one item consumed, 30-tick cooldown.
	player.HealthMax = 400
	player.Health = 350
	_select_item(player, "LifeFruit", 2)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("LifeFruit")).is_equal(1)
	assert_int(player.HealthMax).is_equal(405)
	assert_int(player.Health).is_equal(355)
	# Immediate second use during useTime(30) cooldown does not consume or stack.
	player.UseSelectedItem()
	assert_int(player.CountInventoryItem("LifeFruit")).override_failure_message(
		"Life Fruit must wait for its 30-tick use cooldown").is_equal(1)
	assert_int(player.HealthMax).is_equal(405)
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("LifeFruit")).is_equal(0)
	assert_int(player.HealthMax).is_equal(410)
	assert_int(player.Health).is_equal(360)

	# 20 fruits total cap at 500 max life; at 500 further Life Fruit is not consumed.
	player.HealthMax = 495
	player.Health = 490
	await _use_item(player, "LifeFruit", 2)
	assert_int(player.HealthMax).is_equal(500)
	assert_int(player.Health).is_equal(495)
	assert_int(player.CountInventoryItem("LifeFruit")).is_equal(1)
	await _assert_repeat_use_rejected(player, "LifeFruit")
	assert_int(player.HealthMax).is_equal(500)
	assert_int(player.Health).is_equal(495)

	await Helper.dispose_world(self, world)

func test_shimmer_permanent_booster_effects_and_repeat_rejection() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Vital Crystal (AegisCrystal 5337): natural regen accrual x1.2 (lifeRegenTime +0.2/tick).
	player.HealthMax = 400
	player.Health = 300
	player.ManaMax = 200
	player.Mana = 200
	player.AdvanceNaturalRegenForTest(3.8)
	assert_int(player.Health).override_failure_message(
		"Base 4.5s natural regen should not heal after 3.8s").is_equal(300)
	await _use_item(player, "AegisCrystal")
	assert_int(player.CountInventoryItem("AegisCrystal")).is_equal(0)
	assert_bool(player.UsedAegisCrystal).is_true()
	assert_float(player.PermanentHealthRegenTimeMultiplier).is_equal_approx(1.2, 0.0001)
	player.AdvanceNaturalRegenForTest(0.42)
	assert_int(player.Health).override_failure_message(
		"AegisCrystal 1.2x accrual: 3.8 + 0.42*1.2 = 4.304 < 4.5").is_equal(300)
	player.AdvanceNaturalRegenForTest(0.2)
	assert_int(player.Health).override_failure_message(
		"AegisCrystal 1.2x accrual: 3.8 + 0.62*1.2 = 4.544 >= 4.5 heals 1").is_equal(301)
	await _assert_repeat_use_rejected(player, "AegisCrystal")

	# Aegis Fruit 5338: statDefense += 4, preserved across loadouts.
	player.ClearEquippedGear()
	var base_defense := int(player.EffectiveDefense)
	await _use_item(player, "AegisFruit")
	assert_int(player.CountInventoryItem("AegisFruit")).is_equal(0)
	assert_bool(player.UsedAegisFruit).is_true()
	assert_int(player.EffectiveDefense).is_equal(base_defense + 4)
	assert_int(int(player.EquipmentPermanentDefenseBonusForTest)).is_equal(4)
	player.ChangeLoadout(1)
	assert_int(int(player.EquipmentPermanentDefenseBonusForTest)).override_failure_message(
		"Permanent Aegis Fruit defense must apply in every loadout").is_equal(4)
	assert_int(player.EffectiveDefense).is_equal(base_defense + 4)
	player.ChangeLoadout(0)
	await _assert_repeat_use_rejected(player, "AegisFruit")
	assert_int(player.EffectiveDefense).is_equal(base_defense + 4)

	# Arcane Crystal 5339: vanilla manaRegen += statManaMax2 / 50 applied to the
	# project's continuous 1-mana/0.45s cadence (200 max mana: (67+4)/67).
	player.ManaMax = 200
	player.Mana = 10
	player.AdvanceNaturalRegenForTest(0.43)
	assert_int(player.Mana).override_failure_message(
		"Base mana cadence should not regen after 0.43s").is_equal(10)
	await _use_item(player, "ArcaneCrystal")
	assert_int(player.CountInventoryItem("ArcaneCrystal")).is_equal(0)
	assert_bool(player.UsedArcaneCrystal).is_true()
	# baseRegen = 200/3 + 1 = 67, arcaneBonus = 200/50 = 4 -> 71/67.
	assert_float(player.PermanentManaRegenRateMultiplier).is_equal_approx(71.0 / 67.0, 0.0001)
	player.AdvanceNaturalRegenForTest(0.43)
	assert_int(player.Mana).override_failure_message(
		"Arcane Crystal 1.0597x cadence should regen at 0.43*1.0597 + 0.43 = 0.8857 >= 0.45").is_equal(11)
	# Vanilla integer division statManaMax2 / 50 adds 0 at 20 max mana.
	player.ManaMax = 20
	assert_float(player.PermanentManaRegenRateMultiplier).is_equal_approx(1.0, 0.0001)
	player.ManaMax = 200
	await _assert_repeat_use_rejected(player, "ArcaneCrystal")

	# Galaxy Pearl 5340: luck += 0.03.
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	var base_luck := float(player.Luck)
	await _use_item(player, "GalaxyPearl")
	assert_int(player.CountInventoryItem("GalaxyPearl")).is_equal(0)
	assert_bool(player.UsedGalaxyPearl).is_true()
	assert_float(player.PermanentLuckBonus).is_equal_approx(0.03, 0.0001)
	assert_float(player.Luck - base_luck).is_equal_approx(0.03, 0.0001)
	await _assert_repeat_use_rejected(player, "GalaxyPearl")

	# Gummy Worm 5341: fishingSkill += 3 (midday GoldenFishingRod 50 + MasterBait 50:
	# (100)*0.8=80 -> (103)*0.8=82).
	var fishing = world.Fishing
	fishing.WaterTilesCountOverrideForTest = 300
	fishing.BiomeOverrideForTest = "Forest"
	fishing.HeightLevelOverrideForTest = 1
	fishing.Water1000OverrideForTest = 0
	fishing.DownedBoss3ForTest = 0
	fishing.DidNotUseCombatBookForTest = 1
	player.ClearEquippedGear()
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	assert_int(int(fishing.CurrentFishingLevel(player))).is_equal(80)
	await _use_item(player, "GummyWorm")
	assert_int(player.CountInventoryItem("GummyWorm")).is_equal(0)
	assert_bool(player.UsedGummyWorm).is_true()
	assert_int(player.PermanentFishingPowerBonus).is_equal(3)
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	assert_int(int(fishing.CurrentFishingLevel(player))).override_failure_message(
		"Gummy Worm +3 fishing skill must yield (50+50+3)*0.8=82").is_equal(82)
	await _assert_repeat_use_rejected(player, "GummyWorm")

	# Ambrosia 5342: pickSpeed -= 0.05; tileSpeed/wallSpeed += 0.05.
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	assert_float(player.PickSpeedMultiplier).is_equal_approx(1.0, 0.0001)
	assert_float(player.TilePlacementSpeedMultiplier).is_equal_approx(1.0, 0.0001)
	await _use_item(player, "Ambrosia")
	assert_int(player.CountInventoryItem("Ambrosia")).is_equal(0)
	assert_bool(player.UsedAmbrosia).is_true()
	assert_float(player.PickSpeedMultiplier).is_equal_approx(0.95, 0.0001)
	assert_float(player.TilePlacementSpeedMultiplier).is_equal_approx(1.05, 0.0001)
	assert_float(player.PlacementCooldownSeconds).is_equal_approx(0.12 / 1.05, 0.0001)
	# Builder +0.25 and Ambrosia +0.05 are additive (vanilla tileSpeed +=).
	player.ApplyBuff("Builder", 10.0)
	assert_float(player.TilePlacementSpeedMultiplier).is_equal_approx(1.30, 0.0001)
	assert_float(player.PlacementCooldownSeconds).is_equal_approx(0.12 / 1.30, 0.0001)
	player.RemoveBuff("Builder")
	await _assert_repeat_use_rejected(player, "Ambrosia")

	await Helper.dispose_world(self, world)

func test_artisan_loaf_crafting_station_range() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Place a real WorkBench and test station adjacency distance around 6.5 units (13 tiles).
	var base := Vector3i((player.global_position / 0.5).floor())
	var cell := base + Vector3i(4, 4, 4)
	var tool = world.Terrain.get_voxel_tool()
	for x in range(-2, 4):
		for y in range(-1, 8):
			tool.set_voxel(cell + Vector3i(x, y, 0), world.GetBlockModel("Stone") if y < 0 else 0)
	tool = null
	await get_tree().physics_frame
	player.ClearMainInventory()
	player.GiveItem("WorkBench", 1)
	assert_bool(player.SelectItemById("WorkBench")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
		"Could not place test WorkBench").is_true()
	var benches := get_tree().get_nodes_in_group("placed_workbench")
	assert_int(benches.size()).is_greater_equal(1)
	var bench: Node3D = benches.back()
	var saved_pos: Vector3 = player.global_position

	player.global_position = bench.global_position + Vector3(6.0, 0.0, 0.0)
	assert_bool(player.HasNearbyStation("WorkBench")).override_failure_message(
		"WorkBench within default 6.5 units should be adjacent").is_true()
	player.global_position = bench.global_position + Vector3(7.0, 0.0, 0.0)
	assert_bool(player.HasNearbyStation("WorkBench")).override_failure_message(
		"WorkBench beyond default 6.5 units should not be adjacent").is_false()

	await _use_item(player, "ArtisanLoaf")
	assert_int(player.CountInventoryItem("ArtisanLoaf")).is_equal(0)
	assert_bool(player.AteArtisanBread).is_true()
	assert_float(player.PermanentCraftingStationRangeBonus).is_equal_approx(2.0, 0.0001)
	assert_bool(player.HasNearbyStation("WorkBench")).override_failure_message(
		"Artisan Loaf +4 tiles (2.0 units) extends station range to 8.5 units").is_true()
	player.global_position = bench.global_position + Vector3(8.4, 0.0, 0.0)
	assert_bool(player.HasNearbyStation("WorkBench")).is_true()
	player.global_position = bench.global_position + Vector3(8.6, 0.0, 0.0)
	assert_bool(player.HasNearbyStation("WorkBench")).override_failure_message(
		"Artisan Loaf range must stop beyond 6.5 + 2.0 = 8.5 units").is_false()
	await _assert_repeat_use_rejected(player, "ArtisanLoaf")
	player.global_position = saved_pos
	for bench_node in get_tree().get_nodes_in_group("placed_workbench"):
		if is_instance_valid(bench_node):
			bench_node.free()

	await Helper.dispose_world(self, world)

func test_permanent_boosters_save_roundtrip() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	player.HealthMax = 495
	player.Health = 490
	player.ManaMax = 200
	player.Mana = 50
	await _use_item(player, "LifeFruit", 2)
	for item_id in SHIMMER_ITEMS:
		await _use_item(player, str(item_id))
	await _use_item(player, "ArtisanLoaf")
	assert_int(player.HealthMax).is_equal(500)
	assert_bool(player.UsedAegisCrystal and player.UsedAegisFruit and player.UsedArcaneCrystal and
		player.UsedGalaxyPearl and player.UsedGummyWorm and player.UsedAmbrosia and
		player.AteArtisanBread).is_true()
	assert_bool(player.VerifyPermanentBoosterSaveRoundTripForTest("boosters_roundtrip_test")).override_failure_message(
		".plr save/load must preserve all permanent booster flags, defense and Life Fruit max life").is_true()
	assert_int(player.HealthMax).is_equal(500)
	assert_bool(player.UsedAegisCrystal and player.UsedAegisFruit and player.UsedArcaneCrystal and
		player.UsedGalaxyPearl and player.UsedGummyWorm and player.UsedAmbrosia and
		player.AteArtisanBread).is_true()
	assert_int(int(player.EquipmentPermanentDefenseBonusForTest)).is_equal(4)
	assert_int(player.EffectiveDefense).is_equal(4)

	await Helper.dispose_world(self, world)
