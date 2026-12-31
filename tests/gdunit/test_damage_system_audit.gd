extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# AUDIT-VANILLA-DAMAGE-COUNTING: runtime checks for vanilla 1.4.6.2 damage intake,
# armor penetration debuffs, player defense difficulty scaling, accessory prefix stats
# and /bossdamage attribution after a kill.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	await get_tree().process_frame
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
	player.InvincibilityTime = 0.0
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _spawn_dummy(world: Node, pos: Vector3) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(305, pos)
	assert_object(dummy).override_failure_message("Failed to spawn damage test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 40
		dummy.Health.MaxHealth = 100000
		dummy.Health.CurrentHealth = 100000
	return dummy

func _hit(dummy: Node, amount: int, crit: bool = false, armor_pen: int = 0) -> int:
	var hp := int(dummy.Health.CurrentHealth)
	dummy.TakeDamage(amount, Vector3.ZERO, 0.0, 0, crit, false, armor_pen, -1.0)
	return hp - int(dummy.Health.CurrentHealth)

func test_enemy_defense_crit_order_armor_pen_and_debuffs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var dummy = _spawn_dummy(world, player.global_position + Vector3(1.0, 0.0, -3.0))
	await get_tree().physics_frame

	# NPC.StrikeNPC: 100 - 40*0.5 = 80; crit is applied after defense -> 160.
	assert_int(_hit(dummy, 100)).override_failure_message("40 defense should reduce 100 to 80").is_equal(80)
	await get_tree().create_timer(0.75).timeout
	assert_int(_hit(dummy, 100, true)).override_failure_message("Crit must double post-defense 80 to 160").is_equal(160)
	await get_tree().create_timer(0.75).timeout
	# checkArmorPenetration(40, 15)=7 -> 107-20 = 87.
	assert_int(_hit(dummy, 100, false, 15)).override_failure_message("15 armor pen vs 40 defense = 87").is_equal(87)

	# Vanilla debuffs add checkArmorPenetration: Ichor +15, BrokenArmor +20.
	dummy.ClearEntityDebuffsForTest()
	dummy.ApplyEntityDebuff("Ichor", 10.0)
	await get_tree().create_timer(0.75).timeout
	assert_int(_hit(dummy, 100)).override_failure_message("Ichor 40-defense hit = 87").is_equal(87)
	await get_tree().create_timer(0.75).timeout
	dummy.ClearEntityDebuffsForTest()
	dummy.ApplyEntityDebuff("BrokenArmor", 10.0)
	await get_tree().create_timer(0.75).timeout
	# checkArmorPenetration(40, 20)=10 -> 110-20 = 90.
	assert_int(_hit(dummy, 100)).override_failure_message("Broken Armor 40-defense hit = 90").is_equal(90)

	dummy.queue_free()
	await Helper.dispose_world(self, world)

func test_player_defense_uses_difficulty_scaling_and_endurance() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearEquippedGear()
	# Neutralize incoming Main.DamageVar so defense/endurance math is exact here.
	player.IncomingDamageVarianceRollOverrideForTest = 0
	for piece in ["GoldHelmet", "GoldChainmail", "GoldGreaves"]:
		player.GiveItem(piece, 1)
		assert_bool(player.EquipSelectedArmor(piece)).override_failure_message("Equip " + piece).is_true()
	await get_tree().process_frame
	assert_int(player.EffectiveDefense).override_failure_message("Gold set defense").is_equal(16)

	for entry in [["Classic", 92], ["Expert", 88], ["Master", 84], ["Journey", 92]]:
		world.SetWorldDifficulty(str(entry[0]))
		player.Health = 100000
		player.InvincibilityTime = 0.0
		player.TakeDamage(100, Vector3.ZERO, 0.0, 0)
		assert_int(100000 - int(player.Health)).override_failure_message(
			"%s defense 16 should reduce 100 to %d" % [entry[0], entry[1]]).is_equal(int(entry[1]))

	world.SetWorldDifficulty("Classic")
	player.Health = 100000
	player.InvincibilityTime = 0.0
	player.ApplyBuff("Endurance", 10.0)
	await get_tree().process_frame
	player.TakeDamage(100, Vector3.ZERO, 0.0, 0)
	# Classic: 92, then (int)((1f - 0.1f) * 92) = 82.
	assert_int(100000 - int(player.Health)).override_failure_message("Endurance 92 -> 82").is_equal(82)
	player.RemoveBuff("Endurance")
	player.IncomingDamageVarianceRollOverrideForTest = -2147483648

	await Helper.dispose_world(self, world)

func test_incoming_damage_rolls_damagevar_except_fall_and_lava() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearEquippedGear()
	player.Godmode = false
	player.InvincibilityTime = 0.0
	# Contact damage rolls Main.DamageVar with 0f - player.luck.
	player.IncomingDamageVarianceRollOverrideForTest = 15
	player.Health = 100000
	player.TakeDamage(100, Vector3.ZERO, 0.0, 6)
	assert_int(100000 - int(player.Health)).override_failure_message(
		"Contact +15% roll should deal 115").is_equal(115)
	player.IncomingDamageVarianceRollOverrideForTest = -15
	player.Health = 100000
	player.TakeDamage(100, Vector3.ZERO, 0.0, 6)
	assert_int(100000 - int(player.Health)).override_failure_message(
		"Contact -15% roll should deal 85").is_equal(85)
	# Fall and lava bypass Main.DamageVar in vanilla Player.Hurt callers.
	player.IncomingDamageVarianceRollOverrideForTest = 15
	player.Health = 100000
	player.TakeDamage(100, Vector3.ZERO, 0.0, 4)
	assert_int(100000 - int(player.Health)).override_failure_message(
		"Fall damage must not roll DamageVar").is_equal(100)
	player.Health = 100000
	player.TakeDamage(100, Vector3.ZERO, 0.0, 5)
	assert_int(100000 - int(player.Health)).override_failure_message(
		"Lava damage must not roll DamageVar").is_equal(100)
	player.IncomingDamageVarianceRollOverrideForTest = -2147483648
	await Helper.dispose_world(self, world)

func test_prefix_knockback_and_mana_cost_apply_from_vanilla_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearEquippedGear()
	await _clear_combat()
	# Legendary (81) knockBack x1.15; Enchanted Boomerang base knockBack 8.
	player.ClearMainInventory()
	player.GiveItemWithPrefixForTest("EnchantedBoomerang", 1, 81)
	assert_bool(player.SelectItemById("EnchantedBoomerang")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await get_tree().process_frame
	var boomerangs := get_tree().get_nodes_in_group("boomerang_projectile")
	assert_int(boomerangs.size()).override_failure_message(
		"Enchanted Boomerang did not spawn").is_equal(1)
	if boomerangs.size() >= 1:
		assert_float(float(boomerangs[0].Knockback)).override_failure_message(
			"Legendary boomerang knockback should be 8 * 1.15 = 9.2").is_equal_approx(9.2, 0.02)
	await _clear_combat()
	# Mythical (83) manaCost x0.9 on Space Gun: round(6 * 0.9) = 5.
	player.ClearMainInventory()
	player.GiveItemWithPrefixForTest("SpaceGun", 1, 83)
	assert_bool(player.SelectItemById("SpaceGun")).is_true()
	assert_int(player.GetMagicManaCost("SpaceGun")).override_failure_message(
		"Mythical Space Gun 6 mana -> round(6 * 0.9) = 5").is_equal(5)
	player.Mana = 100
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(100 - int(player.Mana)).override_failure_message(
		"Mythical Space Gun should consume 5 mana").is_equal(5)
	var bolts := get_tree().get_nodes_in_group("magic_projectile")
	if bolts.size() >= 1:
		assert_float(float(bolts[0].Knockback)).override_failure_message(
			"Mythical Space Gun knockback 0.75 * 1.15 = 0.8625").is_equal_approx(0.8625, 0.01)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func _clear_combat() -> void:
	for group_name in ["boomerang_projectile", "magic_projectile", "magic_hazard"]:
		for node in get_tree().get_nodes_in_group(group_name):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func test_vanilla_item_combat_stats_match_1_4_6_2_source() -> void:
	var parsed: Variant = JSON.parse_string(
		FileAccess.get_file_as_string("res://resources/data/vanilla/items.json"))
	assert_object(parsed).is_not_null()
	if typeof(parsed) != TYPE_DICTIONARY:
		return
	var items: Dictionary = parsed["items"]
	var expected_damage := {
		"AmethystStaff": 15, "AquaScepter": 27, "BeeGun": 9, "BeeKeeper": 30,
		"BoneRattle": 0, "CopperAxe": 3, "CopperPickaxe": 4, "CopperShortsword": 5,
		"DiamondStaff": 23, "FireWhip": 37, "FlowerWhip": 50, "FlowerofFire": 48,
		"Flymeal": 15, "GolemFist": 90, "GrenadeLauncher": 60, "HeatRay": 90,
		"HiveWand": 0, "JoustingLance": 60, "LeafBlower": 48, "NightsEdge": 40,
		"PalworldMinionTrustyCattiva": 22, "PalworldMinionTrustyFoxsparks": 40,
		"PaperAirplaneA": 4, "PaperAirplaneB": 4, "PrincessWeapon": 70,
		"PygmyStaff": 40, "ShadowJoustingLance": 130, "SlimeGun": 0, "SlimeStaff": 8,
		"StaffofEarth": 125, "TerraBlade": 85, "TheAxe": 72, "UnholyArrow": 12,
		"UnholyTrident": 150, "VenusMagnum": 50, "WaterBolt": 19, "WoodenArrow": 5,
		"WoodenSword": 7,
	}
	for item_id in expected_damage:
		var entry: Dictionary = items[item_id]
		assert_int(int(entry.get("damage", 0))).override_failure_message(
			"%s damage should match vanilla 1.4.6.2 Item.cs" % item_id).is_equal(int(expected_damage[item_id]))
	var expected_crit := {
		"IceBlade": 2, "Katana": 15, "Kraken": 10, "PiercingStarlight": 10,
		"SDMG": 10, "SparkleGuitar": 20, "StaffofEarth": 20, "Terrarian": 10,
		"WandOfSparking": 10,
	}
	for item_id in expected_crit:
		var entry: Dictionary = items[item_id]
		assert_int(int(entry.get("critBonus", 0))).override_failure_message(
			"%s critBonus should match vanilla 1.4.6.2 Item.crit" % item_id).is_equal(int(expected_crit[item_id]))
	var expected_knockback := {
		"WoodenSword": 5.0, "TerraBlade": 6.5, "CopperAxe": 4.5,
		"LeatherWhip": 1.0, "StaffofEarth": 7.5, "SpaceGun": 0.75,
		"MusketBall": 2.0,
	}
	for item_id in expected_knockback:
		var entry: Dictionary = items[item_id]
		assert_float(float(entry.get("knockBack", -1.0))).override_failure_message(
			"%s knockBack should match vanilla 1.4.6.2 Item.knockBack" % item_id).is_equal_approx(
				float(expected_knockback[item_id]), 0.001)

func test_accessory_prefixes_use_vanilla_ids_and_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearEquippedGear()
	var base_def := int(player.EffectiveDefense)
	var base_mana := int(player.EffectiveMaxMana)
	player.GiveItem("HermesBoots", 1)
	assert_bool(player.EquipAccessoryWithPrefix("HermesBoots", 65)).override_failure_message("Equip Warding").is_true()
	await get_tree().process_frame
	assert_int(player.EffectiveDefense).override_failure_message("Warding +4 defense").is_equal(base_def + 4)
	player.ClearEquippedGear()
	player.GiveItem("Shackle", 1)
	assert_bool(player.EquipAccessoryWithPrefix("Shackle", 66)).override_failure_message("Equip Arcane").is_true()
	await get_tree().process_frame
	assert_int(player.EffectiveMaxMana).override_failure_message("Arcane +20 mana").is_equal(base_mana + 20)
	player.ClearEquippedGear()
	player.GiveItem("Shackle", 1)
	assert_bool(player.EquipAccessoryWithPrefix("Shackle", 72)).override_failure_message("Equip Menacing").is_true()
	await get_tree().process_frame
	assert_bool(absf(float(player.DamageBonus) - 0.04) < 0.0001).override_failure_message("Menacing +4% damage").is_true()
	player.ClearEquippedGear()
	player.GiveItem("Shackle", 1)
	assert_bool(player.EquipAccessoryWithPrefix("Shackle", 67)).override_failure_message("Equip Precise").is_true()
	await get_tree().process_frame
	assert_int(player.MeleeCritChance).override_failure_message("Precise +2 crit").is_greater_equal(2)
	player.ClearEquippedGear()
	var base_speed := float(player.EffectiveSpeed)
	player.GiveItem("HermesBoots", 1)
	assert_bool(player.EquipAccessoryWithPrefix("HermesBoots", 76)).override_failure_message("Equip Quick2").is_true()
	await get_tree().process_frame
	assert_bool(float(player.EffectiveSpeed) > base_speed).override_failure_message("Quick2 +4% speed").is_true()
	player.ClearEquippedGear()
	var base_melee_speed := float(player.MeleeSpeedMultiplier)
	player.GiveItem("Shackle", 1)
	assert_bool(player.EquipAccessoryWithPrefix("Shackle", 80)).override_failure_message("Equip Violent").is_true()
	await get_tree().process_frame
	assert_bool(float(player.MeleeSpeedMultiplier) > base_melee_speed).override_failure_message("Violent +4% melee speed").is_true()

	# Weapon prefix: Legendary (81) gives +15% damage / +5 crit; Broken (39) -30% damage.
	player.ClearMainInventory()
	player.GiveItemWithPrefixForTest("WoodenSword", 1, 81)
	player.SelectItemById("WoodenSword")
	assert_int(int(player.SelectedItemCritBonus)).override_failure_message("Legendary +5 crit").is_equal(5)
	assert_int(int(player.SelectedItemBaseDamage)).override_failure_message(
		"Wooden Sword vanilla base damage is 7").is_equal(7)
	player.ClearMainInventory()
	player.GiveItemWithPrefixForTest("WoodenSword", 1, 39)
	player.SelectItemById("WoodenSword")
	assert_int(int(player.SelectedItemCritBonus)).override_failure_message("Broken no crit").is_equal(0)

	await Helper.dispose_world(self, world)

func test_bossdamage_reports_kill_contribution() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var previous_locale := TranslationServer.get_locale()
	TranslationServer.set_locale("en-US")
	var boss = world.SpawnManager.SpawnBossNearPlayer("KingSlime")
	assert_object(boss).override_failure_message("Failed to spawn KingSlime").is_not_null()
	if boss != null:
		boss.set_physics_process(false)
		boss.Health.Defense = 0
		boss.Health.MaxHealth = 1000
		boss.Health.CurrentHealth = 1000
		boss.TakeDamage(1000, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
		world.MainGameUi.ExecuteCommand("/bossdamage")
		var history := []
		for i in range(int(world.MainGameUi.ChatHistoryCount)):
			history.append(str(world.MainGameUi.ChatHistoryText(i)))
		var joined := "\n".join(history)
		var found := "King Slime" in joined and "100%" in joined and "1000" in joined and \
			"Killed in" in joined and "guest" in joined
		assert_bool(found).override_failure_message(
			"Boss /bossdamage report missing King Slime 100% 1000 kill/player line; history=" + str(history)).is_true()
		# Own damage row reproduces [c/FFAF00:...] via per-line chat color (255,175,0).
		var own_row_found := false
		for i in range(int(world.MainGameUi.StatusFeedCount)):
			var row := str(world.MainGameUi.StatusFeedText(i))
			if "guest" in row and "100%" in row:
				own_row_found = true
				assert_bool(world.MainGameUi.ChatVisibleLineColor(i).is_equal_approx(Color8(255, 175, 0))).override_failure_message(
					"Own /bossdamage row must use FFAF00 highlight, got %s" % str(world.MainGameUi.ChatVisibleLineColor(i))).is_true()
		assert_bool(own_row_found).override_failure_message(
			"Own /bossdamage credit line not found in visible feed").is_true()
	TranslationServer.set_locale(previous_locale)
	await Helper.dispose_world(self, world)
