class_name TestOldOnesArmyArmorAndDrops
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-18D2:
# - 24 tavernkeep armor pieces (4 Tier-1 sets + 4 Tier-3 sets) with vanilla defense/stat
#   values, authentic paper-doll sprites and full-set +1 sentry bonus; 4 dd2 accessories.
# - T1/T2 boss drop table (masks/trophies/accessories/5 weapons/3 pets; T3 master relics/pets).
# - Boss weapon basics: Tome of Infinite Wisdom, Phantom Phoenix, Brand of the Inferno,
#   Sleepy Octopod, Ghastly Glaive.

const ARMOR_IDS := [3797, 3798, 3799, 3800, 3801, 3802, 3803, 3804, 3805, 3806, 3807, 3808,
	3871, 3872, 3873, 3874, 3875, 3876, 3877, 3878, 3879, 3880, 3881, 3882]
const OTHER_ITEM_IDS := [3809, 3810, 3811, 3812, 3823, 3835, 3836, 3852, 3854, 3855, 3856,
	3857, 3864, 3865, 3867, 3868, 4796, 4816, 4946, 4947]
const ARMOR_SPRITES := [
	"Armor_Head_203", "Armor_Head_204", "Armor_Head_205", "Armor_Head_206",
	"Armor_Head_210", "Armor_Head_211", "Armor_Head_212", "Armor_Head_213",
	"Armor/Armor_200", "Armor/Armor_201", "Armor/Armor_202", "Armor/Armor_203",
	"Armor/Armor_204", "Armor/Armor_205", "Armor/Armor_206", "Armor/Armor_207",
	"Armor_Legs_144", "Armor_Legs_145", "Armor_Legs_146", "Armor_Legs_148",
	"Armor_Legs_152", "Armor_Legs_153", "Armor_Legs_154", "Armor_Legs_156",
]
const OGRE_WEAPONS := ["BookStaff", "DD2PhoenixBow", "DD2SquireDemonSword", "MonkStaffT1", "MonkStaffT2"]

func _spawn_world(difficulty: String = "Classic") -> Array:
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
	player.HealthMax = 100000
	world.SetWorldDifficulty(difficulty)
	world.DayCycleNode.SetMinutes(600.0)
	return [world, player, ui]

func _equip_set(player: CharacterBody3D, pieces: Array) -> void:
	for piece in pieces:
		player.GiveItem(str(piece), 1)
		assert_bool(player.EquipSelectedArmor(str(piece))).override_failure_message(
			"Could not equip " + str(piece)).is_true()
	player.RefreshAppearance()

