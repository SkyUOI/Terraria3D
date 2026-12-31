extends SceneTree

# COM-01 regression: Brain of Cthulhu, Queen Bee, mechanical bosses (Twins/Destroyer/
# Skeletron Prime), Plantera, Golem -> Lunatic Cultist, summon items, phases, loot,
# Expert/Master difficulty scaling and treasure bags.

var scene: Node
var player: CharacterBody3D
var failed := false
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 60000:
		fail("Timed out waiting for player to settle.")
	return false

func check(ok: bool, message: String) -> void:
	if not ok:
		failed = true
		push_error("COM_BOSS_FAIL: " + message)

func fail(reason: String) -> void:
	push_error("COM_BOSS_FAIL: " + reason)
	quit(1)

func free_boss_stuff() -> void:
	for group in ["boss", "boss_minion", "boss_projectile", "dropped_item"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await process_frame
	await physics_frame
	await physics_frame

func bosses_of(type_id: String) -> Array:
	var result := []
	for b in get_nodes_in_group("boss"):
		if is_instance_valid(b) and b.TypeId == type_id:
			result.append(b)
	return result

func parts_of(kind: String) -> Array:
	var result := []
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and part.PartKind == kind and not part.is_queued_for_deletion():
			result.append(part)
	return result

func dropped_count(item_id: String) -> int:
	var count := 0
	for d in get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and d.ItemId == item_id:
			count += 1
	return count

func dropped_total(item_id: String) -> int:
	var total := 0
	for d in get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and d.ItemId == item_id:
			total += int(d.Amount)
	return total

func set_biome_patch(block_id: String) -> void:
	var terrain = scene.Terrain
	var tool = terrain.get_voxel_tool()
	var model: int = scene.GetBlockModel(block_id)
	var center: Vector3i = Vector3i(terrain.to_local(player.global_position).floor())
	for dx in range(-5, 6):
		for dz in range(-5, 6):
			for dy in range(5, 7):
				tool.set_voxel(center + Vector3i(dx, dy, dz), model)
	await process_frame
	await process_frame

func clear_biome_patch() -> void:
	var terrain = scene.Terrain
	var tool = terrain.get_voxel_tool()
	var center: Vector3i = Vector3i(terrain.to_local(player.global_position).floor())
	for dx in range(-5, 6):
		for dz in range(-5, 6):
			for dy in range(5, 7):
				tool.set_voxel(center + Vector3i(dx, dy, dz), 0)
	await process_frame
	await process_frame

func summon(item_id: String, biome_block := "") -> void:
	if not biome_block.is_empty():
		await set_biome_patch(biome_block)
	player.GiveItem(item_id, 1)
	check(player.SelectItemById(item_id), "Could not select summon item " + item_id)
	player.UseSelectedItem()
	await process_frame
	await physics_frame
	await physics_frame
	if not biome_block.is_empty():
		await clear_biome_patch()

func kill_boss(boss) -> void:
	if boss == null or not is_instance_valid(boss):
		return
	await create_timer(0.75).timeout
	boss.TakeDamage(5000000, Vector3.ZERO, 0.0, 0)
	await process_frame
	await physics_frame
	await process_frame

func run_checks() -> void:
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.global_position = player.global_position + Vector3(160, 0, 0)
	player.Health = 100000
	player.set_physics_process(false)
	await process_frame

	# 1. Summon item registry + vanilla 1.4.6.2 crafting recipes.
	for summon_item in ["BloodySpine", "Abeemination", "MechanicalEye", "MechanicalWorm", "MechanicalSkull", "LihzahrdPowerCell"]:
		player.GiveItem(summon_item, 1)
		check(player.CountInventoryItem(summon_item) >= 1, "Missing registered summon item " + summon_item)

	# A normal world generates only one evil biome, so its chasm contains the
	# matching altar station (DemonAltar for Corruption, CrimsonAltar for Crimson).
	var altar_count := 0
	for node in get_nodes_in_group("placed_station"):
		if is_instance_valid(node) and node.StationId in ["DemonAltar", "CrimsonAltar"]:
			altar_count += 1
	check(altar_count >= 1, "Expected an altar station near the evil chasm, found %d" % altar_count)

	# Place IronAnvil + MythrilAnvil + OrichalcumAnvil to verify station placement checks.
	var base := Vector3i((player.global_position / 0.5).floor())
	var station_y := base.y + 1
	var station_tool = scene.Terrain.get_voxel_tool()
	var station_stone: int = scene.GetBlockModel("Stone")
	for sx in range(0, 12):
		for sz in [0, 2]:
			for sy in range(5):
				station_tool.set_voxel(Vector3i(base.x + sx, station_y + sy, base.z + sz), 0)
		for sz in [0, 2]:
			station_tool.set_voxel(Vector3i(base.x + sx, station_y - 1, base.z + sz),
				station_stone if sx >= 1 else 0)
	await process_frame
	player.GiveItem("IronAnvil", 1)
	player.SelectItemById("IronAnvil")
	check(player.PlaceSelectedBlockAt(Vector3i(base.x + 3, station_y, base.z)), "Could not place IronAnvil for crafting")
	player.GiveItem("MythrilAnvil", 1)
	player.SelectItemById("MythrilAnvil")
	check(player.PlaceSelectedBlockAt(Vector3i(base.x + 6, station_y, base.z)), "Could not place MythrilAnvil for crafting")
	player.GiveItem("OrichalcumAnvil", 1)
	player.SelectItemById("OrichalcumAnvil")
	check(player.PlaceSelectedBlockAt(Vector3i(base.x + 9, station_y, base.z)), "Could not place OrichalcumAnvil for crafting")
	player.GiveItem("LunarCraftingStation", 1)
	player.SelectItemById("LunarCraftingStation")
	check(player.PlaceSelectedBlockAt(Vector3i(base.x + 2, station_y, base.z + 2)), "Could not place LunarCraftingStation for crafting")
	player.GiveItem("AdamantiteForge", 1)
	player.SelectItemById("AdamantiteForge")
	check(player.PlaceSelectedBlockAt(Vector3i(base.x + 5, station_y, base.z + 2)), "Could not place AdamantiteForge for crafting")
	player.GiveItem("TitaniumForge", 1)
	player.SelectItemById("TitaniumForge")
	check(player.PlaceSelectedBlockAt(Vector3i(base.x + 8, station_y, base.z + 2)), "Could not place TitaniumForge for crafting")
	check(player.HasNearbyStation("MythrilAnvil"), "MythrilAnvil station not detected nearby")
	check(player.HasNearbyStation("OrichalcumAnvil"), "OrichalcumAnvil station not detected nearby")
	check(player.HasNearbyStation("LunarCraftingStation"), "LunarCraftingStation station not detected nearby")
	check(player.HasNearbyStation("AdamantiteForge"), "AdamantiteForge station not detected nearby")
	check(player.HasNearbyStation("TitaniumForge"), "TitaniumForge station not detected nearby")

	var recipe_cases := [
		["Glass", 2, {"SandBlock": 2}, 1],
		["Bottle", 1, {"Glass": 1}, 2],
		["GoldCrown", 1, {"GoldBar": 5, "Ruby": 1}, 1],
		["VilePowder", 1, {"VileMushroom": 1}, 5],
		["ViciousPowder", 1, {"ViciousMushroom": 1}, 5],
		["SuspiciousLookingEye", 6, {"Lens": 6}, 1],
		["SlimeCrown", 20, {"Gel": 20, "GoldCrown": 1}, 1],
		["WormFood", 30, {"VilePowder": 30, "RottenChunk": 15}, 1],
		["BloodySpine", 30, {"ViciousPowder": 30, "Vertebrae": 15}, 1],
		["Abeemination", 5, {"HoneyBlock": 5, "Stinger": 1, "Hive": 5, "BottledHoney": 1}, 1],
		["MythrilBar", 4, {"MythrilOre": 4}, 1],
		["OrichalcumBar", 4, {"OrichalcumOre": 4}, 1],
		["MythrilAnvil", 10, {"MythrilBar": 10}, 1],
		["OrichalcumAnvil", 12, {"OrichalcumBar": 12}, 1],
		["MechanicalEye", 3, {"Lens": 3, "IronBar": 5, "SoulofLight": 6}, 1],
		["MechanicalWorm", 6, {"RottenChunk": 6, "IronBar": 5, "SoulofNight": 6}, 1],
		["MechanicalSkull", 30, {"Bone": 30, "IronBar": 5, "SoulofLight": 3, "SoulofNight": 3}, 1],
		["LunarBar", 4, {"LunarOre": 4}, 1],
		["CelestialSigil", 12, {"FragmentSolar": 12, "FragmentVortex": 12, "FragmentNebula": 12, "FragmentStardust": 12}, 1],
		["SolarFlareHelmet", 10, {"FragmentSolar": 10, "LunarBar": 8}, 1],
		["SolarFlareBreastplate", 20, {"FragmentSolar": 20, "LunarBar": 16}, 1],
		["SolarFlareLeggings", 15, {"FragmentSolar": 15, "LunarBar": 12}, 1],
		["VortexHelmet", 10, {"FragmentVortex": 10, "LunarBar": 8}, 1],
		["VortexBreastplate", 20, {"FragmentVortex": 20, "LunarBar": 16}, 1],
		["VortexLeggings", 15, {"FragmentVortex": 15, "LunarBar": 12}, 1],
		["NebulaHelmet", 10, {"FragmentNebula": 10, "LunarBar": 8}, 1],
		["NebulaBreastplate", 20, {"FragmentNebula": 20, "LunarBar": 16}, 1],
		["NebulaLeggings", 15, {"FragmentNebula": 15, "LunarBar": 12}, 1],
		["StardustHelmet", 10, {"FragmentStardust": 10, "LunarBar": 8}, 1],
		["StardustBreastplate", 20, {"FragmentStardust": 20, "LunarBar": 16}, 1],
		["StardustLeggings", 15, {"FragmentStardust": 15, "LunarBar": 12}, 1],
		["CobaltBar", 3, {"CobaltOre": 3}, 1],
		["PalladiumBar", 3, {"PalladiumOre": 3}, 1],
		["AdamantiteBar", 4, {"AdamantiteOre": 4}, 1],
		["TitaniumBar", 4, {"TitaniumOre": 4}, 1],
		["CobaltPickaxe", 15, {"CobaltBar": 15}, 1],
		["PalladiumPickaxe", 18, {"PalladiumBar": 18}, 1],
		["MythrilPickaxe", 15, {"MythrilBar": 15}, 1],
		["OrichalcumPickaxe", 18, {"OrichalcumBar": 18}, 1],
		["AdamantitePickaxe", 18, {"AdamantiteBar": 18}, 1],
		["TitaniumPickaxe", 20, {"TitaniumBar": 20}, 1],
		["AdamantiteForge", 30, {"AdamantiteOre": 30, "Hellforge": 1}, 1],
		["TitaniumForge", 30, {"TitaniumOre": 30, "Hellforge": 1}, 1],
	]
	for case in recipe_cases:
		var result_id: String = case[0]
		var ingredients: Dictionary = case[2]
		var expected_amount: int = case[3]
		player.ClearMainInventory()
		for ingredient_id in ingredients.keys():
			player.GiveItem(ingredient_id, int(ingredients[ingredient_id]))
		check(player.CraftItem(result_id), "Vanilla summon recipe failed: " + result_id)
		check(player.CountInventoryItem(result_id) == expected_amount,
			"Recipe output mismatch for %s (got %d expected %d)" % [result_id, player.CountInventoryItem(result_id), expected_amount])
	player.ClearMainInventory()
	player.GiveItem("GoldBar", 15)
	player.GiveItem("SilverBar", 15)
	player.GiveItem("Torch", 15)
	check(not player.CraftItem("CelestialSigil"), "CelestialSigil must require 12 of each fragment at LunarCraftingStation")
	player.ClearMainInventory()
	check(not player.CraftItem("LihzahrdPowerCell"), "LihzahrdPowerCell should not have a crafting recipe (Jungle Temple chest loot only)")
	player.ClearMainInventory()
	check(not player.CraftItem("PlanterasBulb"), "PlanterasBulb should not have a crafting recipe (break a world bulb instead)")
	player.ClearMainInventory()
	player.GiveItem("MechanicalEye", 1)
	check(player.CountInventoryItem("MechanicalEye") >= 1, "MechanicalEye not crafted")

	# 2. Brain of Cthulhu: 20 vanilla Creepers, invulnerable until they die, then phase 2.
	# BloodySpine is gated to the Crimson biome in vanilla.
	await free_boss_stuff()
	await summon("BloodySpine", "Crimstone")
	var brain = bosses_of("BrainOfCthulhu")
	check(brain.size() == 1, "BloodySpine did not summon BrainOfCthulhu")
	if brain.size() == 1:
		var b = brain[0]
		await physics_frame
		await physics_frame
		check(b.CreepersAlive == 20, "Expected 20 Creepers, got %d" % b.CreepersAlive)
		check(b.DamageImmune, "Brain should be invulnerable while Creepers live")
		var hp_before: int = b.Health.CurrentHealth
		b.TakeDamage(500, Vector3.ZERO, 0.0, 0)
		check(b.Health.CurrentHealth == hp_before, "Damage went through Brain invulnerability")
		for c in get_nodes_in_group("boss_minion"):
			c.TakeDamage(9999, Vector3.ZERO, 0.0, 0)
		await physics_frame
		await physics_frame
		await process_frame
		check(b.CreepersAlive == 0, "Creepers did not die")
		check(not b.DamageImmune, "Brain should become vulnerable after Creepers die")
		check(b.CurrentPhaseIndex == 1, "Brain should enter phase 2 after Creepers die")
		await kill_boss(b)
		check(dropped_count("CrimtaneOre") >= 1, "Brain normal loot CrimtaneOre was not dropped")

	# 3. Queen Bee phase 2 + normal loot/hazard. Abeemination is gated to the Jungle.
	await free_boss_stuff()
	await summon("Abeemination", "JungleGrass")
	var queen = bosses_of("QueenBee")
	check(queen.size() == 1, "Abeemination did not summon QueenBee")
	if queen.size() == 1:
		var b = queen[0]
		check(b.Health.MaxHealth == 3400, "Queen Bee Classic HP should be 3400, got %d" % b.Health.MaxHealth)
		b.Health.CurrentHealth = int(b.Health.MaxHealth * 0.45)
		await physics_frame
		await physics_frame
		check(b.CurrentPhaseIndex == 1, "Queen Bee did not enter phase 2 below 50%")
		b.ForceQueenBeeStinger()
		await physics_frame
		await physics_frame
		check(get_nodes_in_group("boss_projectile").size() >= 1, "Queen Bee did not fire stinger hazards")
		await kill_boss(b)

	# 4. Twins: Mechanical Eye summons Retinazer + Spazmatism, each transitions at 40%.
	# Mechanical boss summon items are night-only; hardmode unlocks Plantera bulbs later.
	scene.SetHardmodeForTest(true)
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(100.0)
	# Gating check: Plantera bulbs require all three mechanical bosses defeated.
	scene.RefreshPlanteraBulbs()
	await process_frame
	check(get_nodes_in_group("plantera_bulb").is_empty(), "Plantera bulbs must stay locked before all mechanical bosses are defeated")
	await free_boss_stuff()
	await summon("MechanicalEye")
	var ret = bosses_of("Retinazer")
	var spaz = bosses_of("Spazmatism")
	check(ret.size() == 1 and spaz.size() == 1, "MechanicalEye did not summon both Twins (ret=%d spaz=%d)" % [ret.size(), spaz.size()])
	if ret.size() == 1 and spaz.size() == 1:
		check(ret[0].Health.MaxHealth == 20000 and spaz[0].Health.MaxHealth == 23000,
			"Twins Classic HP mismatch: %d / %d" % [ret[0].Health.MaxHealth, spaz[0].Health.MaxHealth])
		ret[0].Health.CurrentHealth = int(ret[0].Health.MaxHealth * 0.3)
		spaz[0].Health.CurrentHealth = int(spaz[0].Health.MaxHealth * 0.3)
		await physics_frame
		await physics_frame
		check(ret[0].CurrentPhaseIndex == 1 and spaz[0].CurrentPhaseIndex == 1, "Twins did not enter phase 2 below 40%")
		await kill_boss(ret[0])
		check(spaz.size() == 1 and is_instance_valid(spaz[0]) and not spaz[0].IsDead, "First twin death removed the pair early")
		await kill_boss(spaz[0])

	# 5. The Destroyer: 80 body + tail vanilla segments + enrage phase.
	await free_boss_stuff()
	await summon("MechanicalWorm")
	var destroyer = bosses_of("TheDestroyer")
	check(destroyer.size() == 1, "MechanicalWorm did not summon TheDestroyer")
	if destroyer.size() == 1:
		var b = destroyer[0]
		check(b.Health.MaxHealth == 80000, "Destroyer Classic HP should be 80000, got %d" % b.Health.MaxHealth)
		check(b.Health.CurrentHealth == 80000, "Destroyer took self-damage at spawn (hp=%d)" % b.Health.CurrentHealth)
		check(b.DestroyerVisualCount == 81, "Destroyer should have 80 body + tail visuals, got %d" % b.DestroyerVisualCount)
		check(b.DestroyerHitboxCount == 81, "Destroyer should expose 81 hittable segments, got %d" % b.DestroyerHitboxCount)
		var hp_before_segment: int = b.Health.CurrentHealth
		var segment_hit = b.get_node_or_null("DestroyerSegment_10/DestroyerHit_10")
		check(segment_hit != null, "Destroyer body segment hitbox missing")
		if segment_hit != null:
			check(b.TrySpawnDestroyerProbeFromHit(segment_hit, true), "Destroyer body hit did not release a Probe")
			await process_frame
			var probes = parts_of("Probe")
			check(probes.size() == 1, "Destroyer Probe part missing after body hit")
			if probes.size() == 1:
				check(probes[0].Health.MaxHealth == 200 and probes[0].Health.Defense == 20,
					"Destroyer Probe stats mismatch: hp=%d def=%d" % [probes[0].Health.MaxHealth, probes[0].Health.Defense])
				check(not b.TrySpawnDestroyerProbeFromHit(segment_hit, true), "Destroyer segment released more than one Probe")
				probes[0].TakeDamage(9999, Vector3.ZERO, 0.0, 0)
				await process_frame
				check(parts_of("Probe").is_empty(), "Destroyer Probe remained after death")
			segment_hit.TakeDamage(100, Vector3.ZERO, 0.0, 0)
			await process_frame
			check(b.Health.CurrentHealth == hp_before_segment - 85, "Destroyer body segment defense/damage mismatch (before=%d after=%d)" % [hp_before_segment, b.Health.CurrentHealth])
		b.Health.CurrentHealth = int(b.Health.MaxHealth * 0.45)
		await physics_frame
		await physics_frame
		check(b.CurrentPhaseIndex == 1, "Destroyer did not enter phase 2 below 50%")
		await kill_boss(b)

	# 6. Skeletron Prime phase + loot.
	await free_boss_stuff()
	await summon("MechanicalSkull")
	var prime = bosses_of("SkeletronPrime")
	check(prime.size() == 1, "MechanicalSkull did not summon SkeletronPrime")
	if prime.size() == 1:
		var b = prime[0]
		check(b.Health.MaxHealth == 28000, "Skeletron Prime HP should be 28000, got %d" % b.Health.MaxHealth)
		var arm_specs := {
			"PrimeCannon": [7000, 23], "PrimeSaw": [9000, 38],
			"PrimeVice": [9000, 34], "PrimeLaser": [6000, 20],
		}
		var prime_hp_before: int = b.Health.CurrentHealth
		for arm_kind in arm_specs.keys():
			var arms = parts_of(arm_kind)
			check(arms.size() == 1, "Skeletron Prime missing %s arm (found %d)" % [arm_kind, arms.size()])
			if arms.size() == 1:
				check(arms[0].Health.MaxHealth == int(arm_specs[arm_kind][0]) and arms[0].Health.Defense == int(arm_specs[arm_kind][1]),
					"%s arm stats mismatch: hp=%d def=%d" % [arm_kind, arms[0].Health.MaxHealth, arms[0].Health.Defense])
				arms[0].TakeDamage(999999, Vector3.ZERO, 0.0, 0)
				await process_frame
				check(parts_of(arm_kind).is_empty(), "%s arm was not destroyed independently" % arm_kind)
				check(b.Health.CurrentHealth == prime_hp_before, "Destroying %s damaged the Skeletron Prime head" % arm_kind)
		check(b.BossPartCount == 0, "Skeletron Prime arms were not cleared after destruction")
		b.Health.CurrentHealth = int(b.Health.MaxHealth * 0.45)
		await physics_frame
		await physics_frame
		check(b.CurrentPhaseIndex == 1, "Skeletron Prime did not enter phase 2")
		await kill_boss(b)
		check(dropped_count("HallowedBar") >= 1, "Skeletron Prime HallowedBar loot missing")

	# 7. Plantera phase 2 + TempleKey drop (break a world Plantera bulb).
	# The per-frame progression hook may already have populated the bulbs once all
	# three mechanical bosses were defeated; RefreshPlanteraBulbs is idempotent.
	await free_boss_stuff()
	scene.RefreshPlanteraBulbs()
	await process_frame
	var bulbs = get_nodes_in_group("plantera_bulb")
	check(bulbs.size() == 3, "Expected 3 world Plantera bulbs after mechanical bosses, got %d" % bulbs.size())
	var broken_bulb_id := ""
	if bulbs.size() >= 1:
		broken_bulb_id = bulbs[0].BulbId
		bulbs[0].TakeDamage(9999, Vector3.ZERO, 0.0, 0)
		await process_frame
		await physics_frame
		await physics_frame
		check(scene.IsPlanteraBulbBroken(broken_bulb_id), "Broken Plantera bulb id was not persisted")
		scene.RefreshPlanteraBulbs()
		await process_frame
		check(get_nodes_in_group("plantera_bulb").size() == 2, "Broken Plantera bulb respawned after refresh")
	var plantera = bosses_of("Plantera")
	check(plantera.size() == 1, "Breaking a Plantera bulb did not summon Plantera")
	if plantera.size() == 1:
		var b = plantera[0]
		check(b.Health.MaxHealth == 30000, "Plantera HP should be 30000, got %d" % b.Health.MaxHealth)
		await physics_frame
		await physics_frame
		var hooks = parts_of("PlanteraHook")
		check(hooks.size() == 3, "Plantera should spawn 3 hooks, got %d" % hooks.size())
		check(b.PlanteraHooksAnchoredCount == 3, "Plantera hooks should attach to terrain anchors, got %d" % b.PlanteraHooksAnchoredCount)
		if hooks.size() == 3:
			var hook = hooks[0]
			check(hook.Health.MaxHealth == 4000 and hook.Health.Defense == 24 and hook.DamageImmune,
				"Plantera hook stats/invulnerability mismatch")
			var hook_hp: int = hook.Health.CurrentHealth
			hook.TakeDamage(5000, Vector3.ZERO, 0.0, 0)
			check(hook.Health.CurrentHealth == hook_hp, "Plantera hook should be invulnerable")
		b.Health.CurrentHealth = int(b.Health.MaxHealth * 0.45)
		await physics_frame
		await physics_frame
		check(b.CurrentPhaseIndex == 1, "Plantera did not enter phase 2 below 50%")
		await process_frame
		var tentacles = parts_of("PlanteraTentacle")
		check(tentacles.size() == 8, "Plantera phase 2 should spawn 8 tentacles, got %d" % tentacles.size())
		if tentacles.size() == 8:
			check(tentacles[0].Health.MaxHealth == 1000 and tentacles[0].Health.Defense == 20,
				"Plantera tentacle stats mismatch: hp=%d def=%d" % [tentacles[0].Health.MaxHealth, tentacles[0].Health.Defense])
			var plantera_hp_before: int = b.Health.CurrentHealth
			tentacles[0].TakeDamage(9999, Vector3.ZERO, 0.0, 0)
			await process_frame
			check(parts_of("PlanteraTentacle").size() == 7, "Plantera tentacle was not destroyed independently")
			check(b.Health.CurrentHealth == plantera_hp_before, "Destroying a tentacle damaged Plantera")
		await kill_boss(b)
		await process_frame
		check(parts_of("PlanteraHook").is_empty() and parts_of("PlanteraTentacle").is_empty(),
			"Plantera appendages remained after her defeat")
		check(dropped_count("TempleKey") >= 1, "Plantera TempleKey drop missing")

	# 8. Golem summon, kill -> auto spawns Lunatic Cultist (vanilla progression).
	# LihzahrdPowerCell requires Hardmode + Plantera defeated + a nearby Lihzahrd Altar.
	await free_boss_stuff()
	var altar_cell := Vector3i(scene.Terrain.to_local(player.global_position).floor()) + Vector3i(1, 1, 1)
	player.AddLihzahrdAltarStationForTest(altar_cell)
	await process_frame
	await summon("LihzahrdPowerCell")
	var golem = bosses_of("Golem")
	check(golem.size() == 1, "LihzahrdPowerCell did not summon Golem")
	if golem.size() == 1:
		var b = golem[0]
		check(b.Health.MaxHealth == 15000, "Golem HP should be 15000, got %d" % b.Health.MaxHealth)
		var golem_heads = parts_of("GolemHead")
		var fists_left = parts_of("GolemFistLeft")
		var fists_right = parts_of("GolemFistRight")
		check(golem_heads.size() == 1, "Golem attached head part missing")
		check(fists_left.size() == 1 and fists_right.size() == 1, "Golem fists parts missing")
		if golem_heads.size() == 1:
			check(golem_heads[0].Health.MaxHealth == 25000 and golem_heads[0].Health.Defense == 20,
				"Golem head stats mismatch")
		if fists_left.size() == 1:
			check(fists_left[0].Health.MaxHealth == 10000 and fists_left[0].Health.Defense == 28,
				"Golem fist stats mismatch")
		check(b.DamageImmune, "Golem body should be immune while the attached head lives")
		var golem_hp_before: int = b.Health.CurrentHealth
		b.TakeDamage(500, Vector3.ZERO, 0.0, 0)
		check(b.Health.CurrentHealth == golem_hp_before, "Golem body took damage while head was alive")
		if golem_heads.size() == 1:
			golem_heads[0].TakeDamage(999999, Vector3.ZERO, 0.0, 0)
			await process_frame
			await physics_frame
			check(not b.DamageImmune, "Golem body stayed immune after the attached head died")
			check(parts_of("GolemHead").is_empty(), "Destroyed Golem head was not removed")
			var free_heads = parts_of("GolemHeadFree")
			check(free_heads.size() == 1, "Golem free head did not spawn after attached head death")
			if free_heads.size() == 1:
				check(free_heads[0].DamageImmune, "Golem free head should be invulnerable")
				var free_hp: int = free_heads[0].Health.CurrentHealth
				free_heads[0].TakeDamage(5000, Vector3.ZERO, 0.0, 0)
				check(free_heads[0].Health.CurrentHealth == free_hp, "Golem free head took damage")
		b.Health.CurrentHealth = int(b.Health.MaxHealth * 0.45)
		await physics_frame
		await physics_frame
		check(b.CurrentPhaseIndex == 1, "Golem did not enter phase 2 below 50%")
		await kill_boss(b)
		await process_frame
		check(parts_of("GolemHeadFree").is_empty() and parts_of("GolemFistLeft").is_empty() and parts_of("GolemFistRight").is_empty(),
			"Golem parts remained after body defeat")
		check(dropped_count("BeetleHusk") >= 1, "Golem BeetleHusk drop missing")
	# Vanilla Golem defeat unlocks the Cultist Ritual at the Dungeon entrance
	# (requires Hardmode + Golem + Skeletron); killing the 4 ritual cultists
	# summons the Lunatic Cultist.
	scene.MarkBossDefeatedForTest("Skeletron")
	var cultist := []
	if not scene.CultistRitualSpawned:
		check(scene.TrySpawnCultistRitualForTest(), "Cultist Ritual should be spawnable after Golem + Skeletron + Hardmode")
	check(scene.CultistRitualCultistsAlive == 4, "Cultist Ritual should spawn 4 cultists, got %d" % scene.CultistRitualCultistsAlive)
	check(scene.KillCultistRitualCultistsForTest() == 4, "Cultist Ritual cultists should be killable")
	var deadline := Time.get_ticks_msec() + 4000
	while Time.get_ticks_msec() < deadline and cultist.is_empty():
		await create_timer(0.1).timeout
		cultist = bosses_of("LunaticCultist")
	check(cultist.size() == 1, "Killing Cultist Ritual cultists did not summon Lunatic Cultist")
	if cultist.size() == 1:
		var b = cultist[0]
		check(b.Health.MaxHealth == 32000, "Lunatic Cultist HP should be 32000, got %d" % b.Health.MaxHealth)
		# Natural attack cycle starts with an elemental attack.
		await create_timer(1.8).timeout
		check(b.LastCultistAttack != "" and b.CultistAttackCount >= 1,
			"Lunatic Cultist did not run its elemental attack cycle")
		for attack_kind in ["Fireball", "IceMist", "Lightning", "AncientLight", "AncientDoom"]:
			b.ForceCultistAttack(attack_kind)
			await process_frame
			check(b.LastCultistAttack == attack_kind, "Cultist force attack failed: " + attack_kind)
			check(get_nodes_in_group("boss_projectile").size() >= 1, "Cultist %s produced no projectile" % attack_kind)
		# Clone ritual: hitting a clone removes that clone, hitting the real Cultist ends it early (no dragon).
		b.StartCultistCloneRitual()
		await process_frame
		check(b.CultistRitualActive, "Cultist clone ritual did not start")
		check(b.CultistClonesAlive == 3, "Cultist ritual should create 3 clones, got %d" % b.CultistClonesAlive)
		var clones = parts_of("CultistClone")
		if clones.size() == 3:
			check(clones[0].Health.MaxHealth == 10000 and clones[0].Health.Defense == 35,
				"Cultist clone stats mismatch")
			clones[0].TakeDamage(1, Vector3.ZERO, 0.0, 0)
			await process_frame
			check(b.CultistRitualActive, "Hitting a clone ended the ritual prematurely")
			check(b.CultistClonesAlive == 2, "Hitting a clone did not remove exactly one clone")
		b.TakeDamage(50, Vector3.ZERO, 0.0, 0)
		await process_frame
		check(not b.CultistRitualActive, "Hitting the real Cultist did not end the clone ritual")
		check(b.CultistClonesAlive == 0 and parts_of("CultistClone").is_empty(), "Ritual clones were not cleared")
		check(parts_of("CultistDragon").is_empty(), "Phantasm Dragon spawned despite interrupted ritual")
		# Completing the ritual summons the Phantasm Dragon.
		b.StartCultistCloneRitual()
		await process_frame
		check(b.CultistRitualActive, "Second Cultist clone ritual did not start")
		deadline = Time.get_ticks_msec() + 7000
		while Time.get_ticks_msec() < deadline and (parts_of("CultistDragon").is_empty() or b.CultistRitualActive):
			await create_timer(0.1).timeout
		var dragons = parts_of("CultistDragon")
		check(dragons.size() == 1, "Completing the clone ritual did not summon Phantasm Dragon")
		check(not b.CultistRitualActive, "Clone ritual did not finish after summoning the dragon")
		if dragons.size() == 1:
			check(dragons[0].Health.MaxHealth == 10000 and dragons[0].Health.Defense == 15,
				"Phantasm Dragon stats mismatch")
			# Vanilla NPC.AI_006_Worms spawns 30 trailing segments (NPC 455-459).
			check(dragons[0].SegmentCount == 30, "Phantasm Dragon should have 30 body/tail segments, got %d" % dragons[0].SegmentCount)
		b.Health.CurrentHealth = int(b.Health.MaxHealth * 0.45)
		await physics_frame
		await physics_frame
		check(b.CurrentPhaseIndex == 1, "Lunatic Cultist did not enter phase 2 below 50%")
		await kill_boss(b)
		await process_frame
		check(parts_of("CultistDragon").is_empty() and parts_of("CultistClone").is_empty(),
			"Cultist parts remained after boss defeat")
		check(dropped_count("LunarCraftingStation") >= 1, "Lunatic Cultist LunarCraftingStation drop missing")

		# 8b. Celestial Pillars spawn after the Cultist: 20,000 HP / 20 defense / 0 contact /
		# 100-point shield, faction kills deplete the shield, and fragments drop on defeat.
		var pillar_types := ["SolarPillar", "VortexPillar", "NebulaPillar", "StardustPillar"]
		var pillar_fragments := {
			"SolarPillar": "FragmentSolar", "VortexPillar": "FragmentVortex",
			"NebulaPillar": "FragmentNebula", "StardustPillar": "FragmentStardust",
		}
		for pt in pillar_types:
			var ps = bosses_of(pt)
			check(ps.size() == 1, "Expected one %s after Lunatic Cultist defeat, got %d" % [pt, ps.size()])
			if ps.size() == 1:
				var p = ps[0]
				check(p.Health.MaxHealth == 20000, "%s HP should be 20000, got %d" % [pt, p.Health.MaxHealth])
				check(p.Health.Defense == 20, "%s defense should be 20, got %d" % [pt, p.Health.Defense])
				check(p.ContactDamage == 0, "%s contact damage should be 0, got %d" % [pt, p.ContactDamage])
				check(p.ShieldStrength == 100 and p.MaxShieldStrength == 100 and p.DamageImmune and p.ShieldActive,
					"%s should start with a full 100-point shield" % pt)
				var before_shield_hp: int = p.Health.CurrentHealth
				p.TakeDamage(5000, Vector3.ZERO, 0.0, 0)
				check(p.Health.CurrentHealth == before_shield_hp, "%s took damage through its shield" % pt)
		var solar = bosses_of("SolarPillar")
		if solar.size() == 1:
			var sp = solar[0]
			var lunar_enemy = scene.SpawnManager.SpawnLunarEnemyForPillar(sp)
			await process_frame
			var solar_roster := ["SolarSolenian", "SolarCorite", "SolarDrakomire", "SolarDrakomireRider", "SolarSroller", "SolarDrakanian", "SolarCrawltipede"]
			check(lunar_enemy != null and lunar_enemy.PillarTypeId == "SolarPillar" and lunar_enemy.TypeId in solar_roster,
				"Solar Pillar did not spawn a Solar roster faction enemy")
			if lunar_enemy != null:
				lunar_enemy.TakeDamage(99999, Vector3.ZERO, 0.0, 0)
				await process_frame
				await physics_frame
			check(sp.ShieldStrength == 99, "Solar faction kill should reduce shield by 1, got %d" % sp.ShieldStrength)
			check(sp.DepletePillarShield(99) and sp.ShieldStrength == 0, "Pillar shield did not deplete to 0")
			check(not sp.DamageImmune and not sp.ShieldActive, "Pillar stayed immune after shield depletion")
			var hp_after_shield: int = sp.Health.CurrentHealth
			sp.TakeDamage(500, Vector3.ZERO, 0.0, 0)
			check(sp.Health.CurrentHealth < hp_after_shield, "Pillar did not take damage after shield break")
			await create_timer(0.75).timeout
			sp.TakeDamage(99999, Vector3.ZERO, 0.0, 0)
			await process_frame
			await physics_frame
			check(scene.IsBossDefeated("SolarPillar"), "SolarPillar defeat was not persisted")
			var fragment_id: String = pillar_fragments["SolarPillar"]
			var fragment_stacks := dropped_count(fragment_id)
			check(fragment_stacks >= 12 and fragment_stacks <= 20,
				"Solar Pillar should drop 12-20 fragment stacks, got %d" % fragment_stacks)
			check(dropped_total(fragment_id) >= 12 and dropped_total(fragment_id) <= 80,
				"Solar Pillar fragment total out of range: %d" % dropped_total(fragment_id))
			scene.RefreshCelestialPillars()
			await process_frame
			check(bosses_of("SolarPillar").is_empty(), "Defeated SolarPillar respawned on refresh")
		for pt in ["VortexPillar", "NebulaPillar", "StardustPillar"]:
			var remaining = bosses_of(pt)
			check(remaining.size() == 1, "Missing remaining pillar " + pt)
			if remaining.size() == 1:
				remaining[0].DepletePillarShield(100)
				await process_frame
				await kill_boss(remaining[0])
				var fid: String = pillar_fragments[pt]
				check(dropped_count(fid) >= 12, "%s fragment drops missing" % pt)
			check(scene.IsBossDefeated(pt), "%s defeat was not persisted" % pt)
		check(scene.SpawnManager.HasPendingBossSpawn and scene.SpawnManager.PendingBossType == "MoonLord",
			"All four defeated pillars should start the 60s Moon Lord countdown")
		scene.SpawnManager.ClearPendingBossSpawn()

	# 9. Expert scaling + treasure bag drop + bag opening.
	await free_boss_stuff()
	scene.SetWorldDifficulty("Expert")
	await summon("Abeemination", "JungleGrass")
	queen = bosses_of("QueenBee")
	check(queen.size() == 1, "Expert Queen Bee summon failed")
	if queen.size() == 1:
		check(queen[0].Health.MaxHealth == 4760, "Expert Queen Bee HP should be 4760, got %d" % queen[0].Health.MaxHealth)
		await kill_boss(queen[0])
		check(dropped_count("QueenBeeBossBag") >= 1, "Expert Queen Bee did not drop a Treasure Bag")
	player.GiveItem("QueenBeeBossBag", 1)
	check(player.SelectItemById("QueenBeeBossBag"), "Could not select Queen Bee bag")
	player.UseSelectedItem()
	check(player.CountInventoryItem("QueenBeeBossBag") == 0, "Boss bag was not consumed")
	check(player.CountInventoryItem("HiveBackpack") >= 1 and player.CountInventoryItem("BeeWax") >= 1 and player.CountInventoryItem("HiveWand") >= 1,
		"Queen Bee bag did not grant vanilla-style rewards")

	# 10. Master scaling + relic (guaranteed) and bag.
	await free_boss_stuff()
	scene.SetWorldDifficulty("Master")
	await summon("Abeemination", "JungleGrass")
	queen = bosses_of("QueenBee")
	check(queen.size() == 1, "Master Queen Bee summon failed")
	if queen.size() == 1:
		check(queen[0].Health.MaxHealth == 6069, "Master Queen Bee HP should be 6069, got %d" % queen[0].Health.MaxHealth)
		await kill_boss(queen[0])
		check(dropped_count("QueenBeeBossBag") >= 1, "Master Queen Bee did not drop a Treasure Bag")
		check(dropped_count("QueenBeeMasterTrophy") >= 1, "Master Queen Bee did not drop its Relic")

	# 10b. Existing bosses use vanilla Expert/Master health tweaks too.
	await free_boss_stuff()
	scene.SetWorldDifficulty("Expert")
	var eye = scene.SpawnManager.SpawnBossNearPlayer("EyeOfCthulhu")
	await physics_frame
	await physics_frame
	check(eye != null and eye.Health.MaxHealth == 3640, "Expert Eye of Cthulhu HP should be 3640")
	await free_boss_stuff()
	scene.SetWorldDifficulty("Master")
	eye = scene.SpawnManager.SpawnBossNearPlayer("EyeOfCthulhu")
	await physics_frame
	await physics_frame
	check(eye != null and eye.Health.MaxHealth == 4641, "Master Eye of Cthulhu HP should be 4641")
	await free_boss_stuff()

	# 10c. All bosses follow vanilla Expert life/damage tweaks (SetDefaults + ScaleStats_ByDifficulty_Tweaks).
	scene.SetWorldDifficulty("Expert")
	var expert_hp := {
		"KingSlime": 2800, "EaterOfWorlds": 15120, "Skeletron": 8800, "WallOfFlesh": 11200,
		"BrainOfCthulhu": 2125, "Retinazer": 30000, "Spazmatism": 34500, "TheDestroyer": 120000,
		"SkeletronPrime": 42000, "Plantera": 42000, "Golem": 22500, "LunaticCultist": 48000,
		"MoonLord": 75000,
	}
	for boss_type in expert_hp.keys():
		await free_boss_stuff()
		var scaled = scene.SpawnManager.SpawnBossNearPlayer(boss_type)
		await process_frame
		check(scaled != null, "Expert %s summon failed" % boss_type)
		if scaled != null:
			check(scaled.Health.MaxHealth == int(expert_hp[boss_type]),
				"Expert %s HP mismatch: got %d expected %d" % [boss_type, scaled.Health.MaxHealth, int(expert_hp[boss_type])])
			if boss_type == "TheDestroyer":
				check(scaled.ContactDamage == 280, "Expert Destroyer head damage should be 280, got %d" % scaled.ContactDamage)
				var scaled_segment = scaled.get_node_or_null("DestroyerSegment_5/DestroyerHit_5")
				check(scaled_segment != null and scaled_segment.ContactDamage == 94,
					"Expert Destroyer body segment contact damage should be 94")
			elif boss_type == "WallOfFlesh":
				check(scaled.Health.Defense == 18, "Expert Wall of Flesh defense should be 18, got %d" % scaled.Health.Defense)
			elif boss_type == "SkeletronPrime":
				var expert_cannon = parts_of("PrimeCannon")
				check(expert_cannon.size() == 1 and expert_cannon[0].Health.MaxHealth == 10500,
					"Expert Prime Cannon HP should be 10500")
			elif boss_type == "Golem":
				var expert_golem_head = parts_of("GolemHead")
				check(expert_golem_head.size() == 1 and expert_golem_head[0].Health.MaxHealth == 37500,
					"Expert Golem head HP should be 37500")
			elif boss_type == "EaterOfWorlds":
				check(scaled.Health.Defense == 4, "Expert Eater of Worlds head defense should be 4, got %d" % scaled.Health.Defense)
				check(scaled.AliveSegments == 72, "Expert Eater of Worlds should be a 72-segment WormBoss, got %d segments" % scaled.AliveSegments)
	await free_boss_stuff()

	# Expert boss hazard projectiles scale their vanilla Classic damage (Queen Bee stinger 11 -> 22).
	await free_boss_stuff()
	scene.SetWorldDifficulty("Expert")
	var hazard_bee = scene.SpawnManager.SpawnBossNearPlayer("QueenBee")
	check(hazard_bee != null, "Expert Queen Bee hazard scaling summon failed")
	if hazard_bee != null:
		hazard_bee.ForceQueenBeeStinger()
		await physics_frame
		await physics_frame
	var hazard_projectile = null
	for p in get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p):
			hazard_projectile = p
			break
	check(hazard_projectile != null and int(hazard_projectile.Damage) == 22,
		"Expert Queen Bee stinger damage should scale from 11 to 22")
	await free_boss_stuff()

	# Journey applies 0.5x life/damage before boss tweaks (no Expert tweak at Journey).
	scene.SetWorldDifficulty("Journey")
	var journey_queen = scene.SpawnManager.SpawnBossNearPlayer("QueenBee")
	await process_frame
	check(journey_queen != null and journey_queen.Health.MaxHealth == 1700,
		"Journey Queen Bee HP should be 1700, got %d" % (journey_queen.Health.MaxHealth if journey_queen != null else -1))
	await free_boss_stuff()

	# Wall of Flesh and Moon Lord now use active AI hazard patterns.
	scene.SetWorldDifficulty("Classic")
	var wof = scene.SpawnManager.SpawnBossNearPlayer("WallOfFlesh")
	check(wof != null, "Wall of Flesh summon failed")
	await physics_frame
	await physics_frame
	if wof != null:
		wof.ForceWallOfFleshEyeShot()
		await physics_frame
		await physics_frame
	check(get_nodes_in_group("boss_projectile").size() >= 2, "Wall of Flesh Eyes did not fire EyeLaser hazards")
	await free_boss_stuff()
	var saw_hazard := false
	var moonlord = scene.SpawnManager.SpawnBossNearPlayer("MoonLord")
	check(moonlord != null, "Moon Lord summon failed")
	await physics_frame
	await physics_frame
	check(parts_of("MoonLordHead").size() == 1 and parts_of("MoonLordHandLeft").size() == 1 and
		parts_of("MoonLordHandRight").size() == 1, "Moon Lord did not spawn Head and two Hands")
	saw_hazard = false
	deadline = Time.get_ticks_msec() + 3500
	while Time.get_ticks_msec() < deadline and not saw_hazard:
		if get_nodes_in_group("boss_projectile").size() > 0:
			saw_hazard = true
			break
		await create_timer(0.08).timeout
	check(saw_hazard, "Moon Lord Head/Hands did not fire their hazard barrages")
	# Moon Lord multi-part progression: down Head + Hands to expose Core, then 600-tick death.
	for kind in ["MoonLordHead", "MoonLordHandLeft", "MoonLordHandRight"]:
		for part in parts_of(kind):
			part.TakeDamage(5000000, Vector3.ZERO, 0.0, 0)
	await process_frame
	await physics_frame
	check(moonlord.CurrentPhaseIndex == 1 and not moonlord.DamageImmune,
		"Moon Lord did not expose its core after Head and Hands were downed")
	moonlord.TakeDamage(5000000, Vector3.ZERO, 0.0, 0)
	await process_frame
	check(moonlord.MoonLordDeathStarted, "Moon Lord lethal core hit did not start the death sequence")
	await create_timer(10.2).timeout
	await process_frame
	await physics_frame
	await process_frame
	check(not is_instance_valid(moonlord), "Moon Lord was not removed after its 10s death sequence")
	var ml_weapons := []
	for wid in ["Meowmere", "Terrarian", "StarWrath", "SDMG", "Celeb2", "LastPrism", "LunarFlareBook", "RainbowCrystalStaff", "MoonlordTurretStaff", "MoonLordWhip"]:
		if dropped_count(wid) > 0:
			ml_weapons.append(wid)
	check(ml_weapons.size() == 2 and ml_weapons[0] != ml_weapons[1],
		"Moon Lord should drop exactly 2 distinct weapons, got %s" % str(ml_weapons))
	var ml_ore := dropped_total("LunarOre")
	check(ml_ore >= 70 and ml_ore <= 90, "Moon Lord Luminite drop should be 70-90, got %d" % ml_ore)
	check(dropped_count("PortalGun") == 1, "Moon Lord Portal Gun drop missing")
	await free_boss_stuff()

	# 11. Moon Lord bag vanilla rewards + other boss bags register and open cleanly.
	player.ClearMainInventory()
	player.GiveItem("MoonLordBossBag", 1)
	check(player.SelectItemById("MoonLordBossBag"), "Could not select MoonLordBossBag")
	player.UseSelectedItem()
	await process_frame
	check(player.CountInventoryItem("MoonLordBossBag") == 0, "MoonLordBossBag not consumed")
	check(player.CountInventoryItem("GravityGlobe") >= 1 and player.CountInventoryItem("SuspiciousLookingTentacle") >= 1 and
		player.CountInventoryItem("LongRainbowTrailWings") >= 1 and player.CountInventoryItem("PortalGun") >= 1,
		"Moon Lord bag missing vanilla equipment/portal gun drops")
	var bag_ore: int = int(player.CountInventoryItem("LunarOre"))
	check(bag_ore >= 90 and bag_ore <= 110, "Moon Lord bag Luminite should be 90-110, got %d" % bag_ore)
	var bag_weapon_count := 0
	for wid in ["Meowmere", "Terrarian", "StarWrath", "SDMG", "Celeb2", "LastPrism", "LunarFlareBook", "RainbowCrystalStaff", "MoonlordTurretStaff", "MoonLordWhip"]:
		if player.CountInventoryItem(wid) >= 1:
			bag_weapon_count += 1
	check(bag_weapon_count == 2, "Moon Lord bag should grant 2 distinct weapons, got %d" % bag_weapon_count)
	for bag_id in ["KingSlimeBossBag", "EyeOfCthulhuBossBag", "EaterOfWorldsBossBag", "BrainOfCthulhuBossBag",
			"SkeletronBossBag", "WallOfFleshBossBag", "DestroyerBossBag", "TwinsBossBag",
			"SkeletronPrimeBossBag", "PlanteraBossBag", "GolemBossBag", "CultistBossBag"]:
		# Clear the main inventory between bags so every bag fits and its rewards are verified.
		player.ClearMainInventory()
		player.GiveItem(bag_id, 1)
		check(player.SelectItemById(bag_id), "Could not select bag " + bag_id)
		player.UseSelectedItem()
		await process_frame
		check(player.CountInventoryItem(bag_id) == 0, "Bag not consumed: " + bag_id)

	if not failed:
		print("COM-01 bosses, phases, loot, Expert/Master bags and Golem->Cultist progression passed.")
	if scene != null:
		scene.queue_free()
	await create_timer(0.3).timeout
	quit(1 if failed else 0)
