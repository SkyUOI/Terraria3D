class_name TestBiomeChestWeapons
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 hardmode dungeon biome chest weapons:
# - Rainbow Gun 1260 / Projectile 250 controller + 251 trail segments:
#   mana 20, useTime 40, damage 45, KB 2.5, shootSpeed 16. 250 (aiStyle 46)
#   spawns 251 every 2 updates after localAI0 > 4 (ticks 5,7,9...), renormalizes
#   speed to 15.95 * scale (scale 1.25); ai0 advances by 1 (or 1 - vel.Y/3 while
#   rising); after ai0 > 30 gravity +0.5 px/update and horizontal drag 0.95/1.05.
#   251 is a friendly magic trail with 10-tick static immunity, velocity *= 0.98,
#   alpha fade-in over first 10 updates and fade-out over last 10.
# - Vampire Knives 1569 / Projectile 304 + heal orb 305:
#   autoReuse, useTime/useAnimation 16, damage 29, KB 2.75, shootSpeed 15,
#   4 + 1/2 + 1/4 + 1/8 + 1/16 knives with rand(-35,36)*0.05*i spread normalized
#   back to speed; after ai0 >= 30 alpha += 10, damage *= 0.9, knockback *= 0.9,
#   despawn at alpha >= 255; 7.5% actual damage lifesteal pool (80 Classic /
#   70 Expert+, +0.6/+0.5 per tick) delivered by 305 orbs (extraUpdates 10).
# - Scourge of the Corruptor 1571 / Projectile 306 + tiny homing eaters 307:
#   autoReuse, useTime 20, damage 70, KB 5, shootSpeed 14, extraUpdates 1.
#   306 fades alpha -50/update; on death spawns 2-4 (1% 15) 307 with
#   damage*0.75 and (int)(KB*0.35), burst velocity rand(-35,36)*0.02*10
#   = +-7 px/update per axis. 307: extraUpdates 3, timeLeft 600,
#   alpha -50/update then extraUpdates 0, 2-frame animation every 6 updates,
#   after 30 updates acquires nearest chaseable target within 800px Manhattan
#   with LOS (sets friendly), steers at 13 px/update with 0.35 px/update^2
#   per-axis acceleration, and bounces off tiles up to 5 times.

const PX := 0.5 / 16.0
const RAINBOW_CONTROLLER_SPEED_PX := 15.95 * 1.25
const RAINBOW_TRAIL_LIFETIME := 2400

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
	player.ResetBiomeChestWeaponsForTest()
	player.ClearWeaponHitImmunityForTest()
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
	player.SetThirdPersonView(false)
	player.velocity = Vector3.ZERO
	var cam: Camera3D = get_tree().root.get_camera_3d()
	player.AimOverrideForTest = -cam.global_basis.z.normalized()
	return cam

func _clear_combat() -> void:
	for group_name in [
		"rainbow_gun_projectile", "vampire_knife_projectile", "vampire_heal_orb",
		"scourge_projectile", "scourge_tiny_eater", "magic_projectile",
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

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 1000, current_hp: int = -1) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.set_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.DefensePenalty = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp if current_hp < 0 else current_hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _active_nodes(group_name: String) -> Array:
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

func _floor_origin(world: Node, player: CharacterBody3D) -> Vector3i:
	return Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-4, 6, 8)

func _stage_floor(world: Node, origin: Vector3i) -> Vector3:
	var tool = world.Terrain.get_voxel_tool()
	for x in range(origin.x - 7, origin.x + 8):
		for z in range(origin.z - 5, origin.z + 6):
			for y in range(origin.y, origin.y + 9):
				tool.set_voxel(Vector3i(x, y, z), 0)
			tool.set_voxel(Vector3i(x, origin.y - 1, z), int(world.GetBlockModel("Stone")))
	tool = null
	await get_tree().process_frame
	return world.Terrain.to_global(Vector3(origin.x + 0.5, origin.y, origin.z + 0.5))

