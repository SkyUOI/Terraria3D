class_name TestEmpressOfLight
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-14 Empress of Light (NPC 636, vanilla 1.4.8.5):
# - Classic/Expert/Master stats (70000 HP / 50 def / 80 contact; Expert life x0.70,
#   Master x0.85, no damage tweak), authentic 2-frame NPC_636 sprite and head icon 37.
# - Prismatic Lacewing (EmpressButterfly 4961) consumable summons the boss; 180-tick
#   invulnerable intro naturally leads into the dash / first Prismatic Bolts attack.
# - AI_120 attacks: Prismatic Bolts (873), Death Aurora (874), Ethereal Lances (919),
#   Everlasting Rainbow (872), Sun Dance (923), Ethereal Lance wall (919), phase 2
#   transition state 10 at 50% HP (defense x1.2), Expert pattern counts.
# - Daytime genuine enrage: 9999 contact/projectile damage, phase 2 defense x1.2,
#   Terraprisma drop, nightfall despawn (state 13).
# - Vanilla drops: Classic one-of-4 weapon + no bag/Terraprisma; Expert bag 4782
#   (Soaring Insignia + one-of-4 weapon + rolls) and enraged Terraprisma.
# - Nightglow / Stellar Tune mana and sprite, Eventide 5-shot fan with Projectile_932,
#   Terraprisma summon minion (Projectile_946), Prismatic Dye, accessories.

const ITEM_ICON_IDS := {
	"EmpressButterfly": 4961, "FairyQueenBossBag": 4782,
	"FairyQueenTrophy": 4783, "FairyQueenMask": 4784,
	"FairyQueenMasterTrophy": 4949, "FairyQueenPetItem": 4811,
	"HallowBossDye": 4778, "RainbowWings": 4823,
	"EmpressFlightBooster": 4989, "PiercingStarlight": 4923,
	"FairyQueenMagicItem": 4952, "FairyQueenRangedItem": 4953,
	"RainbowWhip": 4914, "SparkleGuitar": 4715,
	"EmpressBlade": 5005, "RainbowCursor": 5075,
}

const WEAPON_DAMAGE := {
	"PiercingStarlight": 80, "FairyQueenMagicItem": 50,
	"FairyQueenRangedItem": 50, "RainbowWhip": 170,
	"SparkleGuitar": 85, "EmpressBlade": 90,
}

const EMPRESS_POOL := [
	"PiercingStarlight", "FairyQueenMagicItem", "FairyQueenRangedItem", "RainbowWhip",
]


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
	# Tests default to night (4:30 AM - 7:30 PM is daytime in Terraria); enrage tests switch to day.
	world.DayCycleNode.SetMinutes(30.0)
	return [world, player]


func _clear_boss_stuff() -> void:
	for group in ["boss", "boss_part", "boss_projectile", "summon_minion", "arrow_projectile", "magic_projectile", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _spawn_empress(world: Node, player: CharacterBody3D) -> Node:
	var boss = world.SpawnManager.SpawnBossAt("EmpressOfLight", player.global_position + Vector3(0.0, 5.0, -11.0))
	await get_tree().physics_frame
	return boss


func _kill_empress(boss: Node) -> void:
	if boss == null or not is_instance_valid(boss):
		return
	# Leave the invulnerable intro state before applying lethal damage.
	boss.ForceEmpressAttack("Dash")
	await get_tree().physics_frame
	boss.set_physics_process(false)
	boss.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame


func _count_dropped(item_id: String) -> int:
	var count := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and str(d.ItemId) == item_id:
			count += 1
	return count


func _count_dropped_pool() -> int:
	var count := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and EMPRESS_POOL.has(str(d.ItemId)):
			count += 1
	return count


func _find_empress_projectiles(kind: String) -> Array:
	var found := []
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p) and str(p.Kind) == kind:
			found.append(p)
	return found


