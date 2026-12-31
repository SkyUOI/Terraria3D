class_name TestRetaliationNecklaces
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 damage-triggered accessories:
# - longInvince: CrossNecklace 554, StarVeil 862, SeraphNecklace 6180, CrossedHeartNecklace 6187
#   (damage i-frames 40->80 ticks; 1-damage 20->40 ticks).
# - panic: PanicNecklace 1290, SweetheartNecklace 1578, CrossedHeartNecklace 6187
#   (Panic buff 63: +1.0 move speed for 8s, HUD Buff_63 icon/tooltip).
# - honeyCombItem: HoneyComb 1132, SweetheartNecklace 1578, BeeCloak 1247,
#   StingerNecklace 4007, SweetBarb 6184 -> 1-3 homing bees + Honey buff 48 for 5s
#   (+2 HP/s regen, HUD Buff_48 icon/tooltip).
# - starCloakItem: StarCloak 532 (726), StarVeil 862 (725), BeeCloak 1247 (724),
#   ManaCloak 4001 (723), DruidicSerpentCloak 6186 (1133) -> 3 falling stars,
#   damage 75 (Expert x2 / Master x3), armor pen 25, 2 pierce hits, local immunity 10 ticks.

func _spawn_world() -> Array:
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
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.Mana = 500
	player.ManaMax = 500
	player.set_physics_process(false)
	player.Godmode = false
	player.InvincibilityTime = 0.66
	player.IncomingDamageVarianceRollOverrideForTest = 0
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ResetDamageInvincibilityForTest()
	player.UseRetaliationProjectileStartOverrideForTest = false
	player.RetaliationBeeCountOverrideForTest = -1
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, world.get_node("MainGameUI")]

func _stage(player: CharacterBody3D) -> Camera3D:
	player.global_position = player.global_position + Vector3(0.0, 27.0, -10.0)
	for _i in range(4):
		await get_tree().physics_frame
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3.FORWARD
	player.SetThirdPersonView(false)
	player.velocity = Vector3.ZERO
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in ["magic_projectile", "arrow_projectile", "special_arrow_projectile",
			"harpy_charm_dust", "deerclops_dust", "vanilla_dust", "confetti_dust",
			"moon_event_enemy", "enemy"]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _clear_accessories(player: CharacterBody3D) -> void:
	player.SpecialEquip.ClearAccessoriesForTest()
	player.ClearMainInventory()

func _equip(player: CharacterBody3D, item_id: String) -> void:
	player.GiveItem(item_id, 1)
	assert_bool(player.EquipAccessory(item_id)).override_failure_message(
		"Failed to equip " + item_id).is_true()

func _equip_all(player: CharacterBody3D, ids: Array) -> void:
	for item_id in ids:
		_equip(player, str(item_id))
	await get_tree().process_frame

func _reset_damage_state(player: CharacterBody3D) -> void:
	player.Health = 1000000
	player.ResetDamageInvincibilityForTest()
	player.ClearAllBuffsForTest()
	await get_tree().process_frame

func _take_damage(player: CharacterBody3D, amount: int = 100) -> void:
	player.TakeDamage(amount, Vector3.ZERO, 0.0, 0)