func test_biome_chest_weapon_data_assets_localization_and_dispatch() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	for spec in [[251, 32, 32], [304, 14, 30], [305, 1, 1], [306, 34, 34], [307, 16, 36]]:
		var path := "res://resources/images/Projectile_%d.png" % int(spec[0])
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).is_equal(int(spec[1]))
		assert_int(tex.get_height()).is_equal(int(spec[2]))
	for icon in ["Item_1260", "Item_1569", "Item_1571"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % icon)
			).override_failure_message("Missing icon " + icon).is_true()

	var parsed: Variant = JSON.parse_string(
		FileAccess.get_file_as_string("res://resources/data/vanilla/items.json"))
	assert_object(parsed).is_not_null()
	if typeof(parsed) == TYPE_DICTIONARY:
		var items: Dictionary = parsed["items"]
		var rainbow: Dictionary = items["RainbowGun"]
		assert_str(str(rainbow.get("displayName", ""))).is_equal("Rainbow Gun")
		assert_int(int(rainbow.get("damage", 0))).is_equal(45)
		assert_float(float(rainbow.get("knockBack", 0.0))).is_equal_approx(2.5, 0.001)
		assert_bool(bool(rainbow.get("autoReuse", false))).is_false()
		var knives: Dictionary = items["VampireKnives"]
		assert_int(int(knives.get("damage", 0))).is_equal(29)
		assert_float(float(knives.get("knockBack", 0.0))).is_equal_approx(2.75, 0.001)
		assert_bool(bool(knives.get("autoReuse", false))).is_true()
		var scourge: Dictionary = items["ScourgeoftheCorruptor"]
		assert_int(int(scourge.get("damage", 0))).is_equal(70)
		assert_float(float(scourge.get("knockBack", 0.0))).is_equal_approx(5.0, 0.001)
		assert_bool(bool(scourge.get("autoReuse", false))).is_true()

	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in [
			"Items.ItemName.RainbowGun", "Items.ItemTooltip.RainbowGun",
			"Items.ItemName.VampireKnives", "Items.ItemTooltip.VampireKnives",
			"Items.ItemName.ScourgeoftheCorruptor", "Items.ItemTooltip.ScourgeoftheCorruptor",
		]:
			var text := str(TranslationServer.translate(key))
			assert_bool(text != key and not text.is_empty()).override_failure_message(
				"Missing vanilla localization %s (%s)" % [key, locale]).is_true()
	TranslationServer.set_locale(previous_locale)

	assert_int(int(player.GetMagicManaCost("RainbowGun"))).is_equal(20)
	assert_int(int(player.GetMagicManaCost("VampireKnives"))).is_equal(-1)
	assert_int(int(player.GetMagicManaCost("ScourgeoftheCorruptor"))).is_equal(-1)

	var original_auto: bool = bool(player.AutoReuseAllItemsForTest)
	player.AutoReuseAllItemsForTest = false
	_select(player, "RainbowGun")
	assert_int(int(player.SelectedItemCategoryForTest)).is_equal(1)
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
		"Rainbow Gun is not autoReuse").is_false()
	_select(player, "VampireKnives")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
		"Vampire Knives autoReuse should allow held use").is_true()
	_select(player, "ScourgeoftheCorruptor")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).override_failure_message(
		"Scourge of the Corruptor autoReuse should allow held use").is_true()
	player.AutoReuseAllItemsForTest = original_auto

	# Rainbow Gun cast: mana 20, 40-tick useTime, Projectile 250 with vanilla stats.
	player.ResetBiomeChestWeaponsForTest()
	player.ResetUseCooldownForTest()
	_select(player, "RainbowGun")
	player.ResetBiomeChestWeaponsForTest()
	player.Mana = 500
	player.UseSelectedItem()
	assert_int(int(player.Mana)).override_failure_message(
		"Rainbow Gun should consume 20 mana").is_equal(480)
	_close(float(player.GetUseCooldownForTest()), 40.0 / 60.0, "Rainbow Gun useTime 40")
	_close(float(player.LastSwingDuration), 40.0 / 60.0, "Rainbow Gun useAnimation 40")
	assert_int(int(player.RainbowGunsFired)).is_equal(1)
	var fields := _active_nodes("rainbow_gun_projectile")
	assert_int(fields.size()).is_equal(1)
	if fields.size() == 1:
		var field = fields[0]
		assert_int(int(field.ProjectileId)).is_equal(250)
		assert_int(int(field.Damage)).is_equal(45)
		_close(float(field.Knockback), 2.5, "Rainbow Gun knockback")
		assert_int(int(field.CritChance)).is_equal(
			int(player.MagicCritChance) + int(player.SelectedItemCriticalBonus))
		_close(float(field.InitialSpeedPxPerUpdate), 16.0, "Rainbow Gun shootSpeed 16")
		_close(float(field.VisualScale), 1.25, "Rainbow Gun controller scale 1.25")
		assert_float(field.InitialDirection.dot(player.AimDirection)).is_equal_approx(1.0, 0.001)
		assert_int(int(field.TicksRemaining)).is_equal(2400)

	# Insufficient mana: no cast, no mana spent, no extra field.
	player.ResetUseCooldownForTest()
	player.Mana = 10
	player.UseSelectedItem()
	assert_int(int(player.Mana)).is_equal(10)
	assert_int(int(player.RainbowGunsFired)).is_equal(1)
	assert_int(_active_nodes("rainbow_gun_projectile").size()).is_equal(1)
	player.Mana = 500

	# Melee throw cooldowns (16 and 20 ticks).
	_select(player, "VampireKnives")
	player.ResetBiomeChestWeaponsForTest()
	player.VampireKnivesCountOverrideForTest = 1
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 16.0 / 60.0, "Vampire Knives useTime 16")
	_close(float(player.LastSwingDuration), 16.0 / 60.0, "Vampire Knives useAnimation 16")
	_select(player, "ScourgeoftheCorruptor")
	player.ResetBiomeChestWeaponsForTest()
	player.ScourgeBurstCountOverrideForTest = 1
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 20.0 / 60.0, "Scourge useTime 20")
	_close(float(player.LastSwingDuration), 20.0 / 60.0, "Scourge useAnimation 20")
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_rainbow_gun_controller_trail_static_immunity_and_refire() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	var forward: Vector3 = player.AimDirection.normalized()
	var RainbowScript = load("res://src/items/RainbowGunProjectile.cs")

	# Controller timing, speed normalization, trail cadence and gravity threshold.
	var field = RainbowScript.new()
	field.OwnerPlayer = player
	field.Damage = 45
	field.CritChance = 0
	field.ApplyDamageVariance = false
	field.Knockback = 2.5
	field.InitialDirection = forward
	field.InitialSpeedPxPerUpdate = 16.0
	field.VisualScale = 1.25
	var start: Vector3 = player.global_position + Vector3.UP * 12.0 + forward * 3.0
	world.add_child(field)
	field.global_position = start
	field.StepTicksForTest(1)
	assert_int(int(field.TicksProcessed)).is_equal(1)
	assert_int(int(field.OrbTicksProcessed)).is_equal(1)
	assert_int(int(field.TrailSegmentsSpawned)).is_equal(0)
	assert_int(int(field.LocalAi0)).is_equal(1)
	assert_int(int(field.TicksRemaining)).is_equal(2399)
	_close(float(field.VelocityPxPerUpdate.length()), RAINBOW_CONTROLLER_SPEED_PX,
		"Projectile 250 first update speed 15.95 * 1.25", 0.001)
	assert_int(int(field.ActiveTrailSegments)).is_equal(0)
	field.StepTicksForTest(3)
	assert_int(int(field.LocalAi0)).is_equal(4)
	assert_int(int(field.TrailSegmentsSpawned)).is_equal(0)
	field.StepTicksForTest(1)
	assert_int(int(field.LocalAi0)).is_equal(3)
	assert_int(int(field.TrailSegmentsSpawned)).is_equal(1)
	assert_int(int(field.ActiveTrailSegments)).is_equal(1)
	assert_int(int(field.TicksProcessed)).is_equal(5)
	_close(float(field.OldestTrailAlphaForTest), 255.0, "trail spawn tick alpha 255")
	_close(float(field.OldestTrailTicksRemainingForTest), 2399.0, "trail ticks remaining")
	field.StepTicksForTest(1)
	_close(float(field.OldestTrailAlphaForTest), 230.0, "trail fade-in tick 2")
	field.StepTicksForTest(9)
	_close(float(field.OldestTrailAlphaForTest), 0.0, "trail fully faded in at tick 11")
	assert_int(int(field.TrailSegmentsSpawned)).is_equal(6)
	assert_int(int(field.ActiveTrailSegments)).is_equal(6)
	assert_int(int(field.TicksRemaining)).is_equal(2385)
	# 16 more ticks: ai0 reaches 31, gravity +0.5 px/update down and speed stays fixed.
	field.StepTicksForTest(16)
	assert_float(float(field.Ai0)).is_equal_approx(31.0, 0.001)
	assert_float(float(field.VelocityPxPerUpdate.y)).is_less(-0.4)
	_close(float(field.VelocityPxPerUpdate.length()), RAINBOW_CONTROLLER_SPEED_PX,
		"controller speed remains normalized after gravity", 0.001)
	assert_int(int(field.TrailSegmentsSpawned)).is_equal(14)
	assert_int(int(field.TicksProcessed)).is_equal(31)
	field.ForceKill()
	field = null
	await _clear_combat()

	# Trail hits and shared 10-tick static immunity across all 251 segments.
	var trail_field = RainbowScript.new()
	trail_field.OwnerPlayer = player
	trail_field.Damage = 45
	trail_field.CritChance = 0
	trail_field.ApplyDamageVariance = false
	trail_field.Knockback = 2.5
	trail_field.InitialDirection = forward
	trail_field.InitialSpeedPxPerUpdate = 16.0
	trail_field.VisualScale = 1.25
	world.add_child(trail_field)
	trail_field.global_position = start
	trail_field.StepTicksForTest(5)
	var seg_pos: Vector3 = trail_field.LastTrailSegmentPosition
	var dummy = _spawn_dummy(world, seg_pos - Vector3.UP * 0.6, 1000)
	assert_object(dummy).is_not_null()
	trail_field.StepTicksForTest(1)
	assert_int(int(trail_field.TrailHits)).is_equal(1)
	assert_int(int(trail_field.TrailStaticHits)).is_equal(1)
	assert_str(str(trail_field.LastTrailHitTypeId)).is_equal(str(dummy.TypeId))
	assert_int(int(dummy.Health.CurrentHealth)).override_failure_message(
		"Rainbow trail should deal 45 magic damage").is_equal(955)
	# 9 more ticks stay blocked; the 10th tick after the hit lands again.
	trail_field.StepTicksForTest(9)
	assert_int(int(trail_field.TrailHits)).override_failure_message(
		"251 static immunity must block hits for 10 ticks").is_equal(1)
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(955)
	trail_field.StepTicksForTest(1)
	assert_int(int(trail_field.TrailHits)).is_equal(2)
	assert_int(int(trail_field.TrailStaticHits)).is_equal(2)
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(910)
	assert_int(int(trail_field.TicksProcessed)).is_equal(16)
	trail_field.ForceKill()
	await _clear_combat()

	# Player refire kills the owner's old 250/251 field before spawning a new one.
	_select(player, "RainbowGun")
	player.ResetBiomeChestWeaponsForTest()
	player.Mana = 500
	player.UseSelectedItem()
	var first_fields := _active_nodes("rainbow_gun_projectile")
	assert_int(first_fields.size()).is_equal(1)
	var old_field = first_fields[0] if first_fields.size() == 1 else null
	player.ResetUseCooldownForTest()
	player.Mana = 500
	player.UseSelectedItem()
	assert_int(int(player.RainbowGunsFired)).is_equal(2)
	if old_field != null:
		assert_bool(bool(old_field.Finished)).override_failure_message(
			"Firing Rainbow Gun again must kill the existing 250/251 field").is_true()
	assert_int(_active_nodes("rainbow_gun_projectile").size()).is_equal(1)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_vampire_knives_throw_spread_decay_and_lifesteal() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	var forward: Vector3 = player.AimDirection.normalized()
	var right: Vector3 = cam.global_basis.x.normalized()
	var up: Vector3 = cam.global_basis.y.normalized()
	var KnifeScript = load("res://src/items/VampireKnifeProjectile.cs")

	# Player throw: 4 base + bonus roll override 6, spread roll +35, speed 15.
	player.ResetBiomeChestWeaponsForTest()
	_select(player, "VampireKnives")
	player.ResetBiomeChestWeaponsForTest()
	player.VampireKnivesCountOverrideForTest = 6
	player.VampireKnivesSpreadRollOverrideForTest = 35
	player.UseSelectedItem()
	assert_int(int(player.VampireKnivesThrown)).is_equal(6)
	var knives := _active_nodes("vampire_knife_projectile")
	assert_int(knives.size()).is_equal(6)
	var straight_count := 0
	var max_lateral := 0.0
	var second_lateral := -1.0
	for knife in knives:
		assert_int(int(knife.ProjectileId)).is_equal(304)
		assert_int(int(knife.Damage)).is_equal(29)
		_close(float(knife.Knockback), 2.75, "Vampire Knife knockback")
		_close(float(knife.VelocityPxPerUpdate.length()), 15.0, "Vampire Knife speed 15")
		var fwd := float(knife.VelocityPxPerUpdate.dot(forward))
		assert_float(fwd).is_greater(0.0)
		var lateral := Vector2(float(knife.VelocityPxPerUpdate.dot(right)),
			float(knife.VelocityPxPerUpdate.dot(up))).length()
		if lateral < 0.001:
			straight_count += 1
		if second_lateral < 0.0:
			second_lateral = lateral
		max_lateral = maxf(max_lateral, lateral)
	assert_int(straight_count).override_failure_message(
		"Knife i=0 has zero spread and must fly straight forward").is_equal(1)
	var expected_lateral := (15.0 * (sqrt(2.0) * 35.0 * 0.25)
		/ sqrt(15.0 * 15.0 + 2.0 * (35.0 * 0.25) * (35.0 * 0.25)))
	_close(max_lateral, expected_lateral, "largest spread i=5 lateral component", 0.03)
	assert_float(second_lateral).is_less(max_lateral)
	await _clear_combat()

	# Roll override 0: every knife is perfectly straight despite i > 0.
	player.ResetBiomeChestWeaponsForTest()
	player.VampireKnivesCountOverrideForTest = 2
	player.VampireKnivesSpreadRollOverrideForTest = 0
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var straight_knives := _active_nodes("vampire_knife_projectile")
	assert_int(straight_knives.size()).is_equal(2)
	for knife in straight_knives:
		_close(float(knife.VelocityPxPerUpdate.dot(forward)), 15.0,
			"zero-roll Vampire Knife forward speed", 0.01)
		assert_float(absf(float(knife.VelocityPxPerUpdate.dot(right)))).is_less(0.001)
		assert_float(absf(float(knife.VelocityPxPerUpdate.dot(up)))).is_less(0.001)
	await _clear_combat()

	# Melee speed (Feral Claws +12%) scales useTime/useAnimation and projectile speed.
	player.ResetBiomeChestWeaponsForTest()
	player.GiveItem("FeralClaws", 1)
	assert_bool(player.EquipAccessory("FeralClaws")).is_true()
	_select(player, "VampireKnives")
	player.ResetBiomeChestWeaponsForTest()
	player.VampireKnivesCountOverrideForTest = 4
	player.VampireKnivesSpreadRollOverrideForTest = 0
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 16.0 / 60.0 / 1.12,
		"Vampire Knives useTime with meleeSpeed 1.12")
	_close(float(player.LastSwingDuration), 16.0 / 60.0 / 1.12,
		"Vampire Knives useAnimation with meleeSpeed 1.12")
	var fast_knives := _active_nodes("vampire_knife_projectile")
	assert_int(fast_knives.size()).is_equal(4)
	if fast_knives.size() > 0:
		_close(float(fast_knives[0].VelocityPxPerUpdate.length()), 15.0 / 1.12,
			"Vampire Knife shootSpeed / meleeSpeed")
	player.ClearEquippedGear()
	await _clear_combat()

	# Projectile 304 decay: alpha 0 on first update, then +10 and damage/KB *0.9
	# per update at ai0 >= 30; despawn at alpha >= 255 (55th update).
	var decay = KnifeScript.new()
	decay.OwnerPlayer = player
	decay.Damage = 29
	decay.CritChance = 0
	decay.ApplyDamageVariance = false
	decay.Knockback = 2.75
	decay.VelocityPxPerUpdate = forward * 15.0
	world.add_child(decay)
	decay.global_position = player.global_position + Vector3.UP * 25.0 + forward * 2.0
	decay.StepTicksForTest(1)
	assert_int(int(decay.LocalAi0)).is_equal(1)
	assert_float(float(decay.Alpha)).is_equal_approx(0.0, 0.001)
	assert_int(int(decay.TicksProcessed)).is_equal(1)
	decay.StepTicksForTest(28)
	assert_int(int(decay.Ai0)).is_equal(29)
	assert_int(int(decay.Damage)).is_equal(29)
	_close(float(decay.Knockback), 2.75, "knife knockback before decay")
	assert_float(float(decay.Alpha)).is_equal_approx(0.0, 0.001)
	decay.StepTicksForTest(1)
	assert_int(int(decay.Ai0)).is_equal(30)
	assert_float(float(decay.Alpha)).is_equal_approx(10.0, 0.001)
	assert_int(int(decay.Damage)).override_failure_message(
		"304 update 30 damage = int(29*0.9) = 26").is_equal(26)
	_close(float(decay.Knockback), 2.75 * 0.9, "304 knockback *0.9 at update 30")
	decay.StepTicksForTest(1)
	assert_int(int(decay.Ai0)).is_equal(31)
	assert_float(float(decay.Alpha)).is_equal_approx(20.0, 0.001)
	assert_int(int(decay.Damage)).is_equal(23)
	decay.StepTicksForTest(24)
	assert_int(int(decay.Ai0)).is_equal(55)
	assert_bool(bool(decay.Despawned)).override_failure_message(
		"304 should despawn when alpha reaches 255").is_true()
	assert_bool(bool(decay.Finished)).is_true()
	await _clear_combat()

	# Deterministic hit + 7.5% life steal + Projectile 305 orb flight and heal.
	player.ResetBiomeChestWeaponsForTest()
	player.Health = 1000
	player.ClearAllBuffsForTest()
	player.SetVampireLifeStealForTest(80.0)
	var hit_center: Vector3 = player.global_position + Vector3.UP * 3.0 + forward * 5.0
	var dummy = _spawn_dummy(world, hit_center - Vector3.UP * 0.6, 1000)
	var hit_knife = KnifeScript.new()
	hit_knife.OwnerPlayer = player
	hit_knife.Damage = 29
	hit_knife.CritChance = 0
	hit_knife.ApplyDamageVariance = false
	hit_knife.Knockback = 2.75
	hit_knife.VelocityPxPerUpdate = forward * 15.0
	world.add_child(hit_knife)
	hit_knife.global_position = hit_center
	hit_knife.StepTicksForTest(1)
	assert_int(int(hit_knife.HitsRegistered)).is_equal(1)
	assert_int(int(hit_knife.LastDealtDamage)).is_equal(29)
	assert_bool(bool(hit_knife.Finished)).is_true()
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(971)
	assert_int(int(player.VampireHealOrbsSpawned)).is_equal(1)
	_close(float(player.VampireLifeStealForTest), 80.0 - 29.0 * 0.075,
		"lifeSteal pool spent 7.5% of dealt damage")
	var orbs := _active_nodes("vampire_heal_orb")
	assert_int(orbs.size()).is_equal(1)
	if orbs.size() == 1:
		var orb = orbs[0]
		_close(float(orb.HealAmountFloat), 29.0 * 0.075, "heal orb ai[1] float amount")
		assert_int(int(orb.HealAmount)).is_equal(2)
		for _i in range(200):
			if bool(orb.Finished):
				break
			orb.StepTicksForTest(1)
			if not is_instance_valid(orb):
				break
		if is_instance_valid(orb):
			assert_bool(bool(orb.Finished)).override_failure_message(
				"Vampire heal orb should reach the owner").is_true()
			assert_bool(bool(orb.Arrived)).is_true()
			assert_bool(bool(orb.HealingApplied)).is_true()
			assert_int(int(orb.LastHealApplied)).is_equal(2)
		assert_int(int(player.Health)).override_failure_message(
			"Heal orb should restore int(2.175)=2 HP").is_equal(1002)
		assert_int(int(player.VampireHealingTotal)).is_equal(2)
	await _clear_combat()

	# Moon Bite blocks new heal orbs and collection of an in-flight orb.
	player.ResetBiomeChestWeaponsForTest()
	player.Health = 1000
	player.ApplyBuff("MoonBite", 5.0)
	assert_bool(bool(player.MoonLeechActive)).is_true()
	var mb_dummy = _spawn_dummy(world, hit_center - Vector3.UP * 0.6, 1000)
	var mb_knife = KnifeScript.new()
	mb_knife.OwnerPlayer = player
	mb_knife.Damage = 29
	mb_knife.CritChance = 0
	mb_knife.ApplyDamageVariance = false
	mb_knife.Knockback = 2.75
	mb_knife.VelocityPxPerUpdate = forward * 15.0
	world.add_child(mb_knife)
	mb_knife.global_position = hit_center
	mb_knife.StepTicksForTest(1)
	assert_int(int(mb_knife.HitsRegistered)).is_equal(1)
	assert_int(int(player.VampireHealOrbsSpawned)).is_equal(0)
	_close(float(player.VampireLifeStealForTest), 80.0, "Moon Bite must not spend lifeSteal")
	var blocked_orb = player.SpawnVampireHealOrb(
		player.global_position + Vector3.UP * 0.95 + forward * 3.0, 4.0)
	assert_object(blocked_orb).is_not_null()
	if blocked_orb != null:
		for _i in range(200):
			if bool(blocked_orb.Finished):
				break
			blocked_orb.StepTicksForTest(1)
			if not is_instance_valid(blocked_orb):
				break
		if is_instance_valid(blocked_orb):
			assert_bool(bool(blocked_orb.BlockedByMoonLeech)).is_true()
			assert_bool(bool(blocked_orb.HealingApplied)).is_false()
	assert_int(int(player.Health)).is_equal(1000)
	player.RemoveBuff("MoonBite")
	await _clear_combat()

	# Pool exhausted or int(heal)==0: no orb spawned.
	player.ResetBiomeChestWeaponsForTest()
	player.SetVampireLifeStealForTest(0.0)
	_spawn_dummy(world, hit_center - Vector3.UP * 0.6, 1000)
	var zero_pool_knife = KnifeScript.new()
	zero_pool_knife.OwnerPlayer = player
	zero_pool_knife.Damage = 29
	zero_pool_knife.CritChance = 0
	zero_pool_knife.ApplyDamageVariance = false
	zero_pool_knife.Knockback = 2.75
	zero_pool_knife.VelocityPxPerUpdate = forward * 15.0
	world.add_child(zero_pool_knife)
	zero_pool_knife.global_position = hit_center
	zero_pool_knife.StepTicksForTest(1)
	assert_int(int(zero_pool_knife.HitsRegistered)).is_equal(1)
	assert_int(int(player.VampireHealOrbsSpawned)).is_equal(0)
	_close(float(player.VampireLifeStealForTest), 0.0, "empty pool stays empty")
	await _clear_combat()

	player.ResetBiomeChestWeaponsForTest()
	player.SetVampireLifeStealForTest(80.0)
	_spawn_dummy(world, hit_center - Vector3.UP * 0.6, 1000)
	var tiny_damage_knife = KnifeScript.new()
	tiny_damage_knife.OwnerPlayer = player
	tiny_damage_knife.Damage = 10
	tiny_damage_knife.CritChance = 0
	tiny_damage_knife.ApplyDamageVariance = false
	tiny_damage_knife.Knockback = 2.75
	tiny_damage_knife.VelocityPxPerUpdate = forward * 15.0
	world.add_child(tiny_damage_knife)
	tiny_damage_knife.global_position = hit_center
	tiny_damage_knife.StepTicksForTest(1)
	assert_int(int(tiny_damage_knife.LastDealtDamage)).is_equal(10)
	assert_int(int(player.VampireHealOrbsSpawned)).is_equal(0)
	_close(float(player.VampireLifeStealForTest), 80.0, "int(10*0.075)=0 spends nothing")
	await _clear_combat()

	# lifeMax <= 5 targets never trigger vampireHeal (Damage_PVE flag10).
	_spawn_dummy(world, hit_center - Vector3.UP * 0.6, 5)
	var critter_knife = KnifeScript.new()
	critter_knife.OwnerPlayer = player
	critter_knife.Damage = 29
	critter_knife.CritChance = 0
	critter_knife.ApplyDamageVariance = false
	critter_knife.Knockback = 2.75
	critter_knife.VelocityPxPerUpdate = forward * 15.0
	world.add_child(critter_knife)
	critter_knife.global_position = hit_center
	critter_knife.StepTicksForTest(1)
	assert_int(int(critter_knife.HitsRegistered)).is_equal(1)
	assert_int(int(player.VampireHealOrbsSpawned)).is_equal(0)
	_close(float(player.VampireLifeStealForTest), 80.0, "lifeMax 5 spends nothing")
	await _clear_combat()

	# lifeSteal pool regen: Classic cap 80 (+0.6/tick), Expert/Master cap 70 (+0.5/tick).
	player.ResetBiomeChestWeaponsForTest()
	assert_int(int(player.VampireLifeStealCapForTest)).is_equal(80)
	player.SetVampireLifeStealForTest(0.0)
	player.AdvanceBiomeChestLifeStealForTest(10)
	_close(float(player.VampireLifeStealForTest), 6.0, "Classic lifeSteal +0.6/tick")
	player.AdvanceBiomeChestLifeStealForTest(200)
	_close(float(player.VampireLifeStealForTest), 80.0, "Classic lifeSteal cap 80")
	world.SetWorldDifficulty("Expert")
	player.ResetBiomeChestWeaponsForTest()
	assert_int(int(player.VampireLifeStealCapForTest)).is_equal(70)
	player.SetVampireLifeStealForTest(0.0)
	player.AdvanceBiomeChestLifeStealForTest(10)
	_close(float(player.VampireLifeStealForTest), 5.0, "Expert lifeSteal +0.5/tick")
	player.AdvanceBiomeChestLifeStealForTest(200)
	_close(float(player.VampireLifeStealForTest), 70.0, "Expert lifeSteal cap 70")
	world.SetWorldDifficulty("Classic")
	await Helper.dispose_world(self, world)

