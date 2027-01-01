class_name TestFlyingKnifeKeybrandFlamethrowerHarpoon
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 batch:
# - Flying Knife (3030 / Projectile 491 aiStyle 9): channel, useTime/useAnimation 15,
#   damage 40, KB 4.5, shootSpeed 17, melee noMelee; steering 20 px/tick,
#   (v*4+desired)/5 beyond 100 px, x1.1 inside 100 px, release return after 15
#   local updates at 25 px/tick, 2000 px kill, 10-tick owner immunity.
# - Keybrand (671 / Projectile 1074): crit 16, autoReuse, useTime 20, damage 105,
#   KB 6.5, shootSpeed 15.9, ShootsOnUseRelease; direct and projectile KeyBrandStrike
#   scales up to 2x at <=10% life; spin 0.4, 30-update gravity 1 / drag 0.96 / cap 16,
#   terrain embed (ai0=2) at 0.6 damage/KB, local immunity 10, recall (ai0=1) at
#   40 px/tick +3, extraUpdates from distance, auto recall at timeLeft < 5.
# - Flamethrower (506 / Projectile 85 aiStyle 193): Gel ammo, useTime 6,
#   useAnimation 30, damage 35, KB 0.3, shootSpeed 7; extraUpdates 2, 72 updates,
#   hitbox 13..43 px radius, damage cutoff at update 54, slow x0.95 at 60, pierce 4,
#   armor penetration 15, OnFire3 1200 ticks (20 s), local immunity -1.
# - Harpoon (160 / Projectile 23 aiStyle 13): autoReuse noMelee ranged, useTime 30,
#   damage 25, KB 6, shootSpeed 15, pierce 3, local immunity 12, alpha fade >5,
#   gravity 0.6 / drag 0.995 after update 17, release return >10 at 20 px/tick,
#   1000 px outbound range, 2000 px kill, 50 px return kill, Bleeding 8-12 s.

const PX := 0.5 / 16.0
const FORWARD := Vector3.FORWARD
const KnifeCursorRange := 12.0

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
	player.ResetFlyingKnifeKeybrandHarpoonForTest()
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

func _stage(player: CharacterBody3D) -> Camera3D:
	player.global_position = player.global_position + Vector3(0.0, 27.0, -10.0)
	for _i in range(4):
		await get_tree().physics_frame
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = FORWARD
	player.SetThirdPersonView(false)
	player.velocity = Vector3.ZERO
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in [
		"flying_knife_projectile", "keybrand_projectile", "flamethrower_flame",
		"harpoon_projectile", "flying_knife_dust", "keybrand_dust",
		"keybrand_hit_dust", "flamethrower_dust", "flamethrower_smoke",
		"vanilla_dust", "ranged_projectile", "moon_event_enemy", "enemy",
		"dropped_item",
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

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 100000, cur_hp: int = -1) -> Node:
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
		dummy.Health.CurrentHealth = cur_hp if cur_hp >= 0 else hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _spawn_camera_line_dummy(world: Node, player: CharacterBody3D, distance: float,
		lateral: float = 0.0, hp: int = 100000) -> Node:
	var pos: Vector3 = player.AimOrigin + FORWARD * distance - Vector3.UP * 0.6
	pos += Vector3.RIGHT * lateral
	return _spawn_dummy(world, pos, hp)

func _spawn_melee_dummy(world: Node, cam: Camera3D, hp: int = 100000, cur_hp: int = -1) -> Node:
	var cam_fwd := -cam.global_transform.basis.z.normalized()
	var pos: Vector3 = cam.global_position + cam_fwd * 2.4 - Vector3.UP * 0.6
	return _spawn_dummy(world, pos, hp, cur_hp)

func _active_group(group_name: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group_name):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if node.get("Finished") != null and bool(node.get("Finished")):
			continue
		out.append(node)
	return out

func _close(actual: float, expected: float, message: String, epsilon: float = 0.003) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func _assert_normal_or_crit(dealt: int, base_damage: int, message: String,
		multiplier: float = 1.0) -> void:
	var scaled := base_damage * multiplier
	var normal_ok := dealt >= int(scaled * 0.85) and dealt <= int(scaled * 1.15) + 1
	var crit_ok := dealt >= int(scaled * 0.85) * 2 and dealt <= int(scaled * 1.15) * 2 + 2
	assert_bool(normal_ok or crit_ok).override_failure_message(
		"%s: got %d for base %d x%.2f" % [message, dealt, base_damage, multiplier]).is_true()

