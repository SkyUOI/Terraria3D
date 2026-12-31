class_name TestMoonEventParity
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-19 Pumpkin Moon / Frost Moon parity closeout:
# - Scarecrow 305-314 / Zombie Elf 338-340 authentic variant stats, frames, scale and
#   sprites; Nutcracker 348 -> 349 transform at <=55% life; authentic hit/death audio,
#   attack audio and dust burst telemetry.
# - Auxiliary AI adaptations: Present Mimic AI_025 jumps, Hellhound/Horseman charges,
#   Poltergeist AI_022 spectral float, Elf Copter AI_062 arrow hover, Flocko AI_063 spin.
# - Moon boss audio/dust cues, lights and attack counters for all five bosses.
# - Placeable boss trophies (Tiles_240) and Master relics (Tiles_617 + Extra_198),
#   six moon pets (Projectile 896/897/898/324/353/313), four mounts (Extra_113/167/168,
#   Rudolph_1), event mutual exclusion and luck-based drop gating.

func _spawn_world() -> Array:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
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
	world.DayCycleNode.SetMinutes(1200.0)
	return [world, player]

func _clear_groups(groups: Array) -> void:
	for group in groups:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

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
						if world.GetVoxelModel(air_cell) == 0:
							return air_cell
	return base + Vector3i(3, 4, -3)

