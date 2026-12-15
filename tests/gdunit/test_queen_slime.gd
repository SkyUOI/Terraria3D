class_name TestQueenSlime
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-15 Queen Slime (NPC 657, vanilla 1.4.8.5 AI_121):
# - Classic 18000 HP / 26 def / 60 contact, Expert x0.80 life (28800 HP / 120 contact),
#   Master x0.80*x0.85 life (36720 HP / 180 contact), authentic 2-column x 16-row
#   NPC_657 sheet (24 frames, column-major) and NPC_Head_Boss_38 icon.
# - Gelatin Crystal (QueenSlimeCrystal 4988) only summons in a Hallow zone and is consumed.
# - AI_121: grounded idle picks Bounce/Slam/Gel Ring; Gel Ring spawns 6 Projectile_926
#   (10 in phase 2), Slam lands with Projectile_922 shockwave (40 damage), Teleport
#   vanishes/reappears, 50% HP transition activates wings + flying, health thresholds
#   spawn 1-2 Crystal/Bouncy/Heavenly Slime minions.
# - Minions NPC 658/659/660 stats, sprites, Projectile_920/921 shots, Heavenly flight.
# - Drops/treasure bag 4957 (Volatile Gelatin, 25-75 GelBalloon, 2 distinct Crystal
#   Assassin pieces, 1/7 mask, 1/2 mount, 1/3 Blade Staff, 1/2 Hook, 2/3 Master relic/pet).
# - Item behavior: Crystal Assassin stats/appearance, Blade Staff dagger minion (ignores
#   25 defense), Volatile Gelatin periodic Projectile_937, GelBalloon, Hook teleport, mount.

const ITEM_ICON_IDS := {
	"QueenSlimeCrystal": 4988, "QueenSlimeBossBag": 4957,
	"QueenSlimeTrophy": 4958, "QueenSlimeMask": 4959,
	"QueenSlimeMasterTrophy": 4950, "QueenSlimePetItem": 4960,
	"GelBalloon": 4986, "CrystalNinjaHelmet": 4982,
	"CrystalNinjaChestplate": 4983, "CrystalNinjaLeggings": 4984,
	"Smolstar": 4758, "QueenSlimeMountSaddle": 4981,
	"QueenSlimeHook": 4980, "VolatileGelatin": 4987,
}