func _close(actual: float, expected: float, message: String, epsilon: float = 0.002) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func test_tavernkeep_armor_sets_stats_and_appearance_assets() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for id in ARMOR_IDS:
		assert_object(load("res://resources/images/Item_%d.png" % int(id))).override_failure_message(
			"Missing armor item icon Item_%d" % int(id)).is_not_null()
	for id in OTHER_ITEM_IDS:
		assert_object(load("res://resources/images/Item_%d.png" % int(id))).override_failure_message(
			"Missing Old One's Army item icon Item_%d" % int(id)).is_not_null()
	for sprite in ARMOR_SPRITES:
		assert_object(load("res://resources/images/%s.png" % str(sprite))).override_failure_message(
			"Missing armor paper-doll sprite " + str(sprite)).is_not_null()
	assert_object(load("res://resources/images/Projectile_712.png")).is_not_null()

	# Tier-1 sets: full-set bonus grants +1 sentry, giving 3 total (base 1 + head 1 + set 1).
	_equip_set(player, ["ApprenticeHat", "ApprenticeRobe", "ApprenticeTrousers"])
	assert_bool(player.HasArmorSet("Apprentice")).is_true()
	assert_int(player.EffectiveDefense).is_equal(32)
	_close(player.MagicDamageMultiplier, 1.20, "Apprentice magic damage")
	assert_int(player.MagicCritChance).is_equal(20)
	_close(player.ManaCostMultiplier, 0.90, "Apprentice mana cost")
	_close(player.SummonDamageMultiplier, 1.30, "Apprentice summon damage")
	_close(player.EffectiveSpeed, 3.6, "Apprentice move speed")
	assert_int(player.MaxSentryCount).is_equal(3)
	assert_bool(player.HasApprenticeT2Set).is_true()
	assert_bool(player.HasApprenticeT3Set).is_false()

	_equip_set(player, ["SquireGreatHelm", "SquirePlating", "SquireGreaves"])
	assert_bool(player.HasArmorSet("Squire")).is_true()
	assert_int(player.EffectiveDefense).is_equal(58)
	_close(player.MeleeDamageMultiplier, 1.15, "Squire melee damage")
	assert_int(player.MeleeCritChance).is_equal(15)
	_close(player.SummonDamageMultiplier, 1.30, "Squire summon damage")
	_close(player.LifeRegenBonus, 4.0, "Squire life regen")
	_close(player.EffectiveSpeed, 3.45, "Squire move speed")
	assert_int(player.MaxSentryCount).is_equal(3)
	assert_bool(player.HasSquireT2Set).is_true()
	assert_bool(player.HasSquireT3Set).is_false()

	_equip_set(player, ["HuntressWig", "HuntressJerkin", "HuntressPants"])
	assert_bool(player.HasArmorSet("Huntress")).is_true()
	assert_int(player.EffectiveDefense).is_equal(36)
	_close(player.RangedDamageMultiplier, 1.20, "Huntress ranged damage")
	assert_int(player.RangedCritChance).is_equal(10)
	_close(player.AmmoSaveChance, 0.10, "Huntress ammo save")
	_close(player.SummonDamageMultiplier, 1.30, "Huntress summon damage")
	_close(player.EffectiveSpeed, 3.6, "Huntress move speed")
	assert_int(player.MaxSentryCount).is_equal(3)

	_equip_set(player, ["MonkBrows", "MonkShirt", "MonkPants"])
	assert_bool(player.HasArmorSet("Monk")).is_true()
	assert_int(player.EffectiveDefense).is_equal(46)
	_close(player.MeleeDamageMultiplier, 1.20, "Monk melee damage")
	assert_int(player.MeleeCritChance).is_equal(15)
	_close(player.MeleeSpeedMultiplier, 1.20, "Monk melee speed")
	_close(player.SummonDamageMultiplier, 1.30, "Monk summon damage")
	_close(player.EffectiveSpeed, 3.6, "Monk move speed")
	assert_int(player.MaxSentryCount).is_equal(3)

	# Tier-3 sets: head grants +2 sentries and the full set adds +1 (4 total).
	_equip_set(player, ["ApprenticeAltHead", "ApprenticeAltShirt", "ApprenticeAltPants"])
	assert_bool(player.HasArmorSet("ApprenticeAlt")).is_true()
	assert_int(player.EffectiveDefense).is_equal(42)
	_close(player.MagicDamageMultiplier, 1.25, "Dark Artist magic damage")
	_close(player.SummonDamageMultiplier, 1.60, "Dark Artist summon damage")
	assert_int(player.MagicCritChance).is_equal(25)
	_close(player.ManaCostMultiplier, 0.85, "Dark Artist mana cost")
	_close(player.EffectiveSpeed, 3.6, "Dark Artist move speed")
	assert_int(player.MaxSentryCount).is_equal(4)
	assert_bool(player.HasApprenticeT2Set).is_true()
	assert_bool(player.HasApprenticeT3Set).is_true()

	_equip_set(player, ["SquireAltHead", "SquireAltShirt", "SquireAltPants"])
	assert_bool(player.HasArmorSet("SquireAlt")).is_true()
	assert_int(player.EffectiveDefense).is_equal(68)
	_close(player.MeleeDamageMultiplier, 1.10, "Valhalla Knight melee damage")
	assert_int(player.MeleeCritChance).is_equal(20)
	_close(player.SummonDamageMultiplier, 1.60, "Valhalla Knight summon damage")
	_close(player.LifeRegenBonus, 8.0, "Valhalla Knight life regen")
	_close(player.EffectiveSpeed, 3.6, "Valhalla Knight move speed")
	assert_int(player.MaxSentryCount).is_equal(4)
	assert_bool(player.HasSquireT3Set).is_true()

	_equip_set(player, ["HuntressAltHead", "HuntressAltShirt", "HuntressAltPants"])
	assert_bool(player.HasArmorSet("HuntressAlt")).is_true()
	assert_int(player.EffectiveDefense).is_equal(48)
	_close(player.RangedDamageMultiplier, 1.25, "Red Riding ranged damage")
	assert_int(player.RangedCritChance).is_equal(20)
	_close(player.AmmoSaveChance, 0.20, "Red Riding ammo save")
	_close(player.SummonDamageMultiplier, 1.60, "Red Riding summon damage")
	_close(player.EffectiveSpeed, 3.6, "Red Riding move speed")
	assert_int(player.MaxSentryCount).is_equal(4)
	assert_bool(player.HasHuntressT3Set).is_true()

	_equip_set(player, ["MonkAltHead", "MonkAltShirt", "MonkAltPants"])
	assert_bool(player.HasArmorSet("MonkAlt")).is_true()
	assert_int(player.EffectiveDefense).is_equal(54)
	_close(player.MeleeDamageMultiplier, 1.20, "Shinobi melee damage")
	assert_int(player.MeleeCritChance).is_equal(25)
	_close(player.MeleeSpeedMultiplier, 1.20, "Shinobi melee speed")
	_close(player.SummonDamageMultiplier, 1.60, "Shinobi summon damage")
	_close(player.EffectiveSpeed, 3.9, "Shinobi move speed")
	assert_int(player.MaxSentryCount).is_equal(4)
	assert_bool(player.HasMonkT3Set).is_true()

	# Every piece maps to the correct armor row.
	for piece in ["ApprenticeHat", "SquireAltShirt", "HuntressAltPants", "MonkAltHead"]:
		player.GiveItem(piece, 1)
		assert_bool(player.EquipSelectedArmor(piece)).override_failure_message(
			"ArmorRow mismatch for " + str(piece)).is_true()
	await Helper.dispose_world(self, world)

