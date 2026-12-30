class_name TestDukeFishron
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-11 Duke Fishron (NPC 370, vanilla 1.4.6.2):
# - Classic/Expert/Master stats (60000 HP / 50 def / 100 contact; Expert x0.65 life
#   and x0.70 damage tweaks; Master x0.85 life), 8-frame NPC_370 sprite and head icon 4.
# - TruffleWorm consumable summons Duke Fishron.
# - AI_069 phases: 50% transition -> phase 2 (defense 80% / damage 1.2x), Expert/Master
#   <=15% final enrage -> state >9 (defense 0 / damage 1.1x * 1.2), bubble spit (NPC_371),
#   Sharknado (Projectile_385), bubble vortex, Cthulhunado (Projectile_386).
# - Vanilla drops: Classic one-of-7 weapon + 1/7 mask + 1/15 wings + 1/10 trophy;
#   Expert/Master FishronBossBag 3330 (ShrimpyTruffle + one-of-7 weapon + 1/7 mask +
#   1/10 wings + TryGettingDevArmor handled in test_developer_armor).
# - Fishron drop weapons: Tsunami 5-arrow shot, BubbleGun/RazorbladeTyphoon mana and
#   authentic Projectile_410/409 sprites, TempestStaff Sharknado minion (Projectile_407),
#   Kraken (Projectile_554) and Flairon (Projectile_1058) thrown projectiles, Electric Eel.

const WEAPON_POOL := [
	"FlaironFlail", "Tsunami", "RazorbladeTyphoon", "TempestStaff", "EelWhip", "Kraken", "BubbleGun",
]

const ITEM_ICON_IDS := {
	"TruffleWorm": 2673, "ShrimpyTruffle": 3367, "FishronWings": 2609,
	"DukeFishronMask": 2588, "DukeFishronTrophy": 2589, "FishronBossBag": 3330,
	"DukeFishronMasterTrophy": 4936, "DukeFishronPetItem": 4808,
	"FlaironFlail": 5526, "Tsunami": 2624, "RazorbladeTyphoon": 2622, "TempestStaff": 2621,
	"EelWhip": 5478, "Kraken": 3291, "BubbleGun": 2623,
}

const WEAPON_DAMAGE := {
	"FlaironFlail": 66, "Tsunami": 53, "RazorbladeTyphoon": 85, "TempestStaff": 50,
	"EelWhip": 150, "Kraken": 120, "BubbleGun": 70,
}


func _spawn_world() -> Array:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	return [world, player]


func _clear_boss_stuff() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "summon_minion", "yoyo_projectile", "arrow_projectile", "magic_projectile", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _spawn_duke(world: Node, player: CharacterBody3D) -> Node:
	return world.SpawnManager.SpawnBossAt("DukeFishron", player.global_position + Vector3(0.0, 5.0, -11.0))


func _use_item(player: CharacterBody3D, item_id: String) -> void:
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message("Could not select " + item_id).is_true()
	player.UseSelectedItem()


