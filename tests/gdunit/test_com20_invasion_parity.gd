class_name TestCom20InvasionParity
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-20 invasion parity closeout:
# - Martian Officer (NPC 383) Force Bubble (NPC 384) AI_072 protection, 180-tick respawn,
#   audio/dust cues and officer death cleanup.
# - Authentic hit/death audio + dust telemetry for Martian/Pirate enemies, Probe, Saucer parts,
#   Flying Dutchman cannons and both bosses; Martian Saucer / Flying Dutchman attack cues.
# - Achievements WALK_THE_PLANK / TIN_FOIL_HATTER and bestiary entries/localization for the
#   complete Martian Madness and Pirate Invasion rosters.

const BESTIARY_KEYS := [
	"PirateDeckhand", "PirateCorsair", "PirateDeadeye", "PirateCrossbower",
	"PirateCaptain", "Parrot", "PirateGhost", "PirateShip",
	"BrainScrambler", "RayGunner", "MartianOfficer", "ForceBubble", "GrayGrunt",
	"MartianEngineer", "MartianTurret", "MartianDrone", "GigaZapper",
	"ScutlixRider", "Scutlix", "MartianWalker", "MartianProbe", "MartianSaucer",
]

const BESTIARY_SPRITES := {
	"PirateDeckhand": ["NPC_212", 16], "PirateCorsair": ["NPC_213", 16],
	"PirateDeadeye": ["NPC_214", 20], "PirateCrossbower": ["NPC_215", 20],
	"PirateCaptain": ["NPC_216", 20], "Parrot": ["NPC_252", 5],
	"PirateGhost": ["NPC_662", 4], "PirateShip": ["NPC_491", 1],
	"BrainScrambler": ["NPC_381", 9], "RayGunner": ["NPC_382", 9],
	"MartianOfficer": ["NPC_383", 9], "ForceBubble": ["NPC_384", 1],
	"GrayGrunt": ["NPC_385", 9], "MartianEngineer": ["NPC_386", 11],
	"MartianTurret": ["NPC_387", 2], "MartianDrone": ["NPC_388", 2],
	"GigaZapper": ["NPC_389", 9], "ScutlixRider": ["NPC_390", 5],
	"Scutlix": ["NPC_391", 6], "MartianWalker": ["NPC_520", 8],
	"MartianProbe": ["NPC_399", 8], "MartianSaucer": ["NPC_Head_Boss_9", 1],
}

const SOUND_ASSETS := [
	"NPC_Hit_39", "NPC_Killed_57", "NPC_Hit_53", "NPC_Killed_56",
	"NPC_Hit_42", "NPC_Killed_44", "NPC_Hit_51", "NPC_Killed_54",
	"NPC_Hit_19", "NPC_Killed_22", "NPC_Hit_46", "NPC_Killed_48",
	"NPC_Hit_43", "NPC_Killed_45", "Item_12", "Item_14", "Item_39",
]


func _spawn_world() -> Array:
	var world := Helper.spawn_world(self)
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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.set_process(false)
	return [world, player]