func test_dd2_accessories_shared_effect_does_not_stack() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_int(player.MaxSentryCount).is_equal(1)
	player.GiveItem("HuntressBuckler", 1)
	assert_bool(player.EquipAccessory("HuntressBuckler")).is_true()
	assert_int(player.MaxSentryCount).override_failure_message(
		"Any dd2 accessory grants +1 max sentry").is_equal(2)
	_close(player.SummonDamageMultiplier, 1.10, "dd2 accessory summon damage")
	player.GiveItem("MonkBelt", 1)
	assert_bool(player.EquipAccessory("MonkBelt")).is_true()
	assert_int(player.MaxSentryCount).override_failure_message(
		"Equipping multiple dd2 accessories must not stack the shared vanilla dd2Accessory flag").is_equal(2)
	_close(player.SummonDamageMultiplier, 1.10, "second dd2 accessory must not stack summon bonus")
	for accessory in ["ApprenticeScarf", "SquireShield"]:
		player.GiveItem(accessory, 1)
		assert_bool(player.EquipAccessory(accessory)).is_true()
	assert_int(player.MaxSentryCount).is_equal(2)
	_close(player.SummonDamageMultiplier, 1.10, "all four dd2 accessories share one effect")
	await Helper.dispose_world(self, world)

func _split_drops(text: String) -> Array:
	var result: Array = []
	if text.is_empty():
		return result
	for part in text.split(","):
		result.append(str(part))
	return result

func _drop_counts_for_type(world: Node, type_id: String, difficulty: String, seeds: int) -> Dictionary:
	var counts := {}
	for seed in range(seeds):
		for id in _split_drops(str(world.RollDd2BossDropsForTest(type_id, difficulty, seed))):
			counts[id] = int(counts.get(id, 0)) + 1
	return counts