func test_duke_fishron_stats_sprite_items_and_localization() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	assert_bool(ResourceLoader.exists("res://resources/images/NPC_370.png")).is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/NPC_Head_Boss_4.png")).is_true()

	# Classic Duke Fishron (NPC 370) stats and authentic 8-frame sprite.
	var classic = _spawn_duke(world, player)
	assert_object(classic).override_failure_message("Duke Fishron did not spawn").is_not_null()
	if classic == null:
		await Helper.dispose_world(self, world)
		return
	await get_tree().physics_frame
	classic.set_physics_process(false)
	assert_str(classic.TypeId).is_equal("DukeFishron")
	assert_int(classic.Health.MaxHealth).is_equal(60000)
	assert_int(classic.Health.Defense).is_equal(50)
	assert_int(classic.ContactDamage).is_equal(100)
	assert_int(classic.CurrentPhaseIndex).is_equal(0)
	assert_object(classic.MainSprite).is_not_null()
	if classic.MainSprite != null:
		assert_str(classic.MainSprite.SpriteName).is_equal("NPC_370")
		assert_int(classic.MainSprite.TotalFrames).is_equal(8)

	# Expert: 60000 * 2 * 0.65 = 78000 HP, damage 100 * 2 * 0.70 = 140.
	await _clear_boss_stuff()
	world.SetWorldDifficulty("Expert")
	var expert = _spawn_duke(world, player)
	assert_object(expert).is_not_null()
	if expert != null:
		await get_tree().physics_frame
		expert.set_physics_process(false)
		assert_int(expert.Health.MaxHealth).is_equal(78000)
		assert_int(expert.Health.Defense).is_equal(50)
		assert_int(expert.ContactDamage).is_equal(140)

	# Master: 60000 * 3 * 0.65 * 0.85 = 99450 HP, damage 100 * 3 * 0.70 = 210.
	await _clear_boss_stuff()
	world.SetWorldDifficulty("Master")
	var master = _spawn_duke(world, player)
	assert_object(master).is_not_null()
	if master != null:
		await get_tree().physics_frame
		master.set_physics_process(false)
		assert_int(master.Health.MaxHealth).is_equal(99450)
		assert_int(master.Health.Defense).is_equal(50)
		assert_int(master.ContactDamage).is_equal(210)

	await _clear_boss_stuff()
	world.SetWorldDifficulty("Classic")

	# All vanilla Duke Fishron items are registered, localized, have icons and stats.
	var previous_locale := TranslationServer.get_locale()
	for item_id in ITEM_ICON_IDS.keys():
		var vanilla_id: int = int(ITEM_ICON_IDS[item_id])
		var icon_path := "res://resources/images/Item_%d.png" % vanilla_id
		assert_bool(ResourceLoader.exists(icon_path)).override_failure_message(
			"Missing vanilla item icon " + icon_path).is_true()
		for locale in ["en-US", "zh-Hans"]:
			TranslationServer.set_locale(locale)
			var name_key: String = "Items.ItemName." + str(item_id)
			assert_bool(TranslationServer.translate(name_key) != name_key).override_failure_message(
				"Missing %s name localization for %s" % [locale, item_id]).is_true()
		player.ClearMainInventory()
		player.GiveItem(item_id, 1)
		assert_int(player.CountInventoryItem(item_id)).override_failure_message(
			"Duke Fishron item not registered: " + item_id).is_equal(1)
		assert_bool(player.SelectItemById(item_id)).override_failure_message(
			"Could not select " + item_id).is_true()
		if WEAPON_DAMAGE.has(item_id):
			assert_int(player.SelectedItemBaseDamage).override_failure_message(
				"Vanilla damage mismatch for %s" % item_id).is_equal(int(WEAPON_DAMAGE[item_id]))
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		var tip_key := "Main.Terraria3D.ItemTooltip.TruffleWorm"
		assert_bool(TranslationServer.translate(tip_key) != tip_key).override_failure_message(
			"Missing %s TruffleWorm custom tooltip" % locale).is_true()
	TranslationServer.set_locale(previous_locale)

	# Fishron Wings and Shrimpy Truffle are equippable accessories.
	for accessory in ["FishronWings", "ShrimpyTruffle"]:
		player.ClearMainInventory()
		player.GiveItem(accessory, 1)
		assert_bool(player.EquipAccessory(accessory)).override_failure_message(
			"Could not equip " + accessory).is_true()

	await Helper.dispose_world(self, world)


func test_truffle_worm_summons_duke_fishron_and_consumes_item() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	player.GiveItem("TruffleWorm", 1)
	assert_bool(player.SelectItemById("TruffleWorm")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("TruffleWorm")).override_failure_message(
		"TruffleWorm should be consumed on use").is_equal(0)
	var boss = null
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "DukeFishron":
			boss = node
	assert_object(boss).override_failure_message("TruffleWorm did not summon Duke Fishron").is_not_null()
	if boss != null:
		assert_int(boss.Health.MaxHealth).is_equal(60000)
		assert_str(boss.MainSprite.SpriteName).is_equal("NPC_370")
	await Helper.dispose_world(self, world)