func _spawn_dummy(world: Node, center: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, center)
	assert_object(dummy).override_failure_message("Failed to spawn retaliation dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = center
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	get_tree().root.push_input(motion, true)

func _assert_buff_hud(ui: Control, icon_name: String, key: String) -> void:
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(_tr("Game.BuffName." + key)).override_failure_message(
		"Missing translation Game.BuffName." + key).is_not_equal("Game.BuffName." + key)
	assert_str(_tr("Game.BuffDescription." + key)).override_failure_message(
		"Missing translation Game.BuffDescription." + key).is_not_equal("Game.BuffDescription." + key)
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).override_failure_message("BuffIcon_0 missing").is_not_null()
	if icon == null:
		return
	var icon_tex := icon.find_child("Icon", true, false) as TextureRect
	assert_object(icon_tex).is_not_null()
	if icon_tex != null and icon_tex.texture != null:
		assert_str(str(icon_tex.texture.resource_path)).ends_with(icon_name)
	_push_motion(icon.get_global_rect().get_center())
	await get_tree().process_frame
	await get_tree().process_frame
	var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
	assert_bool(buff_tip.is_visible_in_tree()).is_true()
	var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
	assert_bool(buff_tip_text.contains(_tr("Game.BuffName." + key))).override_failure_message(
		"Buff tooltip missing name %s: %s" % [key, buff_tip_text]).is_true()
	assert_bool(buff_tip_text.contains(_tr("Game.BuffDescription." + key))).override_failure_message(
		"Buff tooltip missing description %s: %s" % [key, buff_tip_text]).is_true()

func _star_nodes() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if bool(node.Finished):
			continue
		if str(node.SourceItemId) in ["StarCloak", "StarVeil", "BeeCloak", "ManaCloak",
				"DruidicSerpentCloak"] and str(node.SpriteName).begins_with("Projectile_"):
			out.append(node)
	return out