const CRYSTAL_PIECES := [
	"CrystalNinjaHelmet", "CrystalNinjaChestplate", "CrystalNinjaLeggings",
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
	world.DayCycleNode.SetMinutes(600.0)
	return [world, player]


func _clear_boss_stuff() -> void:
	for group in ["boss", "boss_minion", "boss_projectile", "summon_minion", "magic_projectile", "dropped_item", "arrow_projectile"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _spawn_queen(world: Node, player: CharacterBody3D) -> Node:
	var boss = world.SpawnManager.SpawnBossAt("QueenSlime", player.global_position + Vector3(0.0, 4.0, -10.0))
	await get_tree().physics_frame
	return boss


func _kill_boss(boss: Node) -> void:
	if boss == null or not is_instance_valid(boss):
		return
	boss.set_physics_process(false)
	boss.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame


func _count_dropped(item_id: String) -> int:
	var count := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and str(d.ItemId) == item_id:
			count += 1
	return count


func _dropped_total(item_id: String) -> int:
	var total := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and str(d.ItemId) == item_id:
			total += int(d.Amount)
	return total


func _count_dropped_piece() -> int:
	var count := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and CRYSTAL_PIECES.has(str(d.ItemId)):
			count += 1
	return count


func test_queen_slime_stats_sprite_items_and_localization() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	for asset in ["NPC_657", "NPC_658", "NPC_659", "NPC_660", "NPC_Head_Boss_38",
			"Extra_185", "Extra_186", "Projectile_920", "Projectile_921", "Projectile_926",
			"Projectile_936", "Projectile_937", "Projectile_864",
			"Armor_Head_261", "Armor/Armor_230", "Armor_Legs_213"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % asset)).override_failure_message(
			"Missing Queen Slime asset " + asset).is_true()

	var classic = await _spawn_queen(world, player)
	assert_object(classic).override_failure_message("Queen Slime did not spawn").is_not_null()
	if classic == null:
		await Helper.dispose_world(self, world)
		return
	classic.set_physics_process(false)
	assert_str(classic.TypeId).is_equal("QueenSlime")
	assert_int(classic.Health.MaxHealth).is_equal(18000)
	assert_int(classic.Health.Defense).is_equal(26)
	assert_int(classic.ContactDamage).is_equal(60)
	assert_int(classic.CurrentPhaseIndex).is_equal(0)
	assert_object(classic.MainSprite).is_not_null()
	if classic.MainSprite != null:
		assert_str(classic.MainSprite.SpriteName).is_equal("NPC_657")
		assert_int(classic.MainSprite.TotalFrames).is_equal(24)
		assert_int(classic.MainSprite.SheetColumns).is_equal(2)
		assert_int(classic.MainSprite.SheetRows).is_equal(16)
		assert_bool(classic.MainSprite.ColumnMajorFrames).is_true()

	await _clear_boss_stuff()
	world.SetWorldDifficulty("Expert")
	var expert = await _spawn_queen(world, player)
	assert_object(expert).is_not_null()
	if expert != null:
		expert.set_physics_process(false)
		assert_int(expert.Health.MaxHealth).is_equal(28800)
		assert_int(expert.Health.Defense).is_equal(26)
		assert_int(expert.ContactDamage).is_equal(120)

	await _clear_boss_stuff()
	world.SetWorldDifficulty("Master")
	var master = await _spawn_queen(world, player)
	assert_object(master).is_not_null()
	if master != null:
		master.set_physics_process(false)
		assert_int(master.Health.MaxHealth).is_equal(36720)
		assert_int(master.Health.Defense).is_equal(26)
		assert_int(master.ContactDamage).is_equal(180)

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
			"Queen Slime item not registered: " + item_id).is_equal(1)
		assert_bool(player.SelectItemById(item_id)).override_failure_message(
			"Could not select " + item_id).is_true()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		var boss_name := TranslationServer.translate("NPCs.NPCName.QueenSlimeBoss")
		assert_bool(boss_name != "NPCs.NPCName.QueenSlimeBoss").override_failure_message(
			"Missing %s Queen Slime NPC name localization" % locale).is_true()
		if locale == "en-US":
			assert_bool(boss_name.contains("Queen Slime")).is_true()
		else:
			assert_bool(boss_name.contains("史莱姆皇后")).is_true()
		for minion_key in ["QueenSlimeMinionBlue", "QueenSlimeMinionPink", "QueenSlimeMinionPurple"]:
			var key: String = "NPCs.NPCName." + str(minion_key)
			assert_bool(TranslationServer.translate(key) != key).is_true()
	TranslationServer.set_locale(previous_locale)

	player.ClearMainInventory()
	player.GiveItem("Smolstar", 1)
	assert_bool(player.SelectItemById("Smolstar")).is_true()
	assert_int(player.SelectedItemBaseDamage).is_equal(6)

	# Crystal Assassin armor: 12 / 14 / 10 defense + piece stats, composite sprites mapped.
	var base_def: int = int(player.EffectiveDefense)
	for piece in CRYSTAL_PIECES:
		player.GiveItem(piece, 1)
		assert_bool(player.EquipSelectedArmor(piece)).override_failure_message(
			"Could not equip " + piece).is_true()
	assert_str(player.GetEquippedArmorId(0)).is_equal("CrystalNinjaHelmet")
	assert_str(player.GetEquippedArmorId(1)).is_equal("CrystalNinjaChestplate")
	assert_str(player.GetEquippedArmorId(2)).is_equal("CrystalNinjaLeggings")
	assert_int(player.EffectiveDefense).override_failure_message(
		"Crystal Assassin set should add 12+14+10 = 36 defense").is_equal(base_def + 36)
	assert_bool(absf(float(player.DamageBonus) - 0.05) < 0.001).is_true()
	assert_bool(absf(float(player.AmmoSaveChance) - 0.10) < 0.001).is_true()

	await Helper.dispose_world(self, world)