func test_flying_knife_keybrand_flamethrower_harpoon_data_timings_spawn() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()

	for spec in [[491, 26, 34], [1074, 58, 62], [23, 14, 42]]:
		var path := "res://resources/images/Projectile_%d.png" % int(spec[0])
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).is_equal(int(spec[1]))
		assert_int(tex.get_height()).is_equal(int(spec[2]))
	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_85.png")).is_true()
	for icon in ["Item_3030", "Item_671", "Item_506", "Item_160"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % icon)
			).override_failure_message("Missing icon " + icon).is_true()

	var parsed: Variant = JSON.parse_string(
		FileAccess.get_file_as_string("res://resources/data/vanilla/items.json"))
	assert_object(parsed).is_not_null()
	if typeof(parsed) == TYPE_DICTIONARY:
		var items: Dictionary = parsed["items"]
		var knife: Dictionary = items["FlyingKnife"]
		assert_int(int(knife.get("damage", 0))).is_equal(40)
		assert_float(float(knife.get("knockBack", 0.0))).is_equal_approx(4.5, 0.001)
		assert_bool(bool(knife.get("channel", false))).is_true()
		var keybrand: Dictionary = items["Keybrand"]
		assert_int(int(keybrand.get("damage", 0))).is_equal(105)
		assert_int(int(keybrand.get("critBonus", 0))).is_equal(16)
		assert_float(float(keybrand.get("knockBack", 0.0))).is_equal_approx(6.5, 0.001)
		assert_bool(bool(keybrand.get("autoReuse", false))).is_true()
		var flamer: Dictionary = items["Flamethrower"]
		assert_int(int(flamer.get("damage", 0))).is_equal(35)
		assert_float(float(flamer.get("knockBack", 0.0))).is_equal_approx(0.3, 0.001)
		assert_bool(bool(flamer.get("autoReuse", false))).is_true()
		var harpoon: Dictionary = items["Harpoon"]
		assert_int(int(harpoon.get("damage", 0))).is_equal(25)
		assert_float(float(harpoon.get("knockBack", 0.0))).is_equal_approx(6.0, 0.001)
		assert_bool(bool(harpoon.get("autoReuse", false))).is_true()

	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in [
			"Items.ItemName.FlyingKnife", "Items.ItemName.Keybrand",
			"Items.ItemName.Flamethrower", "Items.ItemName.Harpoon",
		]:
			var text := str(TranslationServer.translate(key))
			assert_bool(text != key and not text.is_empty()).override_failure_message(
				"Missing vanilla localization %s (%s)" % [key, locale]).is_true()
	TranslationServer.set_locale(previous_locale)

	# KeybrandStrike formula (NPC.cs KeyBrandStrike): 1 + clamp((1-t)/0.9,0,1).
	assert_int(int(player.KeybrandStrikeDamageForTest(105, 100, 100))).is_equal(105)
	assert_int(int(player.KeybrandStrikeDamageForTest(105, 50, 100))).is_equal(163)
	assert_int(int(player.KeybrandStrikeDamageForTest(105, 10, 100))).is_equal(210)
	assert_int(int(player.KeybrandStrikeDamageForTest(105, 0, 100))).is_equal(210)

	# Flying Knife: channel, single active 491, timings, velocity.
	player.UseHeldOverrideForTest = true
	_select(player, "FlyingKnife")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).is_false()
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 15.0 / 60.0, "Flying Knife useTime 15")
	_close(float(player.LastSwingDuration), 15.0 / 60.0, "Flying Knife useAnimation 15")
	assert_int(int(player.FlyingKnifeSpawnedForTest)).is_equal(1)
	var knife = player.ActiveFlyingKnifeForTest()
	assert_object(knife).is_not_null()
	if knife == null:
		await Helper.dispose_world(self, world)
		return
	knife.set_physics_process(false)
	assert_int(int(knife.ProjectileId)).is_equal(491)
	assert_int(int(knife.Damage)).is_equal(40)
	_close(float(knife.Knockback), 4.5, "Flying Knife KB 4.5")
	_close(float(knife.VelocityPxPerUpdate.length()), 17.0, "Flying Knife shootSpeed 17")
	assert_bool(bool(knife.ChannelActive)).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(player.FlyingKnifeSpawnedForTest)).override_failure_message(
		"Only one active Projectile 491 allowed").is_equal(1)
	await _clear_combat()
	player.UseHeldOverrideForTest = false

	# Keybrand: swing while held, release mid-swing throws Projectile 1074,
	# pressing Use again recalls without a new swing.
	player.UseHeldOverrideForTest = true
	_select(player, "Keybrand")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 20.0 / 60.0, "Keybrand useTime 20")
	_close(float(player.LastSwingDuration), 20.0 / 60.0, "Keybrand useAnimation 20")
	assert_int(int(player.KeybrandSwingsForTest)).is_equal(1)
	assert_int(int(player.KeybrandProjectilesSpawnedForTest)).is_equal(0)
	assert_int(int(player.SelectedItemCritBonus)).is_equal(16)
	assert_bool(bool(player.ProcessKeybrandReleaseForTest())).override_failure_message(
		"Keybrand must not throw while Use is held").is_false()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessKeybrandReleaseForTest())).override_failure_message(
		"Releasing Use mid-swing must throw Projectile 1074").is_true()
	assert_int(int(player.KeybrandProjectilesSpawnedForTest)).is_equal(1)
	var keybrand = player.ActiveKeybrandProjectileForTest()
	assert_object(keybrand).is_not_null()
	if keybrand == null:
		await Helper.dispose_world(self, world)
		return
	keybrand.set_physics_process(false)
	assert_int(int(keybrand.ProjectileId)).is_equal(1074)
	assert_int(int(keybrand.Damage)).is_equal(105)
	assert_int(int(keybrand.CritChance)).is_greater_equal(20)
	_close(float(keybrand.Knockback), 6.5, "Keybrand KB 6.5")
	_close(float(keybrand.VelocityPxPerUpdate.length()), 15.9, "Keybrand shootSpeed 15.9")
	assert_int(int(keybrand.Ai0)).is_equal(0)
	assert_int(int(keybrand.TicksRemaining)).is_equal(3600)
	player.ResetUseCooldownForTest()
	player.UseHeldOverrideForTest = true
	player.UseSelectedItem()
	assert_int(int(player.KeybrandSwingsForTest)).override_failure_message(
		"Active Projectile 1074 blocks a new swing").is_equal(1)
	assert_int(int(player.KeybrandProjectileRecallsForTest)).is_equal(1)
	assert_bool(bool(keybrand.Returning)).is_true()
	await _clear_combat()
	player.UseHeldOverrideForTest = false

	# Flamethrower: Gel ammo, 6-tick cooldown, 30-tick animation, Projectile 85.
	player.ClearMainInventory()
	player.GiveItem("Gel", 2)
	player.GiveItem("Flamethrower", 1)
	assert_bool(player.SelectItemById("Flamethrower")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 6.0 / 60.0, "Flamethrower useTime 6")
	_close(float(player.LastSwingDuration), 30.0 / 60.0, "Flamethrower useAnimation 30")
	assert_int(player.CountInventoryItem("Gel")).is_equal(1)
	assert_int(int(player.FlamethrowerShotsFiredForTest)).is_equal(1)
	var flames := _active_group("flamethrower_flame")
	assert_int(flames.size()).is_equal(1)
	if flames.size() == 1:
		var flame = flames[0]
		flame.set_physics_process(false)
		assert_int(int(flame.ProjectileId)).is_equal(85)
		assert_int(int(flame.Damage)).is_equal(35)
		assert_int(int(flame.PierceRemaining)).is_equal(4)
		assert_int(int(flame.ArmorPenetration)).is_equal(15)
		_close(float(flame.Knockback), 0.3, "Flamethrower KB 0.3")
		_close(float(flame.VelocityPxPerUpdate.length()), 7.0, "Flamethrower shootSpeed 7")
	await _clear_combat()
	player.ClearMainInventory()
	player.GiveItem("Flamethrower", 1)
	assert_bool(player.SelectItemById("Flamethrower")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(player.FlamethrowerShotsFiredForTest)).override_failure_message(
		"Flamethrower must not fire without Gel").is_equal(1)
	assert_int(_active_group("flamethrower_flame").size()).is_equal(0)

	# Harpoon: autoReuse ranged, timings, Projectile 23, no direct melee.
	var melee_dummy = _spawn_melee_dummy(world, cam)
	player.UseHeldOverrideForTest = false
	_select(player, "Harpoon")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 30.0 / 60.0, "Harpoon useTime 30")
	_close(float(player.LastSwingDuration), 30.0 / 60.0, "Harpoon useAnimation 30")
	assert_int(int(player.HarpoonShotsFiredForTest)).is_equal(1)
	assert_int(int(melee_dummy.Health.CurrentHealth)).override_failure_message(
		"Harpoon noMelee must not perform the generic melee sphere cast").is_equal(100000)
	var harpoons := _active_group("harpoon_projectile")
	assert_int(harpoons.size()).is_equal(1)
	if harpoons.size() == 1:
		var spear = harpoons[0]
		spear.set_physics_process(false)
		assert_int(int(spear.ProjectileId)).is_equal(23)
		assert_int(int(spear.Damage)).is_equal(25)
		assert_int(int(spear.PierceRemaining)).is_equal(3)
		_close(float(spear.Knockback), 6.0, "Harpoon KB 6")
		_close(float(spear.VelocityPxPerUpdate.length()), 15.0, "Harpoon shootSpeed 15")
	await _clear_combat()

	# Feral Claws melee speed scales Flying Knife and Keybrand but not ranged
	# Flamethrower/Harpoon.
	player.ClearMainInventory()
	player.GiveItem("FeralClaws", 1)
	assert_bool(player.EquipAccessory("FeralClaws")).is_true()
	player.UseHeldOverrideForTest = true
	_select(player, "FlyingKnife")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 15.0 / 60.0 / 1.12,
		"Flying Knife cooldown 1.12x")
	_close(float(player.LastSwingDuration), 15.0 / 60.0 / 1.12,
		"Flying Knife animation 1.12x")
	var fast_knife = player.ActiveFlyingKnifeForTest()
	if fast_knife != null:
		fast_knife.set_physics_process(false)
		_close(float(fast_knife.VelocityPxPerUpdate.length()), 17.0 / 1.12,
			"Flying Knife shootSpeed / meleeSpeed")
	await _clear_combat()
	_player_clear_and_select(player, "Harpoon")
	player.UseHeldOverrideForTest = true
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 30.0 / 60.0,
		"Harpoon ignores melee speed")
	_close(float(player.LastSwingDuration), 30.0 / 60.0,
		"Harpoon animation ignores melee speed")
	await _clear_combat()
	player.GiveItem("Gel", 1)
	player.GiveItem("Flamethrower", 1)
	player.SelectItemById("Flamethrower")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 6.0 / 60.0,
		"Flamethrower ignores melee speed")
	_close(float(player.LastSwingDuration), 30.0 / 60.0,
		"Flamethrower animation ignores melee speed")
	await _clear_combat()
	player.UseHeldOverrideForTest = false
	player.ClearEquippedGear()
	player.ClearMainInventory()
	await Helper.dispose_world(self, world)