func test_scourge_projectile_burst_tiny_eaters_homing_and_bounce() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	await _clear_combat()
	var forward: Vector3 = player.AimDirection.normalized()
	var right: Vector3 = cam.global_basis.x.normalized()
	var up: Vector3 = cam.global_basis.y.normalized()
	var ScourgeScript = load("res://src/items/ScourgeProjectile.cs")
	var TinyScript = load("res://src/items/ScourgeTinyEaterProjectile.cs")

	# Player cast stats and overrides propagation.
	player.ResetBiomeChestWeaponsForTest()
	_select(player, "ScourgeoftheCorruptor")
	player.ResetBiomeChestWeaponsForTest()
	player.ScourgeBurstCountOverrideForTest = 3
	player.ScourgeBurstVelocityRollOverrideForTest = 20
	player.UseSelectedItem()
	assert_int(int(player.ScourgeShotsFired)).is_equal(1)
	var projectiles := _active_nodes("scourge_projectile")
	assert_int(projectiles.size()).is_equal(1)
	if projectiles.size() == 1:
		var p = projectiles[0]
		assert_int(int(p.ProjectileId)).is_equal(306)
		assert_int(int(p.Damage)).is_equal(70)
		_close(float(p.Knockback), 5.0, "Scourge knockback")
		assert_int(int(p.ExtraUpdates)).is_equal(1)
		assert_int(int(p.RemainingUpdates)).is_equal(3600)
		_close(float(p.VelocityPxPerUpdate.length()), 14.0, "Scourge shootSpeed 14")
		assert_float(p.VelocityPxPerUpdate.normalized().dot(forward)).is_equal_approx(1.0, 0.001)
		assert_int(int(p.BurstCountOverrideForTest)).is_equal(3)
		assert_int(int(p.BurstVelocityRollOverrideForTest)).is_equal(20)
	await _clear_combat()

	# Feral Claws melee speed scales useTime/useAnimation and shootSpeed / meleeSpeed.
	player.GiveItem("FeralClaws", 1)
	assert_bool(player.EquipAccessory("FeralClaws")).is_true()
	_select(player, "ScourgeoftheCorruptor")
	player.ResetBiomeChestWeaponsForTest()
	player.ScourgeBurstCountOverrideForTest = 1
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 20.0 / 60.0 / 1.12,
		"Scourge useTime with meleeSpeed 1.12")
	_close(float(player.LastSwingDuration), 20.0 / 60.0 / 1.12,
		"Scourge useAnimation with meleeSpeed 1.12")
	var fast_scourge := _active_nodes("scourge_projectile")
	if fast_scourge.size() == 1:
		_close(float(fast_scourge[0].VelocityPxPerUpdate.length()), 14.0 / 1.12,
			"Scourge shootSpeed / meleeSpeed")
	player.ClearEquippedGear()
	await _clear_combat()

	# Projectile 306 extraUpdates 1: 2 updates per tick, alpha -50/update from 255.
	var eater = ScourgeScript.new()
	eater.OwnerPlayer = player
	eater.Damage = 70
	eater.CritChance = 0
	eater.ApplyDamageVariance = false
	eater.Knockback = 5.0
	eater.InitialDirection = forward
	eater.InitialSpeedPxPerUpdate = 14.0
	eater.BurstCountOverrideForTest = 3
	eater.BurstVelocityRollOverrideForTest = 20
	var start: Vector3 = player.global_position + Vector3.UP * 15.0 + forward * 3.0
	world.add_child(eater)
	eater.global_position = start
	eater.StepTicksForTest(1)
	assert_int(int(eater.TicksProcessed)).is_equal(1)
	assert_int(int(eater.UpdatesProcessed)).is_equal(2)
	assert_int(int(eater.RemainingUpdates)).is_equal(3598)
	_close(float(eater.Alpha), 155.0, "306 alpha after two updates")
	_close(float((eater.global_position - start).dot(forward)), 2.0 * 14.0 * PX,
		"306 moves 2*14 px per tick", 0.005)
	eater.StepTicksForTest(2)
	assert_int(int(eater.UpdatesProcessed)).is_equal(6)
	assert_int(int(eater.RemainingUpdates)).is_equal(3594)
	_close(float(eater.Alpha), 0.0, "306 fades to alpha 0 after 6 updates")
	eater.ForceKillForTest(false)
	eater = null
	await _clear_combat()

	# Enemy hit: 306 deals 70 damage and bursts 3 tiny eaters with 75% damage,
	# (int)(KB*0.35), and rand roll 20 -> +-4 px/update per camera right/up axis.
	var hit_eater = ScourgeScript.new()
	hit_eater.OwnerPlayer = player
	hit_eater.Damage = 70
	hit_eater.CritChance = 0
	hit_eater.ApplyDamageVariance = false
	hit_eater.Knockback = 5.0
	hit_eater.InitialDirection = forward
	hit_eater.InitialSpeedPxPerUpdate = 14.0
	hit_eater.BurstCountOverrideForTest = 3
	hit_eater.BurstVelocityRollOverrideForTest = 20
	world.add_child(hit_eater)
	hit_eater.global_position = start
	var dummy = _spawn_dummy(world, start + forward * 1.2 - Vector3.UP * 0.6, 1000)
	hit_eater.StepTicksForTest(1)
	assert_bool(bool(hit_eater.FinishedByEnemy)).is_true()
	assert_bool(bool(hit_eater.Finished)).is_true()
	assert_int(int(hit_eater.HitsRegistered)).is_equal(1)
	assert_int(int(hit_eater.SpawnedTinyEaters)).is_equal(3)
	assert_int(int(hit_eater.LastTinyEaterDamage)).is_equal(52)
	_close(float(hit_eater.LastTinyEaterKnockback), 1.0, "(int)(5*0.35)=1")
	assert_int(int(dummy.Health.CurrentHealth)).is_equal(930)
	var tinies := _active_nodes("scourge_tiny_eater")
	assert_int(tinies.size()).is_equal(3)
	for tiny in tinies:
		assert_int(int(tiny.ProjectileId)).is_equal(307)
		assert_int(int(tiny.Damage)).is_equal(52)
		_close(float(tiny.Knockback), 1.0, "307 knockback")
		assert_int(int(tiny.ExtraUpdates)).is_equal(3)
		assert_int(int(tiny.RemainingUpdates)).is_equal(600)
		assert_float(float(tiny.Alpha)).is_equal_approx(255.0, 0.001)
		assert_bool(bool(tiny.IsFriendly)).is_false()
		_close(float(tiny.VelocityPxPerUpdate.dot(right)), 4.0,
			"307 burst right velocity rand*0.02*10", 0.01)
		_close(float(tiny.VelocityPxPerUpdate.dot(up)), 4.0,
			"307 burst up velocity rand*0.02*10", 0.01)
		assert_float(absf(float(tiny.VelocityPxPerUpdate.dot(forward)))).is_less(0.01)
		_close(float(tiny.VelocityPxPerUpdate.length()), sqrt(32.0),
			"307 burst speed sqrt(4^2+4^2)", 0.01)
	await _clear_combat()

	# Jackpot 15 override, random 2..4 timeout burst, and no-burst kill.
	var jackpot = ScourgeScript.new()
	jackpot.OwnerPlayer = player
	jackpot.Damage = 100
	jackpot.Knockback = 7.0
	jackpot.BurstCountOverrideForTest = 15
	jackpot.BurstVelocityRollOverrideForTest = 0
	world.add_child(jackpot)
	jackpot.global_position = start
	jackpot.ForceKillForTest(true)
	assert_int(int(jackpot.SpawnedTinyEaters)).is_equal(15)
	assert_int(int(jackpot.LastTinyEaterDamage)).is_equal(75)
	_close(float(jackpot.LastTinyEaterKnockback), 2.0, "(int)(7*0.35)=2")
	await _clear_combat()

	var timeout_eater = ScourgeScript.new()
	timeout_eater.OwnerPlayer = player
	timeout_eater.Damage = 70
	timeout_eater.Knockback = 5.0
	timeout_eater.InitialDirection = forward
	timeout_eater.InitialSpeedPxPerUpdate = 14.0
	timeout_eater.SetRemainingUpdatesForTest(2)
	world.add_child(timeout_eater)
	timeout_eater.global_position = start
	timeout_eater.StepTicksForTest(1)
	assert_bool(bool(timeout_eater.FinishedByTimeout)).is_true()
	assert_int(int(timeout_eater.SpawnedTinyEaters)).is_between(2, 4)
	await _clear_combat()

	var silent_eater = ScourgeScript.new()
	silent_eater.OwnerPlayer = player
	silent_eater.Damage = 70
	silent_eater.Knockback = 5.0
	silent_eater.InitialDirection = forward
	silent_eater.InitialSpeedPxPerUpdate = 14.0
	world.add_child(silent_eater)
	silent_eater.global_position = start
	silent_eater.ForceKillForTest(false)
	assert_int(int(silent_eater.SpawnedTinyEaters)).is_equal(0)
	await _clear_combat()

	# 306 tile collision kills the eater and still splits into tiny eaters.
	var origin := _floor_origin(world, player)
	var floor_top: Vector3 = await _stage_floor(world, origin)
	var wall_eater = ScourgeScript.new()
	wall_eater.OwnerPlayer = player
	wall_eater.Damage = 70
	wall_eater.Knockback = 5.0
	wall_eater.InitialDirection = Vector3.DOWN
	wall_eater.InitialSpeedPxPerUpdate = 14.0
	wall_eater.BurstCountOverrideForTest = 2
	wall_eater.BurstVelocityRollOverrideForTest = 0
	world.add_child(wall_eater)
	wall_eater.global_position = floor_top + Vector3.UP * 0.8
	wall_eater.StepTicksForTest(1)
	assert_bool(bool(wall_eater.FinishedByTerrain)).is_true()
	assert_int(int(wall_eater.SpawnedTinyEaters)).is_equal(2)
	await _clear_combat()

	# Projectile 307: extraUpdates 3, alpha, frame cadence, and friendly gate.
	var tiny = TinyScript.new()
	tiny.OwnerPlayer = player
	tiny.Damage = 52
	tiny.CritChance = 0
	tiny.ApplyDamageVariance = false
	tiny.Knockback = 1.0
	tiny.VelocityPxPerUpdate = Vector3.ZERO
	var tiny_start: Vector3 = player.global_position + Vector3.UP * 14.0 + forward * 18.0
	world.add_child(tiny)
	tiny.global_position = tiny_start
	tiny.StepTicksForTest(1)
	assert_int(int(tiny.TicksProcessed)).is_equal(1)
	assert_int(int(tiny.UpdatesProcessed)).is_equal(4)
	_close(float(tiny.Alpha), 55.0, "307 alpha after 4 updates")
	assert_int(int(tiny.ExtraUpdates)).is_equal(3)
	assert_int(int(tiny.Frame)).is_equal(0)
	tiny.StepTicksForTest(1)
	assert_int(int(tiny.UpdatesProcessed)).is_equal(8)
	_close(float(tiny.Alpha), 0.0, "307 alpha 0 after update 6")
	assert_int(int(tiny.ExtraUpdates)).is_equal(0)
	assert_int(int(tiny.Frame)).is_equal(1)
	assert_int(int(tiny.FrameCounter)).is_equal(2)
	tiny.StepTicksForTest(1)
	assert_int(int(tiny.UpdatesProcessed)).is_equal(9)
	assert_int(int(tiny.FrameCounter)).is_equal(3)
	tiny.StepTicksForTest(4)
	assert_int(int(tiny.Frame)).is_equal(0)
	tiny.queue_free()
	tiny = null
	await _clear_combat()

	# Friendly gate + 800 px Manhattan LOS target acquisition + homing speed 13.
	var homing = TinyScript.new()
	homing.OwnerPlayer = player
	homing.Damage = 52
	homing.CritChance = 0
	homing.ApplyDamageVariance = false
	homing.Knockback = 1.0
	homing.VelocityPxPerUpdate = Vector3.ZERO
	var homing_start: Vector3 = player.global_position + Vector3.UP * 16.0 + forward * 22.0
	world.add_child(homing)
	homing.global_position = homing_start
	var close_dummy = _spawn_dummy(world, homing_start - Vector3.UP * 0.6, 1000)
	homing.StepUpdatesForTest(1)
	assert_bool(bool(homing.IsFriendly)).is_false()
	assert_int(int(homing.HitsRegistered)).override_failure_message(
		"307 does not deal damage before acquiring a target (friendly=false)").is_equal(0)
	assert_int(int(close_dummy.Health.CurrentHealth)).is_equal(1000)
	# Move the dummy beyond 800 px Manhattan (30 units = 960 px) for 30 updates;
	# ai[0] clamps at 30 but finds no target, so friendly stays false.
	close_dummy.global_position = homing_start + right * 30.0 - Vector3.UP * 0.6
	homing.StepUpdatesForTest(30)
	assert_int(int(homing.Ai0)).is_equal(30)
	assert_bool(bool(homing.HasHomingTarget)).is_false()
	assert_bool(bool(homing.IsFriendly)).is_false()
	# Within 800 px (10 units = 320 px) the next update acquires and turns friendly.
	close_dummy.global_position = homing_start + right * 10.0 - Vector3.UP * 0.6
	homing.StepUpdatesForTest(1)
	assert_bool(bool(homing.HasHomingTarget)).override_failure_message(
		"307 should acquire target within 800 px").is_true()
	assert_bool(bool(homing.IsFriendly)).is_true()
	assert_str(str(homing.HomingTargetTypeId)).is_equal(str(close_dummy.TypeId))
	var target_point: Vector3 = close_dummy.global_position + Vector3.UP * 0.6
	assert_float(homing.LastHomingTargetPoint.distance_to(target_point)).is_less(0.01)
	_close(float(homing.VelocityPxPerUpdate.x), 0.35,
		"307 accelerates 0.35 px/update toward target", 0.01)
	_close(float(homing.VelocityPxPerUpdate.y), 0.0, "307 vertical accel zero", 0.01)
	# Continue until it reaches the dummy (homes to 13 px/update and hits for 52).
	for _i in range(120):
		if bool(homing.Finished):
			break
		homing.StepUpdatesForTest(1)
		if not is_instance_valid(homing):
			break
	if is_instance_valid(homing):
		assert_bool(bool(homing.Finished)).override_failure_message(
			"307 homing eater should reach and hit the dummy").is_true()
	assert_int(int(homing.HitsRegistered)).override_failure_message(
		"307 should deal 52 damage on hit").is_equal(1)
	assert_int(int(close_dummy.Health.CurrentHealth)).is_equal(948)
	await _clear_combat()

	# Tile bounces: 5 reflections, 6th collision kills.
	var bouncer = TinyScript.new()
	bouncer.OwnerPlayer = player
	bouncer.Damage = 52
	bouncer.CritChance = 0
	bouncer.ApplyDamageVariance = false
	bouncer.Knockback = 1.0
	bouncer.VelocityPxPerUpdate = Vector3.DOWN * 13.0
	world.add_child(bouncer)
	bouncer.global_position = floor_top + Vector3.UP * 0.2
	for bounce in range(1, 6):
		bouncer.global_position = floor_top + Vector3.UP * 0.2
		bouncer.VelocityPxPerUpdate = Vector3.DOWN * 13.0
		bouncer.StepUpdatesForTest(1)
		assert_int(int(bouncer.BounceCount)).override_failure_message(
			"307 bounce %d should increment ai[1]" % bounce).is_equal(bounce)
		assert_float(float(bouncer.VelocityPxPerUpdate.y)).is_equal_approx(13.0, 0.01)
		assert_bool(bool(bouncer.Finished)).is_false()
	bouncer.global_position = floor_top + Vector3.UP * 0.2
	bouncer.VelocityPxPerUpdate = Vector3.DOWN * 13.0
	bouncer.StepUpdatesForTest(1)
	assert_bool(bool(bouncer.Finished)).override_failure_message(
		"307 dies on the 6th tile collision after 5 bounces").is_true()
	assert_int(int(bouncer.HitsRegistered)).is_equal(0)
	await _clear_combat()
	await Helper.dispose_world(self, world)
