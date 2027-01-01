class_name TestOldOnesArmyParity
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-18 parity closeout:
# - ClientWorldSnapshot wave state + serialized crystal/portal/sentry visuals apply on a mirror.
# - 1.4.6.2 sentry-backpack accessories (Heavy/Scout/Templar Sling, Royal Guard Harness):
#   carry sentry on proximity, right-click pickup/drop relocation, 10% Templar sentry crit.
# - Tavernkeep unconscious NPC 579 random 1/80 roll + talk-to rescue into NPC 550 (first meeting).
# - DD2 enemy AI_107/108/111 details: bomber Projectile 681 arc toss, DD2 Wyvern dive,
#   Kobold ignite explosion, authentic hurt/death/attack audio and dust; boss audio/dust.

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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.SetMinutes(600.0)
	return [world, player, ui]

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

func _place_stand_and_start(world: Node, player: CharacterBody3D) -> Array:
	var cell := _find_air_above_solid(world, player)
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
	return [cell, crystals[0] if crystals.size() == 1 else null]

func _find_npc(type_id: String) -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _talk_to_type(ui: Control, player: CharacterBody3D, type_id: String) -> Node:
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
	if not ui.TryTalkAt(get_tree().root.get_visible_rect().size * 0.5):
		return null
	return npc

func _close_ui(ui: Control) -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func test_dd2_network_snapshot_wave_and_visual_apply() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	player.ClearMainInventory()
	var started := await _place_stand_and_start(world, player)
	assert_object(started[1]).override_failure_message("Old One's Army crystal did not spawn").is_not_null()
	var tower = player.SpawnDd2SentryTowerAt("DD2FlameburstTowerT1Popper", 17,
		player.global_position + Vector3(1.8, 0.0, 0.0))
	assert_object(tower).is_not_null()
	await get_tree().process_frame
	assert_int(get_tree().get_nodes_in_group("eternia_crystal").size()).is_equal(1)
	assert_int(get_tree().get_nodes_in_group("dd2_lane_portal").size()).is_equal(2)

	# Pause the host simulation and complete wave 1 so the between-wave state is stable.
	events.AddOldOnesArmyKillsForTest(int(events.OldOnesArmyRequiredKills))
	assert_bool(bool(events.OldOnesArmyBetweenWaves)).is_true()
	events.set_process(false)
	var bytes = events.SerializeDd2Visuals()
	assert_bool(bytes.size() > 16).override_failure_message("DD2 visual snapshot was empty").is_true()
	events.ApplyNetworkSnapshot(
		600.0, true, false, false, false, 0, "OldOnesArmy", 0, "", 0, 0, 0)
	events.ApplyOldOnesArmyNetworkState(1, 2, 5, 33, 120, true, 12.5, true, bytes)
	assert_int(int(events.OldOnesArmyTier)).is_equal(2)
	assert_int(int(events.OldOnesArmyWave)).is_equal(5)
	assert_int(int(events.OldOnesArmyWaveKills)).is_equal(33)
	assert_int(int(events.OldOnesArmyRequiredKills)).is_equal(120)
	assert_bool(bool(events.OldOnesArmyBetweenWaves)).is_true()
	assert_bool(absf(float(events.OldOnesArmyWaveDelayLeft) - 12.5) < 0.01).is_true()
	assert_bool(bool(events.OldOnesArmyBossSpawned)).is_true()
	assert_bool(bool(events.HasDd2NetworkCrystal)).override_failure_message(
		"Snapshot should mirror the Eternia Crystal on client").is_true()
	assert_int(int(events.Dd2NetworkPortalCount)).is_equal(2)
	assert_int(int(events.Dd2NetworkTowerProxyCount)).is_equal(1)
	assert_bool(bool(events.Dd2NetworkCrystal.IsNetworkProxy)).is_true()
	assert_int(int(events.Dd2NetworkCrystal.Health.MaxHealth)).is_equal(5000)
	assert_bool(int(events.Dd2VisualApplyCount) >= 1).is_true()
	var proxy_found := false
	for node in get_tree().get_nodes_in_group("dd2_sentry"):
		if is_instance_valid(node) and bool(node.IsNetworkProxy) and str(node.ItemId) == "DD2FlameburstTowerT1Popper":
			proxy_found = true
			assert_int(int(node.BaseDamage)).is_equal(17)
			assert_int(int(node.NetId)).is_greater(0)
	assert_bool(proxy_found).override_failure_message("Snapshot did not spawn sentry tower proxy").is_true()
	var portal_proxy_count := 0
	for node in get_tree().get_nodes_in_group("dd2_lane_portal"):
		if is_instance_valid(node) and bool(node.IsNetworkProxy):
			portal_proxy_count += 1
	assert_int(portal_proxy_count).is_equal(2)

	# Empty invasion snapshot clears the proxy wave state and visuals.
	events.ApplyNetworkSnapshot(600.0, true, false, false, false, 0, "", 0, "", 0, 0, 0)
	events.ApplyOldOnesArmyNetworkState(0, 0, 0, 0, 0, false, 0.0, false, PackedByteArray())
	assert_str(str(events.ActiveInvasion)).is_equal("")
	assert_bool(bool(events.HasDd2NetworkCrystal)).is_false()
	assert_int(int(events.Dd2NetworkPortalCount)).is_equal(0)
	assert_int(int(events.Dd2NetworkTowerProxyCount)).is_equal(0)
	await Helper.dispose_world(self, world)