func _player_clear_and_select(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).is_true()
	player.ResetUseCooldownForTest()

func test_flying_knife_projectile_steering_return_immunity_and_dust() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	player.UseHeldOverrideForTest = true
	_select(player, "FlyingKnife")
	player.UseSelectedItem()
	var knife = player.ActiveFlyingKnifeForTest()
	assert_object(knife).is_not_null()
	if knife == null:
		await Helper.dispose_world(self, world)
		return
	knife.set_physics_process(false)
	var spawn_pos: Vector3 = knife.global_position
	var target_pos: Vector3 = player.AimOrigin + FORWARD * KnifeCursorRange
	_close(player.AimOrigin.distance_to(spawn_pos), 0.85, "Flying Knife spawn 0.85 ahead")

	# Beyond 100 px: velocity = (v*4 + desired*20)/5 -> 17.6 after one tick.
	knife.StepTicksForTest(1)
	_close(float(knife.VelocityPxPerUpdate.length()), (17.0 * 4.0 + 20.0) / 5.0,
		"Flying Knife steering v1")
	assert_int(int(knife.DustPuffsSpawned)).is_equal(0)
	knife.StepTicksForTest(1)
	_close(float(knife.VelocityPxPerUpdate.length()), ((17.0 * 4.0 + 20.0) / 5.0 * 4.0 + 20.0) / 5.0,
		"Flying Knife steering v2")
	assert_int(int(knife.DustPuffsSpawned)).is_greater_equal(1)

	# Inside 100 px: velocity grows x1.1 capped at 20 and ai0 oscillates -10..0.
	knife.global_position = player.AimOrigin + FORWARD * (KnifeCursorRange - 1.2)
	knife.VelocityPxPerUpdate = FORWARD * 19.0
	knife.StepTicksForTest(1)
	assert_int(int(knife.Ai0)).is_equal(-10)
	assert_bool(float(knife.VelocityPxPerUpdate.length()) > 19.0).is_true()
	knife.StepTicksForTest(1)
	assert_int(int(knife.Ai0)).is_equal(-9)
	assert_bool(float(knife.VelocityPxPerUpdate.length()) <= 20.0 + 0.001).is_true()

	# Target immunity: 10 ticks per target on the hovering projectile.
	var dummy = _spawn_dummy(world,
		player.AimOrigin + FORWARD * KnifeCursorRange - Vector3.UP * 0.6, 100000)
	await get_tree().physics_frame
	await get_tree().physics_frame
	knife.global_position = player.AimOrigin + FORWARD * KnifeCursorRange
	knife.VelocityPxPerUpdate = Vector3.ZERO
	knife.StepTicksForTest(1)
	assert_int(int(knife.HitsRegistered)).override_failure_message(
		"Flying Knife should hit overlapping target").is_equal(1)
	assert_str(str(knife.LastHitTypeId)).is_equal(str(dummy.TypeId))
	var hp_after: int = int(dummy.Health.CurrentHealth)
	_assert_normal_or_crit(100000 - hp_after, 40, "Flying Knife melee damage")
	knife.StepTicksForTest(9)
	assert_int(int(knife.HitsRegistered)).override_failure_message(
		"10-tick owner immunity should block immediate re-hits").is_equal(1)
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(hp_after)
	knife.StepTicksForTest(1)
	assert_int(int(knife.HitsRegistered)).override_failure_message(
		"Flying Knife should hit again after 10 ticks").is_equal(2)
	assert_int(int(dummy.Health.CurrentHealth)).is_less(hp_after)
	await _clear_combat()

	# Release: return after localAI0 > 15, kill within 20 px of owner.
	player.UseHeldOverrideForTest = true
	_select(player, "FlyingKnife")
	player.UseSelectedItem()
	knife = player.ActiveFlyingKnifeForTest()
	assert_object(knife).is_not_null()
	if knife == null:
		await Helper.dispose_world(self, world)
		return
	knife.set_physics_process(false)
	knife.global_position = player.global_position + Vector3.UP * 0.95 + FORWARD * 3.0
	player.UseHeldOverrideForTest = false
	knife.StepTicksForTest(1)
	assert_bool(bool(knife.Returning)).is_true()
	knife.StepTicksForTest(16)
	knife.StepTicksForTest(40)
	assert_bool(bool(knife.Finished)).override_failure_message(
		"Released Flying Knife should return and die near the player").is_true()

	# Beyond 2000 px the projectile is killed.
	player.UseHeldOverrideForTest = true
	_select(player, "FlyingKnife")
	player.UseSelectedItem()
	knife = player.ActiveFlyingKnifeForTest()
	if knife != null:
		knife.set_physics_process(false)
		knife.global_position = player.global_position + Vector3.UP * 0.95 + FORWARD * 63.0
		knife.StepTicksForTest(1)
		assert_bool(bool(knife.Finished)).override_failure_message(
			"Flying Knife beyond 2000 px must despawn").is_true()
	await _clear_combat()
	player.UseHeldOverrideForTest = false
	await Helper.dispose_world(self, world)