func test_gelatin_crystal_requires_hallow_zone() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	player.GiveItem("QueenSlimeCrystal", 2)
	assert_bool(player.SelectItemById("QueenSlimeCrystal")).is_true()
	assert_bool(player.IsInHallowZone()).override_failure_message(
		"Fresh forest test world should not be Hallow").is_false()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("QueenSlimeCrystal")).override_failure_message(
		"Gelatin Crystal must not be consumed outside the Hallow").is_equal(2)
	assert_int(get_tree().get_nodes_in_group("boss").size()).is_equal(0)

	# Place a 8x8x2 Pearlstone/HallowedGrass slab within the biome scan radius.
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var hallow_model: int = int(world.GetBlockModel("HallowedGrass"))
	var center: Vector3i = Vector3i(terrain.to_local(player.global_position).floor())
	for dx in range(-4, 4):
		for dz in range(-4, 4):
			for dy in range(-2, 0):
				tool.set_voxel(center + Vector3i(dx, dy, dz), hallow_model)
	await get_tree().physics_frame
	assert_bool(player.IsInHallowZone()).override_failure_message(
		"HallowedGrass slab should resolve to Hallow biome (needs 90+ blocks)").is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("QueenSlimeCrystal")).override_failure_message(
		"Gelatin Crystal should be consumed when summoning in the Hallow").is_equal(1)
	var boss = null
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "QueenSlime":
			boss = node
	assert_object(boss).override_failure_message(
		"Gelatin Crystal did not summon Queen Slime").is_not_null()
	await Helper.dispose_world(self, world)