func test_sentry_backpack_accessories_carry_and_right_click_relocation() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for icon in ["Item_6172", "Item_6175", "Item_6176", "Item_6177", "NPC_579"]:
		assert_object(load("res://resources/images/%s.png" % icon)).override_failure_message(
			"Missing imported asset " + icon).is_not_null()
	for key in ["Items.ItemName.HeavySling", "Items.ItemName.ScoutSling",
			"Items.ItemName.TemplarSling", "Items.ItemName.RoyalGuardHarness",
			"Items.ItemTooltip.HeavySling", "Items.ItemTooltip.TemplarSling"]:
		assert_bool(TranslationServer.translate(key) != key).override_failure_message(
			"Missing localization key " + key).is_true()

	player.ClearMainInventory()
	for acc in ["HeavySling", "ScoutSling", "TemplarSling", "RoyalGuardHarness"]:
		player.GiveItem(acc, 1)
		assert_bool(player.EquipAccessory(acc)).override_failure_message(
			"Could not equip " + acc).is_true()
	assert_bool(bool(player.SpecialEquip.SentryBackpackEquipped)).is_true()
	assert_bool(bool(player.SpecialEquip.HasGolemSentryBackpackAccessory)).is_true()
	assert_bool(bool(player.SpecialEquip.HasSentryBackpackShield)).is_true()
	assert_int(int(player.SpecialEquip.SentryBackpackAggroReduction)).is_equal(400)
	assert_bool(absf(float(player.DamageBonus) - 0.05) < 0.001).override_failure_message(
		"Scout's Sling should grant +5% damage").is_true()
	assert_int(player.MaxSentryCount).override_failure_message(
		"Sentry slings do not grant extra sentry slots in vanilla").is_equal(1)

	# Spawning a tower overlapping the player should auto-carry it (walk past a sentry).
	var tower = player.SpawnDd2SentryTowerAt("DD2LightningAuraT2Popper", 11,
		player.global_position + Vector3(0.25, 0.0, 0.0))
	assert_object(tower).is_not_null()
	assert_bool(absf(float(tower.SentryCritChanceBonus) - 0.10) < 0.001).override_failure_message(
		"Templar's Sling should grant +10% sentry crit chance").is_true()
	for _i in range(5):
		await get_tree().physics_frame
		if is_instance_valid(tower) and bool(tower.IsCarriedBySentryBackpack):
			break
	await get_tree().physics_frame
	assert_bool(bool(tower.IsCarriedBySentryBackpack)).override_failure_message(
		"Heavy Sling did not pick up a sentry overlapping the player").is_true()
	assert_int(int(tower.BackpackPickupCount)).is_greater_equal(1)
	assert_int(int(player.SpecialEquip.SentryBackpackPickupCount)).is_greater_equal(1)
	assert_bool(bool(player.SpecialEquip.HasCarriedSentry)).is_true()
	assert_bool(str(player.SpecialEquip.CarriedSentryKind) == "DD2LightningAuraT2Popper").is_true()
	assert_bool(float(player.SpecialEquip.SentryBackpackGrabCooldown) >= 0.0).is_true()
	assert_bool(tower.global_position.distance_to(player.global_position + Vector3.UP * 1.15) < 1.2).override_failure_message(
		"Carried tower should follow above the player's head").is_true()

	# Right-click drops the carried tower in front of the player.
	assert_bool(bool(player.SpecialEquip.TryHandleSentryBackpackRightClick())).override_failure_message(
		"Right-click should drop the carried sentry for relocation").is_true()
	assert_bool(bool(tower.IsCarriedBySentryBackpack)).is_false()
	assert_int(int(tower.BackpackDropCount)).is_equal(1)
	assert_int(int(player.SpecialEquip.SentryBackpackRelocationCount)).is_greater_equal(1)
	assert_bool(tower.global_position.distance_to(player.global_position) < 7.0).is_true()
	await get_tree().process_frame
	# Right-click again picks the nearby resting sentry back up.
	assert_bool(bool(player.SpecialEquip.TryHandleSentryBackpackRightClick())).override_failure_message(
		"Second right-click should pick up the nearby sentry").is_true()
	assert_bool(bool(tower.IsCarriedBySentryBackpack)).is_true()
	assert_int(int(tower.BackpackPickupCount)).is_greater_equal(2)
	# Non-backpack players cannot carry it.
	player.SpecialEquip.ClearAccessoriesForTest()
	assert_bool(bool(player.SpecialEquip.SentryBackpackEquipped)).is_false()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(tower.IsCarriedBySentryBackpack)).override_failure_message(
		"Removing the sling should release a carried sentry").is_false()
	await Helper.dispose_world(self, world)

