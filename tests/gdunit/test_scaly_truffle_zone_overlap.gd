extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-SCALYTRUFFLE-FISHING-OVERLAP:
# Vanilla SceneMetrics.SnowTileCount includes tiles 163/164/200 (Purple/Pink/RedIceBlock)
# while those blocks also satisfy Corruption/Crimson/Hallow counts, so ZoneSnow overlaps
# the infection zone. Fishing then applies Projectile.PrepareFishingContext and
# GameContentFishDropPopulator: ScalyTruffle (2429) = Legendary 2/3 in CorruptionDrops /
# CrimsonDrops / HallowedDrops when TrueSnow + (Corruption|Crimson|Hallow) + HardMode +
# heightLevel 3. Snow+Jungle clears RolledSnow on Next(2)==0 after the drop-level rolls.

# Golden Rod 50 + Master Bait 50 at 10:00 * 0.8 = 80 fishing level, water quality 300/300.
# RollJunk consumes 1 roll; RollDropLevels consumes 6 rolls [common, uncommon, rare,
# veryrare, legendary, crate] = [1, 1, 1, 1, 0, 50] -> Legendary only, no crate.
# RareDrops rolls FrogLeg 1/5, BalloonPufferfish 1/5, ZephyrFish 1/10 and BombFish 1/5
# (BombFish then rejects Legendary) = [1, 1, 1, 1], then ScalyTruffle Next(3) takes 0.
const LEVEL_ROLLS := [0, 1, 1, 1, 1, 0, 50]
const SCALY_ROLLS := [1, 1, 1, 1, 0]
# SnowDrops rolls after RareDrops: FrostDaggerfish 1/12, FrostDaggerfish 1/6,
# FrostMinnow 1/1, AtlanticCod 1/1 (auto), then SpecularFish Any 1/3 on roll 0.
const SNOW_ONLY_ROLLS := [1, 1, 1, 1, 1, 1, 0, 0, 0]

var world: Node
var player: CharacterBody3D
var fishing: Node

func _spawn_world() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = Helper.spawn_world(self)
	get_tree().current_scene = world
	player = world.get_node("Player")
	fishing = world.Fishing
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.DayCycleNode.SetMoonPhaseForTest(2)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

func _base_voxel() -> Vector3i:
	return Vector3i(world.Terrain.to_local(player.global_position).floor())

# Slab inside the 33x33x17 scan volume centered on the player voxel: 6x6x7 = 252 blocks.
func _fill_slab(block_id: String) -> int:
	var base := _base_voxel()
	var model: int = int(world.GetBlockModel(block_id))
	var tool = world.Terrain.get_voxel_tool()
	var fill_box := AABB(Vector3(base.x - 10, base.y + 1, base.z - 4), Vector3(7, 7, 8))
	for _i in range(240):
		if tool.is_area_editable(fill_box):
			break
		await get_tree().physics_frame
	var placed := 0
	for x in range(base.x - 9, base.x - 3):
		for y in range(base.y + 1, base.y + 7):
			for z in range(base.z - 3, base.z + 4):
				tool.set_voxel(Vector3i(x, y, z), model)
				placed += 1
	tool = null
	await get_tree().physics_frame
	await get_tree().physics_frame
	return placed

func _fill_overlap(base: Vector3i, block_id: String, x0: int, x1: int, y0: int, y1: int, z0: int, z1: int) -> int:
	var model: int = int(world.GetBlockModel(block_id))
	var tool = world.Terrain.get_voxel_tool()
	var placed := 0
	for x in range(x0, x1):
		for y in range(y0, y1):
			for z in range(z0, z1):
				tool.set_voxel(Vector3i(base.x + x, base.y + y, base.z + z), model)
				placed += 1
	tool = null
	await get_tree().physics_frame
	await get_tree().physics_frame
	return placed