func test_duke_fishron_classic_phase2_and_attack_patterns() -> void:
	Engine.time_scale = 2.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var boss = _spawn_duke(world, player)
	assert_object(boss).is_not_null()
	if boss == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(boss.DukeFishronState).is_equal(0)
	assert_int(boss.DukeAttackCount).is_equal(0)

	# Natural vanilla hover timer picks a dash without any forced attack.
	var natural_deadline: int = Engine.get_physics_frames() + 150
	while Engine.get_physics_frames() < natural_deadline and int(boss.DukeFishronState) == 0:
		await get_tree().physics_frame
	assert_int(boss.DukeFishronState).override_failure_message(
		"Duke Fishron did not naturally enter a dash state after hovering").is_equal(1)
	assert_str(boss.LastDukeAttack).is_equal("Dash")

	# Bubble spit: spawns authentic 2-frame NPC_371 DetonatingBubble hazards.
	boss.ForceDukeFishronAttack("BubbleSpit")
	assert_str(boss.LastDukeAttack).is_equal("BubbleSpit")
	assert_int(boss.DukeAttackCount).is_greater_equal(1)
	var saw_bubble_sprite := false
	var deadline: int = Engine.get_physics_frames() + 240
	while Engine.get_physics_frames() < deadline and not saw_bubble_sprite:
		for p in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(p) and not p.is_queued_for_deletion() and str(p.SpriteName) == "NPC_371" and int(p.SpriteFrames) == 2:
				saw_bubble_sprite = true
		await get_tree().physics_frame
	assert_bool(saw_bubble_sprite).override_failure_message(
		"BubbleSpit did not spawn an authentic NPC_371 bubble hazard").is_true()
	assert_int(boss.DukeBubblesSpawned).override_failure_message(
		"BubbleSpit did not increment DukeBubblesSpawned").is_greater_equal(1)

	# Sharknado: spawns two authentic 3-frame Projectile_385 water whirl hazards.
	var tornados_before: int = int(boss.DukeTornadoesSpawned)
	boss.ForceDukeFishronAttack("Sharknado")
	assert_str(boss.LastDukeAttack).is_equal("Sharknado")
	var saw_sharknado_sprite := false
	deadline = Engine.get_physics_frames() + 240
	while Engine.get_physics_frames() < deadline and not saw_sharknado_sprite:
		for p in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(p) and not p.is_queued_for_deletion() and str(p.SpriteName) == "Projectile_385" and int(p.SpriteFrames) == 3:
				saw_sharknado_sprite = true
		if not saw_sharknado_sprite:
			await get_tree().physics_frame
	assert_int(boss.DukeTornadoesSpawned).override_failure_message(
		"Sharknado did not spawn 2 Projectile_385 hazards").is_greater_equal(tornados_before + 2)
	assert_bool(saw_sharknado_sprite).override_failure_message(
		"Sharknado hazard did not use authentic Projectile_385 sprite").is_true()

	# Drop to <=50% HP: phase 2 transition (state 4 -> 5), defense 80% / contact 1.2x.
	boss.Health.CurrentHealth = int(boss.Health.MaxHealth * 0.45)
	var deadline_phase: int = Engine.get_physics_frames() + 460
	while Engine.get_physics_frames() < deadline_phase and int(boss.DukeFishronState) != 5:
		await get_tree().physics_frame
	assert_int(boss.DukeFishronState).override_failure_message(
		"Classic Duke Fishron did not finish phase transition into state 5").is_equal(5)
	assert_int(boss.CurrentPhaseIndex).override_failure_message(
		"Classic Duke Fishron should enter phase 2 at <=50% HP").is_equal(1)
	assert_int(boss.Health.Defense).override_failure_message(
		"Phase 2 Duke Fishron defense should be 80% of 50 = 40").is_equal(40)
	assert_int(boss.ContactDamage).override_failure_message(
		"Phase 2 Duke Fishron contact damage should be 100 * 1.2 = 120").is_equal(120)

	# Bubble vortex: spawns a ring of NPC_371 bubbles.
	var bubbles_before: int = int(boss.DukeBubblesSpawned)
	boss.ForceDukeFishronAttack("BubbleVortex")
	assert_str(boss.LastDukeAttack).is_equal("BubbleVortex")
	deadline = Engine.get_physics_frames() + 240
	while Engine.get_physics_frames() < deadline and int(boss.DukeBubblesSpawned) < bubbles_before + 4:
		await get_tree().physics_frame
	assert_int(boss.DukeBubblesSpawned).override_failure_message(
		"BubbleVortex did not spawn ring bubbles").is_greater_equal(bubbles_before + 4)

	# Cthulhunado: spawns an authentic 6-frame Projectile_386 hazard.
	var tornados_phase2: int = int(boss.DukeTornadoesSpawned)
	boss.ForceDukeFishronAttack("Cthulhunado")
	assert_str(boss.LastDukeAttack).is_equal("Cthulhunado")
	var saw_cthulhunado_sprite := false
	deadline = Engine.get_physics_frames() + 260
	while Engine.get_physics_frames() < deadline and not saw_cthulhunado_sprite:
		for p in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(p) and not p.is_queued_for_deletion() and str(p.SpriteName) == "Projectile_386" and int(p.SpriteFrames) == 6:
				saw_cthulhunado_sprite = true
		await get_tree().physics_frame
	assert_int(boss.DukeTornadoesSpawned).override_failure_message(
		"Cthulhunado did not spawn its hazard").is_greater_equal(tornados_phase2 + 1)
	assert_bool(saw_cthulhunado_sprite).override_failure_message(
		"Cthulhunado hazard did not use authentic Projectile_386 sprite").is_true()

	Engine.time_scale = 1.0
	await Helper.dispose_world(self, world)