func test_unconscious_tavernkeep_npc579_random_spawn_and_rescue() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var events = world.WorldEvents
	events.set_process(false)
	assert_bool(bool(world.TryRollUnconsciousBartenderSpawn(0))).override_failure_message(
		"NPC 579 must not spawn before Eater of Worlds / Brain of Cthulhu").is_false()
	world.MarkBossDefeated("BrainOfCthulhu")
	# A failed vanilla 1/80 roll returns false and spawns nothing.
	assert_bool(bool(world.TryRollUnconsciousBartenderSpawn(1))).is_false()
	assert_object(_find_npc("BartenderUnconscious")).is_null()
	assert_bool(bool(world.TryRollUnconsciousBartenderSpawn(0))).override_failure_message(
		"Forced successful spawn roll should create NPC 579").is_true()
	var npc := _find_npc("BartenderUnconscious")
	assert_object(npc).override_failure_message("Unconscious Tavernkeep NPC 579 missing").is_not_null()
	if npc == null:
		await Helper.dispose_world(self, world)
		return
	world.OnBartenderUnlocked()
	for _i in range(3):
		await get_tree().process_frame
	assert_int(get_tree().get_nodes_in_group("bartender_unconscious").size()).is_equal(1)
	var sprite = npc.get_node("Hd2dSprite")
	assert_str(str(sprite.SpriteName)).override_failure_message(
		"NPC 579 should use authentic NPC_579 sprite").is_equal("NPC_579")
	assert_int(int(sprite.TotalFrames)).is_equal(1)
	assert_bool(bool(npc.get_node("Ai").is_physics_processing())).override_failure_message(
		"Unconscious NPC 579 lies still (AI disabled) until rescued").is_false()
	var expected_name := str(TranslationServer.translate("NPCs.NPCName.BartenderUnconscious"))
	assert_str(str(npc.GivenName)).override_failure_message(
		"NPC 579 should use vanilla BartenderUnconscious name").is_equal(expected_name)
	assert_bool(str(npc.GivenName) != "BartenderUnconscious").is_true()

	# Talking to NPC 579 transforms him in place into Tavernkeep NPC 550 and shows first meeting text.
	var talked := await _talk_to_type(ui, player, "BartenderUnconscious")
	assert_object(talked).override_failure_message("Could not talk to unconscious NPC 579").is_not_null()
	if talked != null:
		assert_bool(bool(world.BartenderRescued)).override_failure_message(
			"Talking to NPC 579 should set savedBartender / BartenderRescued").is_true()
		assert_str(str(talked.TypeId)).is_equal("Tavernkeep")
		assert_bool(talked.is_in_group("bartender_unconscious")).is_false()
		var new_sprite = talked.get_node("Hd2dSprite")
		assert_str(str(new_sprite.SpriteName)).override_failure_message(
			"Rescued Tavernkeep should switch to NPC_550").is_equal("NPC_550")
		assert_int(int(new_sprite.TotalFrames)).is_equal(25)
		assert_bool(bool(ui.IsTalking)).is_true()
		assert_str(str(ui.TalkingToNpcId)).is_equal("Tavernkeep")
		assert_bool(str(ui.find_child("Speech", true, false).text) != "").is_true()
		assert_object(ui.find_child("Shop", true, false)).is_not_null()
		await _close_ui(ui)
	assert_bool(bool(world.TryRollUnconsciousBartenderSpawn(0))).override_failure_message(
		"Saved Tavernkeep must not spawn another NPC 579").is_false()
	# Sidecar cleanup so isolated test user data does not leak into later suites.
	var progress_path := ProjectSettings.globalize_path("user://Worlds/%s/bartender_progress.json" % str(world.WorldName))
	if FileAccess.file_exists(progress_path):
		DirAccess.remove_absolute(progress_path)
	await Helper.dispose_world(self, world)