func test_t1_t2_boss_drop_catalog_relics_and_actual_deaths() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	var dark_allowed := ["BossTrophyDarkmage", "BossMaskDarkMage", "SquireShield", "ApprenticeScarf",
		"DD2PetDragon", "DD2PetGato", "WarTable", "WarTableBanner"]
	var ogre_allowed := ["BossTrophyOgre", "BossMaskOgre", "HuntressBuckler", "MonkBelt",
		"DD2PetGhost", "WarTable", "WarTableBanner"] + OGRE_WEAPONS
	var dark_master_allowed: Array = dark_allowed + ["DarkMageBookMountItem"]
	var dark_t3_master_allowed: Array = dark_master_allowed + ["DarkMageMasterTrophy"]
	var ogre_master_allowed: Array = ogre_allowed + ["OgreMasterTrophy", "DD2OgrePetItem"]

	for seed in range(240):
		for case in [
			["DarkMage", "Classic", dark_allowed],
			["DarkMage", "Master", dark_master_allowed],
			["DarkMageT3", "Classic", dark_allowed],
			["Ogre", "Classic", ogre_allowed],
			["Ogre", "Master", ogre_master_allowed],
		]:
			var drops := _split_drops(str(world.RollDd2BossDropsForTest(str(case[0]), str(case[1]), seed)))
			var seen := {}
			for id in drops:
				assert_bool((case[2] as Array).has(id)).override_failure_message(
					"%s %s dropped unexpected %s" % [case[0], case[1], id]).is_true()
				assert_bool(not seen.has(id)).override_failure_message(
					"%s dropped duplicate %s" % [case[0], id]).is_true()
				seen[id] = true
			var weapons := 0
			for id in OGRE_WEAPONS:
				if seen.has(id):
					weapons += 1
			assert_int(weapons).is_less_equal(1)
		var dm_t3 := _split_drops(str(world.RollDd2BossDropsForTest("DarkMageT3", "Master", seed)))
		assert_bool(dm_t3.has("DarkMageMasterTrophy")).override_failure_message(
			"Dark Mage T3 Master must always drop relic").is_true()
		var og_t3 := _split_drops(str(world.RollDd2BossDropsForTest("OgreT3", "Master", seed)))
		assert_bool(og_t3.has("OgreMasterTrophy")).override_failure_message(
			"Ogre T3 Master must always drop relic").is_true()

	var dark_counts := _drop_counts_for_type(world, "DarkMage", "Classic", 240)
	assert_int(int(dark_counts.get("BossTrophyDarkmage", 0))).is_greater(0)
	assert_int(int(dark_counts.get("BossMaskDarkMage", 0))).is_greater(0)
	assert_int(int(dark_counts.get("DD2PetDragon", 0))).is_greater(0)
	assert_int(int(dark_counts.get("DD2PetGato", 0))).is_greater(0)
	assert_int(int(dark_counts.get("WarTable", 0))).is_greater(0)
	assert_int(int(dark_counts.get("WarTableBanner", 0))).is_greater(0)
	assert_bool(dark_counts.has("DD2SquireDemonSword")).is_false()
	var ogre_counts := _drop_counts_for_type(world, "Ogre", "Classic", 240)
	for weapon in OGRE_WEAPONS:
		assert_int(int(ogre_counts.get(weapon, 0))).override_failure_message(
			"Ogre classic drops should include " + str(weapon)).is_greater(0)
	for item in ["BossTrophyOgre", "BossMaskOgre", "HuntressBuckler", "MonkBelt", "DD2PetGhost", "WarTable", "WarTableBanner"]:
		assert_int(int(ogre_counts.get(item, 0))).is_greater(0)
	var master_counts := _drop_counts_for_type(world, "OgreT3", "Master", 120)
	assert_int(int(master_counts.get("OgreMasterTrophy", 0))).is_equal(120)
	assert_int(int(master_counts.get("DD2OgrePetItem", 0))).is_greater(0)

	# Actual boss deaths spawn registered loot.
	var before_total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node):
			before_total += 1
	for i in range(28):
		var boss = world.SpawnManager.SpawnBossAt("DarkMage", player.global_position + Vector3(0, 1, -6))
		if boss != null:
			boss.set_physics_process(false)
			boss.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
			await get_tree().process_frame
			await get_tree().process_frame
	var after_total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node):
			after_total += 1
	assert_int(after_total).override_failure_message(
		"T1/T2 boss deaths should spawn loot from the drop table").is_greater_equal(before_total + 1)

	# T3 Master relic is guaranteed on death.
	var before_relic := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == "DarkMageMasterTrophy":
			before_relic += 1
	world.SetWorldDifficulty("Master")
	var boss_t3 = world.SpawnManager.SpawnBossAt("DarkMageT3", player.global_position + Vector3(0, 1, -6))
	assert_object(boss_t3).is_not_null()
	if boss_t3 != null:
		boss_t3.set_physics_process(false)
		boss_t3.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
		await get_tree().process_frame
	var after_relic := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == "DarkMageMasterTrophy":
			after_relic += 1
	assert_int(after_relic).override_failure_message(
		"Master Dark Mage T3 should always drop DarkMageMasterTrophy").is_equal(before_relic + 1)
	await Helper.dispose_world(self, world)