func test_queen_slime_classic_attacks_phase2_and_minion_triggers() -> void:
	Engine.time_scale = 1.0
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Natural intro idle: falls to the ground, then picks Bounce/Slam/GelRing after its timer.
	var boss = await _spawn_queen(world, player)
	assert_object(boss).is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	var deadline: int = Engine.get_physics_frames() + 320
	while Engine.get_physics_frames() < deadline and int(boss.QueenSlimeState) == 0:
		await get_tree().physics_frame
	assert_bool(int(boss.QueenSlimeState) in [3, 4, 5]).override_failure_message(
		"Queen Slime did not naturally select an attack after idling on the ground, state=%d" % int(boss.QueenSlimeState)).is_true()
	assert_bool(str(boss.LastQueenSlimeAttack) != "").is_true()

	# Force GelRing: 6 Projectile_926 gel shots in Classic, 30 damage.
	boss.ForceQueenSlimeAttack("GelRing")
	for _i in range(70):
		await get_tree().physics_frame
	assert_int(boss.QueenSlimeGelVolleys).override_failure_message(
		"GelRing should fire one volley").is_equal(1)
	var gel_shots := 0
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p) and str(p.SpriteName) == "Projectile_926":
			gel_shots += 1
			assert_int(p.Damage).is_equal(30)
	assert_int(gel_shots).override_failure_message(
		"Classic GelRing should spawn 6 Projectile_926 shots, got %d" % gel_shots).is_equal(6)
	await _clear_boss_stuff()

	# Slam: rises then drops and creates the 40-damage 922 shockwave.
	boss = await _spawn_queen(world, player)
	boss.ForceQueenSlimeAttack("Slam")
	deadline = Engine.get_physics_frames() + 300
	while Engine.get_physics_frames() < deadline and int(boss.QueenSlimeShockwavesSpawned) == 0:
		await get_tree().physics_frame
	assert_int(boss.QueenSlimeShockwavesSpawned).override_failure_message(
		"Slam did not land and spawn a shockwave").is_greater_equal(1)
	var saw_shockwave := false
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p) and float(p.Radius) > 2.0 and int(p.Damage) == 40:
			saw_shockwave = true
	assert_bool(saw_shockwave).override_failure_message(
		"Slam shockwave should be a 40-damage radius-2.8 hazard").is_true()
	await _clear_boss_stuff()

	# Bounce enters state 3 and hops off the ground.
	boss = await _spawn_queen(world, player)
	for _i in range(60):
		await get_tree().physics_frame
	var ground_y: float = float(boss.global_position.y)
	boss.ForceQueenSlimeAttack("Bounce")
	var max_y := ground_y
	for _i in range(45):
		await get_tree().physics_frame
		max_y = maxf(max_y, float(boss.global_position.y))
	assert_bool(max_y > ground_y + 0.3).override_failure_message(
		"Bounce state did not hop upward (ground=%.2f max=%.2f)" % [ground_y, max_y]).is_true()
	await _clear_boss_stuff()

	# Teleport state shrinks, vanishes, and reappears near the player.
	boss = await _spawn_queen(world, player)
	for _i in range(60):
		await get_tree().physics_frame
	boss.ForceQueenSlimeAttack("Teleport")
	assert_int(boss.QueenSlimeState).is_equal(2)
	for _i in range(65):
		await get_tree().physics_frame
	assert_int(boss.QueenSlimeTeleports).override_failure_message(
		"Teleport state did not complete").is_equal(1)
	assert_int(boss.QueenSlimeState).is_equal(1)
	var teleport_dist := Vector2(boss.global_position.x - player.global_position.x,
		boss.global_position.z - player.global_position.z).length()
	assert_bool(teleport_dist < 10.0).override_failure_message(
		"Queen Slime did not teleport near the player (dist=%.2f)" % teleport_dist).is_true()
	for _i in range(35):
		await get_tree().physics_frame
	assert_int(boss.QueenSlimeState).is_equal(0)
	await _clear_boss_stuff()

	# <=50% HP: phase 2 activates wings, flying movement, and Expert-like 10-shot GelRing.
	boss = await _spawn_queen(world, player)
	boss.ForceQueenSlimeAttack("Idle")
	boss.Health.CurrentHealth = int(boss.Health.MaxHealth * 0.45)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(boss.QueenSlimePhase2).override_failure_message(
		"Queen Slime did not enter phase 2 at 45% HP").is_true()
	assert_int(boss.CurrentPhaseIndex).is_equal(1)
	assert_bool(boss.QueenSlimePhase2).is_true()
	var wings = boss.get_node_or_null("QueenSlimeWings")
	assert_object(wings).override_failure_message(
		"Queen Slime phase 2 should create Extra_185 wings").is_not_null()
	if wings != null:
		assert_bool(wings.visible).is_true()
	var before_volleys: int = int(boss.QueenSlimeGelVolleys)
	boss.ForceQueenSlimeAttack("GelRing")
	for _i in range(70):
		await get_tree().physics_frame
	assert_int(boss.QueenSlimeGelVolleys).override_failure_message(
		"Phase 2 GelRing did not fire").is_equal(before_volleys + 1)
	var phase2_shots := 0
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p) and str(p.SpriteName) == "Projectile_926":
			phase2_shots += 1
	assert_int(phase2_shots).override_failure_message(
		"Phase 2 GelRing should spawn 10 Projectile_926 shots, got %d" % phase2_shots).is_equal(10)
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p):
			p.queue_free()
	await get_tree().process_frame

	# Losing >1.5% HP in phase 2 triggers 1-2 slime minions.
	var minions_before: int = int(boss.QueenSlimeMinionsSpawned)
	boss.Health.CurrentHealth = int(boss.Health.MaxHealth * 0.35)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(boss.QueenSlimeMinionsSpawned).override_failure_message(
		"Phase 2 health threshold did not spawn 1-2 minions").is_greater_equal(minions_before + 1)
	assert_int(get_tree().get_nodes_in_group("boss_minion").size()).is_greater_equal(minions_before + 1)
	Engine.time_scale = 1.0
	await Helper.dispose_world(self, world)


