class_name TestPlaythroughHardmode
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# End-to-end Hardmode -> Moon Lord playthrough regression (QA-PLAYTHROUGH-HARDMODE):
# 1. Unlock Hardmode by defeating Wall of Flesh, verify WorldProgress V-strip conversion,
#    then summon and defeat the three mechanical bosses using their vanilla summon items
#    (Twins / Destroyer / Skeletron Prime) and verify phase transitions and key loot.
# 2. Break a gated Plantera bulb, defeat Plantera (phase 2) and collect Temple Key.
# 3. Defeat Golem (attached head immunity -> free head/body), wait for the scheduled
#    Lunatic Cultist, defeat the Cultist and verify the four Celestial Pillars spawn.
# 4. Deplete each pillar shield and defeat all four pillars for fragment drops, verify the
#    Moon Lord pending countdown, summon with Celestial Sigil, defeat Head/Hands/Core and
#    verify the 10s death sequence, Portal Gun and two distinct endgame weapon drops.
# 5. Load a legacy minimal world_state.json (missing all newer optional fields) and verify
#    the world loads Hardmode/DefeatedBosses/AltarSmashCount without errors.

var _legacy_holder_world: Node = null


func _spawn_world(minutes: float = 180.0, clear_state: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(minutes)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]


func _clear_bosses() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "summon_minion",
			"dropped_item", "worm_segment", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _find_boss(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == type_id and not node.IsDead:
			return node
	return null


func _parts_of(kind: String) -> Array:
	var result: Array = []
	for part in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and str(part.PartKind) == kind and not part.is_queued_for_deletion():
			result.append(part)
	return result


func _dropped_stacks(item_id: String) -> int:
	var count := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and str(d.ItemId) == item_id and not d.is_queued_for_deletion():
			count += 1
	return count


func _dropped_total(item_id: String) -> int:
	var total := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and str(d.ItemId) == item_id and not d.is_queued_for_deletion():
			total += int(d.Amount)
	return total


func _use_summon(player: CharacterBody3D, item_id: String) -> void:
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select summon item " + item_id).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame
	await get_tree().process_frame


func _kill_boss_direct(boss: Node, amount: int = 9999999) -> void:
	if boss != null and is_instance_valid(boss) and not boss.IsDead:
		boss.TakeDamage(amount, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
		await get_tree().physics_frame
		await get_tree().process_frame


func test_hardmode_conversion_mechanicals_plantera_golem_cultist_pillars_and_moon_lord() -> void:
	var holder: Array = await _spawn_world(180.0)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wp = world.get_node("WorldProgress")
	assert_bool(world.IsHardmode).override_failure_message("Fresh world must start pre-Hardmode").is_false()
	assert_bool(wp.HardmodeApplied).is_false()

	# 1. Defeat Wall of Flesh with Guide Voodoo Doll in the Underworld and verify Hardmode
	#    V-strip conversion at the surface.
	var spawn_pos: Vector3 = player.global_position
	player.global_position = Vector3(spawn_pos.x, -190.0, spawn_pos.z)
	player.velocity = Vector3.ZERO
	for _i in range(4):
		await get_tree().process_frame
	assert_int(int(world.DayCycleNode.CurrentDepth)).is_equal(3)
	await _use_summon(player, "GuideVoodooDoll")
	var wof := _find_boss("WallOfFlesh")
	assert_object(wof).override_failure_message("Guide Voodoo Doll did not summon Wall of Flesh").is_not_null()
	player.global_position = spawn_pos
	player.velocity = Vector3.ZERO
	await get_tree().process_frame
	if wof != null:
		await _kill_boss_direct(wof)
	assert_bool(world.IsBossDefeated("WallOfFlesh")).is_true()
	assert_bool(world.IsHardmode).override_failure_message(
		"Defeating Wall of Flesh must unlock Hardmode").is_true()
	for _i in range(3):
		await get_tree().process_frame
	assert_bool(wp.HardmodeApplied).override_failure_message(
		"WorldProgress should apply Hardmode conversion").is_true()
	assert_bool(wp.PlanHardmodeActive).is_true()
	var converted := 0
	for _i in range(150):
		await get_tree().process_frame
		converted = int(wp.HardmodeConvertedCells)
		if converted > 0:
			break
	assert_int(converted).override_failure_message(
		"Hardmode V-strip should convert loaded blocks near spawn").is_greater(0)
	await _clear_bosses()

	# 2. The Twins (MechanicalEye): both spawn, phase 2 below 40%, first twin death keeps sibling,
	#    final twin death persists TheTwins and drops Hallowed Bars.
	await _use_summon(player, "MechanicalEye")
	assert_int(int(player.CountInventoryItem("MechanicalEye"))).is_equal(0)
	var ret := _find_boss("Retinazer")
	var spaz := _find_boss("Spazmatism")
	assert_bool(ret != null and spaz != null).override_failure_message(
		"MechanicalEye should summon both Retinazer and Spazmatism").is_true()
	if ret != null and spaz != null:
		assert_int(ret.Health.MaxHealth).is_equal(20000)
		assert_int(spaz.Health.MaxHealth).is_equal(23000)
		ret.Health.CurrentHealth = int(ret.Health.MaxHealth * 0.3)
		spaz.Health.CurrentHealth = int(spaz.Health.MaxHealth * 0.3)
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_int(ret.CurrentPhaseIndex).override_failure_message(
			"Retinazer did not enter phase 2 below 40%").is_equal(1)
		assert_int(spaz.CurrentPhaseIndex).override_failure_message(
			"Spazmatism did not enter phase 2 below 40%").is_equal(1)
		await _kill_boss_direct(ret)
		assert_bool(is_instance_valid(spaz) and not spaz.IsDead).override_failure_message(
			"First twin death removed its sibling early").is_true()
		await _kill_boss_direct(spaz)
	assert_bool(world.IsBossDefeated("TheTwins")).override_failure_message(
		"Defeating both Twins should persist TheTwins").is_true()
	assert_int(_dropped_stacks("HallowedBar")).override_failure_message(
		"Twins should drop Hallowed Bars").is_greater(0)
	await _clear_bosses()

	# 3. The Destroyer (MechanicalWorm): 80 body + tail segments, phase 2 below 50%, Hallowed Bars.
	await _use_summon(player, "MechanicalWorm")
	var destroyer := _find_boss("TheDestroyer")
	assert_object(destroyer).override_failure_message("MechanicalWorm did not summon TheDestroyer").is_not_null()
	if destroyer != null:
		assert_int(destroyer.Health.MaxHealth).is_equal(80000)
		assert_int(destroyer.DestroyerVisualCount).is_equal(81)
		assert_int(destroyer.DestroyerHitboxCount).is_equal(81)
		destroyer.Health.CurrentHealth = int(destroyer.Health.MaxHealth * 0.45)
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_int(destroyer.CurrentPhaseIndex).override_failure_message(
			"The Destroyer did not enter phase 2 below 50%").is_equal(1)
		await _kill_boss_direct(destroyer)
	assert_bool(world.IsBossDefeated("TheDestroyer")).override_failure_message(
		"Defeating The Destroyer should persist progression").is_true()
	assert_int(_dropped_stacks("HallowedBar")).override_failure_message(
		"The Destroyer should drop Hallowed Bars").is_greater(0)
	await _clear_bosses()

	# 4. Skeletron Prime (MechanicalSkull): four independent arms, phase 2 below 50%, Hallowed Bars.
	await _use_summon(player, "MechanicalSkull")
	var prime := _find_boss("SkeletronPrime")
	assert_object(prime).override_failure_message("MechanicalSkull did not summon SkeletronPrime").is_not_null()
	if prime != null:
		assert_int(prime.Health.MaxHealth).is_equal(28000)
		for arm_kind in ["PrimeCannon", "PrimeSaw", "PrimeVice", "PrimeLaser"]:
			assert_int(_parts_of(arm_kind).size()).override_failure_message(
				"Skeletron Prime missing arm " + arm_kind).is_equal(1)
		prime.Health.CurrentHealth = int(prime.Health.MaxHealth * 0.45)
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_int(prime.CurrentPhaseIndex).override_failure_message(
			"Skeletron Prime did not enter phase 2 below 50%").is_equal(1)
		await _kill_boss_direct(prime)
		await get_tree().process_frame
		assert_int(_parts_of("PrimeCannon").size() + _parts_of("PrimeSaw").size() +
			_parts_of("PrimeVice").size() + _parts_of("PrimeLaser").size()).override_failure_message(
			"Skeletron Prime arms remained after defeat").is_equal(0)
	assert_bool(world.IsBossDefeated("SkeletronPrime")).override_failure_message(
		"Defeating Skeletron Prime should persist progression").is_true()
	assert_int(_dropped_stacks("HallowedBar")).override_failure_message(
		"Skeletron Prime should drop Hallowed Bars").is_greater(0)
	await _clear_bosses()

	# 5. Plantera bulbs unlock immediately once all three mechanical bosses are down
	#    (vanilla hardMode && downedMechBoss1/2/3), without requiring a world reload;
	#    breaking a bulb summons Plantera, phase 2 below 50%, and drops the Temple Key.
	var bulbs: Array = []
	for _i in range(30):
		await get_tree().process_frame
		bulbs = get_tree().get_nodes_in_group("plantera_bulb")
		if bulbs.size() == 3:
			break
	assert_int(bulbs.size()).override_failure_message(
		"Expected 3 world Plantera bulbs immediately after all mechanical bosses, got %d" % bulbs.size()).is_equal(3)
	world.RefreshPlanteraBulbs()
	await get_tree().process_frame
	bulbs = get_tree().get_nodes_in_group("plantera_bulb")
	assert_int(bulbs.size()).override_failure_message(
		"RefreshPlanteraBulbs must be idempotent, got %d" % bulbs.size()).is_equal(3)
	if bulbs.size() >= 1:
		var bulb = bulbs[0]
		var bulb_id := str(bulb.BulbId)
		bulb.TakeDamage(9999, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_bool(world.IsPlanteraBulbBroken(bulb_id)).override_failure_message(
			"Broken Plantera bulb id should be persisted").is_true()
		world.RefreshPlanteraBulbs()
		await get_tree().process_frame
		assert_int(get_tree().get_nodes_in_group("plantera_bulb").size()).is_equal(2)
	var plantera := _find_boss("Plantera")
	assert_object(plantera).override_failure_message(
		"Breaking a Plantera bulb did not summon Plantera").is_not_null()
	if plantera != null:
		assert_int(plantera.Health.MaxHealth).is_equal(30000)
		plantera.Health.CurrentHealth = int(plantera.Health.MaxHealth * 0.45)
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_int(plantera.CurrentPhaseIndex).override_failure_message(
			"Plantera did not enter phase 2 below 50%").is_equal(1)
		await get_tree().process_frame
		assert_int(_parts_of("PlanteraTentacle").size()).is_equal(8)
		await _kill_boss_direct(plantera)
		await get_tree().process_frame
		assert_int(_parts_of("PlanteraHook").size() + _parts_of("PlanteraTentacle").size()).is_equal(0)
	assert_bool(world.IsBossDefeated("Plantera")).is_true()
	assert_int(_dropped_stacks("TempleKey")).override_failure_message(
		"Plantera should always drop TempleKey").is_equal(1)
	await _clear_bosses()

	# 6. Golem: LihzahrdPowerCell summon, attached head immunity, phase 2 below 50%, Beetle Husks,
	#    then the vanilla Cultist Ritual at the Dungeon entrance (cultists -> Lunatic Cultist).
	#    The ritual also requires the Dungeon curse lifted (Skeletron defeated).
	world.MarkBossDefeated("Skeletron")
	# Lihzahrd Power Cell only works at a Lihzahrd Altar in Hardmode after Plantera.
	var altar_cell := Vector3i(world.Terrain.to_local(player.global_position).floor())
	player.AddLihzahrdAltarStationForTest(altar_cell)
	await _use_summon(player, "LihzahrdPowerCell")
	var golem := _find_boss("Golem")
	assert_object(golem).override_failure_message("LihzahrdPowerCell did not summon Golem").is_not_null()
	if golem != null:
		assert_int(golem.Health.MaxHealth).is_equal(15000)
		assert_bool(golem.DamageImmune).override_failure_message(
			"Golem body should be immune while attached head lives").is_true()
		var heads := _parts_of("GolemHead")
		var fists := _parts_of("GolemFistLeft").size() + _parts_of("GolemFistRight").size()
		assert_int(heads.size()).is_equal(1)
		assert_int(fists).is_equal(2)
		if heads.size() == 1:
			heads[0].TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
			await get_tree().process_frame
			await get_tree().physics_frame
		assert_bool(golem.DamageImmune).override_failure_message(
			"Golem body should be vulnerable after attached head dies").is_false()
		assert_int(_parts_of("GolemHeadFree").size()).is_equal(1)
		golem.Health.CurrentHealth = int(golem.Health.MaxHealth * 0.45)
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_int(golem.CurrentPhaseIndex).override_failure_message(
			"Golem did not enter phase 2 below 50%").is_equal(1)
		await _kill_boss_direct(golem)
		await get_tree().process_frame
		assert_int(_parts_of("GolemHeadFree").size() + _parts_of("GolemFistLeft").size() +
			_parts_of("GolemFistRight").size()).is_equal(0)
	assert_bool(world.IsBossDefeated("Golem")).is_true()
	assert_int(_dropped_total("BeetleHusk")).override_failure_message(
		"Golem should drop 4-8 Beetle Husks").is_greater_equal(4)
	await _clear_bosses()
	# Defeating Golem must not directly spawn the Lunatic Cultist; the ritual at the
	# Dungeon entrance spawns first, and the boss appears when all four cultists die.
	await get_tree().create_timer(1.1).timeout
	await get_tree().process_frame
	assert_object(_find_boss("LunaticCultist")).override_failure_message(
		"Golem defeat must not bypass the Cultist Ritual").is_null()
	if not world.CultistRitualSpawned:
		assert_bool(world.TrySpawnCultistRitualForTest()).override_failure_message(
			"Cultist Ritual should be spawnable after Golem + Skeletron + Hardmode").is_true()
	assert_int(int(world.CultistRitualCultistsAlive)).override_failure_message(
		"Cultist Ritual should spawn 4 cultists").is_equal(4)
	assert_int(world.KillCultistRitualCultistsForTest()).override_failure_message(
		"Should kill 4 ritual cultists").is_equal(4)
	await get_tree().process_frame
	await get_tree().process_frame
	var cultist: Node = _find_boss("LunaticCultist")
	assert_object(cultist).override_failure_message(
		"Killing the ritual cultists did not spawn the Lunatic Cultist").is_not_null()

	# 7. Lunatic Cultist: phase 2 below 50%, defeat persists progression, drops Lunar Crafting Station
	#    and spawns all four Celestial Pillars with full 100-point shields.
	if cultist != null:
		assert_int(cultist.Health.MaxHealth).is_equal(32000)
		cultist.Health.CurrentHealth = int(cultist.Health.MaxHealth * 0.45)
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_int(cultist.CurrentPhaseIndex).override_failure_message(
			"Lunatic Cultist did not enter phase 2 below 50%").is_equal(1)
		await _kill_boss_direct(cultist)
		await get_tree().process_frame
		await get_tree().physics_frame
		await get_tree().process_frame
	assert_bool(world.IsBossDefeated("LunaticCultist")).is_true()
	assert_int(_dropped_stacks("LunarCraftingStation")).override_failure_message(
		"Lunatic Cultist should always drop LunarCraftingStation").is_equal(1)

	var pillar_fragments := {
		"SolarPillar": "FragmentSolar",
		"VortexPillar": "FragmentVortex",
		"NebulaPillar": "FragmentNebula",
		"StardustPillar": "FragmentStardust",
	}
	for pillar_type in pillar_fragments.keys():
		var pillar := _find_boss(str(pillar_type))
		assert_object(pillar).override_failure_message(
			"Lunatic Cultist defeat did not spawn " + str(pillar_type)).is_not_null()
		if pillar == null:
			continue
		var fragment_id := str(pillar_fragments[pillar_type])
		var stacks_before := _dropped_stacks(fragment_id)
		var total_before := _dropped_total(fragment_id)
		assert_int(pillar.Health.MaxHealth).is_equal(20000)
		assert_bool(pillar.ShieldActive and pillar.DamageImmune).override_failure_message(
			str(pillar_type) + " should start shielded and immune").is_true()
		assert_bool(pillar.DepletePillarShield(100)).override_failure_message(
			str(pillar_type) + " shield did not deplete").is_true()
		await get_tree().process_frame
		assert_bool(not pillar.DamageImmune and not pillar.ShieldActive).is_true()
		await _kill_boss_direct(pillar)
		assert_bool(world.IsBossDefeated(str(pillar_type))).override_failure_message(
			str(pillar_type) + " defeat was not persisted").is_true()
		var gained_stacks := _dropped_stacks(fragment_id) - stacks_before
		var gained_total := _dropped_total(fragment_id) - total_before
		assert_int(gained_stacks).override_failure_message(
			"%s should drop 12-20 fragment stacks, got %d" % [pillar_type, gained_stacks]).is_greater_equal(12)
		assert_int(gained_total).override_failure_message(
			"%s fragment total should be positive" % pillar_type).is_greater_equal(12)
	assert_bool(world.SpawnManager.HasPendingBossSpawn).override_failure_message(
		"Defeating all four Pillars should start the Moon Lord countdown").is_true()
	assert_str(str(world.SpawnManager.PendingBossType)).is_equal("MoonLord")
	world.SpawnManager.ClearPendingBossSpawn()
	await _clear_bosses()

	# 8. Moon Lord via Celestial Sigil: vanilla WorldGen.StartImpendingDoom(720) schedules a
	#    12s countdown, then Moon Lord spawns; Head/Hands gate Core phase 2, lethal Core hit
	#    starts the 10s death sequence, then Portal Gun + two distinct endgame weapons drop.
	player.GiveItem("CelestialSigil", 1)
	assert_bool(player.SelectItemById("CelestialSigil")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("CelestialSigil"))).is_equal(0)
	assert_bool(world.SpawnManager.HasPendingBossSpawn).override_failure_message(
		"Celestial Sigil should start the 12s Moon Lord countdown").is_true()
	assert_str(str(world.SpawnManager.PendingBossType)).is_equal("MoonLord")
	assert_bool(float(world.SpawnManager.PendingBossDelay) > 11.0 and
		float(world.SpawnManager.PendingBossDelay) <= 12.0).override_failure_message(
		"Celestial Sigil countdown should match vanilla 720 ticks (12s)").is_true()
	assert_object(_find_boss("MoonLord")).override_failure_message(
		"Celestial Sigil must not spawn Moon Lord immediately").is_null()
	world.SpawnManager.AdvancePendingBossSpawnForTest(11.9)
	assert_object(_find_boss("MoonLord")).override_failure_message(
		"Moon Lord must wait until the 12s countdown completes").is_null()
	world.SpawnManager.AdvancePendingBossSpawnForTest(0.2)
	await get_tree().process_frame
	var moonlord := _find_boss("MoonLord")
	assert_object(moonlord).override_failure_message(
		"CelestialSigil did not summon Moon Lord after the countdown").is_not_null()
	if moonlord != null:
		assert_int(_parts_of("MoonLordHead").size()).is_equal(1)
		assert_int(_parts_of("MoonLordHandLeft").size()).is_equal(1)
		assert_int(_parts_of("MoonLordHandRight").size()).is_equal(1)
		moonlord.TakeDamage(5000000, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
		await get_tree().physics_frame
		assert_int(moonlord.CurrentPhaseIndex).override_failure_message(
			"Moon Lord core should stay protected while Head and Hands live").is_equal(0)
		for kind in ["MoonLordHead", "MoonLordHandLeft", "MoonLordHandRight"]:
			for part in _parts_of(kind):
				part.TakeDamage(5000000, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
		await get_tree().physics_frame
		assert_int(moonlord.CurrentPhaseIndex).override_failure_message(
			"Moon Lord should expose its core after Head and both Hands are downed").is_equal(1)
		assert_bool(moonlord.DamageImmune).is_false()
		moonlord.TakeDamage(5000000, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
		assert_bool(moonlord.MoonLordDeathStarted).override_failure_message(
			"Lethal Core hit should start the Moon Lord death sequence").is_true()
		await get_tree().create_timer(10.2).timeout
		for _i in range(3):
			await get_tree().process_frame
		assert_bool(not is_instance_valid(moonlord)).override_failure_message(
			"Moon Lord was not removed after its 10s death sequence").is_true()
	assert_bool(world.IsBossDefeated("MoonLord")).override_failure_message(
		"Defeating Moon Lord should persist world progression").is_true()
	var ml_weapons: Array = []
	for weapon_id in ["Meowmere", "Terrarian", "StarWrath", "SDMG", "Celeb2", "LastPrism",
			"LunarFlareBook", "RainbowCrystalStaff", "MoonlordTurretStaff", "MoonLordWhip"]:
		if _dropped_stacks(str(weapon_id)) > 0:
			ml_weapons.append(str(weapon_id))
	assert_int(ml_weapons.size()).override_failure_message(
		"Moon Lord should drop exactly 2 distinct endgame weapons, got %s" % str(ml_weapons)).is_equal(2)
	if ml_weapons.size() == 2:
		assert_str(str(ml_weapons[0])).is_not_equal(str(ml_weapons[1]))
	assert_int(_dropped_stacks("PortalGun")).override_failure_message(
		"Moon Lord Portal Gun drop missing").is_equal(1)
	await _clear_bosses()
	await Helper.dispose_world(self, world)


func test_legacy_world_state_save_loads_backward_compatibly() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var state_dir := state_path.get_base_dir()
	if not DirAccess.dir_exists_absolute(state_dir):
		DirAccess.make_dir_recursive_absolute(state_dir)
	var legacy_bosses := ["WallOfFlesh", "TheTwins", "TheDestroyer", "SkeletronPrime",
		"Plantera", "Golem", "LunaticCultist", "SolarPillar", "VortexPillar",
		"NebulaPillar", "StardustPillar", "MoonLord"]
	# Legacy save: only the original core fields exist; all newer banner/bestiary/event/
	# NPC/fluid/portal fields are absent and must default safely on load.
	var legacy := {
		"IsHardmode": true,
		"DefeatedBosses": legacy_bosses,
		"AltarSmashCount": 1,
		"DownedInvasionT1": false,
	}
	var file := FileAccess.open(state_path, FileAccess.WRITE)
	assert_object(file).is_not_null()
	if file != null:
		file.store_string(JSON.stringify(legacy))
		file.close()
	var holder: Array = await _spawn_world(180.0, false)
	var world: Node = holder[0]
	assert_bool(world.IsHardmode).override_failure_message(
		"Legacy world_state.json IsHardmode should load as true").is_true()
	for boss_id in legacy_bosses:
		assert_bool(world.IsBossDefeated(str(boss_id))).override_failure_message(
			"Legacy save missing defeated boss " + str(boss_id)).is_true()
	assert_int(int(world.AltarSmashCount)).override_failure_message(
		"Legacy AltarSmashCount should load").is_equal(1)
	# World remains usable after loading old data: saving writes a newer state file cleanly.
	world.SaveAllState()
	await get_tree().process_frame
	assert_bool(FileAccess.file_exists(state_path)).is_true()
	var parsed = JSON.parse_string(FileAccess.get_file_as_string(state_path))
	assert_object(parsed).is_not_null()
	if parsed is Dictionary:
		assert_bool(bool(parsed.get("IsHardmode", false))).is_true()
		var defeated = parsed.get("DefeatedBosses", [])
		assert_bool(defeated.has("MoonLord")).is_true()
	await Helper.dispose_world(self, world)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