func test_dd2_enemy_and_boss_ai_audio_dust_details() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.set_physics_process(false)
	var events = world.WorldEvents
	events.set_process(false)
	var base: Vector3 = player.global_position

	# Goblin Bomber (NPC 555): AI_107 throws Projectile 681 in an arc with throw sound.
	var bomber = events.SpawnDd2EnemyForTest(555, base + Vector3(8.0, 0.8, 0.0))
	assert_object(bomber).override_failure_message("Could not spawn DD2 Goblin Bomber").is_not_null()
	if bomber != null:
		for _i in range(240):
			await get_tree().physics_frame
			if int(bomber.ProjectilesFired) >= 1:
				break
		assert_bool(str(bomber.LastAttackName) == "BombeThrow").override_failure_message(
			"Bomber did not perform BombeThrow attack").is_true()
		assert_int(int(bomber.ProjectilesFired)).is_greater_equal(1)
		assert_int(int(bomber.LastProjectileDamage)).is_equal(20)
		assert_int(int(bomber.AttackSoundCount)).is_greater_equal(1)
		assert_int(int(bomber.DustBurstsSpawned)).is_greater_equal(1)
		var bomb_found := false
		for proj in get_tree().get_nodes_in_group("dd2_projectile"):
			if is_instance_valid(proj) and str(proj.SpriteName) == "Projectile_681":
				bomb_found = true
				assert_bool(float(proj.ArcGravity) > 0.0).override_failure_message(
					"Bomber Projectile 681 should use arc gravity").is_true()
		assert_bool(bomb_found).override_failure_message(
			"Bomber should fire authentic Projectile_681 sprite, not Projectile_675").is_true()
		# Authentic DD2 hurt/death sounds + dust counters.
		bomber.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		assert_int(int(bomber.HurtSoundCount)).is_greater_equal(1)
		bomber.Health.Kill()
		assert_int(int(bomber.DeathSoundCount)).override_failure_message(
			"Goblin Bomber death should play dd2_goblin_bomber_death").is_greater_equal(1)
		# Custom DD2 death cue must not be followed by Entity's generic NPC_Killed_1.
		# The first kill also unlocks First Blood, whose achievement_complete cue can
		# follow the custom death cue in the same synchronous death handler.
		var last_death_cue := str(world.SoundManagerNode.LastSpatialSound)
		var prev_death_cue := str(world.SoundManagerNode.PreviousSpatialSound)
		assert_bool(last_death_cue.begins_with("dd2_goblin_bomber_death_") or
			(last_death_cue == "achievement_complete" and
				prev_death_cue.begins_with("dd2_goblin_bomber_death_"))).override_failure_message(
			"Expected custom DD2 bomber death cue, last=%s prev=%s" % [
				last_death_cue, prev_death_cue]).is_true()
		await get_tree().process_frame
	for proj in get_tree().get_nodes_in_group("dd2_projectile"):
		if is_instance_valid(proj):
			proj.queue_free()
	await get_tree().process_frame

	# Etherian Wyvern (NPC 560): AI_108 hover -> charge scream -> dive.
	var wyvern = events.SpawnDd2EnemyForTest(560, base + Vector3(4.0, 3.0, -4.0))
	assert_object(wyvern).is_not_null()
	if wyvern != null:
		for _i in range(260):
			await get_tree().physics_frame
			if int(wyvern.DiveCount) >= 1:
				break
		assert_int(int(wyvern.DiveCount)).override_failure_message(
			"Etherian Wyvern did not perform an AI_108 dive").is_greater_equal(1)
		assert_int(int(wyvern.AttackSoundCount)).is_greater_equal(1)
		wyvern.queue_free()
	await get_tree().process_frame

	# Kobold Walker (NPC 573): ignites after closing in, charges then explodes with DD2_KoboldExplosion.
	var kobold = events.SpawnDd2EnemyForTest(573, base + Vector3(4.0, 0.8, 0.0))
	assert_object(kobold).is_not_null()
	if kobold != null:
		for _i in range(180):
			await get_tree().physics_frame
			if int(kobold.IgniteCount) >= 1:
				break
		assert_int(int(kobold.IgniteCount)).override_failure_message(
			"Kobold Walker did not ignite near the target").is_greater_equal(1)
		assert_bool(bool(kobold.IsIgniting)).is_true()
		var kobold_id: int = kobold.get_instance_id()
		# Exact vanilla AI_107 timeline: 40-tick ignite fuse, localAI3<60
		# charge accel ramp, then collision charge and 3-tick explosion.
		for _i in range(120):
			await get_tree().physics_frame
			if not is_instance_valid(kobold) or kobold.is_queued_for_deletion():
				break
		assert_bool(not is_instance_valid(kobold) or kobold.is_queued_for_deletion()).override_failure_message(
			"Kobold Walker should self-destruct after the ignite charge (%d)" % kobold_id).is_true()

	# Dark Mage (NPC 564): attacks cycle with audible cues, Projectile 675 and dust trail/hurt.
	var dark_mage = world.SpawnManager.SpawnBossAt("DarkMage", base + Vector3(0.0, 2.0, -7.0))
	assert_object(dark_mage).is_not_null()
	if dark_mage != null:
		await get_tree().physics_frame
		var dust_before: int = int(dark_mage.Dd2BossDustBurstsSpawned)
		for _i in range(180):
			await get_tree().physics_frame
			if int(dark_mage.Dd2BossAttacks) >= 1:
				break
		assert_int(int(dark_mage.Dd2BossAttacks)).is_greater_equal(1)
		assert_str(str(dark_mage.LastDd2BossAttack)).override_failure_message(
			"Dark Mage first cast should be the AI_109 bolt").is_equal("DarkMageBolt")
		assert_int(int(dark_mage.Dd2BossAttackSoundCount)).is_greater_equal(1)
		assert_int(int(dark_mage.Dd2BossProjectilesSpawned)).is_greater_equal(1)
		assert_bool(int(dark_mage.Dd2BossDustBurstsSpawned) > dust_before).is_true()
		dark_mage.TakeDamage(5, Vector3.ZERO, 0.0, 0)
		assert_int(int(dark_mage.Dd2BossHurtSoundCount)).override_failure_message(
			"Dark Mage should play dd2_dark_mage_hurt").is_greater_equal(1)
		var boss_death_played_before := int(world.SoundManagerNode.PlayedCount)
		dark_mage.Health.Kill()
		assert_int(int(dark_mage.Dd2BossDeathSoundCount)).override_failure_message(
			"Dark Mage should play dd2_dark_mage_death").is_greater_equal(1)
		# Specialized DD2 boss death cue must not be followed by generic NPC_Killed_1.
		assert_bool(str(world.SoundManagerNode.LastSpatialSound).begins_with(
			"dd2_dark_mage_death_")).override_failure_message(
			"Unexpected Dark Mage final death cue: " + str(world.SoundManagerNode.LastSpatialSound)).is_true()
		assert_int(int(world.SoundManagerNode.PlayedCount)).is_equal(
			boss_death_played_before + 1)
	await Helper.dispose_world(self, world)
