class_name TestFlintLightningMushroomClay
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Flint / Lightning Strike / Mushroom Staff / Clay Bud Staff batch:
# - Flint (5462): channel noMelee melee useStyle 1 useTime/Animation 15, damage 70,
#   KB 5, shoot 1040, shootSpeed 4, glowMask 355. AI_198 charges ai1 (sound
#   DeadCellsFlintCharge at 30, 1/10 Dust 228), release spawns Projectile 1043
#   (damage*1.78, ai0=direction, ai1=6, ai2=1) and at ai1>=30 Projectile 1041
#   ground spikes via EmitSpikes (ai0=-2*i, ai1=1+0.04*i+rand*0.2, step 2 tiles,
#   max 13), which use aiStyle 157 fade/scale, 8-frame 200x48 sheet and
#   DeadCellsFlintWave sound. 1043 uses aiStyle 190 cone 94*scale px, 45 degree
#   half-angle, 2 penetrate, local immunity -1, 6 updates.
# - Lightning Strike (6155): DefaultToStaff(1117,8,55,30) + SetWeaponValues
#   (150,10,10), magic mana 30 useTime/Animation 55, autoReuse, useSound Item_43.
#   Projectile 1117: 30 ticks, 12px target lock scan, 32px/tick homing, windup
#   sound NPCHit34 at tick 4, Kill generates LightningStrikeWeapon main bolt
#   (length 750, step 8, SolidTileCollision false), 64px explosion rect + bolt
#   16x16 point hitbox, damage*0.8, OnFire3 + BlueLightning for 4-7s each.
# - Mushroom Staff 5456 (DeadCellsMushroomBoiSummonItem): summon damage 8
#   useTime/Animation 36, shoot 1022, buff 355, minionSlots 1, local immunity
#   18, 16-frame 42x44 sheet; 800px scan, special leap charge 15 ticks at
#   >160px target height and Projectile 1044 explosion (damage*1.33, KB*3).
# - Clay Bud Staff 6161 (ClayPotMinion): summon damage 5 useTime/Animation 36,
#   shoot 1118, buff 393, minionSlots 1, local immunity 30, 20-frame 38x48
#   sheet; 500px scan, ai0==2 20x20 hitbox offset direction*8px.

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
	player.ResetFlintLightningDeadCellsForTest()
	player.ResetUseCooldownForTest()
	player.ClearWeaponHitImmunityForTest()
	player.UseHeldOverrideForTest = false
	player.AutoReuseAllItemsForTest = false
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
	# Keep the player on the settled spawn voxel floor so ground-surface and
	# minion physics tests run against real terrain.
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = FORWARD
	player.SetThirdPersonView(false)
	player.velocity = Vector3.ZERO
	for _i in range(3):
		await get_tree().physics_frame
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in [
		"deadcells_flint_held", "deadcells_flint_spike",
		"deadcells_flint_slash", "deadcells_flint_projectile",
		"lightning_strike_projectile", "lightning_strike_effect",
		"lightning_strike_dust", "deadcells_flint_dust",
		"deadcells_mushroom_explosion", "deadcells_mushroom_dust",
		"deadcells_mushroom_alert", "summon_minion",
		"moon_event_enemy", "enemy", "dropped_item",
		"magic_projectile", "vanilla_dust",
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

func test_data_assets_localization_mana_and_timings() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage_ground(player)
	await _clear_combat()

	# Authentic vanilla assets.
	for spec in [
		[1022, 42, 704], [1118, 38, 960], [1040, 36, 36],
		[1041, 200, 384], [1043, 170, 680], [1117, 120, 120],
	]:
		var path := "res://resources/images/Projectile_%d.png" % int(spec[0])
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).is_equal(int(spec[1]))
		assert_int(tex.get_height()).is_equal(int(spec[2]))
	for icon in ["Item_5462", "Item_6155", "Item_5456", "Item_6161"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % icon)
			).override_failure_message("Missing icon " + icon).is_true()
	for buff_icon in ["Buff_355", "Buff_393", "Buff_399"]:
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
		var flint: Dictionary = items["DeadCellsFlint"]
		assert_int(int(flint.get("damage", 0))).is_equal(70)
		assert_float(float(flint.get("knockBack", 0.0))).is_equal_approx(5.0, 0.001)
		assert_bool(bool(flint.get("channel", false))).is_true()
		assert_bool(bool(flint.get("autoReuse", false))).is_true()
		var lightning: Dictionary = items["LightningStrike"]
		assert_int(int(lightning.get("damage", 0))).is_equal(150)
		assert_int(int(lightning.get("critBonus", 0))).is_equal(10)
		assert_float(float(lightning.get("knockBack", 0.0))).is_equal_approx(10.0, 0.001)
		assert_bool(bool(lightning.get("autoReuse", false))).is_true()
		var mushroom: Dictionary = items["DeadCellsMushroomBoiSummonItem"]
		assert_int(int(mushroom.get("damage", 0))).is_equal(8)
		assert_float(float(mushroom.get("knockBack", 0.0))).is_equal_approx(2.0, 0.001)
		var clay: Dictionary = items["ClayPotMinion"]
		assert_int(int(clay.get("damage", 0))).is_equal(5)
		assert_float(float(clay.get("knockBack", 0.0))).is_equal_approx(2.0, 0.001)

	var buffs_parsed: Variant = JSON.parse_string(
		FileAccess.get_file_as_string("res://resources/data/vanilla/buffs.json"))
	if typeof(buffs_parsed) == TYPE_DICTIONARY:
		var buffs: Dictionary = buffs_parsed["buffs"]
		assert_bool(buffs.has("DeadCellsMushroomBoiMinion")).is_true()
		assert_bool(buffs.has("ClayPotMinion")).is_true()
		assert_bool(buffs.has("BlueLightning")).is_true()
		assert_str(str(buffs["DeadCellsMushroomBoiMinion"].get("name", ""))).is_equal("Mushroom Boi!")
		assert_str(str(buffs["ClayPotMinion"].get("name", ""))).is_equal("Clay Bud")
		assert_str(str(buffs["BlueLightning"].get("name", ""))).is_equal("Zapped")

	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in [
			"Items.ItemName.DeadCellsFlint", "Items.ItemTooltip.DeadCellsFlint",
			"Items.ItemName.LightningStrike", "Items.ItemTooltip.LightningStrike",
			"Items.ItemName.DeadCellsMushroomBoiSummonItem",
			"Items.ItemTooltip.DeadCellsMushroomBoiSummonItem",
			"Items.ItemName.ClayPotMinion", "Items.ItemTooltip.ClayPotMinion",
			"Game.BuffName.DeadCellsMushroomBoiMinion",
			"Game.BuffDescription.DeadCellsMushroomBoiMinion",
			"Game.BuffName.ClayPotMinion", "Game.BuffDescription.ClayPotMinion",
			"Game.BuffName.BlueLightning", "Game.BuffDescription.BlueLightning",
		]:
			var text := str(TranslationServer.translate(key))
			assert_bool(text != key and not text.is_empty()).override_failure_message(
				"Missing vanilla localization %s (%s)" % [key, locale]).is_true()
	TranslationServer.set_locale(previous_locale)

	# Mana cost / classification.
	assert_int(int(player.GetMagicManaCost("LightningStrike"))).is_equal(30)
	assert_int(int(player.GetMagicManaCost("DeadCellsFlint"))).is_equal(-1)

	# Flint channel held projectile spawn and timing.
	player.UseHeldOverrideForTest = true
	_select(player, "DeadCellsFlint")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 15.0 / 60.0, "Flint useTime 15 ticks")
	_close(float(player.LastSwingDuration), 15.0 / 60.0, "Flint useAnimation 15 ticks")
	assert_int(int(player.DeadCellsFlintHeldSpawnedForTest)).is_equal(1)
	var held = player.ActiveDeadCellsFlintHeldForTest()
	assert_object(held).is_not_null()
	if held != null:
		held.set_physics_process(false)
		assert_int(int(held.ProjectileId)).is_equal(1040)
		assert_int(int(held.UseAnimationTicks)).is_equal(15)
		assert_int(int(held.ChargeTicks)).is_equal(0)
		assert_bool(bool(held.ChannelActive)).is_true()
		held.ForceFinish()
	player.UseHeldOverrideForTest = false
	await _clear_combat()

	# Lightning Strike timing, mana deduction, spawn and insufficient mana gate.
	_select(player, "LightningStrike")
	player.Mana = 500
	player.LightningSeedOverrideForTest = 12345
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 55.0 / 60.0, "Lightning Strike useTime 55 ticks")
	_close(float(player.LastSwingDuration), 55.0 / 60.0, "Lightning Strike useAnimation 55 ticks")
	assert_int(int(player.Mana)).is_equal(470)
	assert_int(int(player.LightningStrikeCastsForTest)).is_equal(1)
	assert_int(int(player.LastLightningStrikeSeedForTest)).is_equal(12345)
	var strike = player.ActiveLightningStrikeForTest()
	assert_object(strike).is_not_null()
	if strike != null:
		strike.set_physics_process(false)
		assert_int(int(strike.ProjectileId)).is_equal(1117)
		assert_int(int(strike.Ai1)).is_equal(0)
		assert_int(int(strike.Seed)).is_equal(12345)
		assert_bool(bool(strike.TargetLocked)).is_false()
	await _clear_combat()
	_select(player, "LightningStrike")
	player.Mana = 29
	player.UseSelectedItem()
	assert_int(int(player.Mana)).is_equal(29)
	assert_int(int(player.LightningStrikeCastsForTest)).is_equal(1)
	assert_object(player.ActiveLightningStrikeForTest()).is_null()
	_close(float(player.GetUseCooldownForTest()), 0.0, "Insufficient mana does not start cooldown")

	# Mushroom Staff summon, buff and timing.
	await _clear_combat()
	_select(player, "DeadCellsMushroomBoiSummonItem")
	player.Mana = 500
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0, "Mushroom Staff useTime 36 ticks")
	assert_int(int(player.Mana)).is_equal(500)
	assert_int(int(player.DeadCellsMushroomStaffCastsForTest)).is_equal(1)
	var mushroom = player.FindActiveMinionByKindForTest("MushroomBoi")
	assert_object(mushroom).override_failure_message("Mushroom Staff should summon MushroomBoi").is_not_null()
	if mushroom != null:
		mushroom.set_physics_process(false)
		assert_str(str(mushroom.AiProfile)).is_equal("MushroomBoiLeapExplode")
		assert_int(int(mushroom.VanillaProjectileId)).is_equal(1022)
		assert_str(str(mushroom.ActiveSpriteName)).is_equal("Projectile_1022")
		assert_int(int(mushroom.MinionSlotCost)).is_equal(1)
		assert_int(int(mushroom.BaseDamage)).is_equal(8)
		assert_int(int(mushroom.DeadCellsContactCooldownTicks)).is_equal(18)
		var sprite = mushroom.get_node_or_null("ClassicMinionSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("Projectile_1022")
			assert_int(int(sprite.TotalFrames)).is_equal(16)
		assert_bool(player.HasBuff("DeadCellsMushroomBoiMinion")).is_true()
		mushroom.queue_free()
	await get_tree().process_frame
	player.SyncDeadCellsMinionBuffsForTest()
	assert_bool(player.HasBuff("DeadCellsMushroomBoiMinion")).is_false()

	# Clay Bud Staff summon, buff and timing.
	_select(player, "ClayPotMinion")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 36.0 / 60.0, "Clay Bud Staff useTime 36 ticks")
	assert_int(int(player.ClayBudStaffCastsForTest)).is_equal(1)
	var clay = player.FindActiveMinionByKindForTest("ClayPot")
	assert_object(clay).override_failure_message("Clay Bud Staff should summon ClayPot").is_not_null()
	if clay != null:
		clay.set_physics_process(false)
		assert_str(str(clay.AiProfile)).is_equal("ClayPotBuddyAttack")
		assert_int(int(clay.VanillaProjectileId)).is_equal(1118)
		assert_str(str(clay.ActiveSpriteName)).is_equal("Projectile_1118")
		assert_int(int(clay.MinionSlotCost)).is_equal(1)
		assert_int(int(clay.BaseDamage)).is_equal(5)
		assert_int(int(clay.DeadCellsContactCooldownTicks)).is_equal(30)
		var csprite = clay.get_node_or_null("ClassicMinionSprite")
		assert_object(csprite).is_not_null()
		if csprite != null:
			assert_str(str(csprite.SpriteName)).is_equal("Projectile_1118")
			assert_int(int(csprite.TotalFrames)).is_equal(20)
		assert_bool(player.HasBuff("ClayPotMinion")).is_true()
		clay.queue_free()
	await get_tree().process_frame
	player.SyncDeadCellsMinionBuffsForTest()
	assert_bool(player.HasBuff("ClayPotMinion")).is_false()

	# BlueLightning debuff registration on the player buff manager.
	player.ApplyBuff("BlueLightning", 4.0)
	assert_bool(player.HasBuff("BlueLightning")).is_true()
	_close(float(player.GetBuffRemainingTime("BlueLightning")), 4.0, "BlueLightning duration", 0.01)
	player.RemoveBuff("BlueLightning")

	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_flint_charge_release_slash_spikes_and_hits() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage_ground(player)
	await _clear_combat()

	_select(player, "DeadCellsFlint")
	player.UseHeldOverrideForTest = true
	player.UseSelectedItem()
	var held = player.ActiveDeadCellsFlintHeldForTest()
	assert_object(held).is_not_null()
	if held == null:
		await Helper.dispose_world(self, world)
		return
	held.set_physics_process(false)
	held.ChargeDustRollOverrideForTest = 5
	held.StepTicksForTest(29)
	assert_int(int(held.ChargeTicks)).is_equal(29)
	assert_int(int(held.ChargeSoundCount)).is_equal(0)
	assert_bool(bool(held.ChargeSoundPlayed)).is_false()
	assert_int(int(held.ChargeDustBursts)).is_equal(0)
	assert_int(int(held.CurrentDummyItemTime)).is_equal(18)
	held.StepTicksForTest(1)
	assert_int(int(held.ChargeTicks)).is_equal(30)
	assert_int(int(held.ChargeSoundCount)).is_equal(1)
	assert_bool(bool(held.ChargeSoundPlayed)).is_true()
	held.ChargeDustRollOverrideForTest = 0
	var dust_before := int(held.ChargeDustBursts)
	held.StepTicksForTest(1)
	assert_int(int(held.ChargeTicks)).is_equal(31)
	assert_int(int(held.ChargeDustBursts)).is_equal(dust_before + 1)

	# Release at full charge spawns slash 1043 and ground spikes 1041.
	player.UseHeldOverrideForTest = false
	held.StepTicksForTest(1)
	assert_bool(bool(held.ReleasedWithFullCharge)).is_true()
	assert_int(int(held.Ai0)).is_equal(1)
	_close(float(held.Ai1FloatForTest), 1.0, "Flint release ai1 after release tick")
	assert_int(int(player.DeadCellsFlintSlashesSpawnedForTest)).is_equal(1)
	assert_bool(int(player.DeadCellsFlintSpikesSpawnedForTest) >= 1).override_failure_message(
		"Full charge release on ground should emit Projectile 1041 spikes").is_true()
	assert_int(int(player.DeadCellsFlintReleaseSoundsForTest)).is_equal(1)
	assert_bool(bool(held.Finished)).is_false()
	held.StepTicksForTest(14)
	assert_bool(bool(held.Finished)).is_true()

	var slash = _first_group_node("deadcells_flint_slash")
	assert_object(slash).override_failure_message("Expected Projectile 1043 slash").is_not_null()
	var raw_damage := int(player.ComputeMeleeDamageForTest(70))
	if slash != null:
		slash.set_physics_process(false)
		assert_int(int(slash.ProjectileId)).is_equal(1043)
		assert_int(int(slash.Damage)).is_equal(int(raw_damage * 1.78))
		assert_int(int(slash.DurationTicks)).is_equal(6)
		assert_int(int(slash.ScaleMultiplier)).is_equal(1)
		assert_int(int(slash.CritChance)).is_equal(4)
		assert_float(float(slash.Knockback)).is_equal_approx(5.0, 0.001)
		assert_int(int(slash.HitsRegistered)).is_equal(0)
		slash.StepTicksForTest(6)
		assert_bool(bool(slash.Finished)).is_true()
		assert_bool(int(slash.VisualLayerCount) >= 3).is_true()

	var spikes := _all_group_nodes("deadcells_flint_spike")
	assert_bool(spikes.size() >= 1).is_true()
	var first_spike = null
	for sp in spikes:
		if int(sp.Ai0) <= 1:
			first_spike = sp
			break
	if first_spike == null and spikes.size() > 0:
		first_spike = spikes[0]
	assert_object(first_spike).override_failure_message("Expected Projectile 1041 spike").is_not_null()
	if first_spike != null:
		first_spike.set_physics_process(false)
		assert_int(int(first_spike.ProjectileId)).is_equal(1041)
		assert_bool(float(first_spike.Ai1Scale) >= 1.0 and float(first_spike.Ai1Scale) <= 1.24).is_true()
		_close(float(first_spike.CurrentScale), 0.1 * float(first_spike.Ai1Scale), "Spike pre-rise scale 0.1*ai1", 0.005)
		first_spike.StepTicksForTest(1)
		assert_bool(bool(first_spike.Initialized)).is_true()
		assert_bool(bool(first_spike.SoundPlayed)).is_true()
		assert_int(int(first_spike.SoundCount)).is_equal(1)
		assert_int(int(first_spike.DustBurstsSpawned)).is_equal(1)
		assert_bool(int(first_spike.Ai0) >= 1).is_true()

	await _clear_combat()

	# Partial charge release: slash only, no spikes and no release sound.
	player.ResetFlintLightningDeadCellsForTest()
	_select(player, "DeadCellsFlint")
	player.UseHeldOverrideForTest = true
	player.UseSelectedItem()
	var held2 = player.ActiveDeadCellsFlintHeldForTest()
	assert_object(held2).is_not_null()
	if held2 != null:
		held2.set_physics_process(false)
		held2.ChargeDustRollOverrideForTest = 5
		held2.StepTicksForTest(10)
		assert_int(int(held2.ChargeTicks)).is_equal(10)
		player.UseHeldOverrideForTest = false
		held2.StepTicksForTest(1)
		assert_bool(bool(held2.ReleasedWithFullCharge)).is_false()
		assert_int(int(player.DeadCellsFlintSlashesSpawnedForTest)).is_equal(1)
		assert_int(int(player.DeadCellsFlintSpikesSpawnedForTest)).is_equal(0)
		assert_int(int(player.DeadCellsFlintReleaseSoundsForTest)).is_equal(0)
		held2.StepTicksForTest(14)
		assert_bool(bool(held2.Finished)).is_true()
	await _clear_combat()

	# Slash cone hit: 1043 sweeps from behind to front over 6 ticks.
	var slash_dummy = _spawn_dummy(world,
		player.global_position + FORWARD * 1.0 + Vector3.UP * (0.95 - 0.6), 500000)
	player.ResetFlintLightningDeadCellsForTest()
	_select(player, "DeadCellsFlint")
	player.UseHeldOverrideForTest = true
	player.UseSelectedItem()
	var held3 = player.ActiveDeadCellsFlintHeldForTest()
	if held3 != null:
		held3.set_physics_process(false)
		held3.ChargeDustRollOverrideForTest = 5
		held3.StepTicksForTest(5)
		player.UseHeldOverrideForTest = false
		held3.StepTicksForTest(1)
	var slash3 = _first_group_node("deadcells_flint_slash")
	assert_object(slash3).is_not_null()
	if slash3 != null:
		slash3.set_physics_process(false)
		slash3.CritChance = 0
		var before_hp := int(slash_dummy.Health.CurrentHealth)
		slash3.StepTicksForTest(6)
		assert_int(int(slash3.HitsRegistered)).is_equal(1)
		assert_str(str(slash3.LastHitTypeId)).is_equal(str(slash_dummy.TypeId))
		var dealt := before_hp - int(slash_dummy.Health.CurrentHealth)
		_assert_damage_range(dealt, int(slash3.Damage), "Flint slash 1043 hit")
	await _clear_combat()

	# Spike line hit: Projectile 1041 hits a target above its base surface.
	player.ResetFlintLightningDeadCellsForTest()
	_select(player, "DeadCellsFlint")
	player.UseHeldOverrideForTest = true
	player.UseSelectedItem()
	var held4 = player.ActiveDeadCellsFlintHeldForTest()
	if held4 != null:
		held4.set_physics_process(false)
		held4.ChargeDustRollOverrideForTest = 5
		held4.StepTicksForTest(30)
		player.UseHeldOverrideForTest = false
		held4.StepTicksForTest(1)
	var spike_nodes := _all_group_nodes("deadcells_flint_spike")
	var hit_spike = null
	for sp in spike_nodes:
		if int(sp.Ai0) == 0:
			hit_spike = sp
			break
	assert_object(hit_spike).override_failure_message(
		"Expected zero-delay first ground spike").is_not_null()
	if hit_spike != null:
		hit_spike.set_physics_process(false)
		hit_spike.CritChance = 0
		var spike_dir: Vector3 = hit_spike.SpikeDirection
		var target_center: Vector3 = hit_spike.global_position + spike_dir * 0.35
		var spike_dummy = _spawn_dummy(world, target_center - Vector3.UP * 0.6, 500000)
		var before_hp := int(spike_dummy.Health.CurrentHealth)
		hit_spike.StepTicksForTest(1)
		assert_int(int(hit_spike.HitsRegistered)).is_equal(1)
		var dealt := before_hp - int(spike_dummy.Health.CurrentHealth)
		_assert_damage_range(dealt, raw_damage, "Flint ground spike 1041 hit")
		hit_spike.StepTicksForTest(25)
		assert_bool(bool(hit_spike.Finished)).is_true()

	await _clear_combat()
	player.UseHeldOverrideForTest = false
	await Helper.dispose_world(self, world)