func _retaliation_nodes(group: String, source_item_id: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if str(node.SourceItemId) == source_item_id:
			out.append(node)
	return out

func test_long_invince_and_panic_buff_for_necklaces() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	await _stage(player)

	# Baseline: no longInvince, no panic; 40-tick (0.66s) i-frames, 20-tick on 1 damage.
	await _reset_damage_state(player)
	assert_bool(player.HasLongInvince).is_false()
	_take_damage(player, 100)
	assert_float(float(player.InvincibilityTimeRemaining)).is_equal_approx(0.66, 0.01)
	await _reset_damage_state(player)
	_take_damage(player, 1)
	assert_float(float(player.InvincibilityTimeRemaining)).override_failure_message(
		"Vanilla 1-damage i-frames are 20 ticks = 0.33s").is_equal_approx(0.33, 0.01)
	assert_bool(player.HasBuff("Panic")).is_false()

	# Cross Necklace doubles 40 -> 80 ticks and 1-damage 20 -> 40 ticks.
	_clear_accessories(player)
	_equip(player, "CrossNecklace")
	assert_bool(player.HasLongInvince).is_true()
	await _reset_damage_state(player)
	_take_damage(player, 100)
	assert_float(float(player.InvincibilityTimeRemaining)).override_failure_message(
		"Cross Necklace 80-tick longInvince = 1.32s").is_equal_approx(1.32, 0.01)
	assert_bool(player.HasBuff("Panic")).is_false()
	await _reset_damage_state(player)
	_take_damage(player, 1)
	assert_float(float(player.InvincibilityTimeRemaining)).override_failure_message(
		"Cross Necklace 1-damage longInvince = 40 ticks = 0.66s").is_equal_approx(0.66, 0.01)

	# All longInvince sources.
	for item_id in ["StarVeil", "SeraphNecklace", "CrossedHeartNecklace"]:
		_clear_accessories(player)
		_equip(player, item_id)
		assert_bool(player.HasLongInvince).override_failure_message(
			item_id + " must enable longInvince").is_true()
		assert_float(float(player.EffectiveInvincibilityTimeForDamage(100))).is_equal_approx(1.32, 0.01)

	# All panic sources: 8s Panic buff, +1.0 move speed, Buff_63 HUD icon/tooltip.
	for item_id in ["PanicNecklace", "SweetheartNecklace", "CrossedHeartNecklace"]:
		await _clear_combat()
		_clear_accessories(player)
		_equip(player, item_id)
		await _reset_damage_state(player)
		var base_speed := float(player.MoveSpeedMultiplier)
		var bees_before := int(player.RetaliationBeesSpawned)
		_take_damage(player, 50)
		assert_bool(player.HasBuff("Panic")).override_failure_message(
			item_id + " must apply Panic buff on damage").is_true()
		assert_float(float(player.GetBuffRemainingTime("Panic"))).is_between(7.9, 8.0)
		assert_float(float(player.MoveSpeedMultiplier)).override_failure_message(
			item_id + " Panic +1.0 movement speed").is_equal_approx(base_speed + 1.0, 0.01)
		if item_id == "PanicNecklace":
			await _assert_buff_hud(ui, "Buff_63.png", "Panic")
			assert_bool(player.HasBuff("Honey")).is_false()
			assert_int(int(player.RetaliationBeesSpawned) - bees_before).is_equal(0)
		if item_id == "CrossedHeartNecklace":
			assert_bool(player.HasBuff("Honey")).is_false()
			assert_int(int(player.RetaliationBeesSpawned) - bees_before).is_equal(0)
		if item_id == "SweetheartNecklace":
			# Sweetheart combines the Panic Necklace and Honey Comb effects.
			assert_bool(player.HasBuff("Honey")).is_true()
			assert_int(int(player.RetaliationBeesSpawned) - bees_before).is_greater_equal(1)
		player.ClearAllBuffsForTest()
		await get_tree().process_frame

	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_honey_comb_bees_honey_buff_and_hud() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var cam: Camera3D = await _stage(player)
	var right := cam.global_basis.x.normalized()
	_clear_accessories(player)
	_equip(player, "HoneyComb")
	player.RetaliationBeeCountOverrideForTest = 2
	await _clear_combat()
	var dummy = _spawn_dummy(world, player.global_position + right * 3.5 + Vector3.UP * 0.7)
	await get_tree().process_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	var bees_before := int(player.RetaliationBeesSpawned)
	await _reset_damage_state(player)
	_take_damage(player, 50)
	assert_bool(player.HasBuff("Honey")).override_failure_message(
		"HoneyComb must apply Honey buff on damage").is_true()
	assert_float(float(player.GetBuffRemainingTime("Honey"))).is_between(4.9, 5.0)
	assert_bool(player.HasBuff("Panic")).is_false()
	assert_int(int(player.RetaliationBeesSpawned) - bees_before).override_failure_message(
		"Bee count override 2 should spawn 2 bees").is_equal(2)
	var bees := _retaliation_nodes("magic_projectile", "HoneyComb")
	assert_int(bees.size()).is_equal(2)
	for bee in bees:
		assert_str(str(bee.SpriteName)).is_equal("Projectile_181")
		assert_bool(int(bee.Damage) >= 13).is_true()
		assert_int(int(bee.PierceRemaining)).is_equal(3)
		assert_float(float(bee.Knockback)).is_equal_approx(0.0, 0.001)
		assert_bool(bool(bee.UsesStaticNPCImmunity)).is_true()
		assert_str(str(bee.ImmunityKey)).is_equal("Projectile_181")
		assert_float(float(bee.HomingRange)).is_greater(0.0)

	# Honey heals vanilla +1 HP/s (lifeRegen +2/tick at 120 count/HP) and shows Buff_48 icon/tooltip.
	player.Health = 1000
	await _assert_buff_hud(ui, "Buff_48.png", "Honey")
	await get_tree().create_timer(1.15).timeout
	assert_int(int(player.Health)).override_failure_message(
		"Honey buff should regenerate at least 1 HP in 1.15s").is_greater_equal(1001)
	assert_int(int(player.Health)).is_less_equal(1003)

	# Bees home to the nearby dummy and deal damage.
	var hit := false
	for _i in range(300):
		await get_tree().physics_frame
		if int(dummy.Health.CurrentHealth) < hp_before:
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"HoneyComb bees should home to the dummy and deal damage").is_true()

	# Hive Backpack strong bees: base 18 damage, Projectile_566 allowed.
	await _clear_combat()
	_clear_accessories(player)
	_equip_all(player, ["HoneyComb", "HiveBackpack"])
	assert_bool(player.HasHiveBackpackEquipped).is_true()
	player.RetaliationBeeCountOverrideForTest = 1
	bees_before = int(player.RetaliationBeesSpawned)
	await _reset_damage_state(player)
	_take_damage(player, 50)
	var strong_bees := _retaliation_nodes("magic_projectile", "HoneyComb")
	assert_int(strong_bees.size()).is_equal(1)
	if strong_bees.size() == 1:
		assert_int(int(strong_bees[0].Damage)).is_greater_equal(18)
		var strong_sprite := str(strong_bees[0].SpriteName)
		assert_bool(strong_sprite in ["Projectile_181", "Projectile_566"]).is_true()
		if strong_sprite == "Projectile_566":
			assert_float(float(strong_bees[0].Knockback)).is_equal_approx(0.5, 0.001)
		else:
			assert_float(float(strong_bees[0].Knockback)).is_equal_approx(0.0, 0.001)
	assert_int(int(player.RetaliationBeesSpawned) - bees_before).is_equal(1)

	# Additional honeyCombItem sources: BeeCloak, StingerNecklace, SweetBarb.
	for item_id in ["BeeCloak", "StingerNecklace", "SweetBarb"]:
		await _clear_combat()
		_clear_accessories(player)
		_equip(player, item_id)
		player.RetaliationBeeCountOverrideForTest = 1
		var before_count := int(player.RetaliationBeesSpawned)
		await _reset_damage_state(player)
		_take_damage(player, 20)
		assert_bool(player.HasBuff("Honey")).override_failure_message(
			item_id + " must trigger Honey buff").is_true()
		assert_int(int(player.RetaliationBeesSpawned) - before_count).is_equal(1)
		player.ClearAllBuffsForTest()

	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_star_cloak_variants_priority_difficulty_and_hit() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)

	var cases := [
		["StarCloak", "Projectile_726"],
		["StarVeil", "Projectile_725"],
		["BeeCloak", "Projectile_724"],
		["ManaCloak", "Projectile_723"],
		["DruidicSerpentCloak", "Projectile_1133"],
	]
	for entry in cases:
		await _clear_combat()
		_clear_accessories(player)
		_equip(player, str(entry[0]))
		player.RetaliationProjectileStartOverrideForTest = player.global_position + Vector3.UP * 6.0
		player.UseRetaliationProjectileStartOverrideForTest = true
		player.RetaliationBeeCountOverrideForTest = 1
		var stars_before := int(player.RetaliationStarsSpawned)
		await _reset_damage_state(player)
		_take_damage(player, 50)
		assert_str(str(player.StarCloakRetaliationSprite)).is_equal(str(entry[1]))
		assert_str(str(player.LastRetaliationStarSprite)).is_equal(str(entry[1]))
		assert_int(int(player.RetaliationStarsSpawned) - stars_before).override_failure_message(
			str(entry[0]) + " must spawn 3 stars").is_equal(3)
		var stars := _star_nodes()
		assert_int(stars.size()).override_failure_message(
			str(entry[0]) + " expected 3 live star nodes, got %d" % stars.size()).is_equal(3)
		for star in stars:
			assert_str(str(star.SpriteName)).is_equal(str(entry[1]))
			assert_int(int(star.Damage)).is_equal(75)
			assert_int(int(star.ArmorPenetration)).is_equal(25)
			assert_float(float(star.Knockback)).is_equal_approx(5.0, 0.001)
			assert_int(int(star.PierceRemaining)).is_equal(2)
			assert_bool(bool(star.UsesLocalNPCImmunity)).is_true()
			assert_float(float(star.LocalHitCooldownSeconds)).is_equal_approx(10.0 / 60.0, 0.002)
			assert_bool(bool(star.DieOnTerrain)).is_true()
			assert_float(float(star.Velocity.length())).is_equal_approx(23.0 * 0.03125 * 60.0, 0.2)
			var to_player: Vector3 = (player.global_position + Vector3.UP * 0.7 - star.global_position).normalized()
			assert_float(star.Velocity.normalized().dot(to_player)).is_greater(0.99)
		player.UseRetaliationProjectileStartOverrideForTest = false
		player.ClearAllBuffsForTest()

	# Vanilla override order when multiple starCloakItem sources are equipped:
	# 1133 > 723 > 724 > 725 > 726.
	await _clear_combat()
	_clear_accessories(player)
	_equip_all(player, ["StarCloak", "StarVeil", "BeeCloak", "ManaCloak", "DruidicSerpentCloak"])
	assert_str(str(player.StarCloakRetaliationSprite)).is_equal("Projectile_1133")
	_clear_accessories(player)
	_equip_all(player, ["StarCloak", "StarVeil", "ManaCloak"])
	assert_str(str(player.StarCloakRetaliationSprite)).is_equal("Projectile_723")
	_clear_accessories(player)
	_equip_all(player, ["StarCloak", "StarVeil", "BeeCloak"])
	assert_str(str(player.StarCloakRetaliationSprite)).is_equal("Projectile_724")
	_clear_accessories(player)
	_equip_all(player, ["StarCloak", "StarVeil"])
	assert_str(str(player.StarCloakRetaliationSprite)).is_equal("Projectile_725")

	# Expert x2 / Master x3 damage scaling.
	for difficulty in [["Expert", 150], ["Master", 225]]:
		await _clear_combat()
		_clear_accessories(player)
		_equip(player, "StarCloak")
		world.SetWorldDifficulty(str(difficulty[0]))
		player.RetaliationProjectileStartOverrideForTest = player.global_position + Vector3.UP * 6.0
		player.UseRetaliationProjectileStartOverrideForTest = true
		await _reset_damage_state(player)
		_take_damage(player, 50)
		var nodes := _star_nodes()
		assert_int(nodes.size()).is_equal(3)
		if nodes.size() > 0:
			assert_int(int(nodes[0].Damage)).override_failure_message(
				str(difficulty[0]) + " StarCloak damage").is_equal(int(difficulty[1]))
	world.SetWorldDifficulty("Classic")

	# Stars spawn above the player, fall through a dummy and deal damage.
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "StarCloak")
	player.RetaliationProjectileStartOverrideForTest = player.global_position + Vector3.UP * 6.0
	player.UseRetaliationProjectileStartOverrideForTest = true
	var dummy = _spawn_dummy(world, player.global_position + Vector3.UP * 2.6)
	await get_tree().process_frame
	await get_tree().physics_frame
	var hp_before := int(dummy.Health.CurrentHealth)
	await _reset_damage_state(player)
	_take_damage(player, 50)
	var hit := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(dummy.Health.CurrentHealth) < hp_before:
			hit = true
			break
	assert_bool(hit).override_failure_message(
		"StarCloak falling stars should hit the dummy on their path").is_true()
	var damage_taken := hp_before - int(dummy.Health.CurrentHealth)
	assert_bool(damage_taken >= 75 and damage_taken % 75 == 0).override_failure_message(
		"StarCloak stars should deal 75 damage each, got %d" % damage_taken).is_true()
	assert_bool(damage_taken <= 225).is_true()

	# StarVeil combines longInvince and 725 stars; BeeCloak spawns 724 stars + bees.
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "StarVeil")
	player.RetaliationProjectileStartOverrideForTest = player.global_position + Vector3.UP * 6.0
	player.UseRetaliationProjectileStartOverrideForTest = true
	await _reset_damage_state(player)
	_take_damage(player, 50)
	assert_float(float(player.InvincibilityTimeRemaining)).is_equal_approx(1.32, 0.01)
	assert_str(str(player.LastRetaliationStarSprite)).is_equal("Projectile_725")
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "BeeCloak")
	player.RetaliationBeeCountOverrideForTest = 1
	await _reset_damage_state(player)
	_take_damage(player, 50)
	assert_str(str(player.LastRetaliationStarSprite)).is_equal("Projectile_724")
	assert_bool(player.HasBuff("Honey")).is_true()
	assert_bool(player.HasBuff("Panic")).is_false()

	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)