func test_queen_slime_minions_stats_and_attacks() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var boss = await _spawn_queen(world, player)
	assert_object(boss).is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	boss.set_physics_process(false)

	var crystal = world.SpawnManager.SpawnQueenSlimeMinion(boss, "Crystal", player.global_position + Vector3(-1.5, 0.6, 0))
	var bouncy = world.SpawnManager.SpawnQueenSlimeMinion(boss, "Bouncy", player.global_position + Vector3(1.5, 0.6, 0))
	var heavenly = world.SpawnManager.SpawnQueenSlimeMinion(boss, "Heavenly", player.global_position + Vector3(9.0, 1.2, 0))
	assert_object(crystal).is_not_null()
	assert_object(bouncy).is_not_null()
	assert_object(heavenly).is_not_null()
	if crystal != null:
		assert_str(crystal.TypeId).is_equal("QueenSlimeMinionBlue")
		assert_str(crystal.MinionKind).is_equal("Crystal")
		assert_int(crystal.Health.MaxHealth).is_equal(150)
		assert_int(crystal.Health.Defense).is_equal(35)
		assert_int(crystal.ContactDamage).is_equal(40)
		var sprite = crystal.get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(sprite.SpriteName).is_equal("NPC_658")
			assert_int(sprite.TotalFrames).is_equal(2)
	if bouncy != null:
		assert_str(bouncy.TypeId).is_equal("QueenSlimeMinionPink")
		assert_int(bouncy.Health.MaxHealth).is_equal(150)
		assert_int(bouncy.ContactDamage).is_equal(40)
		var sprite = bouncy.get_node_or_null("Hd2dSprite")
		if sprite != null:
			assert_str(sprite.SpriteName).is_equal("NPC_659")
			assert_int(sprite.TotalFrames).is_equal(2)
	if heavenly != null:
		assert_str(heavenly.TypeId).is_equal("QueenSlimeMinionPurple")
		assert_int(heavenly.Health.MaxHealth).is_equal(120)
		assert_int(heavenly.Health.Defense).is_equal(30)
		assert_int(heavenly.ContactDamage).is_equal(50)
		var sprite = heavenly.get_node_or_null("Hd2dSprite")
		if sprite != null:
			assert_str(sprite.SpriteName).is_equal("NPC_660")
			assert_int(sprite.TotalFrames).is_equal(4)

	# Heavenly Slime flies toward the player.
	if heavenly != null:
		var dist_before: float = heavenly.global_position.distance_to(player.global_position)
		for _i in range(35):
			await get_tree().physics_frame
		var dist_after: float = heavenly.global_position.distance_to(player.global_position)
		assert_bool(dist_after < dist_before - 0.5).override_failure_message(
			"Heavenly Slime should fly toward the player (%.2f -> %.2f)" % [dist_before, dist_after]).is_true()

	# Crystal fires Projectile_920 (3 frames, 15 classic damage), Bouncy fires Projectile_921.
	var saw_spike := false
	var saw_ball := false
	var deadline: int = Engine.get_physics_frames() + 300
	while Engine.get_physics_frames() < deadline and not (saw_spike and saw_ball):
		for p in get_tree().get_nodes_in_group("boss_projectile"):
			if not is_instance_valid(p):
				continue
			if str(p.SpriteName) == "Projectile_920":
				saw_spike = true
				assert_int(p.SpriteFrames).is_equal(3)
				assert_int(p.Damage).is_equal(15)
			elif str(p.SpriteName) == "Projectile_921":
				saw_ball = true
				assert_int(p.SpriteFrames).is_equal(1)
				assert_int(p.Damage).is_equal(15)
		if not (saw_spike and saw_ball):
			await get_tree().physics_frame
	assert_bool(saw_spike).override_failure_message(
		"Crystal Slime did not fire Projectile_920").is_true()
	assert_bool(saw_ball).override_failure_message(
		"Bouncy Slime did not fire Projectile_921").is_true()
	await _clear_boss_stuff()

	# Expert minion scaling: x0.75 life, x2 damage.
	world.SetWorldDifficulty("Expert")
	boss = await _spawn_queen(world, player)
	boss.set_physics_process(false)
	var expert_crystal = world.SpawnManager.SpawnQueenSlimeMinion(boss, "Crystal", player.global_position + Vector3(2, 0.6, 0))
	var expert_heaven = world.SpawnManager.SpawnQueenSlimeMinion(boss, "Heavenly", player.global_position + Vector3(4, 0.6, 0))
	if expert_crystal != null:
		assert_int(expert_crystal.Health.MaxHealth).is_equal(225)
		assert_int(expert_crystal.ContactDamage).is_equal(80)
	if expert_heaven != null:
		assert_int(expert_heaven.Health.MaxHealth).is_equal(180)
		assert_int(expert_heaven.ContactDamage).is_equal(100)
	world.SetWorldDifficulty("Classic")
	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)