func test_duke_fishron_expert_final_enrage_phase() -> void:
	Engine.time_scale = 4.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	world.SetWorldDifficulty("Expert")
	var boss = _spawn_duke(world, player)
	assert_object(boss).is_not_null()
	if boss == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	await get_tree().physics_frame
	assert_int(boss.Health.MaxHealth).is_equal(78000)
	assert_int(boss.ContactDamage).is_equal(140)
	# Expert <=15% HP: phase 2 transition (state 4 -> 5), then final transition (9 -> 10).
	boss.Health.CurrentHealth = int(boss.Health.MaxHealth * 0.1)
	var deadline: int = Engine.get_physics_frames() + 600
	while Engine.get_physics_frames() < deadline and int(boss.DukeFishronState) != 10:
		await get_tree().physics_frame
	assert_int(boss.DukeFishronState).override_failure_message(
		"Expert Duke Fishron did not reach final enraged state 10").is_equal(10)
	assert_bool(boss.DukeFishronFinalPhase).is_true()
	assert_int(boss.CurrentPhaseIndex).override_failure_message(
		"Expert final enrage should be phase 3").is_equal(2)
	assert_int(boss.Health.Defense).override_failure_message(
		"Final enraged Duke Fishron defense should be 0").is_equal(0)
	# 140 * 1.2 (Expert AI) * 1.1 (final phase) = 184.8 -> 185.
	assert_int(boss.ContactDamage).override_failure_message(
		"Final enraged contact damage mismatch: %d" % int(boss.ContactDamage)).is_equal(185)
	Engine.time_scale = 1.0
	await Helper.dispose_world(self, world)


func _count_inventory_pool_weapons(player: CharacterBody3D) -> Dictionary:
	var found := []
	for weapon_id in WEAPON_POOL:
		if int(player.CountInventoryItem(weapon_id)) > 0:
			found.append(weapon_id)
	return {"list": found, "total": found.size()}


func _count_dropped(item_id: String) -> int:
	var count := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and str(d.ItemId) == item_id:
			count += 1
	return count


func _count_dropped_pool_weapons() -> int:
	var count := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and WEAPON_POOL.has(str(d.ItemId)):
			count += 1
	return count