func _nodes(group: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out


func _dust_totals(group: String, dust_id: int) -> Dictionary:
	var total := {"bursts": 0, "puffs": 0, "atlas": false, "no_gravity": false}
	for node in get_tree().get_nodes_in_group(group):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if int(node.DustId) != dust_id:
			continue
		total["bursts"] = int(total["bursts"]) + 1
		total["puffs"] = int(total["puffs"]) + int(node.PuffCount)
		total["atlas"] = bool(total["atlas"]) or bool(node.UsesVanillaAtlas)
		total["no_gravity"] = bool(total["no_gravity"]) or bool(node.NoGravity)
	return total


func _clear_groups(groups: Array) -> void:
	for group in groups:
		for node in get_tree().get_nodes_in_group(str(group)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame


func test_force_bubble_protection_respawn_and_audio() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var base: Vector3 = player.global_position + Vector3(2.5, 0.1, -3.0)

	var officer = events.SpawnMartianEnemyForTest(383, base)
	assert_object(officer).override_failure_message(
		"Failed to spawn Martian Officer 383").is_not_null()
	if officer == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(ResourceLoader.exists("res://resources/images/NPC_384.png")).is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/Dust.png")).is_true()
	# Vanilla NPC 383 creates NPC 384 on its first AI update, not during SetDefaults.
	assert_bool(bool(officer.HasForceBubble)).override_failure_message(
		"Force Bubble should not exist before the officer's first AI tick").is_false()
	assert_bool(bool(officer.DamageImmune)).is_false()
	assert_int(int(officer.ForceBubblesSpawned)).is_equal(0)
	await get_tree().physics_frame
	officer.set_physics_process(false)
	assert_bool(bool(officer.HasForceBubble)).override_failure_message(
		"Martian Officer should deploy Force Bubble NPC 384 on its first AI tick").is_true()
	assert_bool(bool(officer.DamageImmune)).override_failure_message(
		"Officer must be invulnerable while Force Bubble lives").is_true()
	assert_int(int(officer.ForceBubblesSpawned)).is_equal(1)
	var bubbles := _nodes("martian_force_bubble")
	assert_int(bubbles.size()).is_equal(1)
	var bubble = bubbles[0]
	assert_int(int(bubble.NpcId)).is_equal(384)
	assert_int(int(bubble.Health.MaxHealth)).override_failure_message(
		"Force Bubble Classic HP should be 1000").is_equal(1000)
	assert_int(int(bubble.Health.Defense)).is_equal(20)
	assert_int(int(bubble.ContactDamage)).override_failure_message(
		"Vanilla NPC 384 keeps the default 0 contact damage").is_equal(0)
	var bubble_sprite = bubble.get_node("Hd2dSprite")
	assert_str(str(bubble_sprite.SpriteName)).is_equal("NPC_384")
	assert_int(int(bubble_sprite.TotalFrames)).is_equal(1)
	assert_bool(bubble.is_in_group("martian_force_bubble")).is_true()

	# Damage to the protected officer is ignored while the bubble exists.
	var officer_hp := int(officer.Health.CurrentHealth)
	officer.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	assert_int(int(officer.Health.CurrentHealth)).is_equal(officer_hp)
	assert_int(int(officer.HurtSoundCount)).is_equal(0)

	# Bubble follows the officer and takes damage with authentic hit/death audio + dust.
	officer.global_position += Vector3(1.1, 0.35, -0.4)
	await get_tree().physics_frame
	assert_bool((bubble.global_position as Vector3).distance_to(officer.global_position) < 0.2).is_true()
	var bubble_hp_before := int(bubble.Health.CurrentHealth)
	bubble.TakeDamage(25, Vector3.ZERO, 0.0, 0)
	var bubble_dealt := bubble_hp_before - int(bubble.Health.CurrentHealth)
	var bubble_hit_expected := maxi(1, int(ceil(float(bubble_dealt) / 1000.0 * 50.0)))
	assert_int(int(bubble.HurtSoundCount)).override_failure_message(
		"Force Bubble should play NPC_Hit_43").is_equal(1)
	assert_bool(bool(bubble.HasBubbleAudio)).is_true()
	assert_int(int(bubble.DustBurstsSpawned)).is_equal(1)
	var bubble_hit_dust := _dust_totals("martian_enemy_dust", 226)
	assert_int(int(bubble_hit_dust["puffs"])).override_failure_message(
		"Vanilla NPC 384 hit dust count should be dmg/lifeMax*50 (ceil)").is_equal(bubble_hit_expected)
	assert_bool(bool(bubble_hit_dust["atlas"])).override_failure_message(
		"Dust must use the vanilla Dust.png frames").is_true()
	# Hit flash fades back to the translucent cyan bubble glass tint.
	for _i in range(12):
		await get_tree().physics_frame
	var bubble_mat = bubble.get_node("Hd2dSprite/Hd2dQuad").material_override
	assert_bool(float(bubble_mat.albedo_color.a) <= 0.95).override_failure_message(
		"Force Bubble should restore its alpha-blended glass tint after hit flash").is_true()
	assert_bool(float(bubble_mat.albedo_color.b) >= 0.9).is_true()
	bubble.Health.Kill()
	assert_int(int(bubble.DeathSoundCount)).override_failure_message(
		"Force Bubble should play NPC_Killed_45").is_equal(1)
	var bubble_death_dust := _dust_totals("martian_enemy_dust", 226)
	assert_int(int(bubble_death_dust["puffs"])).override_failure_message(
		"Vanilla NPC 384 death dust adds 70x dust 226").is_equal(bubble_hit_expected + 70)
	await get_tree().process_frame
	await get_tree().physics_frame
	assert_bool(bool(officer.HasForceBubble)).is_false()
	assert_bool(bool(officer.DamageImmune)).override_failure_message(
		"Officer becomes vulnerable for 180 ticks after bubble death").is_false()
	assert_bool(float(officer.ForceBubbleRespawnTicks) > 150.0).is_true()

	officer.TakeDamage(10, Vector3.ZERO, 0.0, 0)
	assert_int(int(officer.HurtSoundCount)).override_failure_message(
		"Martian Officer should play NPC_Hit_39").is_equal(1)
	assert_bool(int(officer.DustBurstsSpawned) >= 1).is_true()
	var officer_hit_dust := _dust_totals("martian_enemy_dust", 227)
	assert_int(int(officer_hit_dust["puffs"])).override_failure_message(
		"Vanilla NPC 383 hit dust is dust 227").is_equal(1)
	assert_bool(bool(officer_hit_dust["atlas"])).is_true()

	# Deterministic 180-tick respawn helper.
	officer.AdvanceForceBubbleRespawnForTest(1.9)
	assert_bool(bool(officer.HasForceBubble)).is_false()
	officer.AdvanceForceBubbleRespawnForTest(1.2)
	assert_bool(bool(officer.HasForceBubble)).override_failure_message(
		"Force Bubble should reform after the 3 s cooldown").is_true()
	assert_int(int(officer.ForceBubblesSpawned)).is_equal(2)
	assert_bool(bool(officer.DamageImmune)).is_true()
	assert_int(_nodes("martian_force_bubble").size()).is_equal(1)

	# Killing the officer removes the attached bubble.
	officer.Health.Kill()
	assert_int(int(officer.DeathSoundCount)).override_failure_message(
		"Martian Officer should play NPC_Killed_57").is_equal(1)
	var officer_death_dust := _dust_totals("martian_enemy_dust", 227)
	assert_int(int(officer_death_dust["puffs"])).override_failure_message(
		"Vanilla NPC 383 death adds 30x dust 227").is_equal(31)
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	assert_int(_nodes("martian_force_bubble").size()).is_equal(0)
	await _clear_groups(["martian_enemy", "martian_force_bubble", "martian_enemy_dust", "dropped_item"])
	await Helper.dispose_world(self, world)


func test_invasion_enemy_audio_dust_and_achievements() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var base: Vector3 = player.global_position + Vector3(2.0, 0.2, -3.0)

	for sound_name in SOUND_ASSETS:
		assert_bool(ResourceLoader.exists("res://resources/sounds/%s.wav" % str(sound_name))).override_failure_message(
			"Missing invasion sound asset " + str(sound_name)).is_true()

	# Martian enemy hurt/death audio + vanilla HitEffect DustIDs/counts (Dust.png atlas).
	var martian_rows := [
		[385, "NPC_Hit_39", "NPC_Killed_57", 227, 30],
		[387, "NPC_Hit_53", "NPC_Killed_56", 226, 30],
		[388, "NPC_Hit_42", "NPC_Killed_44", 226, 10],
		[391, "NPC_Hit_51", "NPC_Killed_54", 227, 30],
		[520, "NPC_Hit_4", "NPC_Killed_14", 226, 30],
	]
	for row in martian_rows:
		var npc_id := int(row[0])
		var dust_id := int(row[3])
		var enemy = events.SpawnMartianEnemyForTest(npc_id, base + Vector3(float(npc_id % 3), 0.0, 0.0))
		assert_object(enemy).override_failure_message(
			"Failed to spawn Martian enemy %d" % npc_id).is_not_null()
		if enemy == null:
			continue
		enemy.set_physics_process(false)
		if npc_id == 387:
			enemy.ForceAttackNowForTest()
		enemy.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		assert_int(int(enemy.HurtSoundCount)).override_failure_message(
			"Martian NPC %d did not play hurt sound %s" % [npc_id, str(row[1])]).is_equal(1)
		assert_bool(bool(enemy.HasMartianAudio)).is_true()
		assert_int(int(enemy.DustBurstsSpawned)).override_failure_message(
			"Martian NPC %d did not spawn hit dust" % npc_id).is_equal(1)
		var hit_dust := _dust_totals("martian_enemy_dust", dust_id)
		assert_int(int(hit_dust["puffs"])).override_failure_message(
			"Martian NPC %d hit dust should be one DustID %d" % [npc_id, dust_id]).is_equal(1)
		assert_bool(bool(hit_dust["atlas"])).is_true()
		enemy.Health.Kill()
		assert_int(int(enemy.DeathSoundCount)).override_failure_message(
			"Martian NPC %d did not play death sound %s" % [npc_id, str(row[2])]).is_equal(1)
		var death_dust := _dust_totals("martian_enemy_dust", dust_id)
		assert_int(int(death_dust["puffs"])).override_failure_message(
			"Martian NPC %d death dust mismatch" % npc_id).is_equal(1 + int(row[4]))
		await get_tree().process_frame
		await _clear_groups(["martian_enemy", "martian_projectile", "martian_enemy_dust", "dropped_item"])

	# Pirate enemy hurt/death audio + HitEffect DustID 5 / 180 counts.
	var pirate_rows := [
		[212, "NPC_Hit_1", "NPC_Killed_1", 5, false],
		[252, "NPC_Hit_46", "NPC_Killed_48", 5, false],
		[662, "NPC_Hit_1", "NPC_Killed_6", 180, true],
	]
	for row in pirate_rows:
		var npc_id := int(row[0])
		var dust_id := int(row[3])
		var enemy = events.SpawnPirateEnemyForTest(npc_id, base + Vector3(float(npc_id % 3), 0.0, 0.0))
		assert_object(enemy).override_failure_message(
			"Failed to spawn Pirate enemy %d" % npc_id).is_not_null()
		if enemy == null:
			continue
		enemy.set_physics_process(false)
		enemy.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		assert_int(int(enemy.HurtSoundCount)).override_failure_message(
			"Pirate NPC %d did not play hurt sound %s" % [npc_id, str(row[1])]).is_equal(1)
		assert_bool(bool(enemy.HasPirateAudio)).is_true()
		assert_int(int(enemy.DustBurstsSpawned)).is_equal(1)
		var hit_dust := _dust_totals("pirate_enemy_dust", dust_id)
		assert_int(int(hit_dust["puffs"])).override_failure_message(
			"Pirate NPC %d hit dust should be one DustID %d" % [npc_id, dust_id]).is_equal(1)
		if bool(row[4]):
			assert_bool(bool(hit_dust["no_gravity"])).override_failure_message(
				"Pirate's Curse dust 180 should be noGravity").is_true()
		enemy.Health.Kill()
		assert_int(int(enemy.DeathSoundCount)).override_failure_message(
			"Pirate NPC %d did not play death sound %s" % [npc_id, str(row[2])]).is_equal(1)
		var death_dust := _dust_totals("pirate_enemy_dust", dust_id)
		assert_int(int(death_dust["puffs"])).override_failure_message(
			"Pirate NPC %d death dust should add 50x DustID %d" % [npc_id, dust_id]).is_equal(51)
		await get_tree().process_frame
		await _clear_groups(["pirate_enemy", "pirate_projectile", "pirate_enemy_dust", "dropped_item"])

	# Martian Probe audio + vanilla HitEffect dust 226 counts (hit 1, death 10).
	var probe = events.SpawnMartianProbeForTest(base + Vector3(0.0, 5.0, 0.0))
	assert_object(probe).is_not_null()
	if probe != null:
		probe.set_physics_process(false)
		probe.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		assert_int(int(probe.HurtSoundCount)).override_failure_message(
			"Martian Probe should play NPC_Hit_4").is_equal(1)
		var probe_hit := _dust_totals("martian_enemy_dust", 226)
		assert_int(int(probe_hit["puffs"])).is_equal(1)
		probe.Health.Kill()
		assert_int(int(probe.DeathSoundCount)).override_failure_message(
			"Martian Probe should play NPC_Killed_14").is_equal(1)
		var probe_death := _dust_totals("martian_enemy_dust", 226)
		assert_int(int(probe_death["puffs"])).override_failure_message(
			"Vanilla NPC 399 death dust adds 10x dust 226").is_equal(11)
	await get_tree().process_frame
	await _clear_groups(["martian_probe", "martian_enemy_dust", "dropped_item"])

	# Event completion achievements: Walk the Plank / Tin-Foil Hatter.
	events.StartPirateInvasion()
	assert_bool(bool(events.PirateInvasionActive)).is_true()
	var guard := 0
	while bool(events.PirateInvasionActive) and guard < 500:
		events.NotifyPirateEnemyKilled(212)
		guard += 1
	assert_bool(bool(events.PirateInvasionActive)).is_false()
	assert_bool(player.IsAchievementUnlocked("WALK_THE_PLANK")).override_failure_message(
		"Completing Pirate Invasion should unlock WALK_THE_PLANK").is_true()

	events.StartMartianMadness()
	assert_bool(bool(events.MartianMadnessActive)).is_true()
	guard = 0
	while bool(events.MartianMadnessActive) and guard < 600:
		events.NotifyMartianEnemyKilled(385)
		guard += 1
	assert_bool(bool(events.MartianMadnessActive)).is_false()
	assert_bool(player.IsAchievementUnlocked("TIN_FOIL_HATTER")).override_failure_message(
		"Completing Martian Madness should unlock TIN_FOIL_HATTER").is_true()

	await _clear_groups(["martian_enemy", "martian_enemy_dust", "pirate_enemy", "pirate_enemy_dust"])
	await Helper.dispose_world(self, world)


func test_invasion_boss_audio_dust_and_attacks() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var base: Vector3 = player.global_position + Vector3(0.0, 6.0, -8.0)

	# Martian Saucer: attack cues, part hit/death sounds, boss death cue and dust.
	var saucer = events.SpawnMartianSaucerForTest(base)
	assert_object(saucer).override_failure_message("Martian Saucer did not spawn").is_not_null()
	if saucer != null:
		await get_tree().physics_frame
		assert_bool(bool(saucer.IsMartianSaucerBoss)).is_true()
		assert_int(_nodes("martian_saucer_part").size()).is_equal(4)
		saucer.ForceMartianSaucerAttack("Deathray")
		saucer.ForceMartianSaucerAttack("Turret")
		saucer.ForceMartianSaucerAttack("Cannon")
		assert_int(int(saucer.MartianSaucerAttackSoundCount)).override_failure_message(
			"Saucer attacks should play Item_12/Item_39 cues").is_greater_equal(3)
		assert_bool(int(saucer.MartianSaucerDustBurstsSpawned) >= 1).is_true()
		var saucer_attack_dust := _dust_totals("martian_boss_dust", 31)
		assert_int(int(saucer_attack_dust["puffs"])).override_failure_message(
			"Saucer attack cues should shed vanilla dust 31").is_greater_equal(6)
		assert_bool(bool(saucer_attack_dust["atlas"])).is_true()
		assert_bool(bool(saucer.HasMartianSaucerAudio)).is_true()

		var parts := _nodes("martian_saucer_part")
		if parts.size() >= 1:
			var part = parts[0]
			part.set_physics_process(false)
			part.TakeDamage(1, Vector3.ZERO, 0.0, 0)
			assert_int(int(part.HurtSoundCount)).override_failure_message(
				"Saucer part should play NPC_Hit_4").is_equal(1)
			assert_int(int(part.DustBurstsSpawned)).is_equal(1)
			var part_hit_dust := _dust_totals("martian_boss_dust", 228)
			assert_int(int(part_hit_dust["puffs"])).is_equal(1)
			part.Health.Kill()
			assert_int(int(part.DeathSoundCount)).override_failure_message(
				"Saucer part should play NPC_Killed_14").is_equal(1)
			var part_death_dust := _dust_totals("martian_boss_dust", 228)
			assert_int(int(part_death_dust["puffs"])).override_failure_message(
				"Vanilla 393/394 death dust adds 30x dust 228").is_equal(31)

		var dust_before := int(saucer.MartianSaucerDustBurstsSpawned)
		saucer.Health.Kill()
		assert_int(int(saucer.MartianSaucerDeathSoundCount)).override_failure_message(
			"Saucer death should play NPC_Killed_14").is_equal(1)
		assert_bool(int(saucer.MartianSaucerDustBurstsSpawned) > dust_before).is_true()
		var saucer_death_dust := _dust_totals("martian_boss_dust", 228)
		assert_int(int(saucer_death_dust["puffs"])).override_failure_message(
			"Vanilla 395 death dust adds 30x dust 228").is_equal(61)
		await get_tree().process_frame
		await get_tree().physics_frame
	await _clear_groups(["martian_projectile", "martian_saucer_part", "martian_boss_dust", "dropped_item", "boss", "boss_part"])

	# Flying Dutchman: cannon attack cue, cannon part hit/death sounds, ship death cue.
	var ship = events.SpawnPirateShipForTest(base)
	assert_object(ship).override_failure_message("Flying Dutchman did not spawn").is_not_null()
	if ship != null:
		for _i in range(3):
			await get_tree().process_frame
			await get_tree().physics_frame
		assert_bool(bool(ship.IsPirateShipBoss)).is_true()
		assert_int(_nodes("pirate_ship_cannon").size()).override_failure_message(
			"Flying Dutchman should mount 4 NPC 492 cannon ports").is_equal(4)
		ship.ForcePirateShipAttack("Cannonball")
		assert_int(int(ship.PirateShipAttackCount)).is_greater_equal(1)
		assert_int(int(ship.PirateShipAttackSoundCount)).override_failure_message(
			"Dutchman cannon attack should play Projectile 240's Item_14").is_equal(4)
		assert_bool(int(ship.PirateShipDustBurstsSpawned) >= 12).is_true()
		assert_bool(bool(ship.HasPirateShipAudio)).is_true()
		var shot_dust31 := _dust_totals("pirate_boss_dust", 31)
		var shot_dust6 := _dust_totals("pirate_boss_dust", 6)
		assert_int(int(shot_dust31["puffs"])).override_failure_message(
			"4 cannonballs spawn 7x dust 31 each").is_equal(28)
		assert_int(int(shot_dust6["puffs"])).override_failure_message(
			"4 cannonballs spawn 6x dust 6 each").is_equal(24)
		assert_bool(bool(shot_dust31["atlas"])).is_true()

		var cannons := _nodes("pirate_ship_cannon")
		if cannons.size() >= 1:
			var cannon = cannons[0]
			cannon.set_physics_process(false)
			cannon.TakeDamage(1, Vector3.ZERO, 0.0, 0)
			assert_int(int(cannon.HurtSoundCount)).override_failure_message(
				"Dutchman cannon should play NPC_Hit_4").is_equal(1)
			assert_int(int(cannon.DustBurstsSpawned)).override_failure_message(
				"Vanilla NPC 492 has no living HitEffect dust").is_equal(0)
			assert_int(int(_dust_totals("pirate_boss_dust", 31)["puffs"])).is_equal(28)
			cannon.Health.Kill()
			assert_int(int(cannon.DeathSoundCount)).override_failure_message(
				"Dutchman cannon should play NPC_Killed_14").is_equal(1)
			assert_int(int(cannon.DustBurstsSpawned)).is_equal(1)
			var cannon_death := _dust_totals("pirate_boss_dust", 31)
			assert_int(int(cannon_death["puffs"])).override_failure_message(
				"Vanilla NPC 492 death adds 7x dust 31").is_equal(35)

		var ship_dust_before := int(ship.PirateShipDustBurstsSpawned)
		ship.Health.Kill()
		assert_int(int(ship.PirateShipDeathSoundCount)).override_failure_message(
			"Flying Dutchman death should play NPC_Killed_22").is_equal(1)
		assert_bool(int(ship.PirateShipDustBurstsSpawned) > ship_dust_before).is_true()
		var ship_death_dust6 := _dust_totals("pirate_boss_dust", 6)
		assert_int(int(ship_death_dust6["puffs"])).override_failure_message(
			"Vanilla NPC 491 death adds 240x dust 6").is_equal(264)
		await get_tree().process_frame
		await get_tree().physics_frame
	await _clear_groups(["pirate_projectile", "pirate_ship_cannon", "pirate_boss_dust", "dropped_item", "boss", "boss_part"])
	await Helper.dispose_world(self, world)


func test_invasion_bestiary_entries_and_localization() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Node = world.get_node("MainGameUI")
	# Unlock every registered Bestiary entry through the vanilla kill/chat trackers
	# so sprite and stat assertions inspect the discovered entries.
	for node in ui.find_children("Entry_*", "", true, false):
		var bestiary_key := str(node.get_meta("bestiary_key", ""))
		if bestiary_key.is_empty():
			continue
		if int(node.get_meta("bestiary_category", 0)) == 1:
			world.WorldEvents.RecordTownNpcChat(bestiary_key)
		else:
			for _i in range(50):
				world.WorldEvents.RecordBestiaryKill(bestiary_key)
	var refresh_search := ui.find_child("BestiarySearch", true, false)
	if refresh_search != null:
		refresh_search.emit_signal("text_changed", refresh_search.text)

	# Bestiary panel registers all Martian/Pirate roster entries with authentic sprites.
	var grid := ui.find_child("EntriesGrid", true, false)
	assert_object(grid).override_failure_message(
		"Bestiary should host its paginated vanilla grid").is_not_null()
	if grid != null:
		assert_int(grid.get_child_count()).override_failure_message(
			"Bestiary grid should contain the full entity registry").is_greater_equal(90)
	for control_name in ["BestiarySearch", "BestiaryFilterButton", "BestiarySortButton",
			"BestiaryPageBack", "BestiaryPageForward", "BestiaryRange", "BestiaryProgressBar",
			"BestiaryStatHP", "BestiaryStatAttack", "BestiaryStatDefense", "BestiaryStatKnockback"]:
		assert_object(ui.find_child(control_name, true, false)).override_failure_message(
			"Bestiary missing vanilla UI control " + control_name).is_not_null()
	for key in BESTIARY_KEYS:
		var entry := ui.find_child("Entry_" + str(key), true, false)
		assert_object(entry).override_failure_message(
			"Bestiary missing invasion entry " + str(key)).is_not_null()
		if entry != null:
			var icon = entry.get_node_or_null("Icon")
			assert_object(icon).is_not_null()
			assert_object(icon.texture).is_not_null()
			if icon != null and icon.texture != null:
				var expected: Array = BESTIARY_SPRITES[str(key)]
				var expected_file := str(expected[0]) + ".png"
				var expected_rows := int(expected[1])
				var actual_file := ""
				if icon.texture is AtlasTexture:
					var atlas: AtlasTexture = icon.texture
					actual_file = atlas.atlas.resource_path.get_file()
					var frame_h := atlas.atlas.get_height() / float(expected_rows)
					assert_bool(absf(atlas.region.size.y - frame_h) <= 1.0).override_failure_message(
						"Bestiary %s icon should crop one row of %s" % [key, expected_file]).is_true()
				else:
					actual_file = icon.texture.resource_path.get_file()
				assert_str(actual_file).override_failure_message(
					"Bestiary %s uses fallback sprite %s instead of %s" % [key, actual_file, expected_file]
					).is_equal(expected_file)
	# Every registered bestiary entry uses an authentic sprite or boss head, never the
	# Button_Filtering fallback texture.
	var fallback_path := "res://resources/images/UI/Bestiary/Button_Filtering.png"
	var all_entries: Array = ui.find_children("Entry_*", "", true, false)
	assert_int(all_entries.size()).override_failure_message(
		"Bestiary should list the full entity registry").is_greater_equal(90)
	for entry_node in all_entries:
		var icon_node = entry_node.get_node_or_null("Icon")
		assert_object(icon_node).override_failure_message(
			"Bestiary entry missing icon: " + str(entry_node.name)).is_not_null()
		if icon_node == null or icon_node.texture == null:
			continue
		var icon_path := ""
		if icon_node.texture is AtlasTexture:
			icon_path = icon_node.texture.atlas.resource_path
		else:
			icon_path = icon_node.texture.resource_path
		assert_bool(icon_path != fallback_path).override_failure_message(
			"Bestiary entry %s still uses fallback icon" % entry_node.name).is_true()
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book_btn := ui.find_child("BestiaryButton", true, false)
	assert_object(book_btn).is_not_null()
	if book_btn != null:
		book_btn.emit_signal("pressed")
	await get_tree().process_frame
	var search := ui.find_child("BestiarySearch", true, false)
	assert_object(search).is_not_null()
	if search != null:
		search.text = "ForceBubble"
		search.emit_signal("text_changed", "ForceBubble")
	await get_tree().process_frame
	var bubble_entry := ui.find_child("Entry_ForceBubble", true, false)
	assert_object(bubble_entry).is_not_null()
	if bubble_entry != null:
		assert_bool(bubble_entry.is_visible_in_tree()).override_failure_message(
			"Search should surface Entry_ForceBubble on the current page").is_true()
		bubble_entry.emit_signal("pressed")
		await get_tree().process_frame
		var details := ui.find_child("SelectedEntry", true, false)
		assert_object(details).is_not_null()
		var hp_value := ui.find_child("BestiaryStatHPValue", true, false)
		var defense_value := ui.find_child("BestiaryStatDefenseValue", true, false)
		assert_object(hp_value).is_not_null()
		assert_str(str(hp_value.text)).override_failure_message(
			"Force Bubble bestiary details should show 1000 Life").is_equal("1000")
		assert_str(str(defense_value.text)).is_equal("20")
		if details != null:
			assert_bool(str(details.text) != "Entry_ForceBubble").is_true()
	ui.SetPlayerInventoryOpen(false)

	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in BESTIARY_KEYS:
			var npc_key := "NPCs.NPCName." + str(key)
			assert_bool(TranslationServer.translate(npc_key) != npc_key).override_failure_message(
				"Missing %s NPC name localization for %s" % [locale, key]).is_true()
		for achievement in ["WALK_THE_PLANK", "TIN_FOIL_HATTER"]:
			for suffix in ["Name", "Description"]:
				var ach_key := "Main.Terraria3D.Achievement.%s.%s" % [achievement, suffix]
				assert_bool(TranslationServer.translate(ach_key) != ach_key).override_failure_message(
					"Missing %s achievement localization for %s" % [locale, ach_key]).is_true()
	TranslationServer.set_locale(previous_locale)

	# Client network proxy for the deployed NPC 384 Force Bubble mirrors the cyan
	# alpha-blended glass and authentic 1-frame NPC_384 sprite.
	var proxy_script = load("res://src/net/NetworkEntityProxy.cs")
	assert_object(proxy_script).is_not_null()
	if proxy_script != null:
		var proxy = proxy_script.new()
		proxy.TypeId = "MartianEnemy_384"
		world.add_child(proxy)
		await get_tree().process_frame
		var proxy_sprite = proxy.get_node_or_null("ProxySprite")
		assert_object(proxy_sprite).is_not_null()
		if proxy_sprite != null:
			assert_str(str(proxy_sprite.SpriteName)).is_equal("NPC_384")
			assert_int(int(proxy_sprite.TotalFrames)).is_equal(1)
			var pquad = proxy_sprite.get_node_or_null("Hd2dQuad")
			assert_object(pquad).is_not_null()
			if pquad != null and pquad.material_override != null:
				var pmat: StandardMaterial3D = pquad.material_override
				assert_bool(pmat.albedo_color.a <= 0.95).override_failure_message(
					"Client Force Bubble proxy should be alpha-blended").is_true()
				assert_int(pmat.shading_mode).is_equal(BaseMaterial3D.SHADING_MODE_UNSHADED)
		proxy.queue_free()
		await get_tree().process_frame

	await Helper.dispose_world(self, world)