func test_keybrand_direct_melee_scaling_and_projectile_mechanics() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()

	# Direct melee Keybrand uses KeyBrandStrike before DamageVar.
	player.UseHeldOverrideForTest = true
	_select(player, "Keybrand")
	var full_dummy = _spawn_melee_dummy(world, cam, 1000, 1000)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.UseSelectedItem()
	assert_int(int(player.KeybrandSwingsForTest)).is_equal(1)
	var dealt_full: int = 1000 - int(full_dummy.Health.CurrentHealth)
	assert_bool(dealt_full > 0).override_failure_message(
		"Keybrand direct swing must hit a target in its melee sphere").is_true()
	# Full life: multiplier 1x -> normal 89..121 or crit 178..242.
	assert_bool((dealt_full >= 89 and dealt_full <= 121) or
		(dealt_full >= 178 and dealt_full <= 242)).override_failure_message(
		"Keybrand full-health hit out of range: %d" % dealt_full).is_true()
	await _clear_combat()
	full_dummy = _spawn_melee_dummy(world, cam, 100000, 10000)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var dealt_low: int = 10000 - int(full_dummy.Health.CurrentHealth)
	# <=10% life: KeyBrandStrike 2x before DamageVar.
	assert_bool((dealt_low >= 178 and dealt_low <= 242) or
		(dealt_low >= 356 and dealt_low <= 484)).override_failure_message(
		"Keybrand <=10%% health hit should be 2x, got %d" % dealt_low).is_true()
	await _clear_combat()

	# Release while swinging throws Projectile 1074 along the aim direction.
	player.UseHeldOverrideForTest = true
	_select(player, "Keybrand")
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessKeybrandReleaseForTest())).is_true()
	var keybrand = player.ActiveKeybrandProjectileForTest()
	assert_object(keybrand).is_not_null()
	if keybrand == null:
		await Helper.dispose_world(self, world)
		return
	keybrand.set_physics_process(false)
	var spawn_pos: Vector3 = keybrand.global_position
	_close(spawn_pos.distance_to(player.AimOrigin), 0.85, "Keybrand spawn 0.85 ahead")

	# Outbound spin 0.4/update before 30 updates; after 30 gravity/drag apply.
	keybrand.StepTicksForTest(1)
	_close(float(keybrand.SpinRadians), 0.4, "Keybrand spin 0.4")
	assert_int(int(keybrand.Ai1)).is_equal(1)
	assert_int(int(keybrand.SoundCount)).is_greater_equal(1)
	keybrand.StepTicksForTest(29)
	assert_int(int(keybrand.Ai1)).is_equal(30)
	_close(float(keybrand.VelocityPxPerUpdate.y), -1.0, "Keybrand gravity -1 px")
	_close(absf(float(keybrand.VelocityPxPerUpdate.z)), 15.9 * 0.96, "Keybrand drag 0.96", 0.02)
	keybrand.StepTicksForTest(1)
	_close(float(keybrand.VelocityPxPerUpdate.y), -2.0, "Keybrand gravity accumulates")

	# Projectile KeyBrandStrike and local immunity (10 ticks).
	await _clear_combat()
	player.UseHeldOverrideForTest = true
	_select(player, "Keybrand")
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessKeybrandReleaseForTest())).is_true()
	keybrand = player.ActiveKeybrandProjectileForTest()
	if keybrand == null:
		await Helper.dispose_world(self, world)
		return
	keybrand.set_physics_process(false)
	var dummy = _spawn_dummy(world,
		keybrand.global_position + FORWARD * 0.4 - Vector3.UP * 0.6, 100000)
	await get_tree().physics_frame
	await get_tree().physics_frame
	keybrand.StepTicksForTest(1)
	assert_int(int(keybrand.HitsRegistered)).is_equal(1)
	assert_str(str(keybrand.LastHitTypeId)).is_equal(str(dummy.TypeId))
	_assert_normal_or_crit(100000 - int(dummy.Health.CurrentHealth), 105,
		"Keybrand projectile damage")
	var hp_after: int = int(dummy.Health.CurrentHealth)
	# Keep projectile overlapping the target to verify local immunity 10 ticks.
	keybrand.VelocityPxPerUpdate = Vector3.ZERO
	keybrand.global_position = dummy.global_position + Vector3.UP * 0.6
	keybrand.StepTicksForTest(9)
	assert_int(int(keybrand.HitsRegistered)).override_failure_message(
		"Keybrand local immunity 10 should block re-hit").is_equal(1)
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(hp_after)
	keybrand.StepTicksForTest(1)
	assert_int(int(keybrand.HitsRegistered)).is_equal(2)
	await _clear_combat()

	# Recall mid-throw: extraUpdates from distance, steering to owner, dies on touch.
	player.UseHeldOverrideForTest = true
	_select(player, "Keybrand")
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessKeybrandReleaseForTest())).is_true()
	keybrand = player.ActiveKeybrandProjectileForTest()
	if keybrand != null:
		keybrand.set_physics_process(false)
		keybrand.global_position = player.global_position + Vector3.UP * 0.95 + FORWARD * 3.0
		keybrand.RequestRecall()
		keybrand.StepTicksForTest(1)
		assert_bool(bool(keybrand.Returning)).is_true()
		assert_bool(bool(keybrand.ReturnSoundPlayed)).is_true()
		assert_int(int(keybrand.ExtraUpdatesActive)).is_equal(1)
		keybrand.StepTicksForTest(80)
		assert_bool(bool(keybrand.Finished)).override_failure_message(
			"Recalled Keybrand should return to owner and finish").is_true()
	await _clear_combat()

	# Terrain contact embeds the Keybrand (ai0=2); embedded hits deal 0.6x
	# damage/KB; recall by pressing Use; timeLeft<5 auto-recalls.
	player.UseHeldOverrideForTest = true
	_select(player, "Keybrand")
	player.AimOverrideForTest = Vector3.DOWN
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessKeybrandReleaseForTest())).is_true()
	keybrand = player.ActiveKeybrandProjectileForTest()
	if keybrand == null:
		await Helper.dispose_world(self, world)
		return
	keybrand.set_physics_process(false)
	keybrand.StepTicksForTest(120)
	assert_bool(bool(keybrand.Embedded)).override_failure_message(
		"Keybrand should embed on terrain contact within 2 seconds").is_true()
	assert_int(int(keybrand.DustBurstsSpawned)).is_greater_equal(1)
	assert_int(int(keybrand.SoundCount)).is_greater_equal(1)
	var embedded_dummy = _spawn_dummy(world,
		keybrand.global_position - Vector3.UP * 0.6, 100000)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var before_embedded_hits := int(keybrand.HitsRegistered)
	keybrand.StepTicksForTest(1)
	assert_int(int(keybrand.HitsRegistered)).is_equal(before_embedded_hits + 1)
	assert_int(int(keybrand.EmbeddedHits)).is_greater_equal(1)
	_assert_normal_or_crit(100000 - int(embedded_dummy.Health.CurrentHealth), 105,
		"Keybrand embedded damage 0.6x", 0.6)
	var embedded_hp: int = int(embedded_dummy.Health.CurrentHealth)
	keybrand.StepTicksForTest(9)
	assert_int(int(keybrand.HitsRegistered)).is_equal(before_embedded_hits + 1)
	assert_int(int(embedded_dummy.Health.CurrentHealth)).is_equal(embedded_hp)
	keybrand.StepTicksForTest(1)
	assert_int(int(keybrand.HitsRegistered)).is_equal(before_embedded_hits + 2)
	player.UseHeldOverrideForTest = true
	keybrand.StepTicksForTest(1)
	assert_bool(bool(keybrand.Returning)).is_true()
	keybrand.StepTicksForTest(100)
	assert_bool(bool(keybrand.Finished)).is_true()
	await _clear_combat()

	# timeLeft < 5 auto recall (default 3600-tick / 1 minute lifetime).
	player.AimOverrideForTest = FORWARD
	player.UseHeldOverrideForTest = true
	_select(player, "Keybrand")
	player.UseSelectedItem()
	player.UseHeldOverrideForTest = false
	assert_bool(bool(player.ProcessKeybrandReleaseForTest())).is_true()
	keybrand = player.ActiveKeybrandProjectileForTest()
	if keybrand != null:
		keybrand.set_physics_process(false)
		keybrand.SetTicksRemainingForTest(6)
		keybrand.StepTicksForTest(1)
		assert_bool(bool(keybrand.Returning)).override_failure_message(
			"timeLeft 5 must not auto-recall yet").is_false()
		keybrand.StepTicksForTest(1)
		assert_bool(bool(keybrand.Returning)).override_failure_message(
			"timeLeft < 5 must auto-recall").is_true()
	await _clear_combat()
	player.UseHeldOverrideForTest = false
	await Helper.dispose_world(self, world)