func _find_owned_projectile(sprite_name: String, group: String) -> Array:
	var found: Array = []
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and str(node.SpriteName) == sprite_name:
			found.append(node)
	return found

func _clear_projectiles() -> void:
	for group in ["magic_projectile", "arrow_projectile", "ranged_projectile", "boss_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_t1_t2_boss_weapons_basic_behaviors() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Tome of Infinite Wisdom (BookStaff): 20 mana -> Projectile_712 magic shot, 36 damage, pierce 2.
	player.Mana = 200
	player.ClearMainInventory()
	player.GiveItem("BookStaff", 1)
	assert_bool(player.SelectItemById("BookStaff")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.Mana).override_failure_message("BookStaff should cost 20 mana").is_equal(180)
	var tomes := _find_owned_projectile("Projectile_712", "magic_projectile")
	assert_int(tomes.size()).override_failure_message("BookStaff should fire Projectile_712").is_equal(1)
	if tomes.size() == 1:
		assert_int(int(tomes[0].Kind)).is_equal(2) # DamageType.Magic
		assert_int(int(tomes[0].Damage)).is_equal(36)
		assert_int(int(tomes[0].PierceRemaining)).is_equal(2)
		assert_int(int(tomes[0].SpriteFrames)).is_equal(8)
	await _clear_projectiles()

	# Phantom Phoenix (DD2PhoenixBow): consumes one arrow and fires two ranged arrows
	# (vanilla Projectile 705; every 3rd shot is a 2x Projectile 706 phoenix).
	player.ClearMainInventory()
	player.GiveItem("WoodenArrow", 5)
	player.GiveItem("DD2PhoenixBow", 1)
	assert_bool(player.SelectItemById("DD2PhoenixBow")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("WoodenArrow")).is_equal(4)
	var arrows := get_tree().get_nodes_in_group("arrow_projectile")
	assert_int(arrows.size()).override_failure_message(
		"Phantom Phoenix should fire two arrow projectiles per shot").is_equal(2)
	for arrow in arrows:
		assert_int(int(arrow.Damage)).is_equal(37)
	await _clear_projectiles()

	# Melee drops: Brand of the Inferno 95, Sleepy Octopod 50, Ghastly Glaive 45.
	for pair in [["DD2SquireDemonSword", 95], ["MonkStaffT1", 50], ["MonkStaffT2", 45]]:
		player.ClearMainInventory()
		player.GiveItem(str(pair[0]), 1)
		assert_bool(player.SelectItemById(str(pair[0]))).override_failure_message(
			"Could not select " + str(pair[0])).is_true()
		assert_int(player.SelectedItemBaseDamage).override_failure_message(
			"Wrong damage for " + str(pair[0])).is_equal(int(pair[1]))
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_bool(player.UseCooldownRemaining > 0.0).override_failure_message(
			str(pair[0]) + " should use cooldown").is_true()
	await Helper.dispose_world(self, world)