func test_duke_fishron_normal_drops_and_treasure_bag_contents() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Classic: always exactly one weapon from the seven-item pool, no Treasure Bag.
	var classic = _spawn_duke(world, player)
	assert_object(classic).is_not_null()
	if classic == null:
		await Helper.dispose_world(self, world)
		return
	classic.set_physics_process(false)
	classic.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(_count_dropped_pool_weapons()).override_failure_message(
		"Classic Duke Fishron should drop exactly one pool weapon").is_equal(1)
	assert_int(_count_dropped("FishronBossBag")).override_failure_message(
		"Classic Duke Fishron must not drop a Treasure Bag").is_equal(0)
	await _clear_boss_stuff()

	# Expert: drops FishronBossBag instead of direct mask/wings/weapon.
	world.SetWorldDifficulty("Expert")
	var expert = _spawn_duke(world, player)
	assert_object(expert).is_not_null()
	if expert != null:
		expert.set_physics_process(false)
		expert.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
		await get_tree().process_frame
		assert_int(_count_dropped("FishronBossBag")).override_failure_message(
			"Expert Duke Fishron did not drop FishronBossBag").is_equal(1)
		assert_int(_count_dropped_pool_weapons()).override_failure_message(
			"Expert Duke Fishron should move pool weapons into the Treasure Bag").is_equal(0)
		assert_int(_count_dropped("DukeFishronMask")).is_equal(0)
		assert_int(_count_dropped("FishronWings")).is_equal(0)
	await _clear_boss_stuff()

	# FishronBossBag 3330: ShrimpyTruffle always + 1/7 mask + 1/10 wings +
	# one random weapon from the seven-item pool (plus TryGettingDevArmor 1/16).
	var seen_weapons := {}
	for _i in range(48):
		player.ClearMainInventory()
		player.GiveItem("FishronBossBag", 1)
		assert_bool(player.SelectItemById("FishronBossBag")).is_true()
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(player.CountInventoryItem("FishronBossBag")).is_equal(0)
		assert_int(player.CountInventoryItem("ShrimpyTruffle")).override_failure_message(
			"FishronBossBag must always grant ShrimpyTruffle").is_equal(1)
		var pool := _count_inventory_pool_weapons(player)
		assert_int(int(pool.total)).override_failure_message(
			"FishronBossBag must grant exactly one pool weapon").is_equal(1)
		if int(pool.total) == 1:
			seen_weapons[pool.list[0]] = true
		assert_bool(int(player.CountInventoryItem("DukeFishronMask")) <= 1).is_true()
		assert_bool(int(player.CountInventoryItem("FishronWings")) <= 1).is_true()
	assert_int(seen_weapons.size()).override_failure_message(
		"FishronBossBag should draw several distinct pool weapons").is_greater_equal(5)
	world.SetWorldDifficulty("Classic")
	await Helper.dispose_world(self, world)