func test_lightning_strike_lock_windup_bolt_and_buffs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage_ground(player)
	await _clear_combat()

	var dummy = _spawn_dummy(world, player.global_position + Vector3(4.0, 0.0, 0.0), 500000)
	var spawn_center: Vector3 = dummy.global_position + Vector3.UP * 0.6
	player.LightningStrikeSpawnPointOverrideEnabledForTest = true
	player.LightningStrikeSpawnPointOverrideForTest = spawn_center
	player.LightningSeedOverrideForTest = 424242
	_select(player, "LightningStrike")
	player.Mana = 500
	player.UseSelectedItem()
	assert_int(int(player.Mana)).is_equal(470)
	assert_int(int(player.LightningStrikeCastsForTest)).is_equal(1)
	var proj = player.ActiveLightningStrikeForTest()
	assert_object(proj).is_not_null()
	if proj == null:
		await Helper.dispose_world(self, world)
		return
	proj.set_physics_process(false)
	proj.CritChance = 0
	proj.BuffDurationRollOverrideForTest = 6
	proj.DustRollOverrideForTest = 0
	_close(proj.global_position.distance_to(spawn_center), 0.0, "Lightning spawn at override point", 0.01)
	assert_bool(bool(proj.TargetLocked)).is_false()

	proj.StepTicksForTest(1)
	assert_bool(bool(proj.TargetLocked)).override_failure_message(
		"Projectile 1117 should lock a target within 12px on first update").is_true()
	assert_str(str(proj.LockedTargetTypeId)).is_equal(str(dummy.TypeId))
	assert_int(int(proj.Ai1)).is_equal(1)
	assert_int(int(proj.SoundCount)).is_equal(0)
	assert_bool(int(proj.DustBurstsSpawned) >= 1).is_true()
	proj.StepTicksForTest(2)
	assert_int(int(proj.Ai1)).is_equal(3)
	assert_int(int(proj.SoundCount)).is_equal(0)
	proj.StepTicksForTest(1)
	assert_int(int(proj.Ai1)).is_equal(4)
	assert_int(int(proj.SoundCount)).is_equal(1)

	# Locked target movement: 32 px/tick = 1 world unit toward the target.
	var before_pos: Vector3 = proj.global_position
	dummy.global_position = dummy.global_position + Vector3(2.0, 0.0, 0.0)
	proj.StepTicksForTest(1)
	assert_int(int(proj.Ai1)).is_equal(5)
	_close(proj.global_position.distance_to(before_pos), 32.0 * PX,
		"1117 homing move 32px/tick", 0.02)

	proj.StepTicksForTest(25)
	assert_bool(bool(proj.StrikeTriggered)).is_true()
	assert_int(int(proj.StrikeCount)).is_equal(1)
	assert_bool(int(proj.BoltPointCount) > 30).override_failure_message(
		"LightningStrikeWeapon bolt should contain many 8px path points").is_true()
	assert_bool(int(proj.HitsRegistered) >= 1).is_true()
	assert_str(str(proj.LastHitTypeId)).is_equal(str(dummy.TypeId))
	var expected_strike := (int(proj.Damage) * 8) / 10
	var dealt := 500000 - int(dummy.Health.CurrentHealth)
	_assert_damage_range(dealt, expected_strike, "Lightning Strike 1117 damage * 0.8")
	assert_int(int(proj.LastBuffDurationRollForTest)).is_equal(6)
	_assert_close(proj.LastOnFireSeconds, 6.0, "Lightning OnFire3 duration")
	_assert_close(proj.LastBlueLightningSeconds, 6.0, "Lightning BlueLightning duration")
	assert_bool(dummy.HasDebuff("OnFire3")).is_true()
	assert_bool(dummy.HasDebuff("BlueLightning")).is_true()
	_close(float(dummy.GetDebuffRemaining("OnFire3")), 6.0, "Dummy OnFire3 remaining", 0.01)
	_close(float(dummy.GetDebuffRemaining("BlueLightning")), 6.0, "Dummy BlueLightning remaining", 0.01)
	var effect = _first_group_node("lightning_strike_effect")
	assert_object(effect).override_failure_message("Expected LightningStrikeEffect bolt visual").is_not_null()
	if effect != null:
		assert_bool(int(effect.SegmentCount) > 0).is_true()
		assert_int(int(effect.PathPointCount)).is_equal(int(proj.BoltPointCount))
		assert_bool(float(effect.LifeSeconds) > 0.0).is_true()

	await _clear_combat()

	# Empty-cursor strike: no target, stays at spawn, still strikes at tick 30.
	player.LightningStrikeSpawnPointOverrideForTest = player.global_position + Vector3(0.0, 0.0, -4.0)
	player.LightningSeedOverrideForTest = 7
	_select(player, "LightningStrike")
	player.Mana = 500
	player.UseSelectedItem()
	var no_target_proj = player.ActiveLightningStrikeForTest()
	assert_object(no_target_proj).is_not_null()
	if no_target_proj != null:
		no_target_proj.set_physics_process(false)
		no_target_proj.CritChance = 0
		var fixed_spawn: Vector3 = no_target_proj.global_position
		no_target_proj.StepTicksForTest(30)
		assert_bool(bool(no_target_proj.TargetLocked)).is_false()
		assert_bool(bool(no_target_proj.StrikeTriggered)).is_true()
		assert_int(int(no_target_proj.StrikeCount)).is_equal(1)
		assert_int(int(no_target_proj.HitsRegistered)).is_equal(0)
		assert_bool(int(no_target_proj.BoltPointCount) > 20).is_true()
		assert_int(int(no_target_proj.TargetScanAttempts)).is_equal(30)
		var end_point: Vector3 = no_target_proj.LastBoltWorldEndPoint
		assert_bool(end_point.distance_to(fixed_spawn) <= 0.5).override_failure_message(
			"Bolt path should end at the strike center").is_true()

	await _clear_combat()
	player.ResetFlintLightningDeadCellsForTest()
	await Helper.dispose_world(self, world)

