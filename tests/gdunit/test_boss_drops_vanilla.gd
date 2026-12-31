extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for vanilla ItemDropDatabase 1.4.6.2 boss drops:
# - Expert/Master Treasure Bags replace the NotExpert item drops (no bag + Solidifier/Hook).
# - Classic drops use OneFromOptions / sequential failure rules, not independent JSON rolls.
# - Twins only roll shared loot/bag when the last twin dies; each twin rolls its own trophy.
# - Lunatic Cultist has no Treasure Bag in vanilla (mask + Lunar Crafting Station + Master relic/pet).
# - Plantera's first Classic kill guarantees Grenade Launcher + Rockets; later kills use one-of-8.

const NINJA_PIECES := ["NinjaHood", "NinjaShirt", "NinjaPants"]
const QUEEN_BEE_WEAPONS := ["BeeGun", "BeeKeeper", "BeesKnees"]
const PLANTERA_POOL := ["GrenadeLauncher", "VenusMagnum", "NettleBurst", "LeafBlower",
	"FlowerPow", "WaspGun", "Seedler", "FlowerWhip"]
const GOLEM_WEAPONS := ["Stynger", "PossessedHatchet", "SunStone", "EyeoftheGolem",
	"HeatRay", "StaffofEarth", "GolemFist"]