func _clear_slab() -> void:
	var base := _base_voxel()
	var tool = world.Terrain.get_voxel_tool()
	for x in range(base.x - 9, base.x - 3):
		for y in range(base.y + 1, base.y + 7):
			for z in range(base.z - 3, base.z + 4):
				tool.set_voxel(Vector3i(x, y, z), 0)
	tool = null
	await get_tree().physics_frame
	await get_tree().physics_frame

func _zones() -> Array:
	return Array(player.GetActiveBiomeIds())

func _prime_rod() -> void:
	world.SetHardmodeForTest(true)
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	fishing.BiomeOverrideForTest = ""
	fishing.HeightLevelOverrideForTest = 3
	fishing.Water1000OverrideForTest = 0
	fishing.DownedBoss3ForTest = 0
	fishing.DidNotUseCombatBookForTest = 1
	fishing.WaterTilesCountOverrideForTest = 300
	fishing.SetFloatRollQueueForTest([0.0, 1.0])

func _reel_with(rolls: Array) -> String:
	var queue := rolls.duplicate()
	queue.append_array([1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.SetRollQueueForTest(queue)
	fishing.ArmCastForTest(player.global_position + Vector3(0.0, 0.2, -3.0))
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	for item_id in ["ScalyTruffle", "SpecularFish", "DeadCellsBarnacleSummonItem", "GoldenCarp", "Toxikarp"]:
		if int(player.CountInventoryItem(item_id)) > 0:
			return item_id
	return ""

func test_purple_ice_snow_corruption_overlap_catches_scaly_truffle() -> void:
	await _spawn_world()
	world.SetHardmodeForTest(false)
	assert_int(await _fill_slab("PurpleIceBlock")).is_equal(252)
	var zones := _zones()
	assert_bool(zones.has("Snow")).override_failure_message(
		"PurpleIceBlock must satisfy vanilla SnowTileCount: %s" % str(zones)).is_true()
	assert_bool(zones.has("Corruption")).override_failure_message(
		"PurpleIceBlock must also count toward Corruption: %s" % str(zones)).is_true()
	assert_str(player.GetPlayerBiome()).override_failure_message(
		"Legacy single priority biome must remain Corruption").is_equal("Corruption")

	# Early mode: ScalyTruffle requires HardMode; the same Legendary queue must miss it.
	_prime_rod()
	world.SetHardmodeForTest(false)
	var early := await _reel_with(LEVEL_ROLLS + SCALY_ROLLS)
	assert_int(int(player.CountInventoryItem("ScalyTruffle"))).is_equal(0)
	assert_bool(early != "ScalyTruffle").is_true()

	# HardMode + heightLevel 3 + ZoneSnow + RolledCorruption -> ScalyTruffle (bait preserved).
	_prime_rod()
	var caught := await _reel_with(LEVEL_ROLLS + SCALY_ROLLS)
	assert_str(caught).override_failure_message("Expected ScalyTruffle catch").is_equal("ScalyTruffle")
	assert_int(int(player.CountInventoryItem("ScalyTruffle"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("MasterBait"))).is_equal(1)

	# 2/3 roll fails: Snow+Corruption falls through to Toxikarp on the next Legendary roll.
	_prime_rod()
	var failed_roll := await _reel_with(LEVEL_ROLLS + [1, 1, 1, 1, 2, 0])
	assert_str(failed_roll).override_failure_message("roll 2/3 should fall through to Toxikarp").is_equal("Toxikarp")
	assert_int(int(player.CountInventoryItem("ScalyTruffle"))).is_equal(0)

	# Snow-only after clearing the corrupted ice: no ScalyTruffle, legendary roll reaches SnowDrops.
	await _clear_slab()
	assert_int(await _fill_slab("Snow")).is_equal(252)
	zones = _zones()
	assert_bool(zones.has("Snow")).is_true()
	assert_bool(not zones.has("Corruption")).override_failure_message(
		"Snow-only slab must not be Corruption: %s" % str(zones)).is_true()
	_prime_rod()
	var snow_only := await _reel_with(LEVEL_ROLLS + SNOW_ONLY_ROLLS)
	assert_str(snow_only).override_failure_message(
		"Snow-only legendary roll should catch SpecularFish, not ScalyTruffle").is_equal("SpecularFish")
	assert_int(int(player.CountInventoryItem("ScalyTruffle"))).is_equal(0)

	# Snow + Hallow (PinkIceBlock) -> HallowedDrops ScalyTruffle at the same rule position.
	await _clear_slab()
	assert_int(await _fill_slab("PinkIceBlock")).is_equal(252)
	zones = _zones()
	assert_bool(zones.has("Snow") and zones.has("Hallow")).override_failure_message(
		"PinkIceBlock must yield Snow + Hallow overlap: %s" % str(zones)).is_true()
	_prime_rod()
	var hallow_catch := await _reel_with(LEVEL_ROLLS + SCALY_ROLLS)
	assert_str(hallow_catch).override_failure_message("Hallow snow ScalyTruffle").is_equal("ScalyTruffle")

	# Snow + Crimson (RedIceBlock) -> CrimsonDrops ScalyTruffle.
	await _clear_slab()
	assert_int(await _fill_slab("RedIceBlock")).is_equal(252)
	zones = _zones()
	assert_bool(zones.has("Snow") and zones.has("Crimson")).override_failure_message(
		"RedIceBlock must yield Snow + Crimson overlap: %s" % str(zones)).is_true()
	_prime_rod()
	var crimson_catch := await _reel_with(LEVEL_ROLLS + SCALY_ROLLS)
	assert_str(crimson_catch).override_failure_message("Crimson snow ScalyTruffle").is_equal("ScalyTruffle")

	# Snow (252 minus 90 overwritten = 162 >= 150) + JungleGrass (90 >= 80):
	# PrepareFishingContext consumes Next(2) AFTER drop levels; roll 0 clears RolledSnow,
	# so SnowDrops are skipped and the legendary queue reaches JungleDrops' first rule.
	await _clear_slab()
	assert_int(await _fill_slab("Snow")).is_equal(252)
	var base := _base_voxel()
	var jungle_placed := await _fill_overlap(base, "JungleGrass", -9, -4, 1, 4, -3, 3)
	assert_int(jungle_placed).is_equal(90)
	zones = _zones()
	assert_bool(zones.has("Snow") and zones.has("Jungle")).override_failure_message(
		"Snow+JungleGrass slab must yield overlapping zones: %s" % str(zones)).is_true()
	_prime_rod()
	var overlap_clear := await _reel_with(LEVEL_ROLLS + [0, 1, 1, 1, 1, 0])
	assert_str(overlap_clear).override_failure_message(
		"Next(2)==0 must clear RolledSnow and reach JungleDrops").is_equal("DeadCellsBarnacleSummonItem")

	# Same Snow+Jungle zones but Next(2)==1 keeps RolledSnow -> SnowDrops SpecularFish.
	_prime_rod()
	var overlap_keep := await _reel_with(LEVEL_ROLLS + [1] + SNOW_ONLY_ROLLS)
	assert_str(overlap_keep).override_failure_message(
		"Next(2)==1 keeps RolledSnow and catches SpecularFish").is_equal("SpecularFish")

	# Cleanup test overrides and world.
	fishing.BiomeOverrideForTest = ""
	fishing.HeightLevelOverrideForTest = -1
	fishing.Water1000OverrideForTest = -1
	fishing.DownedBoss3ForTest = -1
	fishing.DidNotUseCombatBookForTest = -1
	fishing.WaterTilesCountOverrideForTest = -1
	fishing.SetRollQueueForTest([])
	fishing.SetFloatRollQueueForTest([])
	world.SetHardmodeForTest(false)
	await Helper.dispose_world(self, world)