func test_empress_stats_sprite_items_and_localization() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	assert_bool(ResourceLoader.exists("res://resources/images/NPC_636.png")).is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/NPC_Head_Boss_37.png")).is_true()
	for asset in ["Projectile_872", "Projectile_873", "Projectile_874", "Projectile_919",
			"Projectile_923", "Projectile_931", "Projectile_932", "Projectile_856", "Projectile_946"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % asset)).override_failure_message(
			"Missing Empress projectile asset " + asset).is_true()

	var classic = await _spawn_empress(world, player)
	assert_object(classic).override_failure_message("Empress of Light did not spawn").is_not_null()
	if classic == null:
		await Helper.dispose_world(self, world)
		return
	classic.set_physics_process(false)
	assert_str(classic.TypeId).is_equal("EmpressOfLight")
	assert_int(classic.Health.MaxHealth).is_equal(70000)
	assert_int(classic.Health.Defense).is_equal(50)
	assert_int(classic.ContactDamage).is_equal(80)
	assert_int(classic.CurrentPhaseIndex).is_equal(0)
	assert_bool(classic.EmpressEnraged).override_failure_message(
		"Night-spawned Empress should not be genuinely enraged").is_false()
	assert_object(classic.MainSprite).is_not_null()
	if classic.MainSprite != null:
		assert_str(classic.MainSprite.SpriteName).is_equal("NPC_636")
		assert_int(classic.MainSprite.TotalFrames).is_equal(2)

	# Expert: 70000 * 2 * 0.70 = 98000 HP, contact 80 * 2 = 160, defense 50.
	await _clear_boss_stuff()
	world.SetWorldDifficulty("Expert")
	var expert = await _spawn_empress(world, player)
	assert_object(expert).is_not_null()
	if expert != null:
		expert.set_physics_process(false)
		assert_int(expert.Health.MaxHealth).is_equal(98000)
		assert_int(expert.Health.Defense).is_equal(50)
		assert_int(expert.ContactDamage).is_equal(160)

	# Master: 70000 * 3 * 0.70 * 0.85 = 124950 HP, contact 80 * 3 = 240.
	await _clear_boss_stuff()
	world.SetWorldDifficulty("Master")
	var master = await _spawn_empress(world, player)
	assert_object(master).is_not_null()
	if master != null:
		master.set_physics_process(false)
		assert_int(master.Health.MaxHealth).is_equal(124950)
		assert_int(master.Health.Defense).is_equal(50)
		assert_int(master.ContactDamage).is_equal(240)

	await _clear_boss_stuff()
	world.SetWorldDifficulty("Classic")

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
			"Empress item not registered: " + item_id).is_equal(1)
		assert_bool(player.SelectItemById(item_id)).override_failure_message(
			"Could not select " + item_id).is_true()
		if WEAPON_DAMAGE.has(item_id):
			assert_int(player.SelectedItemBaseDamage).override_failure_message(
				"Vanilla damage mismatch for %s" % item_id).is_equal(int(WEAPON_DAMAGE[item_id]))

	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		var boss_name := TranslationServer.translate("NPCs.NPCName.HallowBoss")
		assert_bool(boss_name != "NPCs.NPCName.HallowBoss").override_failure_message(
			"Missing %s Empress of Light NPC name localization" % locale).is_true()
		if locale == "en-US":
			assert_bool(boss_name.contains("Empress")).is_true()
		else:
			assert_bool(boss_name.contains("光之女皇")).is_true()
	TranslationServer.set_locale(previous_locale)

	for accessory in ["RainbowWings", "EmpressFlightBooster", "RainbowCursor"]:
		player.ClearMainInventory()
		player.GiveItem(accessory, 1)
		assert_bool(player.EquipAccessory(accessory)).override_failure_message(
			"Could not equip " + accessory).is_true()

	# Prismatic Dye applies a cosmetic dye tint and consumes one item.
	player.ClearMainInventory()
	player.GiveItem("HallowBossDye", 3)
	assert_bool(player.SelectItemById("HallowBossDye")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_str(player.AppliedDyeId).is_equal("HallowBossDye")
	assert_int(player.CountInventoryItem("HallowBossDye")).is_equal(2)

	await Helper.dispose_world(self, world)


func test_prismatic_lacewing_summons_empress_and_natural_intro_cycle() -> void:
	Engine.time_scale = 2.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	player.GiveItem("EmpressButterfly", 1)
	assert_bool(player.SelectItemById("EmpressButterfly")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("EmpressButterfly")).override_failure_message(
		"Prismatic Lacewing should be consumed on use").is_equal(0)
	var boss = null
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "EmpressOfLight":
			boss = node
	assert_object(boss).override_failure_message(
		"Prismatic Lacewing did not summon the Empress of Light").is_not_null()
	if boss == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return
	await get_tree().physics_frame
	assert_int(boss.Health.MaxHealth).is_equal(70000)
	assert_int(boss.EmpressState).is_equal(0)
	assert_bool(boss.DamageImmune).override_failure_message(
		"Empress intro state should be invulnerable (vanilla dontTakeDamage)").is_true()
	var hp_before: int = int(boss.Health.CurrentHealth)
	boss.TakeDamage(5000, Vector3.ZERO, 0.0, 0)
	assert_int(boss.Health.CurrentHealth).override_failure_message(
		"Empress should ignore damage during her intro").is_equal(hp_before)

	var deadline: int = Engine.get_physics_frames() + 260
	while Engine.get_physics_frames() < deadline and int(boss.EmpressState) == 0:
		await get_tree().physics_frame
	assert_int(boss.EmpressState).override_failure_message(
		"Empress did not leave her 180-tick intro state").is_equal(1)
	assert_str(boss.LastEmpressAttack).is_equal("Dash")
	deadline = Engine.get_physics_frames() + 80
	while Engine.get_physics_frames() < deadline and int(boss.EmpressState) != 2:
		await get_tree().physics_frame
	assert_int(boss.EmpressState).override_failure_message(
		"Empress did not naturally select Prismatic Bolts after her intro dash").is_equal(2)
	assert_str(boss.LastEmpressAttack).is_equal("PrismaticBolts")
	deadline = Engine.get_physics_frames() + 40
	while Engine.get_physics_frames() < deadline and int(boss.EmpressBoltsSpawned) == 0:
		await get_tree().physics_frame
	assert_int(boss.EmpressBoltsSpawned).override_failure_message(
		"Prismatic Bolts state did not fire any Projectile_873 bolts").is_greater_equal(1)
	var bolts: Array = _find_empress_projectiles("Bolt")
	assert_bool(bolts.size() >= 1).override_failure_message(
		"No Bolt projectiles found during Prismatic Bolts").is_true()
	if bolts.size() >= 1:
		assert_str(bolts[0].SpriteName).is_equal("Projectile_873")
		assert_int(bolts[0].SpriteFrames).is_equal(1)
		assert_int(bolts[0].Damage).is_equal(45)
	Engine.time_scale = 1.0
	await Helper.dispose_world(self, world)


func test_empress_attacks_and_phase_transition() -> void:
	Engine.time_scale = 1.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var boss = await _spawn_empress(world, player)
	assert_object(boss).is_not_null()
	if boss == null:
		Engine.time_scale = 1.0
		await Helper.dispose_world(self, world)
		return

	# 2: Prismatic Bolts (Projectile 873).
	boss.ForceEmpressAttack("PrismaticBolts")
	var deadline: int = Engine.get_physics_frames() + 40
	while Engine.get_physics_frames() < deadline and int(boss.EmpressBoltsSpawned) < 4:
		await get_tree().physics_frame
	assert_int(boss.EmpressBoltsSpawned).override_failure_message(
		"Prismatic Bolts did not spawn Projectile_873 bolts").is_greater_equal(4)
	var bolts: Array = _find_empress_projectiles("Bolt")
	assert_bool(bolts.size() >= 1).is_true()
	if bolts.size() >= 1:
		assert_str(bolts[0].SpriteName).is_equal("Projectile_873")
		assert_int(bolts[0].Damage).is_equal(45)
		assert_bool(float(bolts[0].HomingDelay) > 0.0).is_true()
	await _clear_boss_stuff()

	# 3: Death Aurora (Projectile 874).
	boss = await _spawn_empress(world, player)
	boss.ForceEmpressAttack("DeathAurora")
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(boss.EmpressAurorasSpawned).override_failure_message(
		"Death Aurora did not spawn Projectile_874").is_greater_equal(1)
	var auroras: Array = _find_empress_projectiles("Aurora")
	assert_bool(auroras.size() >= 1).is_true()
	var damaging_aurora = null
	for aurora in auroras:
		if is_instance_valid(aurora) and int(aurora.Damage) == 40:
			damaging_aurora = aurora
	assert_object(damaging_aurora).override_failure_message(
		"Death Aurora state did not spawn a 40-damage Projectile_874").is_not_null()
	if damaging_aurora != null:
		assert_str(damaging_aurora.SpriteName).is_equal("Projectile_874")
	await _clear_boss_stuff()

	# 5: Everlasting Rainbow (Projectile 872 ring of 13).
	boss = await _spawn_empress(world, player)
	boss.ForceEmpressAttack("EverlastingRainbow")
	await get_tree().physics_frame
	assert_int(boss.EmpressRainbowsSpawned).override_failure_message(
		"Everlasting Rainbow should spawn 13 Projectile_872 waves").is_equal(13)
	var rainbows: Array = _find_empress_projectiles("Rainbow")
	assert_int(rainbows.size()).is_equal(13)
	if rainbows.size() >= 1:
		assert_str(rainbows[0].SpriteName).is_equal("Projectile_872")
		assert_int(rainbows[0].Damage).is_equal(45)
	await _clear_boss_stuff()

	# 4: Ethereal Lances (Projectile 919 aimed around the player).
	boss = await _spawn_empress(world, player)
	var lances_before: int = int(boss.EmpressLancesSpawned)
	boss.ForceEmpressAttack("EtherealLances")
	deadline = Engine.get_physics_frames() + 40
	while Engine.get_physics_frames() < deadline and int(boss.EmpressLancesSpawned) <= lances_before + 1:
		await get_tree().physics_frame
	assert_int(boss.EmpressLancesSpawned).override_failure_message(
		"Ethereal Lances did not spawn Projectile_919 lances").is_greater_equal(lances_before + 2)
	var lances: Array = _find_empress_projectiles("Lance")
	assert_bool(lances.size() >= 2).is_true()
	if lances.size() >= 1:
		assert_str(lances[0].SpriteName).is_equal("Projectile_919")
		assert_int(lances[0].Damage).is_equal(50)
	await _clear_boss_stuff()

	# 7: Ethereal Lance wall pattern (14 lances in the classic first volley).
	boss = await _spawn_empress(world, player)
	boss.ForceEmpressAttack("EtherealLanceWall")
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(boss.EmpressLancesSpawned).override_failure_message(
		"Ethereal Lance wall did not spawn its first classic pattern (14 lances)").is_greater_equal(14)
	lances = _find_empress_projectiles("Lance")
	assert_bool(lances.size() >= 14).is_true()
	if lances.size() >= 1:
		assert_str(lances[0].SpriteName).is_equal("Projectile_919")
		assert_int(lances[0].Damage).is_equal(70)
		var saw_waiting := false
		for lance in lances:
			if is_instance_valid(lance) and not bool(lance.IsFiring):
				saw_waiting = true
		assert_bool(saw_waiting).override_failure_message(
			"Ethereal Lance wall lances should telegraph before firing").is_true()
	deadline = Engine.get_physics_frames() + 70
	while Engine.get_physics_frames() < deadline and not bool(lances[0].IsFiring):
		await get_tree().physics_frame
	assert_bool(lances[0].IsFiring).override_failure_message(
		"Ethereal Lance should fire after its 60-tick windup").is_true()
	assert_bool(float(lances[0].Velocity.length()) > 1.0).is_true()
	await _clear_boss_stuff()

	# 6: Sun Dance (Projectile 923, 6 rays classic, attached to the boss).
	boss = await _spawn_empress(world, player)
	boss.ForceEmpressAttack("SunDance")
	await get_tree().physics_frame
	assert_int(boss.EmpressRaysSpawned).override_failure_message(
		"Classic Sun Dance should spawn 6 Sun Ray projectiles").is_equal(6)
	var rays: Array = _find_empress_projectiles("SunRay")
	assert_int(rays.size()).is_equal(6)
	if rays.size() >= 1:
		assert_str(rays[0].SpriteName).is_equal("Projectile_923")
		assert_int(rays[0].SpriteFrames).is_equal(2)
		assert_int(rays[0].Damage).is_equal(50)
		assert_object(rays[0].OwnerBoss).is_same(boss)
	await _clear_boss_stuff()

	# 8/9: Sword dash is invulnerable during ticks 6..40 and deals 1.5x contact after.
	boss = await _spawn_empress(world, player)
	boss.ForceEmpressAttack("SwordDash")
	for _i in range(12):
		await get_tree().physics_frame
	assert_bool(boss.DamageImmune).override_failure_message(
		"Sword dash should be invulnerable during the pass (ticks 6..40)").is_true()
	for _i in range(40):
		await get_tree().physics_frame
	assert_bool(boss.DamageImmune).override_failure_message(
		"Sword dash invulnerability should end after tick 40").is_false()
	assert_int(boss.ContactDamage).override_failure_message(
		"Sword dash should deal 1.5x contact damage (80 * 1.5 = 120) after the pass").is_equal(120)
	await _clear_boss_stuff()

	# State 10 phase transition at <= 50% HP: telesteps at tick 90, defense x1.2,
	# then returns to the dash and enters the phase-2 attack cycle.
	boss = await _spawn_empress(world, player)
	boss.ForceEmpressAttack("Dash")
	await get_tree().physics_frame
	boss.Health.CurrentHealth = int(boss.Health.MaxHealth * 0.45)
	deadline = Engine.get_physics_frames() + 90
	while Engine.get_physics_frames() < deadline and int(boss.EmpressState) != 10:
		await get_tree().physics_frame
	assert_int(boss.EmpressState).override_failure_message(
		"Empress should enter PhaseTransition state 10 after a dash at <=50% HP").is_equal(10)
	assert_str(boss.LastEmpressAttack).is_equal("PhaseTransition")
	deadline = Engine.get_physics_frames() + 180
	while Engine.get_physics_frames() < deadline and not bool(boss.EmpressPhase2):
		await get_tree().physics_frame
	assert_bool(boss.EmpressPhase2).override_failure_message(
		"Empress did not enter phase 2 at state 10 tick 90").is_true()
	assert_int(boss.CurrentPhaseIndex).is_equal(1)
	assert_int(boss.Health.Defense).override_failure_message(
		"Phase 2 Empress defense should be 50 * 1.2 = 60").is_equal(60)
	await _clear_boss_stuff()

	# Expert pattern counts: Sun Dance 8 rays, lance wall 19 lances.
	world.SetWorldDifficulty("Expert")
	boss = await _spawn_empress(world, player)
	boss.ForceEmpressPhase2(false)
	boss.ForceEmpressAttack("SunDance")
	await get_tree().physics_frame
	assert_int(boss.EmpressRaysSpawned).override_failure_message(
		"Expert Sun Dance should spawn 8 rays").is_equal(8)
	await _clear_boss_stuff()
	boss = await _spawn_empress(world, player)
	boss.ForceEmpressPhase2(false)
	boss.ForceEmpressAttack("EtherealLanceWall")
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(boss.EmpressLancesSpawned).override_failure_message(
		"Expert lance wall should spawn 19 lances in the first volley").is_greater_equal(19)
	world.SetWorldDifficulty("Classic")
	Engine.time_scale = 1.0
	await Helper.dispose_world(self, world)


func test_empress_daytime_enrage_and_terraprisma_drop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	world.DayCycleNode.SetMinutes(600.0) # daytime

	var enraged = await _spawn_empress(world, player)
	assert_object(enraged).is_not_null()
	if enraged == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(enraged.EmpressEnraged).override_failure_message(
		"Empress spawned at full health in daytime should be genuinely enraged").is_true()
	assert_int(enraged.ContactDamage).override_failure_message(
		"Enraged Empress contact damage should be 9999").is_equal(9999)
	enraged.ForceEmpressPhase2(true)
	assert_int(enraged.Health.Defense).is_equal(60)
	assert_int(enraged.ContactDamage).is_equal(9999)
	enraged.ForceEmpressAttack("SunDance")
	await get_tree().physics_frame
	var rays: Array = _find_empress_projectiles("SunRay")
	assert_int(rays.size()).override_failure_message(
		"Enraged Empress uses the Expert Sun Dance pattern (8 rays)").is_equal(8)
	if rays.size() >= 1:
		assert_int(rays[0].Damage).override_failure_message(
			"Enraged Sun Ray damage should be 9999").is_equal(9999)
	await _clear_boss_stuff()

	# Killing a genuinely enraged Empress always drops Terraprisma.
	enraged = await _spawn_empress(world, player)
	await _kill_empress(enraged)
	assert_int(_count_dropped("EmpressBlade")).override_failure_message(
		"Enraged Empress should drop Terraprisma").is_equal(1)
	await _clear_boss_stuff()

	# Killing at night does not drop Terraprisma.
	world.DayCycleNode.SetMinutes(30.0)
	var calm = await _spawn_empress(world, player)
	assert_bool(calm.EmpressEnraged).is_false()
	await _kill_empress(calm)
	assert_int(_count_dropped("EmpressBlade")).override_failure_message(
		"Nighttime Empress should not drop Terraprisma").is_equal(0)
	await _clear_boss_stuff()

	# A genuinely enraged Empress despawns (state 13) when night falls.
	world.DayCycleNode.SetMinutes(600.0)
	var despawn_boss = await _spawn_empress(world, player)
	assert_bool(despawn_boss.EmpressEnraged).is_true()
	despawn_boss.ForceEmpressAttack("Dash")
	await get_tree().physics_frame
	world.DayCycleNode.SetMinutes(30.0)
	var deadline: int = Engine.get_physics_frames() + 50
	while Engine.get_physics_frames() < deadline and is_instance_valid(despawn_boss):
		await get_tree().physics_frame
	await get_tree().process_frame
	assert_bool(not is_instance_valid(despawn_boss) or despawn_boss.is_queued_for_deletion()).override_failure_message(
		"Enraged Empress did not despawn when night fell").is_true()

	world.DayCycleNode.SetMinutes(30.0)
	await Helper.dispose_world(self, world)


func test_empress_normal_drops_and_treasure_bag() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Classic night kill: one pool weapon, no bag, no Terraprisma.
	var classic = await _spawn_empress(world, player)
	await _kill_empress(classic)
	assert_int(_count_dropped_pool()).override_failure_message(
		"Classic Empress should drop exactly one weapon from the 4-item pool").is_equal(1)
	assert_int(_count_dropped("FairyQueenBossBag")).override_failure_message(
		"Classic Empress must not drop a Treasure Bag").is_equal(0)
	assert_int(_count_dropped("EmpressBlade")).is_equal(0)
	await _clear_boss_stuff()

	# Expert night kill: Treasure Bag replaces direct pool/mask/wings.
	world.SetWorldDifficulty("Expert")
	var expert = await _spawn_empress(world, player)
	await _kill_empress(expert)
	assert_int(_count_dropped("FairyQueenBossBag")).override_failure_message(
		"Expert Empress did not drop FairyQueenBossBag").is_equal(1)
	assert_int(_count_dropped_pool()).override_failure_message(
		"Expert Empress should move pool weapons into the Treasure Bag").is_equal(0)
	assert_int(_count_dropped("FairyQueenMask")).is_equal(0)
	assert_int(_count_dropped("RainbowWings")).is_equal(0)
	await _clear_boss_stuff()

	# Expert day-enraged kill drops Terraprisma in addition to the bag.
	world.DayCycleNode.SetMinutes(600.0)
	var expert_enraged = await _spawn_empress(world, player)
	await _kill_empress(expert_enraged)
	assert_int(_count_dropped("FairyQueenBossBag")).is_equal(1)
	assert_int(_count_dropped("EmpressBlade")).override_failure_message(
		"Enraged Expert Empress should still drop Terraprisma alongside the bag").is_equal(1)
	await _clear_boss_stuff()
	world.DayCycleNode.SetMinutes(30.0)

	# FairyQueenBossBag 4782: Soaring Insignia always, one random weapon from 4-item pool,
	# 1/7 mask, 1/10 wings, 1/20 Stellar Tune, 1/4 Prismatic Dye x3, 1/20 Rainbow Cursor.
	var seen_weapons := {}
	for _i in range(64):
		player.ClearMainInventory()
		player.GiveItem("FairyQueenBossBag", 1)
		assert_bool(player.SelectItemById("FairyQueenBossBag")).is_true()
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(player.CountInventoryItem("FairyQueenBossBag")).is_equal(0)
		assert_int(player.CountInventoryItem("EmpressFlightBooster")).override_failure_message(
			"FairyQueenBossBag must always grant Soaring Insignia").is_equal(1)
		var found := []
		for weapon_id in EMPRESS_POOL:
			if int(player.CountInventoryItem(weapon_id)) > 0:
				found.append(weapon_id)
		assert_int(found.size()).override_failure_message(
			"FairyQueenBossBag must grant exactly one pool weapon, found %s" % str(found)).is_equal(1)
		if found.size() == 1:
			seen_weapons[found[0]] = true
		assert_bool(int(player.CountInventoryItem("FairyQueenMask")) <= 1).is_true()
		assert_bool(int(player.CountInventoryItem("RainbowWings")) <= 1).is_true()
		assert_bool(int(player.CountInventoryItem("SparkleGuitar")) <= 1).is_true()
		assert_bool(int(player.CountInventoryItem("RainbowCursor")) <= 1).is_true()
		var dye_count: int = int(player.CountInventoryItem("HallowBossDye"))
		assert_bool(dye_count == 0 or dye_count == 3).override_failure_message(
			"Prismatic Dye roll should be 0 or 3, got %d" % dye_count).is_true()
	assert_int(seen_weapons.size()).override_failure_message(
		"FairyQueenBossBag should draw several distinct pool weapons").is_greater_equal(3)
	world.SetWorldDifficulty("Classic")
	await Helper.dispose_world(self, world)


func test_empress_drop_weapons_behaviors() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ManaMax = 100
	player.Mana = 100

	# Nightglow (FairyQueenMagicItem 4952): 23 mana, piercing Projectile_931.
	player.ClearMainInventory()
	player.GiveItem("FairyQueenMagicItem", 1)
	assert_bool(player.SelectItemById("FairyQueenMagicItem")).is_true()
	assert_int(player.GetMagicManaCost("FairyQueenMagicItem")).is_equal(23)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.Mana).override_failure_message("Nightglow should cost 23 mana").is_equal(77)
	var magic := get_tree().get_nodes_in_group("magic_projectile")
	assert_int(magic.size()).is_equal(1)
	if magic.size() == 1:
		assert_str(magic[0].SpriteName).is_equal("Projectile_931")
		assert_int(magic[0].SpriteFrames).is_equal(1)
		assert_int(magic[0].PierceRemaining).is_equal(3)
		var dmg_n: int = int(magic[0].Damage)
		assert_bool(dmg_n == 50 or dmg_n == 100).override_failure_message(
			"Nightglow damage should be 50 (or crit 100), got %d" % dmg_n).is_true()
	await _clear_boss_stuff()

	# Stellar Tune (SparkleGuitar 4715): 12 mana, Projectile_856.
	player.Mana = 100
	player.ClearMainInventory()
	player.GiveItem("SparkleGuitar", 1)
	assert_bool(player.SelectItemById("SparkleGuitar")).is_true()
	assert_int(player.GetMagicManaCost("SparkleGuitar")).is_equal(12)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.Mana).override_failure_message("Stellar Tune should cost 12 mana").is_equal(88)
	magic = get_tree().get_nodes_in_group("magic_projectile")
	assert_int(magic.size()).is_equal(1)
	if magic.size() == 1:
		assert_str(magic[0].SpriteName).is_equal("Projectile_856")
		assert_int(magic[0].PierceRemaining).is_equal(2)
		var dmg_g: int = int(magic[0].Damage)
		assert_bool(dmg_g == 85 or dmg_g == 170).override_failure_message(
			"Stellar Tune damage should be 85 (or crit 170), got %d" % dmg_g).is_true()
	await _clear_boss_stuff()

	# Eventide (FairyQueenRangedItem 4953): one arrow consumed for a 5-arrow fan; the
	# middle shot is double-damage piercing Projectile_932.
	player.ClearMainInventory()
	player.GiveItem("FairyQueenRangedItem", 1)
	player.GiveItem("WoodenArrow", 2)
	assert_bool(player.SelectItemById("FairyQueenRangedItem")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var arrows := get_tree().get_nodes_in_group("arrow_projectile")
	var special_shots := get_tree().get_nodes_in_group("magic_projectile")
	assert_int(arrows.size()).override_failure_message(
		"Eventide should fire 4 regular arrows plus 1 Projectile_932").is_equal(4)
	assert_int(special_shots.size()).is_equal(1)
	if special_shots.size() == 1:
		assert_str(special_shots[0].SpriteName).is_equal("Projectile_932")
		assert_int(special_shots[0].PierceRemaining).is_equal(5)
		assert_int(special_shots[0].Kind).is_equal(1) # DamageType.Ranged
		var dmg_s: int = int(special_shots[0].Damage)
		assert_bool(dmg_s == 110 or dmg_s == 220).override_failure_message(
			"Eventide middle shot should deal 110 (or crit 220), got %d" % dmg_s).is_true()
	assert_int(player.CountInventoryItem("WoodenArrow")).override_failure_message(
		"Eventide should consume only one arrow for the fan").is_equal(1)
	await _clear_boss_stuff()

	# Terraprisma (EmpressBlade 5005): summons an Enchanted Sword minion (Projectile_946).
	player.ClearMainInventory()
	player.GiveItem("EmpressBlade", 1)
	assert_bool(player.SelectItemById("EmpressBlade")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var terra = null
	for minion in get_tree().get_nodes_in_group("summon_minion"):
		if is_instance_valid(minion) and str(minion.MinionKind) == "Terraprisma":
			terra = minion
	assert_object(terra).override_failure_message(
		"Terraprisma did not summon a Terraprisma minion").is_not_null()
	if terra != null:
		assert_int(terra.BaseDamage).is_equal(90)
		var sprite = terra.get_node_or_null("TerraprismaMinionSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(sprite.SpriteName).is_equal("Projectile_946")
			assert_int(sprite.TotalFrames).is_equal(1)
	await _clear_boss_stuff()

	# Starlight and Kaleidoscope expose authentic base damage / category behavior.
	player.ClearMainInventory()
	player.GiveItem("PiercingStarlight", 1)
	player.GiveItem("RainbowWhip", 1)
	assert_bool(player.SelectItemById("PiercingStarlight")).is_true()
	assert_int(player.SelectedItemBaseDamage).is_equal(80)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_bool(player.SelectItemById("RainbowWhip")).is_true()
	assert_int(player.SelectedItemBaseDamage).is_equal(170)
	await Helper.dispose_world(self, world)
