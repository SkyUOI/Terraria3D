class_name TestManaCloakBarbs
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 follow-up accessory batch:
# - ManaCloak (4001): magic projectile NPC hit proc spawns 1 Projectile 723 star
#   (damage 100, KB 5, armorPen 25, 2 hits, local immunity 10t) with 300-tick cooldown;
#   723 ai[2]==1 Kill drops ManaCloakStar 4143 (pickup +50 mana, no inventory slot).
# - PoisonBarb 6165 / SweetBarb 6184 / CatalystBand 6185 accPoisonBarb:
#   arrow hits apply Poisoned for 90 ticks (1.5s) on SpecialArrowProjectile,
#   legacy ArrowProjectile and MagicProjectile 710/932 arrow=true.
# - SweetBarb 6184 accHoneyedBarb: arrow hits roll 0.2 - 0.02*ownedBees to spawn
#   honeyed barb bees (6 attempts, even indices + 1/3 odds, damage int(hitDamage*0.05)+4,
#   penetrate 2, KB 0/0.5 strong, Projectile 181/566).
# - StingerNecklace 4007 and SharkToothNecklace 3212 each add +5 armor penetration,
#   stacking and applying to projectile/melee/magic armor penetration values.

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
	player.ClearWeaponHitImmunityForTest()
	player.ClearAllBuffsForTest()
	player.ResetManaCloakCooldownForTest()
	player.UseManaCloakStarStartOverrideForTest = false
	player.HoneyedBarbProcRollOverrideForTest = -1.0
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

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
	for group_name in ["magic_projectile", "special_arrow_projectile", "arrow_projectile",
			"special_ranged_projectile", "special_gun_projectile", "ranged_projectile",
			"dropped_item", "vanilla_dust", "deerclops_dust", "moon_event_enemy", "enemy"]:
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

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 500000) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn barb test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _mana_proc_stars() -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if str(node.SourceItemId) == "ManaCloakProc" and str(node.SpriteName) == "Projectile_723":
			out.append(node)
	return out

