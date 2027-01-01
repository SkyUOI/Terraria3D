class_name TestRuinousKillingBarnacleSwarm
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Ruinous Staff (6164) / Killing Deck (5461) / Barnacle Staff
# (5463) / Swarm Grenade (5466) regression suite.

const PX := 0.5 / 16.0
const FORWARD := Vector3.FORWARD

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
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
	player.Health = 1000000
	player.HealthMax = 1000000
	player.Mana = 500
	player.ManaMax = 500
	player.set_physics_process(false)
	player.set_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetDeadCellsBatch2ForTest()
	player.ResetUseCooldownForTest()
	player.ClearWeaponHitImmunityForTest()
	player.UseHeldOverrideForTest = false
	player.AutoReuseAllItemsForTest = false
	if player.SpecialEquip != null:
		player.SpecialEquip.SyncDeadCellsSwarmPetForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _stage_ground(player: CharacterBody3D) -> Camera3D:
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = FORWARD
	player.SetThirdPersonView(false)
	player.velocity = Vector3.ZERO
	for _i in range(3):
		await get_tree().physics_frame
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in [
		"killing_deck_card", "killing_deck_projectile",
		"ruinous_staff_shot", "forbidden_minion_shot",
		"barnacle_shot", "deadcells_barnacle_shot",
		"player_sentry", "summon_minion", "magic_projectile",
		"deadcells_swarm_pet_dust", "barnacle_spawn_dust",
		"barnacle_attach_dust", "barnacle_shot_firing_dust",
		"barnacle_shot_firing_smoke", "ruinous_shot_dust",
		"ruinous_shot_kill_dust", "killing_deck_card_spawn_dust",
		"killing_deck_card_attach_dust", "killing_deck_card_return_dust",
		"killing_deck_card_kill_dust",
		"moon_event_enemy", "enemy", "dropped_item", "vanilla_dust",
	]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _select(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.set_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.DefensePenalty = 0
		dummy.Health.KnockbackResistance = 0.0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _close(actual: float, expected: float, message: String, epsilon: float = 0.003) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func _assert_damage_range(dealt: int, base_damage: int, message: String, allow_crit: bool = false) -> void:
	var normal_ok := dealt >= int(base_damage * 0.85) and dealt <= int(base_damage * 1.15) + 2
	if allow_crit:
		var crit_ok := dealt >= int(base_damage * 0.85) * 2 and dealt <= int(base_damage * 1.15) * 2 + 4
		assert_bool(normal_ok or crit_ok).override_failure_message(
			"%s: expected normal/crit for %d, got %d" % [message, base_damage, dealt]).is_true()
	else:
		assert_bool(normal_ok).override_failure_message(
			"%s: expected normal %d +/-15%%, got %d" % [message, base_damage, dealt]).is_true()

func _first_group_node(group_name: String) -> Node:
	for node in get_tree().get_nodes_in_group(group_name):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			if node.get("Finished") != null and bool(node.get("Finished")):
				continue
			return node
	return null

func _all_group_nodes(group_name: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group_name):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out

func _active_cards(player: CharacterBody3D) -> Array:
	var out: Array = []
	for card in _all_group_nodes("killing_deck_card"):
		if is_instance_valid(card) and not card.is_queued_for_deletion() \
				and bool(card.OwnerPlayer == player) and not bool(card.Finished):
			out.append(card)
	return out

func test_data_assets_localization_mana_and_timings() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage_ground(player)
	await _clear_combat()

	for spec in [
		[1024, 18, 144], [1025, 46, 248], [1026, 30, 72],
		[1027, 38, 170], [1119, 28, 324], [1120, 72, 72],
	]:
		var path := "res://resources/images/Projectile_%d.png" % int(spec[0])
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).is_equal(int(spec[1]))
		assert_int(tex.get_height()).is_equal(int(spec[2]))
	for icon in ["Item_6164", "Item_5461", "Item_5463", "Item_5466"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % icon)
			).override_failure_message("Missing icon " + icon).is_true()
	for buff_icon in ["Buff_356", "Buff_394"]:
		var bpath := "res://resources/images/%s.png" % buff_icon
		assert_bool(ResourceLoader.exists(bpath)).override_failure_message(
			"Missing buff icon " + bpath).is_true()
		var btex: Texture2D = load(bpath)
		assert_int(btex.get_width()).is_equal(32)
		assert_int(btex.get_height()).is_equal(32)

	var parsed: Variant = JSON.parse_string(
		FileAccess.get_file_as_string("res://resources/data/vanilla/items.json"))
	assert_object(parsed).is_not_null()
	if typeof(parsed) == TYPE_DICTIONARY:
		var items: Dictionary = parsed["items"]
		var ruin: Dictionary = items["ForbiddenMinion"]
		assert_int(int(ruin.get("damage", 0))).is_equal(40)
		assert_float(float(ruin.get("knockBack", 0.0))).is_equal_approx(4.0, 0.001)
		assert_bool(bool(ruin.get("autoReuse", false))).is_true()
		assert_str(str(ruin.get("category", ""))).is_equal("Weapon")
		var deck: Dictionary = items["DeadCellsKillingDeck"]
		assert_int(int(deck.get("damage", 0))).is_equal(22)
		assert_float(float(deck.get("knockBack", 0.0))).is_equal_approx(5.0, 0.001)
		assert_bool(bool(deck.get("autoReuse", false))).is_true()
		assert_str(str(deck.get("useSound", ""))).is_equal("Item_7")
		var barnacle: Dictionary = items["DeadCellsBarnacleSummonItem"]
		assert_int(int(barnacle.get("damage", 0))).is_equal(33)
		assert_float(float(barnacle.get("knockBack", 0.0))).is_equal_approx(7.5, 0.001)
		assert_str(str(barnacle.get("icon", ""))).is_equal("Item_5463")
		var swarm: Dictionary = items["DeadCellsSwarmGrenade"]
		assert_str(str(swarm.get("icon", ""))).is_equal("Item_5466")
		assert_str(str(swarm.get("useSound", ""))).is_equal("Item_2")

	var buffs_parsed: Variant = JSON.parse_string(
		FileAccess.get_file_as_string("res://resources/data/vanilla/buffs.json"))
	if typeof(buffs_parsed) == TYPE_DICTIONARY:
		var buffs: Dictionary = buffs_parsed["buffs"]
		assert_bool(buffs.has("DeadCellsSwarmBiter")).is_true()
		assert_bool(buffs.has("ForbiddenMinion")).is_true()
		assert_str(str(buffs["DeadCellsSwarmBiter"].get("name", ""))).is_equal("Swarm Biter")
		assert_str(str(buffs["ForbiddenMinion"].get("name", ""))).is_equal("Forbidden Ruin")

	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in [
			"Items.ItemName.ForbiddenMinion", "Items.ItemTooltip.ForbiddenMinion",
			"Items.ItemName.DeadCellsKillingDeck", "Items.ItemTooltip.DeadCellsKillingDeck",
			"Items.ItemName.DeadCellsBarnacleSummonItem",
			"Items.ItemTooltip.DeadCellsBarnacleSummonItem",
			"Items.ItemName.DeadCellsSwarmGrenade",
			"Items.ItemTooltip.DeadCellsSwarmGrenade",
			"Game.BuffName.DeadCellsSwarmBiter",
			"Game.BuffDescription.DeadCellsSwarmBiter",
			"Game.BuffName.ForbiddenMinion",
			"Game.BuffDescription.ForbiddenMinion",
		]:
			var text := str(TranslationServer.translate(key))
			assert_bool(text != key and not text.is_empty()).override_failure_message(
				"Missing vanilla localization %s (%s)" % [key, locale]).is_true()
	TranslationServer.set_locale(previous_locale)

	assert_int(int(player.GetMagicManaCost("DeadCellsKillingDeck"))).is_equal(8)
	assert_int(int(player.GetMagicManaCost("ForbiddenMinion"))).is_equal(-1)
	assert_int(int(player.GetMagicManaCost("DeadCellsBarnacleSummonItem"))).is_equal(-1)
	assert_int(int(player.GetMagicManaCost("DeadCellsSwarmGrenade"))).is_equal(-1)

	# Ruinous Staff summon useTime 36, buff ForbiddenMinion, Projectile 1119.
	_select(player, "ForbiddenMinion")
	player.Mana = 500
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0, "Ruinous Staff useTime 36 ticks")
	assert_int(int(player.Mana)).is_equal(500)
	assert_int(int(player.ForbiddenRuinStaffCastsForTest)).is_equal(1)
	var ruin_minion = player.FindActiveMinionByKindForTest("ForbiddenMinion")
	assert_object(ruin_minion).override_failure_message(
		"Ruinous Staff should summon ForbiddenMinion").is_not_null()
	if ruin_minion != null:
		ruin_minion.set_physics_process(false)
		assert_int(int(ruin_minion.VanillaProjectileId)).is_equal(1119)
		assert_str(str(ruin_minion.ActiveSpriteName)).is_equal("Projectile_1119")
		assert_str(str(ruin_minion.AiProfile)).is_equal("ForbiddenRuinBarrage")
		assert_int(int(ruin_minion.MinionSlotCost)).is_equal(1)
		assert_int(int(ruin_minion.BaseDamage)).is_equal(40)
		var rsprite = ruin_minion.get_node_or_null("ClassicMinionSprite")
		assert_object(rsprite).is_not_null()
		if rsprite != null:
			assert_str(str(rsprite.SpriteName)).is_equal("Projectile_1119")
			assert_int(int(rsprite.TotalFrames)).is_equal(9)
		assert_bool(player.HasBuff("ForbiddenMinion")).is_true()
	await _clear_combat()
	player.SyncForbiddenMinionBuffForTest()
	assert_bool(player.HasBuff("ForbiddenMinion")).is_false()

	# Killing Deck timing/mana/projectile data.
	_select(player, "DeadCellsKillingDeck")
	player.Mana = 500
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 20.0 / 60.0, "Killing Deck useTime 20 ticks")
	_close(float(player.LastSwingDuration), 20.0 / 60.0, "Killing Deck useAnimation 20 ticks")
	assert_int(int(player.Mana)).is_equal(492)
	assert_int(int(player.KillingDeckCastsForTest)).is_equal(1)
	var cards := _active_cards(player)
	assert_int(cards.size()).is_equal(1)
	if cards.size() == 1:
		var card = cards[0]
		card.set_physics_process(false)
		assert_int(int(card.ProjectileId)).is_equal(1024)
		assert_int(int(card.Ai0)).is_equal(0)
		assert_float(absf(float(card.CurveParam))).is_equal_approx(0.4, 0.001)
		_close(float(card.VelocityPxPerUpdate.length()), 12.0, "Killing Deck shootSpeed 12 px/update", 0.01)
		var csprite = card.get_node_or_null("KillingDeckCardSprite")
		assert_object(csprite).is_not_null()
		if csprite != null:
			assert_str(str(csprite.SpriteName)).is_equal("Projectile_1024")
			assert_int(int(csprite.TotalFrames)).is_equal(8)
	await _clear_combat()

	# Barnacle Staff useTime 30, sentry 1025 and sprite sheet.
	_select(player, "DeadCellsBarnacleSummonItem")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 30.0 / 60.0, "Barnacle Staff useTime 30 ticks")
	var sentries := _all_group_nodes("player_sentry")
	assert_int(sentries.size()).is_equal(1)
	if sentries.size() == 1:
		var sentry = sentries[0]
		sentry.set_physics_process(false)
		assert_str(str(sentry.SentryKind)).is_equal("Barnacle")
		assert_str(str(sentry.ItemId)).is_equal("DeadCellsBarnacleSummonItem")
		assert_str(str(sentry.name)).is_equal("BarnacleSentry")
		assert_int(int(sentry.BaseDamage)).is_equal(33)
		var bsprite = sentry.get_node_or_null("BarnacleSentrySprite")
		assert_object(bsprite).is_not_null()
		if bsprite != null:
			assert_str(str(bsprite.SpriteName)).is_equal("Projectile_1025")
			assert_int(int(bsprite.TotalFrames)).is_equal(4)
	await _clear_combat()

	# Swarm Grenade useTime 20, Buff 356, use sound and count.
	_select(player, "DeadCellsSwarmGrenade")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 20.0 / 60.0, "Swarm Grenade useTime 20 ticks")
	assert_int(int(player.DeadCellsSwarmGrenadeUseCountForTest)).is_equal(1)
	assert_bool(player.HasBuff("DeadCellsSwarmBiter")).is_true()

	await Helper.dispose_world(self, world)