func _spawn_world(difficulty: String = "Classic") -> Array:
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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty(difficulty)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _clear_group(group: String) -> void:
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _clear_drops_and_bosses() -> void:
	for group in ["boss", "boss_part", "boss_minion", "dropped_item", "worm_segment", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _count_drop(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func _stacks_drop(item_id: String) -> int:
	var stacks := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if str(node.ItemId) == item_id:
			stacks += 1
	return stacks

func _count_any(ids: Array) -> int:
	var total := 0
	for id in ids:
		total += _count_drop(str(id))
	return total

func _total_drops() -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			total += 1
	return total

func _spawn_boss(world: Node, player: CharacterBody3D, boss_id: String, offset: Vector3 = Vector3(0.0, 4.0, -9.0)) -> Node:
	var boss = world.SpawnManager.SpawnBossAt(boss_id, player.global_position + offset)
	assert_object(boss).override_failure_message("Could not spawn %s" % boss_id).is_not_null()
	if boss != null:
		await get_tree().physics_frame
		await get_tree().physics_frame
	return boss

func _defeat_boss(boss: Node) -> void:
	if boss == null or not is_instance_valid(boss):
		return
	var type_id := str(boss.TypeId)
	if type_id == "BrainOfCthulhu":
		boss.ForceBrainPhase2()
	elif type_id == "EaterOfWorlds":
		for i in range(int(boss.SegmentCount)):
			if boss.IsSegmentAlive(i):
				boss.ForceWormSegmentDamageForTest(i, 999999)
		await get_tree().process_frame
		await get_tree().physics_frame
		return
	elif type_id == "Golem":
		for part in get_tree().get_nodes_in_group("boss_part"):
			if is_instance_valid(part) and str(part.PartKind) == "GolemHead":
				part.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
		await get_tree().physics_frame
	boss.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame

func _kill_boss(world: Node, player: CharacterBody3D, boss_id: String, offset: Vector3 = Vector3(0.0, 4.0, -9.0)) -> void:
	await _clear_drops_and_bosses()
	var boss = await _spawn_boss(world, player, boss_id, offset)
	await _defeat_boss(boss)

func test_king_slime_eye_queen_bee_and_wof_drops() -> void:
	var holder: Array = await _spawn_world("Classic")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# King Slime Classic: no bag; Solidifier + exactly one Ninja piece + one of Hook/Gun.
	await _kill_boss(world, player, "KingSlime")
	assert_int(_count_drop("KingSlimeBossBag")).override_failure_message("Classic KingSlime dropped a bag").is_equal(0)
	assert_int(_count_drop("Solidifier")).is_equal(1)
	assert_int(_count_any(NINJA_PIECES)).override_failure_message("Classic KingSlime needs one Ninja piece").is_equal(1)
	assert_int(_count_any(["SlimeHook", "SlimeGun"])).override_failure_message("Classic KingSlime needs exactly one of SlimeHook/SlimeGun").is_equal(1)
	await _clear_group("boss")

	# King Slime Expert: bag replaces all NotExpert item drops.
	world.SetWorldDifficulty("Expert")
	await _kill_boss(world, player, "KingSlime")
	assert_int(_count_drop("KingSlimeBossBag")).override_failure_message("Expert KingSlime must drop one bag").is_equal(1)
	assert_int(_count_drop("Solidifier")).override_failure_message("Expert KingSlime must not drop Solidifier directly").is_equal(0)
	assert_int(_count_any(["SlimeHook", "SlimeGun"])).override_failure_message("Expert KingSlime must not drop SlimeHook/SlimeGun directly").is_equal(0)
	assert_int(_count_any(NINJA_PIECES)).override_failure_message("Expert KingSlime must not drop Ninja pieces directly").is_equal(0)
	await _clear_group("boss")

	# King Slime Master: bag + relic, still no Solidifier/Hook/Gun.
	world.SetWorldDifficulty("Master")
	await _kill_boss(world, player, "KingSlime")
	assert_int(_count_drop("KingSlimeBossBag")).is_equal(1)
	assert_int(_count_drop("KingSlimeMasterTrophy")).override_failure_message("Master KingSlime must drop relic").is_equal(1)
	assert_int(_count_drop("Solidifier")).is_equal(0)
	assert_int(_count_any(["SlimeHook", "SlimeGun"])).is_equal(0)
	await _clear_group("boss")

	# Eye of Cthulhu Classic vs Expert vs Master.
	world.SetWorldDifficulty("Classic")
	await _kill_boss(world, player, "EyeOfCthulhu")
	assert_int(_count_drop("EyeOfCthulhuBossBag")).is_equal(0)
	assert_int(_count_drop("UnholyArrow")).override_failure_message("Classic EoC should drop 20-50 UnholyArrow").is_greater_equal(20)
	assert_bool(_count_drop("UnholyArrow") <= 50).is_true()
	var crimtane := _count_drop("CrimtaneOre")
	var demonite := _count_drop("DemoniteOre")
	var eye_ore_total := crimtane + demonite
	assert_bool(eye_ore_total >= 30 and eye_ore_total <= 90).override_failure_message("Classic EoC ore should be 30-90").is_true()
	assert_bool((crimtane > 0 and demonite == 0) or (demonite > 0 and crimtane == 0)).is_true()
	var eye_seed_total := _count_drop("CrimsonSeeds") + _count_drop("CorruptSeeds")
	assert_bool(eye_seed_total >= 1 and eye_seed_total <= 3).is_true()
	assert_int(_count_drop("WoodenArrow")).override_failure_message("EoC must not use legacy JSON WoodenArrow drop").is_equal(0)
	assert_int(_count_drop("GoldCoin")).is_equal(0)
	await _clear_group("boss")

	world.SetWorldDifficulty("Expert")
	await _kill_boss(world, player, "EyeOfCthulhu")
	assert_int(_count_drop("EyeOfCthulhuBossBag")).is_equal(1)
	assert_int(_count_drop("UnholyArrow")).override_failure_message("Expert EoC must not drop UnholyArrow directly").is_equal(0)
	assert_int(_count_drop("CrimtaneOre") + _count_drop("DemoniteOre")).is_equal(0)
	assert_int(_count_drop("CrimsonSeeds") + _count_drop("CorruptSeeds")).is_equal(0)
	await _clear_group("boss")

	world.SetWorldDifficulty("Master")
	await _kill_boss(world, player, "EyeOfCthulhu")
	assert_int(_count_drop("EyeOfCthulhuBossBag")).is_equal(1)
	assert_int(_count_drop("EyeofCthulhuMasterTrophy")).is_equal(1)
	assert_int(_count_drop("AviatorSunglasses")).override_failure_message("Master EoC must drop AviatorSunglasses").is_equal(1)
	assert_int(_count_drop("UnholyArrow")).is_equal(0)
	await _clear_group("boss")

	# Queen Bee Classic: exactly one weapon, BeeWax 17-30, no bag. Expert: bag only.
	world.SetWorldDifficulty("Classic")
	await _kill_boss(world, player, "QueenBee")
	assert_int(_count_drop("QueenBeeBossBag")).is_equal(0)
	assert_int(_count_any(QUEEN_BEE_WEAPONS)).override_failure_message("Classic Queen Bee must drop exactly one weapon").is_equal(1)
	assert_bool(_count_drop("BeeWax") >= 17 and _count_drop("BeeWax") <= 30).override_failure_message("Classic Queen Bee must drop 17-30 BeeWax").is_true()
	await _clear_group("boss")

	world.SetWorldDifficulty("Expert")
	await _kill_boss(world, player, "QueenBee")
	assert_int(_count_drop("QueenBeeBossBag")).is_equal(1)
	assert_int(_count_any(QUEEN_BEE_WEAPONS)).is_equal(0)
	assert_int(_count_drop("BeeWax")).is_equal(0)
	await _clear_group("boss")

	# Wall of Flesh Classic: Pwnhammer + one emblem + one weapon, no legacy coins/souls.
	world.SetWorldDifficulty("Classic")
	await _kill_boss(world, player, "WallOfFlesh")
	assert_int(_count_drop("WallOfFleshBossBag")).is_equal(0)
	assert_int(_count_drop("Pwnhammer")).is_equal(1)
	assert_int(_count_any(["WarriorEmblem", "RangerEmblem", "SorcererEmblem", "SummonerEmblem"])).is_equal(1)
	assert_int(_count_any(["BreakerBlade", "ClockworkAssaultRifle", "LaserRifle", "FireWhip"])).is_equal(1)
	assert_int(_count_drop("GoldCoin")).is_equal(0)
	assert_int(_count_drop("SoulofLight")).is_equal(0)
	assert_int(_count_drop("SoulofNight")).is_equal(0)
	await _clear_group("boss")

	# Brain of Cthulhu Classic vs Expert.
	world.SetWorldDifficulty("Classic")
	await _kill_boss(world, player, "BrainOfCthulhu")
	assert_int(_count_drop("BrainOfCthulhuBossBag")).is_equal(0)
	assert_bool(_count_drop("CrimtaneOre") >= 40 and _count_drop("CrimtaneOre") <= 90).is_true()
	assert_int(_count_drop("TissueSample")).override_failure_message("Brain itself must not drop legacy TissueSample").is_equal(0)
	await _clear_group("boss")

	world.SetWorldDifficulty("Expert")
	await _kill_boss(world, player, "BrainOfCthulhu")
	assert_int(_count_drop("BrainOfCthulhuBossBag")).is_equal(1)
	assert_int(_count_drop("CrimtaneOre")).is_equal(0)
	await _clear_group("boss")

	# Eater of Worlds Classic segment ore/scales + boss drops; Expert bag only for boss rows.
	world.SetWorldDifficulty("Classic")
	await _kill_boss(world, player, "EaterOfWorlds")
	assert_int(_count_drop("EaterOfWorldsBossBag")).is_equal(0)
	assert_bool(_count_drop("DemoniteOre") >= 20).override_failure_message("Classic EoW must drop at least 20 DemoniteOre").is_true()
	assert_int(_count_drop("ShadowScale")).override_failure_message("Classic EoW should drop ShadowScales from segments").is_greater(0)
	await _clear_group("boss")

	world.SetWorldDifficulty("Expert")
	await _kill_boss(world, player, "EaterOfWorlds")
	assert_int(_count_drop("EaterOfWorldsBossBag")).is_equal(1)
	assert_int(_count_drop("EaterMask")).override_failure_message("Expert EoW must not drop EaterMask directly").is_equal(0)

	await Helper.dispose_world(self, world)

func test_midgame_twins_plantera_cultist_and_bag_contents() -> void:
	var holder: Array = await _spawn_world("Classic")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Destroyer / Skeletron Prime Classic direct bars+souls vs Expert bag only.
	for pair in [["TheDestroyer", "DestroyerBossBag", "SoulofMight"], ["SkeletronPrime", "SkeletronPrimeBossBag", "SoulofFright"]]:
		world.SetWorldDifficulty("Classic")
		await _kill_boss(world, player, str(pair[0]))
		assert_int(_count_drop(str(pair[1]))).is_equal(0)
		assert_int(_stacks_drop("HallowedBar")).is_equal(1)
		assert_bool(_count_drop("HallowedBar") >= 15 and _count_drop("HallowedBar") <= 30).is_true()
		assert_bool(_count_drop(str(pair[2])) >= 25 and _count_drop(str(pair[2])) <= 40).is_true()
		await _clear_group("boss")

		world.SetWorldDifficulty("Expert")
		await _kill_boss(world, player, str(pair[0]))
		assert_int(_count_drop(str(pair[1]))).is_equal(1)
		assert_int(_count_drop("HallowedBar")).is_equal(0)
		assert_int(_count_drop(str(pair[2]))).is_equal(0)
		await _clear_group("boss")

	# Twins Classic: first eye only rolls its own trophy; last eye rolls shared drops once.
	world.SetWorldDifficulty("Classic")
	await _clear_drops_and_bosses()
	var ret = await _spawn_boss(world, player, "Retinazer", Vector3(-2.0, 4.0, -9.0))
	var spaz = await _spawn_boss(world, player, "Spazmatism", Vector3(2.0, 4.0, -9.0))
	await _defeat_boss(ret)
	assert_int(_count_drop("TwinsBossBag")).is_equal(0)
	assert_int(_count_drop("HallowedBar")).override_failure_message("First twin must not drop shared HallowedBar").is_equal(0)
	assert_int(_count_drop("SoulofSight")).is_equal(0)
	await _defeat_boss(spaz)
	assert_int(_stacks_drop("HallowedBar")).override_failure_message("Last twin should drop exactly one HallowedBar stack").is_equal(1)
	assert_bool(_count_drop("HallowedBar") >= 15 and _count_drop("HallowedBar") <= 30).is_true()
	assert_int(_stacks_drop("SoulofSight")).is_equal(1)
	assert_int(_count_drop("TwinsBossBag")).is_equal(0)
	await _clear_group("boss")

	world.SetWorldDifficulty("Expert")
	await _clear_drops_and_bosses()
	ret = await _spawn_boss(world, player, "Retinazer", Vector3(-2.0, 4.0, -9.0))
	spaz = await _spawn_boss(world, player, "Spazmatism", Vector3(2.0, 4.0, -9.0))
	await _defeat_boss(ret)
	assert_int(_count_drop("TwinsBossBag")).override_failure_message("First Expert twin must not drop bag").is_equal(0)
	await _defeat_boss(spaz)
	assert_int(_count_drop("TwinsBossBag")).override_failure_message("Last Expert twin must drop exactly one bag").is_equal(1)
	assert_int(_count_drop("HallowedBar")).is_equal(0)
	assert_int(_count_drop("SoulofSight")).is_equal(0)
	await _clear_group("boss")

	# Plantera Classic first kill vs subsequent kill.
	world.SetWorldDifficulty("Classic")
	await _kill_boss(world, player, "Plantera")
	assert_int(_count_drop("PlanteraBossBag")).is_equal(0)
	assert_int(_count_drop("TempleKey")).is_equal(1)
	assert_int(_count_drop("GrenadeLauncher")).override_failure_message("First Plantera kill must drop GrenadeLauncher").is_equal(1)
	assert_bool(_count_drop("RocketI") >= 50 and _count_drop("RocketI") <= 150).is_true()
	await _clear_group("boss")

	await _kill_boss(world, player, "Plantera")
	assert_int(_count_drop("TempleKey")).is_equal(1)
	assert_int(_count_any(PLANTERA_POOL)).override_failure_message("Later Plantera kills must drop exactly one pool item").is_equal(1)
	await _clear_group("boss")

	world.SetWorldDifficulty("Expert")
	await _kill_boss(world, player, "Plantera")
	assert_int(_count_drop("PlanteraBossBag")).is_equal(1)
	assert_int(_count_drop("TempleKey")).is_equal(0)
	assert_int(_count_any(PLANTERA_POOL)).is_equal(0)
	await _clear_group("boss")

	# Golem Classic one-of-seven weapon + 4-8 BeetleHusk; Expert bag only.
	world.SetWorldDifficulty("Classic")
	await _kill_boss(world, player, "Golem")
	assert_int(_count_drop("GolemBossBag")).is_equal(0)
	assert_int(_count_any(GOLEM_WEAPONS)).override_failure_message("Classic Golem must drop one weapon option").is_equal(1)
	assert_bool(_count_drop("BeetleHusk") >= 4 and _count_drop("BeetleHusk") <= 8).is_true()
	await _clear_group("boss")

	world.SetWorldDifficulty("Expert")
	await _kill_boss(world, player, "Golem")
	assert_int(_count_drop("GolemBossBag")).is_equal(1)
	assert_int(_count_any(GOLEM_WEAPONS)).is_equal(0)
	assert_int(_count_drop("BeetleHusk")).is_equal(0)
	await _clear_group("boss")

	# Lunatic Cultist: no Treasure Bag in any difficulty; always mask chance/station; Master relic.
	world.SetWorldDifficulty("Classic")
	await _kill_boss(world, player, "LunaticCultist")
	assert_int(_count_drop("CultistBossBag")).is_equal(0)
	assert_int(_count_drop("LunarCraftingStation")).is_equal(1)
	await _clear_group("boss")

	world.SetWorldDifficulty("Expert")
	await _kill_boss(world, player, "LunaticCultist")
	assert_int(_count_drop("CultistBossBag")).override_failure_message("Vanilla Lunatic Cultist has no Treasure Bag").is_equal(0)
	assert_int(_count_drop("LunarCraftingStation")).is_equal(1)
	await _clear_group("boss")

	world.SetWorldDifficulty("Master")
	await _kill_boss(world, player, "LunaticCultist")
	assert_int(_count_drop("CultistBossBag")).is_equal(0)
	assert_int(_count_drop("LunaticCultistMasterTrophy")).is_equal(1)
	assert_int(_count_drop("LunarCraftingStation")).is_equal(1)
	await _clear_group("boss")

	# King Slime bag contents: Royal Gel (3090), Solidifier, two distinct Ninja pieces,
	# one of SlimeGun/SlimeHook, and no legacy Bag-added Gel/GoldCoin.
	await _clear_drops_and_bosses()
	player.ClearMainInventory()
	player.GiveItem("KingSlimeBossBag", 1)
	assert_bool(player.SelectItemById("KingSlimeBossBag")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("RoyalGel")).override_failure_message("KingSlimeBossBag must grant RoyalGel").is_equal(1)
	assert_int(player.CountInventoryItem("Solidifier")).is_equal(1)
	assert_int(player.CountInventoryItem("Gel")).override_failure_message("KingSlimeBossBag must not grant plain Gel").is_equal(0)
	assert_int(player.CountInventoryItem("GoldCoin")).override_failure_message("KingSlimeBossBag must not grant GoldCoin").is_equal(0)
	var ninja_count := 0
	for piece in NINJA_PIECES:
		if int(player.CountInventoryItem(str(piece))) > 0:
			ninja_count += 1
	assert_int(ninja_count).override_failure_message("KingSlimeBossBag must grant two distinct Ninja pieces").is_equal(2)
	assert_int(int(player.CountInventoryItem("SlimeGun")) + int(player.CountInventoryItem("SlimeHook"))).is_equal(1)

	await Helper.dispose_world(self, world)