func _bees_for(source_item_id: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group("magic_projectile"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if str(node.SourceItemId) == source_item_id:
			out.append(node)
	return out

func _select_bow(player: CharacterBody3D, bow_id: String, arrow_id: String, amount: int = 30) -> void:
	player.ClearMainInventory()
	for i in range(4):
		player.SetAmmoSlotForTest(i, "", 0, 0)
	player.GiveItem(bow_id, 1)
	player.GiveItem(arrow_id, amount)
	assert_bool(player.SelectItemById(bow_id)).override_failure_message(
		"Failed to select " + bow_id).is_true()
	player.ResetUseCooldownForTest()
	player.velocity = Vector3.ZERO
	player.Mana = 500

func _select_wand(player: CharacterBody3D) -> void:
	player.ClearMainInventory()
	player.GiveItem("WandOfSparking", 1)
	assert_bool(player.SelectItemById("WandOfSparking")).is_true()
	player.ResetUseCooldownForTest()
	player.Mana = 500
	player.velocity = Vector3.ZERO

func test_manacloak_magic_hit_proc_cooldown_and_star_drop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := -cam.global_basis.z.normalized()
	await _clear_combat()
	_clear_accessories(player)
	assert_bool(player.HasManaCloakEquipped).is_false()
	# Without ManaCloak no proc.
	assert_bool(player.TrySpawnManaCloakStarProc(player.global_position)).is_false()
	_equip(player, "ManaCloak")
	assert_bool(player.HasManaCloakEquipped).is_true()
	var dummy = _spawn_dummy(world, cam.global_position + forward * 1.8 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hit_pos: Vector3 = dummy.global_position + Vector3.UP * 0.8
	var stars_before := int(player.ManaCloakStarsSpawned)
	_select_wand(player)
	player.UseSelectedItem()
	var proc := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(player.ManaCloakStarsSpawned) > stars_before:
			proc = true
			break
	assert_bool(proc).override_failure_message(
		"WandOfSparking magic hit should trigger ManaCloak 723 star proc").is_true()
	var stars := _mana_proc_stars()
	assert_int(stars.size()).is_equal(1)
	var star = stars[0] if stars.size() == 1 else null
	if star != null:
		assert_int(int(star.Damage)).is_equal(100)
		assert_float(float(star.Knockback)).is_equal_approx(5.0, 0.001)
		assert_int(int(star.ArmorPenetration)).is_equal(25)
		assert_int(int(star.PierceRemaining)).is_equal(2)
		assert_bool(bool(star.UsesLocalNPCImmunity)).is_true()
		assert_float(float(star.LocalHitCooldownSeconds)).is_equal_approx(10.0 / 60.0, 0.002)
		assert_str(str(star.FinishDropItemId)).is_equal("ManaCloakStar")
		assert_str(str(star.SpriteName)).is_equal("Projectile_723")
		assert_str(str(star.SourceItemId)).is_equal("ManaCloakProc")
		assert_float(float(star.Velocity.length())).is_equal_approx(
			23.0 * 0.03125 * 60.0, 0.2)
		if is_instance_valid(star) and not bool(star.Finished):
			var to_target: Vector3 = (hit_pos - star.global_position).normalized()
			assert_float(star.Velocity.normalized().dot(to_target)).is_greater(0.99)
	assert_int(int(player.ManaCloakProcCooldownRemainingTicks)).override_failure_message(
		"ManaCloak proc cooldown should start at 300 ticks").is_between(250, 300)

	# Cooldown blocks the next magic hit proc.
	var hp_before := int(dummy.Health.CurrentHealth)
	var stars_while_cooling := int(player.ManaCloakStarsSpawned)
	player.Mana = 500
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var second_hit := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(dummy.Health.CurrentHealth) < hp_before:
			second_hit = true
			break
	assert_bool(second_hit).override_failure_message(
		"Second WandOfSparking cast should still hit dummy while proc is cooling down").is_true()
	assert_int(int(player.ManaCloakStarsSpawned)).override_failure_message(
		"ManaCloak cooldown should block a second proc").is_equal(stars_while_cooling)

	# Reset cooldown -> next magic hit procs again; finish the star and check 4143 drop.
	player.ResetManaCloakCooldownForTest()
	var hp_before_third := int(dummy.Health.CurrentHealth)
	var stars_before_third := int(player.ManaCloakStarsSpawned)
	player.Mana = 500
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	var proc_third := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(player.ManaCloakStarsSpawned) > stars_before_third:
			proc_third = true
			break
	assert_bool(proc_third).override_failure_message(
		"Reset ManaCloak cooldown should allow another proc").is_true()
	var new_stars := _mana_proc_stars()
	var drop_star = new_stars[new_stars.size() - 1] if new_stars.size() > 0 else null
	assert_object(drop_star).is_not_null()
	if drop_star != null:
		# Calling FinishProjectile mirrors Projectile 723 Kill on pierce/lifetime end.
		drop_star.FinishProjectile()
	# Inspect synchronously before ManaCloakStar's 300px grab range can auto-pick it up.
	var mana_drop = null
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == "ManaCloakStar":
			mana_drop = node
			break
	assert_object(mana_drop).override_failure_message(
		"Projectile 723 ManaCloak proc star Kill must drop ManaCloakStar (4143)").is_not_null()
	if mana_drop != null:
		player.ManaMax = 500
		player.Mana = 5
		mana_drop.PickupForTest()
		assert_int(int(player.Mana)).override_failure_message(
			"ManaCloakStar pickup should restore 50 mana without inventory slot").is_equal(55)
		assert_int(int(player.CountInventoryItem("ManaCloakStar"))).is_equal(0)

	# Cooldown ticks down at 60Hz (20 ticks -> <20 after 0.25s).
	player.ResetManaCloakCooldownForTest()
	player.SetManaCloakCooldownTicksForTest(20)
	await get_tree().create_timer(0.25).timeout
	assert_int(int(player.ManaCloakProcCooldownRemainingTicks)).is_less(20)
	assert_int(int(player.ManaCloakProcCooldownRemainingTicks)).is_greater_equal(0)

	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_poison_barb_and_sweet_barb_arrow_hits() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage(player)
	var forward := -cam.global_basis.z.normalized()

	# PoisonBarb 6165 + WoodenBow UseSelectedItem: arrow hit applies Poisoned 90 ticks.
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "PoisonBarb")
	assert_bool(player.HasPoisonBarbEquipped).is_true()
	var dummy = _spawn_dummy(world, cam.global_position + forward * 1.8 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var procs_before := int(player.ArrowPoisonProcs)
	_select_bow(player, "WoodenBow", "WoodenArrow", 30)
	player.UseSelectedItem()
	var poisoned := false
	for _i in range(120):
		await get_tree().physics_frame
		if bool(dummy.HasDebuff("Poisoned")):
			poisoned = true
			break
	assert_bool(poisoned).override_failure_message(
		"PoisonBarb must make WoodenBow arrow hit apply Poisoned").is_true()
	assert_int(int(player.ArrowPoisonProcs)).is_greater(procs_before)
	var remaining := float(dummy.GetDebuffRemaining("Poisoned"))
	assert_float(remaining).override_failure_message(
		"PoisonBarb arrow Poisoned duration should be 90 ticks (1.5s), got %.2f" % remaining
		).is_between(1.2, 1.5)

	# CatalystBand also sets accPoisonBarb (vanilla case 6185).
	_clear_accessories(player)
	_equip(player, "CatalystBand")
	assert_bool(player.HasPoisonBarbEquipped).is_true()
	_clear_accessories(player)
	_equip(player, "SweetBarb")
	assert_bool(player.HasPoisonBarbEquipped).is_true()
	assert_bool(player.HasHoneyedBarbEquipped).is_true()

	# SweetBarb arrow hit: Poisoned + honeyed barb bee burst with forced roll 0.
	await _clear_combat()
	dummy = _spawn_dummy(world, cam.global_position + forward * 1.8 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.HoneyedBarbProcRollOverrideForTest = 0.0
	procs_before = int(player.ArrowPoisonProcs)
	var honey_procs_before := int(player.HoneyedBarbProcs)
	var honey_bees_before := int(player.HoneyedBarbBeesSpawned)
	_select_bow(player, "WoodenBow", "WoodenArrow", 30)
	player.UseSelectedItem()
	var sweet_hit := false
	for _i in range(120):
		await get_tree().physics_frame
		if int(player.HoneyedBarbProcs) > honey_procs_before:
			sweet_hit = true
			break
	assert_bool(sweet_hit).override_failure_message(
		"SweetBarb arrow hit should trigger honeyed barb bee proc").is_true()
	assert_bool(bool(dummy.HasDebuff("Poisoned"))).override_failure_message(
		"SweetBarb inherits accPoisonBarb arrow Poisoned").is_true()
	assert_int(int(player.ArrowPoisonProcs)).is_greater(procs_before)
	assert_int(int(player.HoneyedBarbProcs) - honey_procs_before).is_equal(1)
	var bee_delta := int(player.HoneyedBarbBeesSpawned) - honey_bees_before
	assert_int(bee_delta).override_failure_message(
		"Vanilla 6-attempt honeyed barb burst spawns 3..6 bees, got %d" % bee_delta
		).is_between(3, 6)
	var honey_bees := _bees_for("SweetBarb")
	assert_int(honey_bees.size()).is_equal(bee_delta)
	for bee in honey_bees:
		assert_bool(str(bee.SpriteName) in ["Projectile_181", "Projectile_566"]).is_true()
		assert_int(int(bee.PierceRemaining)).override_failure_message(
			"Honeyed barb bees set penetrate = 2").is_equal(2)
		assert_int(int(bee.Damage)).is_greater_equal(4)
		if str(bee.SpriteName) == "Projectile_566":
			assert_float(float(bee.Knockback)).is_equal_approx(0.5, 0.001)
		else:
			assert_float(float(bee.Knockback)).is_equal_approx(0.0, 0.001)
	player.HoneyedBarbProcRollOverrideForTest = -1.0

	# Legacy ArrowProjectile (Tsunami/Eventide/DD2 path) also applies Poisoned.
	await _clear_combat()
	_clear_accessories(player)
	_equip(player, "PoisonBarb")
	dummy = _spawn_dummy(world, cam.global_position + forward * 1.8 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	procs_before = int(player.ArrowPoisonProcs)
	var legacy = load("res://src/items/ArrowProjectile.cs").new()
	legacy.name = "LegacyPoisonArrow"
	legacy.OwnerPlayer = player
	legacy.Damage = 9
	legacy.Knockback = 3.5
	legacy.CritChance = 0
	legacy.ApplyDamageVariance = false
	legacy.ArmorPenetration = 0
	legacy.Gravity = 0.0
	legacy.Velocity = forward * 25.0
	world.add_child(legacy)
	legacy.global_position = dummy.global_position - forward * 1.5
	var legacy_poisoned := false
	for _i in range(60):
		await get_tree().physics_frame
		if bool(dummy.HasDebuff("Poisoned")):
			legacy_poisoned = true
			break
	assert_bool(legacy_poisoned).override_failure_message(
		"Legacy ArrowProjectile must apply PoisonBarb Poisoned").is_true()
	assert_int(int(player.ArrowPoisonProcs)).is_greater(procs_before)

	# MagicProjectile 710 Aerial Bane arrow=true also applies Poisoned.
	await _clear_combat()
	dummy = _spawn_dummy(world, cam.global_position + forward * 1.8 - Vector3.UP * 0.7)
	await get_tree().physics_frame
	await get_tree().physics_frame
	procs_before = int(player.ArrowPoisonProcs)
	_select_bow(player, "DD2BetsyBow", "WoodenArrow", 30)
	player.UseSelectedItem()
	var magic710_poisoned := false
	for _i in range(150):
		await get_tree().physics_frame
		if bool(dummy.HasDebuff("Poisoned")):
			magic710_poisoned = true
			break
	assert_bool(magic710_poisoned).override_failure_message(
		"Aerial Bane MagicProjectile 710 arrow hit must apply PoisonBarb Poisoned").is_true()
	assert_int(int(player.ArrowPoisonProcs)).is_greater(procs_before)

	_clear_accessories(player)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_stinger_and_shark_tooth_armor_penetration() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()
	_clear_accessories(player)
	player.ClearMainInventory()
	player.GiveItemWithPrefixForTest("WoodenBow", 1, 85) # Fabled: armorPen +10
	player.GiveItem("WoodenArrow", 20)
	assert_bool(player.SelectItemById("WoodenBow")).override_failure_message(
		"Failed to select Fabled WoodenBow").is_true()
	assert_int(int(player.SelectedItemPrefixArmorPenetration)).override_failure_message(
		"Fabled prefix alone gives 10 armor pen").is_equal(10)
	assert_int(int(player.AccessoryArmorPenetrationBonus)).is_equal(0)

	_equip(player, "SharkToothNecklace")
	assert_int(int(player.AccessoryArmorPenetrationBonus)).override_failure_message(
		"SharkToothNecklace adds +5 armor penetration").is_equal(5)
	assert_int(int(player.SelectedItemPrefixArmorPenetration)).is_equal(15)
	_equip(player, "StingerNecklace")
	assert_int(int(player.AccessoryArmorPenetrationBonus)).override_failure_message(
		"StingerNecklace adds +5 and stacks with SharkToothNecklace").is_equal(10)
	assert_int(int(player.SelectedItemPrefixArmorPenetration)).is_equal(20)

	# The selected bow's spawned arrow carries the full 10 prefix + 10 accessory pen.
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await get_tree().process_frame
	var arrow = null
	for node in get_tree().get_nodes_in_group("special_arrow_projectile"):
		if is_instance_valid(node) and str(node.SourceItemId) == "WoodenBow":
			arrow = node
			break
	assert_object(arrow).override_failure_message("WoodenBow did not spawn an arrow").is_not_null()
	if arrow != null:
		assert_int(int(arrow.ArmorPenetration)).override_failure_message(
			"WoodenBow arrow should carry 10 prefix + 10 accessory armor penetration"
			).is_equal(20)

	# StingerNecklace alone is +5; removing accessories clears the bonus.
	_clear_accessories(player)
	_equip(player, "StingerNecklace")
	assert_int(int(player.AccessoryArmorPenetrationBonus)).is_equal(5)
	_clear_accessories(player)
	assert_int(int(player.AccessoryArmorPenetrationBonus)).is_equal(0)

	await _clear_combat()
	await Helper.dispose_world(self, world)