func test_ruinous_staff_forbidden_minion_and_shot_burst() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage_ground(player)
	await _clear_combat()

	var dummy = _spawn_dummy(world, player.global_position + FORWARD * 5.0 + Vector3.UP * 0.05)
	_select(player, "ForbiddenMinion")
	player.UseSelectedItem()
	var minion = player.FindActiveMinionByKindForTest("ForbiddenMinion")
	assert_object(minion).is_not_null()
	if minion == null:
		await Helper.dispose_world(self, world)
		return
	minion.set_physics_process(false)
	minion.VanillaRandomRollOverrideForTest = 0
	assert_int(int(minion.ForbiddenInitialAi0)).is_equal(45)
	assert_int(int(minion.ForbiddenAi0)).is_equal(45)
	assert_bool(player.HasBuff("ForbiddenMinion")).is_true()
	# SpawnMinionOnCursor item 6164 sets ai0=45: 45 ticks of hover before the first cycle.
	minion.StepTicksForTest(1)
	assert_int(int(minion.ForbiddenAi0)).is_equal(44)
	assert_int(int(minion.ForbiddenAimStartCount)).is_equal(0)
	minion.StepTicksForTest(43)
	assert_int(int(minion.ForbiddenAi0)).is_equal(1)
	minion.StepTicksForTest(1)
	assert_int(int(minion.ForbiddenAi0)).is_equal(150)
	assert_int(int(minion.ForbiddenAimStartCount)).is_equal(1)
	assert_str(str(minion.CurrentTargetTypeId)).is_equal(str(dummy.TypeId))
	assert_int(int(minion.ForbiddenGroupTotalForTest)).is_equal(1)
	assert_int(int(minion.ForbiddenGroupIndexForTest)).is_equal(0)
	assert_bool(float(minion.ForbiddenVelocityPx.length()) <= 16.01).is_true()
	assert_bool(float(minion.ForbiddenHoverTargetDistancePx) > 0.0).is_true()

	# ai0 150 -> 124 at update 27: windup frame 5 begins.
	minion.StepTicksForTest(26)
	assert_int(int(minion.ForbiddenAi0)).is_equal(124)
	assert_int(int(minion.ForbiddenFrame)).is_equal(5)
	assert_int(int(minion.ForbiddenShotCount)).is_equal(0)
	assert_bool(int(minion.ForbiddenWindupTicksObserved) >= 20).is_true()

	# ai0 124 -> 121, then 120 fires Projectile 1120 and recoils.
	minion.StepTicksForTest(3)
	assert_int(int(minion.ForbiddenAi0)).is_equal(121)
	assert_int(int(minion.ForbiddenShotCount)).is_equal(0)
	minion.StepTicksForTest(1)
	assert_int(int(minion.ForbiddenShotCount)).is_equal(1)
	assert_int(int(minion.ForbiddenLastAttackRoll)).is_equal(105)
	assert_int(int(minion.ForbiddenAi0)).is_equal(75)
	assert_bool(bool(minion.LastForbiddenShotFiredTowardTarget)).is_true()
	assert_str(str(minion.LastForbiddenShotTargetTypeId)).is_equal(str(dummy.TypeId))
	assert_int(int(player.RuinousStaffShotsFiredForTest)).is_equal(1)
	var shot = _first_group_node("ruinous_staff_shot")
	assert_object(shot).override_failure_message("Expected Ruinous Staff Projectile 1120").is_not_null()
	if shot != null:
		shot.set_physics_process(false)
		assert_int(int(shot.ProjectileId)).is_equal(1120)
		assert_int(int(shot.Damage)).is_equal(40)
		assert_float(float(shot.Knockback)).is_equal_approx(4.0, 0.001)
		var shot_dir: Vector3 = shot.VelocityPxPerUpdate
		assert_bool(shot_dir.length() > 0.1 and shot_dir.length() <= 32.01).is_true()
		var to_dummy: Vector3 = dummy.global_position + Vector3.UP * 0.6 - shot.global_position
		assert_bool(shot_dir.normalized().dot(to_dummy.normalized()) > 0.8).override_failure_message(
			"1120 initial velocity should point toward target (MoveTowards 32 px)").is_true()
		assert_bool(minion.ForbiddenVelocityPx.dot(shot_dir) < 0.0).override_failure_message(
			"1119 recoil velocity = -vector * 0.3").is_true()
		shot.queue_free()

	# Direct hit + 112px kill AoE on a second target; hit target keeps immunity.
	await get_tree().process_frame
	var shot2 = load("res://src/items/RuinousStaffShot.cs").new()
	shot2.OwnerPlayer = player
	shot2.Damage = 40
	shot2.Knockback = 4.0
	shot2.VelocityPxPerUpdate = FORWARD * 2.0
	world.add_child(shot2)
	shot2.global_position = player.global_position + Vector3(0.0, 8.0, 0.0)
	shot2.set_physics_process(false)
	var dummy1 = _spawn_dummy(world, shot2.global_position - Vector3.UP * 0.7)
	var dummy2 = _spawn_dummy(world, shot2.global_position + Vector3(0.8, -0.7, 0.0))
	var hp1 := int(dummy1.Health.CurrentHealth)
	var hp2 := int(dummy2.Health.CurrentHealth)
	shot2.StepTicksForTest(1)
	assert_bool(bool(shot2.Finished)).is_true()
	assert_int(int(shot2.KillBursts)).is_equal(1)
	assert_int(int(shot2.KillBurstHits)).is_equal(1)
	assert_int(int(shot2.HitsRegistered)).is_equal(2)
	var dealt1 := hp1 - int(dummy1.Health.CurrentHealth)
	var dealt2 := hp2 - int(dummy2.Health.CurrentHealth)
	_assert_damage_range(dealt1, 40, "1120 direct hit")
	_assert_damage_range(dealt2, 40, "1120 112px kill burst AoE")
	await get_tree().process_frame

	# FastThenSlow drag 0.97/update and scale decay + kill AoE near expiry.
	var shot_fast = load("res://src/items/RuinousStaffShot.cs").new()
	shot_fast.OwnerPlayer = player
	shot_fast.Damage = 40
	shot_fast.VelocityPxPerUpdate = FORWARD * 32.0
	world.add_child(shot_fast)
	shot_fast.global_position = player.global_position + Vector3(0.0, 20.0, 0.0)
	shot_fast.set_physics_process(false)
	shot_fast.StepTicksForTest(1)
	_close(float(shot_fast.VelocityPxPerUpdate.length()), 32.0 * 0.97 * 0.97,
		"1120 FastThenSlow 0.97 drag per update", 0.05)
	assert_bool(int(shot_fast.DustBurstsSpawned) >= 2).is_true()
	shot_fast.StepTicksForTest(40)
	assert_bool(bool(shot_fast.Finished)).is_true()
	assert_bool(int(shot_fast.KillBursts) >= 1).is_true()

	# Zero-velocity scale decay below 0.1 triggers Kill AoE.
	var shot_slow = load("res://src/items/RuinousStaffShot.cs").new()
	shot_slow.OwnerPlayer = player
	shot_slow.Damage = 40
	shot_slow.VelocityPxPerUpdate = Vector3.ZERO
	world.add_child(shot_slow)
	shot_slow.global_position = player.global_position + Vector3(0.0, 25.0, 0.0)
	shot_slow.set_physics_process(false)
	shot_slow.StepTicksForTest(1)
	_close(float(shot_slow.ShotScale), 0.99, "1120 slow scale decay 0.005/update", 0.001)
	shot_slow.StepTicksForTest(40)
	assert_bool(bool(shot_slow.Finished)).is_true()

	await _clear_combat()
	player.SyncForbiddenMinionBuffForTest()
	assert_bool(player.HasBuff("ForbiddenMinion")).is_false()
	await Helper.dispose_world(self, world)