func _find_placed_trophy(item_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("placed_moon_boss_trophy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			return node
	return null

func _has_non_spooky_drop(text: String) -> bool:
	for part in text.split(","):
		var id := str(part)
		if not id.is_empty() and id != "SpookyWood":
			return true
	return false

func test_variant_stats_nutcracker_transform_and_audio_dust() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	events.StartPumpkinMoon()
	events.set_process(false)
	var base: Vector3 = player.global_position

	for tex in ["NPC_306", "NPC_307", "NPC_308", "NPC_309", "NPC_310", "NPC_311",
			"NPC_312", "NPC_313", "NPC_314", "NPC_339", "NPC_340", "NPC_349",
			"Extra_113", "Extra_114", "Extra_167", "Extra_168", "Extra_198",
			"Rudolph_0", "Rudolph_1", "Rudolph_2", "Projectile_313", "Projectile_324", "Projectile_353",
			"Projectile_896", "Projectile_897", "Projectile_898", "Tiles_240", "Tiles_617"]:
		assert_object(load("res://resources/images/%s.png" % tex)).override_failure_message(
			"Missing imported moon parity image " + tex).is_not_null()
	for snd in ["NPC_Hit_4", "NPC_Hit_7", "NPC_Hit_12", "NPC_Killed_5", "NPC_Killed_6",
			"NPC_Killed_14", "NPC_Killed_18"]:
		assert_object(load("res://resources/sounds/%s.wav" % snd)).override_failure_message(
			"Missing imported moon parity sound " + snd).is_not_null()

	# Vanilla NPC.SetDefaults variant stat lines and Main.npcFrameCount sheets.
	var variant_rows := [
		[306, "NPC_306", 6, 400, 14, 52, 1.05],
		[309, "NPC_309", 6, 450, 26, 52, 1.10],
		[310, "NPC_310", 15, 500, 18, 60, 1.00],
		[314, "NPC_314", 15, 450, 26, 52, 1.10],
		[339, "NPC_339", 15, 700, 24, 52, 1.05],
		[340, "NPC_340", 15, 500, 14, 78, 0.90],
	]
	for row in variant_rows:
		var enemy = events.SpawnMoonEventEnemyForTest(int(row[0]), base + Vector3(2.0, 0.1, 0.0))
		assert_object(enemy).override_failure_message("Failed to spawn variant %d" % int(row[0])).is_not_null()
		if enemy == null:
			continue
		enemy.set_physics_process(false)
		assert_int(int(enemy.NpcId)).is_equal(int(row[0]))
		assert_int(int(enemy.Health.MaxHealth)).override_failure_message(
			"Variant %d HP" % int(row[0])).is_equal(int(row[3]))
		assert_int(int(enemy.Health.Defense)).is_equal(int(row[4]))
		assert_int(int(enemy.ContactDamage)).is_equal(int(row[5]))
		assert_bool(absf(float(enemy.scale.x) - float(row[6])) < 0.001).is_true()
		var sprite = enemy.get_node("Hd2dSprite")
		assert_str(str(sprite.SpriteName)).is_equal(str(row[1]))
		assert_int(int(sprite.TotalFrames)).is_equal(int(row[2]))
		enemy.queue_free()
		await get_tree().process_frame

	# Hurt/death audio + dust on a normal moon enemy.
	var scarecrow = events.SpawnMoonEventEnemyForTest(305, base + Vector3(2.0, 0.1, 0.0))
	assert_object(scarecrow).is_not_null()
	if scarecrow != null:
		scarecrow.set_physics_process(false)
		var dust_before := int(scarecrow.DustBurstsSpawned)
		scarecrow.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		assert_int(int(scarecrow.HurtSoundCount)).is_equal(1)
		assert_bool(int(scarecrow.DustBurstsSpawned) > dust_before).is_true()
		scarecrow.Health.Kill()
		assert_int(int(scarecrow.DeathSoundCount)).is_equal(1)
		await get_tree().process_frame
	await _clear_groups(["moon_event_enemy", "moon_enemy_dust", "dropped_item"])

	# Nutcracker 348 transforms into spinning NPC 349 at <=55% life, swaps sprite and stats.
	var nut = events.SpawnMoonEventEnemyForTest(348, base + Vector3(2.0, 0.1, 0.0))
	assert_object(nut).is_not_null()
	if nut == null:
		await Helper.dispose_world(self, world)
		return
	nut.Health.CurrentHealth = int(nut.Health.MaxHealth * 0.54)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(nut.IsSpinningPhase)).override_failure_message(
		"Nutcracker should transform at <=55% life").is_true()
	assert_bool(bool(nut.IsNutcrackerTransformed)).is_true()
	assert_int(int(nut.NpcId)).is_equal(349)
	assert_str(str(nut.TypeId)).is_equal("MoonEnemy_349")
	assert_int(int(nut.Health.Defense)).is_equal(42)
	assert_int(int(nut.ContactDamage)).is_equal(100)
	assert_int(int(nut.AttackCount)).is_greater_equal(1)
	assert_int(int(nut.AttackSoundCount)).override_failure_message(
		"Nutcracker transform has no vanilla sound cue").is_equal(0)
	assert_bool(int(nut.DustBurstsSpawned) >= 1).is_true()
	var nut_sprite = nut.get_node("Hd2dSprite")
	assert_str(str(nut_sprite.SpriteName)).is_equal("NPC_349")
	assert_int(int(nut_sprite.TotalFrames)).is_equal(8)
	nut.set_physics_process(false)
	var nut_dust := int(nut.DustBurstsSpawned)
	nut.TakeDamage(1, Vector3.ZERO, 0.0, 0)
	assert_int(int(nut.HurtSoundCount)).is_greater_equal(1)
	assert_bool(int(nut.DustBurstsSpawned) > nut_dust).is_true()
	var kills_before := int(events.MoonEventWaveKills)
	nut.Health.Kill()
	assert_int(int(nut.DeathSoundCount)).override_failure_message(
		"Nutcracker spinning death should play death sound").is_equal(1)
	await get_tree().process_frame
	assert_int(int(events.MoonEventWaveKills)).override_failure_message(
		"NPC 349 spinning Nutcracker death should award 4 vanilla points").is_equal(kills_before + 4)
	await Helper.dispose_world(self, world)

func test_auxiliary_ai_behaviors_and_projectiles() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	events.StartPumpkinMoon()
	player.set_physics_process(false)
	events.set_process(false)
	var base: Vector3 = player.global_position

	# Present Mimic AI_025: dormant -> alternating jumps on ground contact.
	var mimic = events.SpawnMoonEventEnemyForTest(341, base + Vector3(1.8, 0.2, 0.0))
	assert_object(mimic).is_not_null()
	if mimic != null:
		for _i in range(150):
			await get_tree().physics_frame
			if int(mimic.JumpCount) >= 1:
				break
		assert_int(int(mimic.JumpCount)).override_failure_message(
			"Present Mimic did not jump").is_greater_equal(1)
		assert_str(str(mimic.LastAttackName)).is_equal("PresentMimicJump")
		assert_int(int(mimic.AttackSoundCount)).override_failure_message(
			"Present Mimic jump has no vanilla sound cue").is_equal(0)
		assert_bool(int(mimic.DustBurstsSpawned) >= 1).is_true()
		mimic.queue_free()
		await get_tree().process_frame

	# Hellhound AI_026 ground leap charge.
	var hound = events.SpawnMoonEventEnemyForTest(329, base + Vector3(2.2, 0.2, 0.0))
	assert_object(hound).is_not_null()
	if hound != null:
		for _i in range(150):
			await get_tree().physics_frame
			if int(hound.AttackCount) >= 1:
				break
		assert_str(str(hound.LastAttackName)).override_failure_message(
			"Hellhound should leap-charge its target").is_equal("HellhoundLeap")
		assert_int(int(hound.AttackSoundCount)).override_failure_message(
			"Hellhound leap has no vanilla sound cue").is_equal(0)
		assert_int(int(hound.DustBurstsSpawned)).is_greater_equal(1)
		hound.queue_free()
		await get_tree().process_frame

	# Poltergeist AI_022 spectral hover with periodic phase/sound/dust cue.
	var ghost = events.SpawnMoonEventEnemyForTest(330, base + Vector3(2.8, 2.0, -1.0))
	assert_object(ghost).is_not_null()
	if ghost != null:
		for _i in range(180):
			await get_tree().physics_frame
			if int(ghost.AttackCount) >= 1:
				break
		assert_str(str(ghost.LastAttackName)).override_failure_message(
			"Poltergeist should perform SpectralShift").is_equal("SpectralShift")
		assert_int(int(ghost.AttackSoundCount)).override_failure_message(
			"Poltergeist spectral shift has no vanilla sound cue").is_equal(0)
		assert_bool(int(ghost.DustBurstsSpawned) >= 1).is_true()
		ghost.queue_free()
		await get_tree().process_frame

	# Elf Copter AI_062 hover-shot fires Projectile_180 with bow sound/dust.
	var copter = events.SpawnMoonEventEnemyForTest(347, base + Vector3(4.5, 3.0, -3.0))
	assert_object(copter).is_not_null()
	if copter != null:
		for _i in range(200):
			await get_tree().physics_frame
			if int(copter.AttackCount) >= 1:
				break
		assert_str(str(copter.LastAttackName)).override_failure_message(
			"Elf Copter should shoot its bow").is_equal("Arrow")
		assert_int(int(copter.AttackSoundCount)).is_greater_equal(1)
		assert_bool(int(copter.DustBurstsSpawned) >= 1).is_true()
		var arrow_found := false
		for proj in get_tree().get_nodes_in_group("moon_projectile"):
			if is_instance_valid(proj) and str(proj.SpriteName) == "Projectile_180":
				arrow_found = true
		assert_bool(arrow_found).override_failure_message(
			"Elf Copter should spawn Projectile_180").is_true()
		copter.queue_free()
		await _clear_groups(["moon_projectile"])

	# Flocko AI_063 swoop spin at close range.
	var flocko = events.SpawnMoonEventEnemyForTest(352, base + Vector3(1.3, 1.2, 0.0))
	assert_object(flocko).is_not_null()
	if flocko != null:
		for _i in range(120):
			await get_tree().physics_frame
			if int(flocko.AttackCount) >= 1:
				break
		assert_str(str(flocko.LastAttackName)).override_failure_message(
			"Flocko should trigger its close-range spin").is_equal("FlockoSpin")
		assert_int(int(flocko.AIStateCode)).is_greater_equal(1)
		assert_int(int(flocko.AttackSoundCount)).override_failure_message(
			"Flocko spin has no vanilla sound cue").is_equal(0)
		flocko.queue_free()
		await get_tree().process_frame

	# Headless Horseman AI_026 ground chase and 480-tick Projectile 1001 pumpkin.
	var horseman = events.SpawnMoonEventEnemyForTest(315, base + Vector3(6.0, 2.4, -4.0))
	assert_object(horseman).is_not_null()
	if horseman != null:
		for _i in range(560):
			await get_tree().physics_frame
			if int(horseman.AttackCount) >= 1:
				break
		assert_str(str(horseman.LastAttackName)).override_failure_message(
			"Headless Horseman should fire its AI_026 Horseman Pumpkin").is_equal("HorsemanPumpkin")
		assert_int(int(horseman.AttackSoundCount)).override_failure_message(
			"Headless Horseman pumpkin has no vanilla sound cue").is_equal(0)
		assert_bool(int(horseman.DustBurstsSpawned) >= 1).is_true()
		assert_int(int(horseman.HorsemanPumpkinsSpawned)).is_equal(1)
		assert_int(int(horseman.LastHorsemanPumpkinDamage)).is_equal(40)
		var pumpkin_found := false
		for proj in get_tree().get_nodes_in_group("moon_projectile"):
			if is_instance_valid(proj) and str(proj.SpriteName) == "Projectile_1001":
				assert_bool(bool(proj.VanillaProjectile1001)).is_true()
				pumpkin_found = true
		assert_bool(pumpkin_found).override_failure_message(
			"Headless Horseman should spawn Projectile_1001 Horseman Pumpkin").is_true()
		horseman.queue_free()
		await get_tree().process_frame
		await _clear_groups(["moon_projectile"])

	await Helper.dispose_world(self, world)

func test_moon_boss_audio_dust_and_attack_modes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.set_physics_process(false)
	var events = world.WorldEvents
	events.set_process(false)
	var base: Vector3 = player.global_position + Vector3(0.0, 0.0, -8.0)

	var rows := [
		["MourningWood", "Volley", "MourningWoodFlameVolley"],
		["Pumpking", "Volley", "PumpkingVolley"],
		["Everscream", "Volley", "EverscreamSporeVolley"],
		["IceQueen", "Icicle", "IceQueenIcicles"],
		["SantaNK1", "MachineGun", "SantaMachineGun"],
	]
	for row in rows:
		var boss = world.SpawnManager.SpawnBossAt(str(row[0]), base)
		assert_object(boss).override_failure_message(str(row[0]) + " did not spawn").is_not_null()
		if boss == null:
			continue
		await get_tree().physics_frame
		assert_object(boss.get_node_or_null("MoonBossLight")).override_failure_message(
			str(row[0]) + " missing authentic light cue").is_not_null()
		boss.ForceMoonEventAttack(str(row[1]))
		assert_str(str(boss.LastMoonEventAttack)).override_failure_message(
			"Force attack name mismatch for " + str(row[0])).is_equal(str(row[2]))
		assert_int(int(boss.MoonEventAttackSoundCount)).override_failure_message(
			"Boss attack should stay silent for " + str(row[0])).is_equal(0)
		assert_bool(int(boss.MoonEventDustBurstsSpawned) >= 1).override_failure_message(
			"Boss attack dust for " + str(row[0])).is_true()
		for _i in range(4):
			await get_tree().physics_frame
		assert_int(int(boss.MoonEventHazardsSpawned)).override_failure_message(
			"Boss attack hazards for " + str(row[0])).is_greater_equal(1)
		boss.set_physics_process(false)
		var dust_before := int(boss.MoonEventDustBurstsSpawned)
		boss.TakeDamage(2, Vector3.ZERO, 0.0, 0)
		assert_int(int(boss.MoonEventHurtSoundCount)).override_failure_message(
			"Boss hurt audio for " + str(row[0])).is_greater_equal(1)
		assert_bool(int(boss.MoonEventDustBurstsSpawned) > dust_before).is_true()
		assert_bool(bool(boss.HasMoonEventAudio)).is_true()
		boss.Health.Kill()
		assert_int(int(boss.MoonEventDeathSoundCount)).override_failure_message(
			"Boss death audio for " + str(row[0])).is_greater_equal(1)
		await get_tree().process_frame
		await _clear_groups(["moon_projectile", "moon_boss_dust", "boss", "dropped_item"])

	# Forced alternate attack modes expose the correct vanilla attack names/modes.
	var ever_data = [["MourningWood", "Rain", 2, "MourningWoodFlamingRain"],
		["Pumpking", "Blades", 2, "PumpkingBlades"],
		["Everscream", "Rain", 2, "EverscreamOrnamentRain"],
		["IceQueen", "Spin", 2, "IceQueenSpin"],
		["SantaNK1", "Missiles", 0, "SantaMissiles"]]
	for row in ever_data:
		var boss2 = world.SpawnManager.SpawnBossAt(str(row[0]), base)
		if boss2 == null:
			continue
		await get_tree().physics_frame
		boss2.set_physics_process(false)
		boss2.ForceMoonEventAttack(str(row[1]))
		assert_int(int(boss2.MoonEventAttackMode)).is_equal(int(row[2]))
		assert_str(str(boss2.LastMoonEventAttack)).is_equal(str(row[3]))
		await get_tree().process_frame
		boss2.queue_free()
		await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_trophy_relic_placement_pets_and_mounts() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.set_physics_process(false)
	world.WorldEvents.set_process(false)
	player.ClearMainInventory()

	var trophy_ids := [
		"MourningWoodTrophy", "PumpkingTrophy", "IceQueenTrophy", "SantaNK1Trophy", "EverscreamTrophy",
	]
	var relic_ids := [
		"MourningWoodMasterTrophy", "PumpkingMasterTrophy", "IceQueenMasterTrophy",
		"EverscreamMasterTrophy", "SantankMasterTrophy",
	]
	var wall := _find_air_above_solid(world, player) + Vector3i.UP * 8
	var tool = world.Terrain.get_voxel_tool()
	for x in range(-1,2):
		for y in range(-1,2):
			var backing := wall + Vector3i(x,y,0)
			tool.set_voxel(backing,world.GetBlockModel("Stone"))
			tool.set_voxel(backing + Vector3i.BACK,0)
			world.Walls.PlaceWall(backing,Vector3i.BACK,"WoodWall")
	for item_id in trophy_ids + relic_ids:
		player.GiveItem(str(item_id), 1)
		assert_bool(player.SelectItemById(str(item_id))).override_failure_message(
			"Could not select " + str(item_id)).is_true()
		var cell := wall + Vector3i.BACK if item_id in trophy_ids else _find_air_above_solid(world, player)
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"Could not place " + str(item_id)).is_true()
		assert_int(player.CountInventoryItem(str(item_id))).is_equal(0)
		var placed := _find_placed_trophy(str(item_id))
		assert_object(placed).override_failure_message(
			"Missing placed node for " + str(item_id)).is_not_null()
		if placed != null:
			var is_relic: bool = str(item_id).ends_with("MasterTrophy")
			assert_bool(bool(placed.IsRelic)).is_equal(is_relic)
			assert_str(str(placed.TextureName)).is_equal("Extra_198" if is_relic else "Tiles_240")
			assert_str(str(placed.BaseTextureName)).is_equal("Tiles_617" if is_relic else "Tiles_240")
			if is_relic:
				assert_bool(bool(placed.HasRelicBody)).is_true()
				assert_str(str(placed.RelicSpriteName)).is_equal("Extra_198")
				assert_int(int(placed.RelicFrameCount)).is_equal(28)
				assert_object(placed.get_node_or_null("MasterTrophyRelicGlow")).is_not_null()
			else:
				assert_int(int(placed.TrophyFrameRow)).is_equal(1)
				assert_bool(placed.get_child(0).mesh is ArrayMesh).is_true()
			placed.queue_free()
		await get_tree().process_frame

	# Duplicate cell placement is rejected and the second item is not consumed.
	player.GiveItem("MourningWoodTrophy", 1)
	player.SelectItemById("MourningWoodTrophy")
	var dup_cell := wall + Vector3i.BACK
	assert_bool(player.PlaceSelectedBlockAt(dup_cell)).is_true()
	player.GiveItem("PumpkingTrophy", 1)
	player.SelectItemById("PumpkingTrophy")
	assert_bool(player.PlaceSelectedBlockAt(dup_cell)).override_failure_message(
		"Occupied trophy cell must reject placement").is_false()
	assert_int(player.CountInventoryItem("PumpkingTrophy")).is_equal(1)
	await _clear_groups(["placed_moon_boss_trophy"])

	# Six moon pets: Projectile 896/897/898/324/353/313 sheets, toggle visibility by ownership.
	var pet_rows := [
		["PumpkingPetItem", "PumpkingPetVisible", "PumpkingPetSpriteName", "PumpkingPetFrameCount", "Projectile_896", 16],
		["EverscreamPetItem", "EverscreamPetVisible", "EverscreamPetSpriteName", "EverscreamPetFrameCount", "Projectile_897", 11],
		["IceQueenPetItem", "IceQueenPetVisible", "IceQueenPetSpriteName", "IceQueenPetFrameCount", "Projectile_898", 16],
		["CursedSapling", "CursedSaplingPetVisible", "CursedSaplingPetSpriteName", "CursedSaplingPetFrameCount", "Projectile_324", 10],
		["BabyGrinchMischiefWhistle", "BabyGrinchPetVisible", "BabyGrinchPetSpriteName", "BabyGrinchPetFrameCount", "Projectile_353", 14],
		["SpiderEgg", "SpiderPetVisible", "SpiderPetSpriteName", "SpiderPetFrameCount", "Projectile_313", 12],
	]
	player.ClearMainInventory()
	for row in pet_rows:
		player.GiveItem(str(row[0]), 1)
		await get_tree().physics_frame
		await get_tree().physics_frame
		var spec = player.SpecialEquip
		assert_bool(bool(spec.get(str(row[1])))).override_failure_message(
			"Pet did not become visible for " + str(row[0])).is_true()
		assert_str(str(spec.get(str(row[2])))).is_equal(str(row[4]))
		assert_int(int(spec.get(str(row[3])))).is_equal(int(row[5]))
		player.ClearMainInventory()
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_bool(bool(spec.get(str(row[1])))).override_failure_message(
			"Pet stayed visible after losing " + str(row[0])).is_false()

	# Four moon mounts: authentic sprites/frame counts, hover flight budgets and toggle.
	var mount_rows := [
		["WitchBroom", "WitchBroom", "WitchBroomMountVisible", "WitchBroomMountSpriteName", "WitchBroomMountFrameCount", "Extra_113", 6, true],
		["ReindeerBells", "Reindeer", "ReindeerMountVisible", "ReindeerMountSpriteName", "ReindeerMountFrameCount", "Rudolph_0", 12, true],
		["SpookyWoodMountItem", "SpookyWood", "SpookyWoodMountVisible", "SpookyWoodMountSpriteName", "SpookyWoodMountFrameCount", "Extra_167", 8, false],
		["SantankMountItem", "Santank", "SantankMountVisible", "SantankMountSpriteName", "SantankMountFrameCount", "Extra_168", 27, false],
	]
	for row in mount_rows:
		player.ClearMainInventory()
		player.GiveItem(str(row[0]), 1)
		assert_bool(player.SelectItemById(str(row[0]))).is_true()
		assert_bool(player.ToggleMount()).override_failure_message(
			"Could not mount " + str(row[0])).is_true()
		var spec = player.SpecialEquip
		assert_bool(bool(spec.IsMounted)).is_true()
		assert_str(str(spec.ActiveMountKind)).is_equal(str(row[1]))
		assert_bool(bool(spec.get(str(row[2])))).override_failure_message(
			"Mount sprite hidden for " + str(row[0])).is_true()
		assert_str(str(spec.get(str(row[3])))).is_equal(str(row[5]))
		assert_int(int(spec.get(str(row[4])))).is_equal(int(row[6]))
		assert_bool(bool(spec.IsFlyingMount)).is_equal(bool(row[7]))
		if str(row[1]) == "WitchBroom":
			assert_bool(bool(spec.WitchBroomTrinketVisible)).is_true()
			assert_str(str(spec.WitchBroomTrinketSpriteName)).is_equal("Extra_114")
			assert_bool(bool(spec.UpdatePirateShipFlight(1.0 / 60.0, false, true))).is_true()
		elif str(row[1]) == "Reindeer":
			assert_str(str(spec.ReindeerMountFrontSpriteName)).is_equal("Rudolph_1")
			assert_str(str(spec.ReindeerMountExtraSpriteName)).is_equal("Rudolph_2")
			assert_bool(absf(float(spec.PirateShipFlightTicks) - 160.0) < 0.01).is_true()
		assert_bool(player.ToggleMount()).is_false()
		assert_bool(bool(spec.IsMounted)).is_false()
		assert_bool(bool(spec.get(str(row[2])))).is_false()
	await Helper.dispose_world(self, world)