func test_fishron_drop_weapons_behaviors() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ManaMax = 100
	player.Mana = 100

	# Tsunami: consumes one arrow and fires 5 arrows at once.
	player.ClearMainInventory()
	player.GiveItem("Tsunami", 1)
	player.GiveItem("WoodenArrow", 2)
	assert_bool(player.SelectItemById("Tsunami")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var arrows := get_tree().get_nodes_in_group("arrow_projectile")
	assert_int(arrows.size()).override_failure_message(
		"Tsunami should fire 5 arrows at once").is_equal(5)
	for arrow in arrows:
		var dmg: int = int(arrow.Damage)
		assert_bool(dmg == 58 or dmg == 116).override_failure_message(
			"Tsunami arrow damage should be 53 + 5 (or crit 116), got %d" % dmg).is_true()
	assert_int(player.CountInventoryItem("WoodenArrow")).override_failure_message(
		"Tsunami should consume only one arrow for the 5-arrow volley").is_equal(1)
	await _clear_boss_stuff()

	# BubbleGun: 5 mana, rapid magic Projectile_410 bubble.
	player.Mana = 100
	player.ClearMainInventory()
	player.GiveItem("BubbleGun", 1)
	assert_bool(player.SelectItemById("BubbleGun")).is_true()
	assert_int(player.GetMagicManaCost("BubbleGun")).is_equal(5)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.Mana).override_failure_message("BubbleGun should cost 5 mana").is_equal(95)
	var magic := get_tree().get_nodes_in_group("magic_projectile")
	assert_int(magic.size()).is_equal(1)
	if magic.size() == 1:
		var bubble = magic[0]
		assert_str(bubble.SpriteName).is_equal("Projectile_410")
		assert_int(bubble.SpriteFrames).is_equal(1)
		var dmg_b: int = int(bubble.Damage)
		assert_bool(dmg_b == 70 or dmg_b == 140).override_failure_message(
			"BubbleGun damage should be 70 (or crit 140), got %d" % dmg_b).is_true()
	await _clear_boss_stuff()

	# RazorbladeTyphoon: 20 mana, 3-frame piercing Projectile_409.
	player.Mana = 100
	player.ClearMainInventory()
	player.GiveItem("RazorbladeTyphoon", 1)
	assert_bool(player.SelectItemById("RazorbladeTyphoon")).is_true()
	assert_int(player.GetMagicManaCost("RazorbladeTyphoon")).is_equal(20)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.Mana).override_failure_message("RazorbladeTyphoon should cost 20 mana").is_equal(80)
	magic = get_tree().get_nodes_in_group("magic_projectile")
	assert_int(magic.size()).is_equal(1)
	if magic.size() == 1:
		var typhoon = magic[0]
		assert_str(typhoon.SpriteName).is_equal("Projectile_409")
		assert_int(typhoon.SpriteFrames).is_equal(3)
		assert_int(typhoon.PierceRemaining).is_greater(1000000)
		var dmg_r: int = int(typhoon.Damage)
		assert_bool(dmg_r == 85 or dmg_r == 170).override_failure_message(
			"RazorbladeTyphoon damage should be 85 (or crit 170), got %d" % dmg_r).is_true()
	await _clear_boss_stuff()

	# TempestStaff: summons a Sharknado minion with authentic Projectile_407 sprite.
	player.ClearMainInventory()
	player.GiveItem("TempestStaff", 1)
	assert_bool(player.SelectItemById("TempestStaff")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var sharknado = null
	for minion in get_tree().get_nodes_in_group("summon_minion"):
		if is_instance_valid(minion) and str(minion.MinionKind) == "Sharknado":
			sharknado = minion
	assert_object(sharknado).override_failure_message(
		"TempestStaff did not summon a Sharknado minion").is_not_null()
	if sharknado != null:
		assert_int(sharknado.BaseDamage).is_equal(50)
		var sprite = sharknado.get_node_or_null("SharknadoMinionSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(sprite.SpriteName).is_equal("Projectile_407")
			assert_int(sprite.TotalFrames).is_equal(6)
	await _clear_boss_stuff()

	# Kraken: thrown yoyo using authentic Projectile_554, 120 melee damage (10% crit).
	player.ClearMainInventory()
	player.GiveItem("Kraken", 1)
	assert_bool(player.SelectItemById("Kraken")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var yoyos := get_tree().get_nodes_in_group("yoyo_projectile")
	assert_int(yoyos.size()).is_equal(1)
	if yoyos.size() == 1:
		var kraken = yoyos[0]
		assert_str(kraken.SpriteName).is_equal("Projectile_554")
		var dmg_k: int = int(kraken.Damage)
		assert_bool(dmg_k == 120 or dmg_k == 240).override_failure_message(
			"Kraken damage should be 120 (or crit 240), got %d" % dmg_k).is_true()
	await _clear_boss_stuff()

	# Flairon: thrown flail projectile using authentic Projectile_1058, 66 melee damage.
	player.ClearMainInventory()
	player.GiveItem("FlaironFlail", 1)
	assert_bool(player.SelectItemById("FlaironFlail")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	yoyos = get_tree().get_nodes_in_group("yoyo_projectile")
	assert_int(yoyos.size()).is_equal(1)
	if yoyos.size() == 1:
		var flairon = yoyos[0]
		assert_str(flairon.SpriteName).is_equal("Projectile_1058")
		assert_int(flairon.Damage).is_equal(66)
	await _clear_boss_stuff()

	# Electric Eel whip: selectable summon weapon with vanilla 150 damage.
	player.ClearMainInventory()
	player.GiveItem("EelWhip", 1)
	assert_bool(player.SelectItemById("EelWhip")).is_true()
	assert_int(player.SelectedItemBaseDamage).is_equal(150)
	await Helper.dispose_world(self, world)