func test_flamethrower_projectile_85_growth_cutoff_slow_pierce_and_burn() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	# 5 targets along the stream: pierce 4 caps hits, applies OnFire3 20 s.
	var dummies: Array = []
	for dist in [1.8, 2.6, 3.4, 4.2, 5.0]:
		dummies.append(_spawn_camera_line_dummy(world, player, dist, 0.0, 100000))
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.ClearMainInventory()
	player.GiveItem("Gel", 1)
	player.GiveItem("Flamethrower", 1)
	assert_bool(player.SelectItemById("Flamethrower")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var flames := _active_group("flamethrower_flame")
	assert_int(flames.size()).is_equal(1)
	if flames.size() != 1:
		await Helper.dispose_world(self, world)
		return
	var flame = flames[0]
	flame.set_physics_process(false)
	flame.StepTicksForTest(1)
	assert_int(int(flame.TicksProcessed)).is_equal(1)
	assert_int(int(flame.LocalAi0)).is_equal(3)
	assert_int(int(flame.UpdatesProcessed)).is_equal(3)
	_close(float(flame.CurrentRadiusWorld), (3.0 + 11.25) * PX, "Flame radius at update 3", 0.002)
	var radius_early := float(flame.CurrentRadiusWorld)
	flame.StepTicksForTest(15)
	assert_int(int(flame.LocalAi0)).is_equal(48)
	assert_bool(float(flame.CurrentRadiusWorld) > radius_early).is_true()
	assert_bool(bool(flame.CanDealDamage)).override_failure_message(
		"Pierce 0 stops further damage before the 54-update cutoff").is_false()
	assert_int(int(flame.HitsRegistered)).override_failure_message(
		"Projectile 85 penetrate 4 should hit at most 4 targets").is_equal(4)
	assert_int(int(flame.PierceRemaining)).is_equal(0)
	var damaged := 0
	for d in dummies:
		if int(d.Health.CurrentHealth) < 100000:
			damaged += 1
	assert_int(damaged).override_failure_message(
		"Exactly four of five targets should be damaged by one flame").is_equal(4)
	assert_bool(str(flame.LastAppliedBuffId) == "OnFire3").is_true()
	for d in dummies:
		if int(d.Health.CurrentHealth) < 100000:
			assert_bool(bool(d.HasDebuff("OnFire3"))).override_failure_message(
				"Flamethrower must apply OnFire3 (buff 323)").is_true()
			assert_float(float(d.GetDebuffRemaining("OnFire3"))).is_equal_approx(20.0, 0.05)
	flame.StepTicksForTest(2)
	assert_int(int(flame.LocalAi0)).is_equal(54)
	assert_bool(bool(flame.CanDealDamage)).override_failure_message(
		"Projectile 85 stops dealing damage after update 54").is_false()
	flame.StepTicksForTest(1)
	assert_int(int(flame.LocalAi0)).is_equal(57)
	assert_bool(bool(flame.Finished)).is_false()
	flame.StepTicksForTest(1) # update 60
	_close(float(flame.VelocityPxPerUpdate.length()), 7.0 * 0.95,
		"Flame slows x0.95 at update 60", 0.02)
	flame.StepTicksForTest(4) # update 72
	assert_bool(bool(flame.Finished)).override_failure_message(
		"Projectile 85 kills at update 72").is_true()
	await _clear_combat()

	# Local immunity -1: the same flame never re-hits one target.
	player.ClearMainInventory()
	player.GiveItem("Gel", 1)
	player.GiveItem("Flamethrower", 1)
	player.SelectItemById("Flamethrower")
	player.ResetUseCooldownForTest()
	var d2 = _spawn_camera_line_dummy(world, player, 1.8, 0.0, 100000)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.UseSelectedItem()
	flames = _active_group("flamethrower_flame")
	if flames.size() == 1:
		flame = flames[0]
		flame.set_physics_process(false)
		flame.StepTicksForTest(20)
		assert_int(int(flame.HitsRegistered)).is_equal(1)
		assert_int(int(d2.Health.CurrentHealth)).is_less(100000)
		assert_bool(bool(d2.HasDebuff("OnFire3"))).is_true()
	await _clear_combat()

	# Damage cutoff at update 54 with an unhit target (pierce still available).
	player.ClearMainInventory()
	player.GiveItem("Gel", 1)
	player.GiveItem("Flamethrower", 1)
	player.SelectItemById("Flamethrower")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	flames = _active_group("flamethrower_flame")
	if flames.size() == 1:
		flame = flames[0]
		flame.set_physics_process(false)
		flame.StepTicksForTest(17)
		assert_int(int(flame.LocalAi0)).is_equal(51)
		assert_bool(bool(flame.CanDealDamage)).override_failure_message(
			"Projectile 85 can damage before update 54").is_true()
		flame.StepTicksForTest(1)
		assert_int(int(flame.LocalAi0)).is_equal(54)
		assert_bool(bool(flame.CanDealDamage)).override_failure_message(
			"Projectile 85 stops dealing damage at update 54").is_false()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_harpoon_projectile_23_bleed_gravity_pierce_return_and_range() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	# Hit: 25 ranged damage, Bleeding 8-12 s (override 9.5 s), pierce 3,
	# 12-tick local immunity.
	player.HarpoonBleedDurationOverrideForTest = 9.5
	player.UseHeldOverrideForTest = true
	_select(player, "Harpoon")
	player.UseSelectedItem()
	var harpoons := _active_group("harpoon_projectile")
	assert_int(harpoons.size()).is_equal(1)
	if harpoons.size() != 1:
		await Helper.dispose_world(self, world)
		return
	var spear = harpoons[0]
	spear.set_physics_process(false)
	var dummy = _spawn_dummy(world,
		spear.global_position + FORWARD * 0.5 - Vector3.UP * 0.6, 100000)
	await get_tree().physics_frame
	await get_tree().physics_frame
	spear.StepTicksForTest(1)
	assert_int(int(spear.HitsRegistered)).is_equal(1)
	assert_str(str(spear.LastHitTypeId)).is_equal(str(dummy.TypeId))
	assert_bool(str(spear.LastAppliedBuffId) == "Bleeding").is_true()
	assert_bool(bool(dummy.HasDebuff("Bleeding"))).is_true()
	_close(float(dummy.GetDebuffRemaining("Bleeding")), 9.5, "Harpoon Bleeding override", 0.05)
	_assert_normal_or_crit(100000 - int(dummy.Health.CurrentHealth), 25,
		"Harpoon ranged damage")
	assert_int(int(spear.PierceRemaining)).is_equal(2)
	var hp_after: int = int(dummy.Health.CurrentHealth)
	spear.VelocityPxPerUpdate = Vector3.ZERO
	spear.global_position = dummy.global_position + Vector3.UP * 0.6
	spear.StepTicksForTest(11)
	assert_int(int(spear.HitsRegistered)).override_failure_message(
		"12-tick local immunity should block re-hits").is_equal(1)
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(hp_after)
	spear.StepTicksForTest(1)
	assert_int(int(spear.HitsRegistered)).is_equal(2)
	assert_int(int(spear.PierceRemaining)).is_equal(1)
	# Two more 12-tick cycles exhaust penetrate=3 and switch to return.
	spear.StepTicksForTest(12)
	assert_int(int(spear.HitsRegistered)).is_equal(3)
	assert_int(int(spear.PierceRemaining)).is_equal(0)
	assert_bool(bool(spear.Returning)).override_failure_message(
		"Harpoon returns after penetrate 3 is exhausted").is_true()
	await _clear_combat()

	# Gravity starts at update 17: velocity.Y +=0.6 (downward), X *=0.995.
	player.UseHeldOverrideForTest = true
	_select(player, "Harpoon")
	player.UseSelectedItem()
	harpoons = _active_group("harpoon_projectile")
	if harpoons.size() == 1:
		spear = harpoons[0]
		spear.set_physics_process(false)
		spear.StepTicksForTest(17)
		assert_int(int(spear.Ai1)).is_equal(17)
		_close(float(spear.VelocityPxPerUpdate.y), -0.6, "Harpoon gravity 0.6 px")
		_close(absf(float(spear.VelocityPxPerUpdate.z)), 15.0 * 0.995, "Harpoon drag 0.995", 0.01)
		spear.StepTicksForTest(1)
		_close(float(spear.VelocityPxPerUpdate.y), -1.2, "Harpoon gravity accumulates")
	await _clear_combat()

	# Release after ai1 > 10 switches to return at 20 px/tick.
	player.UseHeldOverrideForTest = true
	_select(player, "Harpoon")
	player.UseSelectedItem()
	harpoons = _active_group("harpoon_projectile")
	if harpoons.size() == 1:
		spear = harpoons[0]
		spear.set_physics_process(false)
		spear.StepTicksForTest(10)
		player.UseHeldOverrideForTest = false
		spear.StepTicksForTest(1)
		assert_int(int(spear.Ai1)).is_equal(11)
		assert_bool(bool(spear.Returning)).override_failure_message(
			"Harpoon release return requires ai1 > 10").is_false()
		spear.StepTicksForTest(1)
		assert_bool(bool(spear.Returning)).is_true()
		_close(float(spear.VelocityPxPerUpdate.length()), 20.0,
			"Harpoon return speed 20 px")
		spear.StepTicksForTest(200)
		assert_bool(bool(spear.Finished)).override_failure_message(
			"Harpoon kills within 50 px of the player").is_true()
	await _clear_combat()

	# 1000 px max outbound range switches to return.
	player.UseHeldOverrideForTest = true
	_select(player, "Harpoon")
	player.UseSelectedItem()
	harpoons = _active_group("harpoon_projectile")
	if harpoons.size() == 1:
		spear = harpoons[0]
		spear.set_physics_process(false)
		spear.global_position = player.global_position + Vector3.UP * 0.95 + FORWARD * 31.3
		spear.StepTicksForTest(1)
		assert_bool(bool(spear.Returning)).override_failure_message(
			"Harpoon > 1000 px switches to return").is_true()
	await _clear_combat()

	# > 2000 px kill; default Bleeding roll is within 8-12 seconds.
	player.UseHeldOverrideForTest = true
	player.HarpoonBleedDurationOverrideForTest = -1.0
	_select(player, "Harpoon")
	player.UseSelectedItem()
	harpoons = _active_group("harpoon_projectile")
	if harpoons.size() == 1:
		spear = harpoons[0]
		spear.set_physics_process(false)
		var bleed_dummy = _spawn_dummy(world,
			spear.global_position + FORWARD * 0.5 - Vector3.UP * 0.6, 100000)
		await get_tree().physics_frame
		await get_tree().physics_frame
		spear.StepTicksForTest(1)
		var secs := float(bleed_dummy.GetDebuffRemaining("Bleeding"))
		assert_bool(secs >= 8.0 and secs <= 12.0).override_failure_message(
			"Harpoon Bleeding Next(8,13) should be 8-12 s, got %.2f" % secs).is_true()
		spear.global_position = player.global_position + Vector3.UP * 0.95 + FORWARD * 63.0
		spear.StepTicksForTest(1)
		assert_bool(bool(spear.Finished)).override_failure_message(
			"Harpoon beyond 2000 px must despawn").is_true()
	await _clear_combat()
	player.UseHeldOverrideForTest = false
	await Helper.dispose_world(self, world)