func test_queen_slime_drops_and_treasure_bag() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Classic kill: GelBalloon 25-75 + one Crystal Assassin piece; no bag.
	var classic = await _spawn_queen(world, player)
	await _kill_boss(classic)
	var balloons: int = _dropped_total("GelBalloon")
	assert_bool(balloons >= 25 and balloons <= 75).override_failure_message(
		"Classic Queen Slime should drop 25-75 Sparkle Slime Balloons, got %d" % balloons).is_true()
	assert_int(_count_dropped_piece()).override_failure_message(
		"Classic Queen Slime should drop exactly one Crystal Assassin piece").is_equal(1)
	assert_int(_count_dropped("QueenSlimeBossBag")).is_equal(0)
	assert_int(_count_dropped("VolatileGelatin")).is_equal(0)
	await _clear_boss_stuff()

	# Expert kill: Treasure Bag replaces direct GelBalloon/armor drops.
	world.SetWorldDifficulty("Expert")
	var expert = await _spawn_queen(world, player)
	await _kill_boss(expert)
	assert_int(_count_dropped("QueenSlimeBossBag")).override_failure_message(
		"Expert Queen Slime did not drop QueenSlimeBossBag").is_equal(1)
	assert_int(_count_dropped("GelBalloon")).is_equal(0)
	assert_int(_count_dropped_piece()).is_equal(0)
	await _clear_boss_stuff()

	# Master kill: bag + relic + 1/4 pet roll.
	world.SetWorldDifficulty("Master")
	var master = await _spawn_queen(world, player)
	await _kill_boss(master)
	assert_int(_count_dropped("QueenSlimeBossBag")).is_equal(1)
	assert_int(_count_dropped("QueenSlimeMasterTrophy")).override_failure_message(
		"Master Queen Slime did not drop her Relic").is_equal(1)
	assert_bool(_count_dropped("QueenSlimePetItem") <= 1).is_true()
	world.SetWorldDifficulty("Classic")
	await _clear_boss_stuff()

	# QueenSlimeBossBag 4957: Volatile Gelatin always, GelBalloon 25-75, two distinct
	# Crystal Assassin pieces, 1/7 mask, 1/2 mount, 1/3 Blade Staff, 1/2 Hook.
	var seen_pieces := {}
	var saw_smolstar := false
	var saw_mount := false
	var saw_hook := false
	for _i in range(64):
		player.ClearMainInventory()
		player.GiveItem("QueenSlimeBossBag", 1)
		assert_bool(player.SelectItemById("QueenSlimeBossBag")).is_true()
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(player.CountInventoryItem("QueenSlimeBossBag")).is_equal(0)
		assert_int(player.CountInventoryItem("VolatileGelatin")).override_failure_message(
			"QueenSlimeBossBag must always grant Volatile Gelatin").is_equal(1)
		var bag_balloons: int = int(player.CountInventoryItem("GelBalloon"))
		assert_bool(bag_balloons >= 25 and bag_balloons <= 75).override_failure_message(
			"Bag GelBalloon stack should be 25-75, got %d" % bag_balloons).is_true()
		var found_pieces := []
		for piece in CRYSTAL_PIECES:
			if int(player.CountInventoryItem(piece)) > 0:
				found_pieces.append(piece)
				seen_pieces[piece] = true
		assert_int(found_pieces.size()).override_failure_message(
			"QueenSlimeBossBag must grant two distinct armor pieces, found %s" % str(found_pieces)).is_equal(2)
		assert_bool(int(player.CountInventoryItem("QueenSlimeMask")) <= 1).is_true()
		if int(player.CountInventoryItem("Smolstar")) > 0:
			saw_smolstar = true
		if int(player.CountInventoryItem("QueenSlimeMountSaddle")) > 0:
			saw_mount = true
		if int(player.CountInventoryItem("QueenSlimeHook")) > 0:
			saw_hook = true
	assert_int(seen_pieces.size()).override_failure_message(
		"64 bags should have rolled all three Crystal Assassin pieces").is_equal(3)
	assert_bool(saw_smolstar).override_failure_message("Bag never rolled Blade Staff in 64 tries").is_true()
	assert_bool(saw_mount).override_failure_message("Bag never rolled Gelatinous Pillion in 64 tries").is_true()
	assert_bool(saw_hook).override_failure_message("Bag never rolled Hook of Dissonance in 64 tries").is_true()
	await Helper.dispose_world(self, world)