func test_moon_event_exclusions_luck_and_gating() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.set_physics_process(false)
	var events = world.WorldEvents
	events.set_process(false)

	# Pumpkin/Frost Moon are mutually exclusive and suppress Blood Moon.
	events.StartPumpkinMoon()
	assert_bool(bool(events.PumpkinMoonActive)).is_true()
	events.StartBloodMoon()
	assert_bool(bool(events.IsBloodMoon)).override_failure_message(
		"Blood Moon must not start during a moon event").is_false()
	events.StartFrostMoon()
	assert_bool(bool(events.FrostMoonActive)).is_true()
	assert_bool(bool(events.PumpkinMoonActive)).is_false()
	assert_str(str(events.ActiveMoonEvent)).is_equal("FrostMoon")

	# Old One's Army cannot start while a moon event is active, and moon events cannot
	# start while Old One's Army is active.
	events.StartInvasion("OldOnesArmy")
	assert_str(str(events.ActiveInvasion)).override_failure_message(
		"Old One's Army should be blocked during Frost Moon").is_equal("")
	events.ForceStopMoonEventForTest()
	assert_bool(bool(events.MoonEventActive)).is_false()
	events.StartInvasion("OldOnesArmy")
	assert_str(str(events.ActiveInvasion)).is_equal("OldOnesArmy")
	# Item-level use of the Naughty Present is blocked (and not consumed) during Old One's Army.
	player.ClearMainInventory()
	player.GiveItem("NaughtyPresent", 1)
	assert_bool(player.SelectItemById("NaughtyPresent")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("NaughtyPresent")).override_failure_message(
		"Moon summon item should not be consumed during Old One's Army").is_equal(1)
	assert_bool(bool(events.MoonEventActive)).override_failure_message(
		"Moon event should be blocked by Old One's Army item use").is_false()
	events.StartBloodMoon()
	assert_bool(bool(events.IsBloodMoon)).is_true()
	events.CancelInvasion()
	assert_str(str(events.ActiveInvasion)).is_equal("")
	events.EndBloodMoon()
	events.StartFrostMoon()
	assert_bool(bool(events.FrostMoonActive)).is_true()
	events.ForceStopMoonEventForTest()

	# Luck cap/floor and equipment based luck bonus.
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.LuckOverrideForTest = 0.0
	assert_bool(absf(float(player.Luck)) < 0.001).is_true()
	player.LuckOverrideForTest = 1.0
	assert_bool(absf(float(player.Luck) - 1.0) < 0.001).is_true()
	player.LuckOverrideForTest = -2.0
	assert_bool(absf(float(player.Luck) + 0.7) < 0.01).is_true()
	player.LuckOverrideForTest = NAN
	player.SpecialEquip.ClearAccessoriesForTest()
	player.GiveItem("LuckyCoin", 1)
	assert_bool(player.EquipAccessory("LuckyCoin")).is_true()
	player.RecalculateLuck()
	assert_bool(absf(float(player.EquipmentBasedLuckBonus) - 0.05) < 0.01).override_failure_message(
		"Lucky Coin should grant +0.05 equipment luck").is_true()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearMainInventory()

	# Vanilla moon-event gate rolls use luck; positive luck gives more gated drops than negative.
	assert_str(str(world.RollMoonBossDropsWithLuckForTest("MourningWood", "Classic", 16, true, 3, 0.0))).is_equal(
		str(world.RollMoonBossDropsForTest("MourningWood", "Classic", 16, true, 3)))
	var positive_hits := 0
	var negative_hits := 0
	for seed in range(300):
		var pos_text := str(world.RollMoonBossDropsWithLuckForTest("MourningWood", "Classic", 16, true, seed, 1.0))
		var neg_text := str(world.RollMoonBossDropsWithLuckForTest("MourningWood", "Classic", 16, true, seed, -0.7))
		if _has_non_spooky_drop(pos_text):
			positive_hits += 1
		if _has_non_spooky_drop(neg_text):
			negative_hits += 1
	assert_int(positive_hits).override_failure_message(
		"Positive luck should boost moon event wave-gate drops (pos=%d neg=%d)" % [positive_hits, negative_hits]).is_greater(negative_hits)
	assert_int(negative_hits).is_greater(0)
	await Helper.dispose_world(self, world)