func test_killing_deck_cycle_fan_attach_recall_and_card_kinematics() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage_ground(player)
	await _clear_combat()

	# Cast 0: one forward card.
	_select(player, "DeadCellsKillingDeck")
	player.Mana = 500
	player.UseSelectedItem()
	assert_int(int(player.KillingDeckLastFireTypeForTest)).is_equal(0)
	assert_int(int(player.KillingCardFireTypeForTest)).is_equal(1)
	assert_int(int(player.KillingDeckCardsSpawnedForTest)).is_equal(1)
	var cards0 := _active_cards(player)
	assert_int(cards0.size()).is_equal(1)
	for c in cards0:
		c.set_physics_process(false)

	# Card kinematics: update 1 dust, then after 60 updates drag 0.98 + gravity 0.35.
	var kin = cards0[0] if cards0.size() > 0 else null
	if kin != null:
		kin.global_position = player.global_position + Vector3(0.0, 30.0, 0.0)
		kin.VelocityPxPerUpdate = FORWARD * 12.0
		kin.CurveParam = 0.4
		var initial_v: Vector3 = kin.VelocityPxPerUpdate
		kin.StepTicksForTest(1)
		assert_bool(int(kin.DustBurstCount) >= 1).is_true()
		assert_bool(int(kin.DustParticleCount) >= 6).is_true()
		assert_bool(kin.VelocityPxPerUpdate.distance_to(initial_v) > 0.01).is_true()
		assert_bool(int(kin.Alpha) <= 205).is_true()
		kin.global_position = player.global_position + Vector3(0.0, 30.0, 0.0)
		kin.VelocityPxPerUpdate = FORWARD * 12.0
		kin.CurveParam = 0.0
		kin.StepTicksForTest(31)
		assert_bool(kin.VelocityPxPerUpdate.y < -0.5).override_failure_message(
			"AI_113 gravity Y += 0.35 after 60 updates").is_true()
		var speed_now := Vector2(kin.VelocityPxPerUpdate.x, kin.VelocityPxPerUpdate.z).length()
		assert_bool(speed_now < 12.0).override_failure_message(
			"AI_113 horizontal drag 0.98 after 60 updates").is_true()
	await _clear_combat()

	# Cast 1: forward + reverse (2 cards).
	player.ResetDeadCellsBatch2ForTest()
	_select(player, "DeadCellsKillingDeck")
	player.Mana = 500
	player.UseSelectedItem()
	assert_int(int(player.KillingDeckLastFireTypeForTest)).is_equal(0)
	var before_count := _active_cards(player).size()
	assert_int(before_count).is_equal(1)
	for c in _active_cards(player):
		c.set_physics_process(false)
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(player.KillingDeckLastFireTypeForTest)).is_equal(1)
	var cards1 := _active_cards(player)
	assert_int(cards1.size()).is_equal(3)
	for c in cards1:
		c.set_physics_process(false)
	var saw_forward := false
	var saw_reverse := false
	for c in cards1:
		var vn: Vector3 = c.VelocityPxPerUpdate.normalized()
		if vn.dot(FORWARD) > 0.99:
			saw_forward = true
		if vn.dot(-FORWARD) > 0.99:
			saw_reverse = true
	assert_bool(saw_forward and saw_reverse).override_failure_message(
		"fireType 1 should spawn forward and reverse cards").is_true()
	await _clear_combat()

	# Cast 2: 6-card fan spanning PI/4 with alternating curve signs.
	player.ResetDeadCellsBatch2ForTest()
	_select(player, "DeadCellsKillingDeck")
	player.Mana = 500
	player.UseSelectedItem()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var ids_before_cast := {}
	for c in _active_cards(player):
		ids_before_cast[c.get_instance_id()] = true
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(player.KillingDeckLastFireTypeForTest)).is_equal(2)
	var cards2 := _active_cards(player)
	assert_int(cards2.size()).is_equal(9)
	for c in cards2:
		c.set_physics_process(false)
	var fan_cards: Array = []
	for c in cards2:
		if not ids_before_cast.has(c.get_instance_id()):
			fan_cards.append(c)
	assert_int(fan_cards.size()).is_equal(6)
	if fan_cards.size() == 6:
		var min_angle := 999.0
		var max_angle := -999.0
		for i in range(fan_cards.size()):
			var fc = fan_cards[i]
			fc.set_physics_process(false)
			assert_float(absf(float(fc.CurveParam))).is_equal_approx(0.4, 0.001)
			if i == 0:
				_close(float(fc.CurveParam), -0.4, "first fan card curve -0.4", 0.001)
			var vn: Vector3 = fc.VelocityPxPerUpdate.normalized()
			var angle := atan2(vn.x, -vn.z)
			min_angle = minf(min_angle, angle)
			max_angle = maxf(max_angle, angle)
		_close(min_angle, -PI / 8.0, "fan left offset -PI/8", 0.03)
		_close(max_angle, PI / 8.0, "fan right offset +PI/8", 0.03)
	assert_int(int(player.Mana)).is_equal(476)

	# Recall (fireType 3): all cards set ai0=2, velocity=0, clear immunity, burst 1.5x.
	var target_card = fan_cards[0] if fan_cards.size() > 0 else cards2[0]
	var recall_dummy = _spawn_dummy(world,
		target_card.global_position - Vector3.UP * 0.7 + Vector3(0.0, 4.0, 0.0))
	target_card.global_position = recall_dummy.global_position + Vector3.UP * 0.7
	var recall_hp := int(recall_dummy.Health.CurrentHealth)
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(player.KillingDeckLastFireTypeForTest)).is_equal(3)
	assert_int(int(player.KillingCardFireTypeForTest)).is_equal(0)
	assert_bool(int(player.KillingDeckCardsRecalledForTest) >= 9).is_true()
	assert_bool(int(player.KillingDeckRecallCastsForTest) >= 1).is_true()
	for c in cards2:
		assert_int(int(c.Ai0)).is_equal(2)
		assert_bool(c.VelocityPxPerUpdate.length() < 0.001).is_true()
		assert_bool(int(c.BurstCount) >= 1).is_true()
	var recall_dealt := recall_hp - int(recall_dummy.Health.CurrentHealth)
	_assert_damage_range(recall_dealt, int(int(target_card.Damage) * 1.5),
		"Recall burst 1.5x damage")
	assert_bool(bool(target_card.HasImmunityTo(recall_dummy))).is_true()
	await _clear_combat()

	# Stuck card: initial hit 1x, 5s timeout burst 1.5x, then return & kill.
	player.ResetDeadCellsBatch2ForTest()
	_select(player, "DeadCellsKillingDeck")
	player.Mana = 500
	player.UseSelectedItem()
	var stuck_cards := _active_cards(player)
	assert_int(stuck_cards.size()).is_equal(1)
	if stuck_cards.size() == 1:
		var card = stuck_cards[0]
		card.set_physics_process(false)
		card.CritChance = 0
		var dummy = _spawn_dummy(world, player.global_position + FORWARD * 2.0 + Vector3.UP * 0.05)
		card.global_position = dummy.global_position + Vector3.UP * 0.7
		card.VelocityPxPerUpdate = Vector3.ZERO
		var hp := int(dummy.Health.CurrentHealth)
		card.StepTicksForTest(1)
		assert_int(int(card.Ai0)).is_equal(1)
		assert_int(int(card.HitsDealt)).is_equal(1)
		assert_str(str(card.AttachedTargetTypeId)).is_equal(str(dummy.TypeId))
		assert_bool(bool(card.HasImmunityTo(dummy))).is_true()
		var initial_dealt := hp - int(dummy.Health.CurrentHealth)
		_assert_damage_range(initial_dealt, int(card.Damage), "Killing card initial attach hit")
		# During ai0==1 no further damage; attached sprite frame 0.
		hp = int(dummy.Health.CurrentHealth)
		card.StepTicksForTest(1)
		assert_int(int(card.Frame)).is_equal(0)
		assert_int(int(card.HitsDealt)).is_equal(1)
		assert_int(int(dummy.Health.CurrentHealth)).is_equal(hp)
		# 600 updates at 2 updates/tick = 300 ticks timeout -> ai0=2, 1.5x burst.
		card.StepTicksForTest(297)
		assert_int(int(card.Ai0)).is_equal(1)
		card.StepTicksForTest(2)
		assert_int(int(card.Ai0)).is_equal(2)
		assert_bool(int(card.BurstCount) >= 1).is_true()
		var burst_dealt := hp - int(dummy.Health.CurrentHealth)
		_assert_damage_range(burst_dealt, int(int(card.Damage) * 1.5),
			"Attached card timeout burst 1.5x")
		card.StepTicksForTest(40)
		assert_bool(bool(card.Finished)).override_failure_message(
			"Returning card should kill on reaching player").is_true()
		assert_bool(int(card.SoundCount) >= 1).is_true()

	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_barnacle_sentry_ceiling_firing_and_shot() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage_ground(player)
	await _clear_combat()

	# Use the real staff entry point once to validate cursor spawn + slot.
	_select(player, "DeadCellsBarnacleSummonItem")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 30.0 / 60.0, "Barnacle Staff useTime 30 ticks")
	var sentries := _all_group_nodes("player_sentry")
	assert_int(sentries.size()).is_equal(1)
	if sentries.size() != 1:
		await Helper.dispose_world(self, world)
		return
	var sentry = sentries[0]
	sentry.set_physics_process(false)
	sentry.BarnacleAttachedFrameRollOverrideForTest = 1
	assert_str(str(sentry.SentryKind)).is_equal("Barnacle")
	assert_str(str(sentry.ItemId)).is_equal("DeadCellsBarnacleSummonItem")
	assert_str(str(sentry.name)).is_equal("BarnacleSentry")
	assert_int(int(sentry.BaseDamage)).is_equal(33)
	assert_int(int(sentry.BarnacleFrame)).is_equal(3)
	assert_bool(bool(sentry.BarnacleAttached)).is_false()

	# Spawn state and upward acceleration when solid ground is within 15 tiles.
	sentry.global_position = player.global_position + Vector3(0.0, 1.0, 0.0)
	sentry.StepBarnacleTicksForTest(1)
	assert_bool(bool(sentry.BarnacleInitialized)).is_true()
	assert_bool(int(sentry.BarnacleDustBursts) >= 1).is_true()
	_close(float(sentry.BarnacleVelocityPx.y), 0.1, "Barnacle ai0=0 upward accel 0.1/tick", 0.001)
	var start_y: float = sentry.global_position.y
	sentry.StepBarnacleTicksForTest(9)
	_close(float(sentry.BarnacleVelocityPx.y), 1.0, "Barnacle upward speed after 10 ticks", 0.001)
	assert_bool(sentry.global_position.y > start_y).is_true()

	# No target: localAI0 holds at 50 and never fires.
	for _i in range(55):
		sentry.StepBarnacleTicksForTest(1)
	assert_int(int(sentry.BarnacleLocalAi0)).is_equal(50)
	assert_int(int(sentry.BarnacleShotsFired)).is_equal(0)
	assert_int(int(sentry.AttacksPerformed)).is_equal(0)

	# Target present: next tick fires Projectile 1026 from center - 10px Y.
	var sentry_pos: Vector3 = sentry.global_position
	var dummy = _spawn_dummy(world, sentry_pos + Vector3(2.0, -0.4, 0.0), 500000)
	sentry.StepBarnacleTicksForTest(1)
	assert_int(int(sentry.BarnacleShotsFired)).is_equal(1)
	assert_int(int(sentry.AttacksPerformed)).is_equal(1)
	assert_int(int(sentry.BarnacleLocalAi0)).is_equal(0)
	var shot = _first_group_node("barnacle_shot")
	assert_object(shot).override_failure_message("Expected Barnacle Projectile 1026").is_not_null()
	if shot != null:
		assert_str(str(shot.name)).is_equal("BarnacleShot1026")
		assert_str(str(shot.SpriteName)).is_equal("Projectile_1026")
		assert_int(int(shot.SpriteFrames)).is_equal(4)
		assert_int(int(shot.Damage)).is_equal(33)
		assert_str(str(shot.HitBuffId)).is_equal("OnFire")
		assert_float(float(shot.HitBuffSeconds)).is_equal_approx(5.0, 0.001)
		assert_float(float(shot.HitBuffSecondsMax)).is_equal_approx(10.0, 0.001)
		_close(float(shot.Velocity.length()), 12.0 * PX * 60.0 * 3.0,
			"1026 speed 12 px/update with extraUpdates 2", 0.1)
		assert_float(float(shot.LifeSeconds)).is_equal_approx(20.0, 0.001)
		assert_float(float(shot.Knockback)).is_equal_approx(7.5, 0.001)
		assert_int(int(shot.FinishDustCount)).is_equal(20)
		assert_str(str(shot.FinishSoundName)).is_equal("Item_167")
	var hit_ok := false
	for _i in range(90):
		await get_tree().physics_frame
		if dummy != null and int(dummy.Health.CurrentHealth) < 500000 \
				and bool(dummy.HasDebuff("OnFire")):
			hit_ok = true
			break
	assert_bool(hit_ok).override_failure_message(
		"Barnacle Projectile 1026 should damage dummy and apply OnFire 5-10s").is_true()
	if dummy != null and hit_ok:
		assert_float(float(dummy.GetDebuffRemaining("OnFire"))).is_between(4.0, 10.0)
	await _clear_combat()

	# Ceiling attach: build a 5x5 stone ceiling 4 voxels above the player,
	# spawn a barnacle under it, let it rise and stick with frames 0..2.
	var local_player: Vector3 = world.Terrain.to_local(player.global_position)
	var base_cell := Vector3i(floori(local_player.x), floori(local_player.y), floori(local_player.z))
	for dx in range(-2, 3):
		for dz in range(-2, 3):
			world.SetVoxelForTest(base_cell + Vector3i(dx, 5, dz), "Stone")
	player.ResetUseCooldownForTest()
	_select(player, "DeadCellsBarnacleSummonItem")
	var ceiling_sentry = player.SpawnPlayerSentryAt("DeadCellsBarnacleSummonItem", 33,
		player.global_position + Vector3(0.0, 1.0, 0.0) + FORWARD * 0.0)
	assert_object(ceiling_sentry).is_not_null()
	if ceiling_sentry != null:
		ceiling_sentry.set_physics_process(false)
		ceiling_sentry.BarnacleAttachedFrameRollOverrideForTest = 1
		for _i in range(80):
			ceiling_sentry.StepBarnacleTicksForTest(1)
			if bool(ceiling_sentry.BarnacleAttached):
				break
		assert_bool(bool(ceiling_sentry.BarnacleAttached)).override_failure_message(
			"Barnacle 1025 should rise and attach to the stone ceiling").is_true()
		assert_int(int(ceiling_sentry.BarnacleAttachCount)).is_equal(1)
		assert_bool(int(ceiling_sentry.BarnacleSoundCount) >= 1).is_true()
		assert_bool(int(ceiling_sentry.BarnacleFrame) >= 0 and int(ceiling_sentry.BarnacleFrame) <= 2).is_true()
		assert_int(int(ceiling_sentry.BarnacleFrame)).is_equal(1)
		var attached_pos: Vector3 = ceiling_sentry.global_position
		ceiling_sentry.StepBarnacleTicksForTest(1)
		_close(ceiling_sentry.global_position.distance_to(attached_pos), 0.0,
			"Attached barnacle holds position with zero velocity", 0.001)
		# Remove ceiling: support gone -> ai0=0, frame 3.
		var clear_tool = world.Terrain.get_voxel_tool()
		for dx in range(-2, 3):
			for dz in range(-2, 3):
				clear_tool.set_voxel(base_cell + Vector3i(dx, 5, dz), 0)
		ceiling_sentry.global_position = attached_pos
		ceiling_sentry.StepBarnacleTicksForTest(1)
		assert_bool(bool(ceiling_sentry.BarnacleAttached)).is_false()
		assert_int(int(ceiling_sentry.BarnacleDetachCount)).is_equal(1)
		assert_int(int(ceiling_sentry.BarnacleFrame)).is_equal(3)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_swarm_grenade_pet_follow_frame_teleport_and_buff() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage_ground(player)
	await _clear_combat()

	assert_bool(bool(player.SpecialEquip.DeadCellsSwarmPetVisible)).is_false()
	assert_bool(player.HasBuff("DeadCellsSwarmBiter")).is_false()

	_select(player, "DeadCellsSwarmGrenade")
	player.UseSelectedItem()
	assert_int(int(player.DeadCellsSwarmGrenadeUseCountForTest)).is_equal(1)
	assert_bool(player.HasBuff("DeadCellsSwarmBiter")).is_true()
	player.SpecialEquip.SyncDeadCellsSwarmPetForTest()
	assert_bool(bool(player.SpecialEquip.DeadCellsSwarmPetVisible)).is_true()
	assert_str(str(player.SpecialEquip.DeadCellsSwarmPetSpriteName)).is_equal("Projectile_1027")
	assert_int(int(player.SpecialEquip.DeadCellsSwarmPetFrameCount)).is_equal(5)
	assert_str(str(player.SpecialEquip.SwarmBiterPetSpriteName)).is_equal("Projectile_1027")
	var pet_sprite = player.SpecialEquip.get_node_or_null("DeadCellsSwarmPet")
	assert_object(pet_sprite).is_not_null()
	if pet_sprite == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(pet_sprite.SpriteName)).is_equal("Projectile_1027")
	assert_int(int(pet_sprite.TotalFrames)).is_equal(5)

	# Follow movement: starts near player, advances toward -28px behind and settles.
	player.SpecialEquip.AdvanceDeadCellsSwarmPetForTest(60)
	var pet_pos: Vector3 = player.SpecialEquip.DeadCellsSwarmPetPosition
	var flat_dist: float = Vector2(pet_pos.x - player.global_position.x,
		pet_pos.z - player.global_position.z).length()
	assert_bool(flat_dist < 2.0).override_failure_message(
		"Swarm pet should follow owner within a compact trailing radius").is_true()
	assert_bool(bool(player.SpecialEquip.DeadCellsSwarmPetGrounded)).is_true()
	assert_int(int(player.SpecialEquip.DeadCellsSwarmPetFrame)).is_between(0, 4)
	assert_int(int(player.SpecialEquip.DeadCellsSwarmPetTicks)).is_equal(60)

	# Dropped from height: first tick frame 0 (pre-gravity vy==0), then falling frame 4.
	pet_sprite.global_position = player.global_position + Vector3(0.0, 5.0, 0.0)
	player.SpecialEquip.AdvanceDeadCellsSwarmPetForTest(1)
	player.SpecialEquip.AdvanceDeadCellsSwarmPetForTest(1)
	assert_int(int(player.SpecialEquip.DeadCellsSwarmPetFrame)).is_equal(4)
	assert_bool(float(player.SpecialEquip.DeadCellsSwarmPetVelocityPx.y) < -0.7).is_true()
	assert_bool(absf(float(player.SpecialEquip.DeadCellsSwarmPetTilt)) > 0.001).is_true()

	# Far pet: ai0=1, velocity stops, alpha 255 + 25 Dust 282 ring; next settled
	# tick teleports to player bottom and resets ai0=0.
	var dust_before := int(player.SpecialEquip.DeadCellsSwarmPetDustBursts)
	var particles_before := int(player.SpecialEquip.DeadCellsSwarmPetDustParticles)
	pet_sprite.global_position = player.global_position + Vector3(20.0, 0.0, 0.0)
	player.SpecialEquip.AdvanceDeadCellsSwarmPetForTest(1)
	assert_int(int(player.SpecialEquip.DeadCellsSwarmPetAi0)).is_equal(1)
	assert_float(float(player.SpecialEquip.DeadCellsSwarmPetVelocityPx.length())).is_equal_approx(0.0, 0.001)
	assert_int(int(player.SpecialEquip.DeadCellsSwarmPetAlpha)).is_equal(255)
	assert_int(int(player.SpecialEquip.DeadCellsSwarmPetDustBursts)).is_equal(dust_before + 1)
	assert_int(int(player.SpecialEquip.DeadCellsSwarmPetDustParticles)).is_equal(
		particles_before + 25)
	player.SpecialEquip.AdvanceDeadCellsSwarmPetForTest(1)
	assert_int(int(player.SpecialEquip.DeadCellsSwarmPetTeleports)).is_equal(1)
	assert_int(int(player.SpecialEquip.DeadCellsSwarmPetAi0)).is_equal(0)
	var tele_pos: Vector3 = player.SpecialEquip.DeadCellsSwarmPetPosition
	assert_bool(tele_pos.distance_to(player.global_position + Vector3.UP * 13.0 * PX) < 0.2
		).override_failure_message("Teleport should place pet at player bottom").is_true()
	assert_int(int(player.SpecialEquip.DeadCellsSwarmPetDustBursts)).is_equal(dust_before + 2)

	# Removing the item hides the pet and removes Buff 356.
	player.ClearMainInventory()
	player.SpecialEquip.SyncDeadCellsSwarmPetForTest()
	assert_bool(bool(player.SpecialEquip.DeadCellsSwarmPetVisible)).is_false()
	assert_bool(player.HasBuff("DeadCellsSwarmBiter")).is_false()

	await _clear_combat()
	await Helper.dispose_world(self, world)