func _assert_close(actual: float, expected: float, message: String, epsilon: float = 0.001) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func test_mushroom_boi_and_clay_bud_minions() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage_ground(player)
	await _clear_combat()

	# Mushroom Boi ground chase, contact immunity 18 ticks and buff sync.
	_select(player, "DeadCellsMushroomBoiSummonItem")
	player.UseSelectedItem()
	var mushroom = player.FindActiveMinionByKindForTest("MushroomBoi")
	assert_object(mushroom).is_not_null()
	if mushroom == null:
		await Helper.dispose_world(self, world)
		return
	mushroom.set_physics_process(false)
	mushroom.StepTicksForTest(80)
	var dummy = _spawn_dummy(world, mushroom.global_position + Vector3(1.3, 0.0, 0.0), 500000)
	mushroom.StepTicksForTest(120)
	assert_bool(int(mushroom.HitsDealt) >= 1).override_failure_message(
		"Mushroom Boi should chase and hit nearby dummy").is_true()
	assert_bool(int(dummy.Health.CurrentHealth) < 500000).is_true()
	assert_bool(int(mushroom.DeadCellsAttackStateEntryCount) >= 1).is_true()
	assert_bool(int(mushroom.HitsDealt) <= 8).override_failure_message(
		"Mushroom Boi contact hits must respect 18-tick local immunity").is_true()
	await _clear_combat()
	await get_tree().process_frame
	player.SyncDeadCellsMinionBuffsForTest()
	assert_bool(player.HasBuff("DeadCellsMushroomBoiMinion")).is_false()

	# Mushroom Boi special leap at >160px height target -> Projectile 1044 explosion.
	player.ResetFlintLightningDeadCellsForTest()
	_select(player, "DeadCellsMushroomBoiSummonItem")
	player.UseSelectedItem()
	var leaper = player.FindActiveMinionByKindForTest("MushroomBoi")
	assert_object(leaper).is_not_null()
	if leaper != null:
		leaper.set_physics_process(false)
		leaper.DeadCellsExplosionSoundGuaranteedForTest = true
		leaper.StepTicksForTest(80)
		var high_dummy = _spawn_dummy(world, leaper.global_position + Vector3(1.5, 5.0, 0.0), 500000)
		var exploded := false
		for _i in range(90):
			leaper.StepTicksForTest(1)
			if int(leaper.DeadCellsExplosionCount) >= 1:
				exploded = true
				break
		assert_bool(exploded).override_failure_message(
			"Mushroom Boi should charge 15 ticks and leap to explode").is_true()
		assert_bool(int(leaper.DeadCellsLeapCount) >= 1).is_true()
		assert_bool(int(leaper.DeadCellsTargetFoundMarkers) >= 1).is_true()
		assert_bool(float(leaper.DeadCellsAi2) < 0.0).is_true()
		assert_bool(leaper.global_position.distance_to(player.global_position) < 4.0).override_failure_message(
			"Mushroom Boi should teleport back to the player after exploding").is_true()
		var explosion = _first_group_node("deadcells_mushroom_explosion")
		assert_object(explosion).override_failure_message(
			"Expected Projectile 1044 explosion node").is_not_null()
		if explosion != null:
			explosion.set_physics_process(false)
			assert_int(int(explosion.ProjectileId)).is_equal(1044)
			assert_int(int(explosion.Damage)).is_equal(int(8 * 1.33))
			assert_float(float(explosion.Knockback)).is_equal_approx(6.0, 0.001)
			var before_hp := int(high_dummy.Health.CurrentHealth)
			explosion.StepTicksForTest(1)
			assert_int(int(explosion.HitsRegistered)).is_equal(1)
			assert_int(int(explosion.SoundCount)).is_equal(1)
			var dealt := before_hp - int(high_dummy.Health.CurrentHealth)
			_assert_damage_range(dealt, int(explosion.Damage), "Mushroom Boi explosion 1044 hit")
			explosion.StepTicksForTest(5)
			assert_bool(bool(explosion.Finished)).is_true()

	await _clear_combat()

	# Clay Bud chase, ai0==2 20x20 offset hitbox, 30-tick immunity, buff sync.
	player.ResetFlintLightningDeadCellsForTest()
	_select(player, "ClayPotMinion")
	player.UseSelectedItem()
	var clay = player.FindActiveMinionByKindForTest("ClayPot")
	assert_object(clay).is_not_null()
	if clay != null:
		clay.set_physics_process(false)
		clay.StepTicksForTest(80)
		var clay_dummy = _spawn_dummy(world, clay.global_position + Vector3(1.0, 0.0, 0.0), 500000)
		var saw_special := false
		var special_offset := -1.0
		for _i in range(150):
			clay.StepTicksForTest(1)
			if bool(clay.DeadCellsSpecialHitboxActive):
				saw_special = true
				special_offset = clay.DeadCellsSpecialHitboxCenterWorld.distance_to(clay.global_position)
		assert_bool(int(clay.HitsDealt) >= 1).override_failure_message(
			"Clay Bud should chase and hit nearby dummy").is_true()
		assert_bool(int(clay_dummy.Health.CurrentHealth) < 500000).is_true()
		assert_bool(int(clay.DeadCellsAttackStateEntryCount) >= 1).is_true()
		assert_bool(saw_special).override_failure_message(
			"Clay Bud should enter ai0==2 attack/fall state").is_true()
		if saw_special:
			_close(special_offset, 8.0 * PX, "Clay Bud ai0==2 hitbox offset 8px", 0.01)
		assert_bool(int(clay.HitsDealt) <= 7).override_failure_message(
			"Clay Bud contact hits must respect 30-tick local immunity").is_true()
		assert_bool(player.HasBuff("ClayPotMinion")).is_true()
		clay.queue_free()
	await get_tree().process_frame
	player.SyncDeadCellsMinionBuffsForTest()
	assert_bool(player.HasBuff("ClayPotMinion")).is_false()

	await _clear_combat()
	await Helper.dispose_world(self, world)