func test_queen_slime_drop_items_behaviors() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Blade Staff (Smolstar): 6 damage Enchanted Dagger minion, Projectile_864 sprite.
	player.ClearMainInventory()
	player.GiveItem("Smolstar", 1)
	assert_bool(player.SelectItemById("Smolstar")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var dagger = null
	for minion in get_tree().get_nodes_in_group("summon_minion"):
		if is_instance_valid(minion) and str(minion.MinionKind) == "EnchantedDagger":
			dagger = minion
	assert_object(dagger).override_failure_message(
		"Blade Staff did not summon an Enchanted Dagger minion").is_not_null()
	if dagger != null:
		assert_int(dagger.BaseDamage).is_equal(6)
		var sprite = dagger.get_node_or_null("BladeStaffMinionSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(sprite.SpriteName).is_equal("Projectile_864")
	await _clear_boss_stuff()

	# Volatile Gelatin accessory: periodically launches Projectile_937 (65 damage, pierce 3)
	# at a nearby hostile target.
	player.ClearMainInventory()
	player.GiveItem("VolatileGelatin", 1)
	assert_bool(player.EquipAccessory("VolatileGelatin")).is_true()
	var target_boss = world.SpawnManager.SpawnBossAt("QueenSlime", player.global_position + Vector3(0.0, 2.0, -6.0))
	if target_boss != null:
		target_boss.set_physics_process(false)
	var saw_gelatin_shot := false
	var deadline: int = Engine.get_process_frames() + 140
	while Engine.get_process_frames() < deadline and not saw_gelatin_shot:
		for p in get_tree().get_nodes_in_group("magic_projectile"):
			if is_instance_valid(p) and str(p.SpriteName) == "Projectile_937":
				saw_gelatin_shot = true
				assert_int(p.Damage).is_equal(65)
				assert_int(p.PierceRemaining).is_equal(3)
		if not saw_gelatin_shot:
			await get_tree().process_frame
	assert_bool(saw_gelatin_shot).override_failure_message(
		"Volatile Gelatin did not fire Projectile_937 after 40 ticks").is_true()
	await _clear_boss_stuff()

	# Sparkle Slime Balloon (GelBalloon): consumable harmless Projectile_936 balloon.
	player.ClearMainInventory()
	player.GiveItem("GelBalloon", 3)
	assert_bool(player.SelectItemById("GelBalloon")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("GelBalloon")).is_equal(2)
	var balloon := false
	for p in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(p) and str(p.SpriteName) == "Projectile_936":
			balloon = true
			assert_int(p.Damage).is_equal(0)
	assert_bool(balloon).override_failure_message(
		"GelBalloon use did not throw Projectile_936").is_true()
	await _clear_boss_stuff()

	# Gelatinous Pillion mount + Hook of Dissonance teleport.
	player.ClearMainInventory()
	player.GiveItem("QueenSlimeMountSaddle", 1)
	assert_bool(player.SelectItemById("QueenSlimeMountSaddle")).is_true()
	player.UseSelectedItem()
	assert_bool(player.SpecialEquip.IsMounted).override_failure_message(
		"Gelatinous Pillion did not mount").is_true()
	player.ToggleMount()
	assert_bool(player.SpecialEquip.IsMounted).is_false()
	player.GiveItem("QueenSlimeHook", 1)
	assert_bool(player.SelectItemById("QueenSlimeHook")).is_true()
	var cam: Camera3D = get_tree().root.get_camera_3d()
	var saved_rot := cam.rotation_degrees
	cam.rotation_degrees = Vector3(-85.0, 0.0, 0.0)
	await get_tree().physics_frame
	var pos_before: Vector3 = player.global_position
	player.UseSelectedItem()
	cam.rotation_degrees = saved_rot
	await get_tree().physics_frame
	assert_bool(player.global_position.distance_to(pos_before) > 0.2).override_failure_message(
		"Hook of Dissonance did not teleport the player to the latch point").is_true()
	assert_bool(player.SpecialEquip.IsGrappling).is_false()

	await Helper.dispose_world(self, world)
