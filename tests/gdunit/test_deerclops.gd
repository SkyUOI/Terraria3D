class_name TestDeerclops
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-16 Deerclops (NPC 668, vanilla 1.4.6.2):
# - Classic 7000 HP / 10 def / 20 contact; Expert x0.85 life (11900 HP / 40 contact);
#   Master x0.85*x0.85 life (15173 HP / 60 contact); 5x5 column-major NPC_668 sheet
#   (25 frames of 218x240), head icon 39, Extra_245.
# - Deer Thing (5120) only summons in a Snow biome (150+ Snow blocks) and is consumed.
# - AI_123: close-range ForwardSpikes (20 Projectile_961, tick 36 groups of 4, Frozen buff
#   47), BothSidesSpikes (30 spikes), GroundSlam (20 Projectile_962 chunks, ticks 32..51),
#   SlowRoar (buff 32 for 12 s), ShadowHands (6 Projectile_965 at tick 30), TeleportHome,
#   Despawn without drops, Expert passive shadow hands and scaled hazard damage.
# - Vanilla drops and treasure bag 5111 (Bone Helm always, one of four weapons, masks,
#   Eyebrella, Eye Bone, Radio Thing, Dizzy's Rare Gecko Chester hat).
# - Item behavior: Bone Helm shadow hand (Projectile_964, 18 dmg, 20 armor pen, 3 pierce),
#   Eyebrella/DizzyHat head sprites, Radio Thing overlay, Pew-matic Horn (Projectile_968
#   with bullets), Weather Pain (Projectile_969, 30 mana, 10 armor pen, homing),
#   Houndius Shootius sentry (Projectile_966/967), Lucy the Axe stats.

const ITEM_ICON_IDS := {
	"DeerThing": 5120, "DeerclopsBossBag": 5111, "DeerclopsTrophy": 5108,
	"DeerclopsMask": 5109, "DeerclopsMasterTrophy": 5110, "DeerclopsPetItem": 5090,
	"BoneHelm": 5100, "DizzyHat": 5385, "ChesterPetItem": 5098,
	"Eyebrella": 5101, "DontStarveShaderItem": 5113, "PewMaticHorn": 5117,
	"WeatherPain": 5118, "HoundiusShootius": 5119, "LucyTheAxe": 5095,
}

const DEER_POOL := ["PewMaticHorn", "WeatherPain", "HoundiusShootius", "LucyTheAxe"]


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
	for group in ["boss", "boss_minion", "boss_projectile", "summon_minion", "magic_projectile",
			"player_sentry", "bone_helm_shadow_hand", "ranged_projectile", "dropped_item", "sentry_bolt"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _spawn_boss(world: Node, player: CharacterBody3D, offset: Vector3 = Vector3(0.0, 2.8, -9.0)) -> Node:
	var boss = world.SpawnManager.SpawnBossAt("Deerclops", player.global_position + offset)
	if boss != null:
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


func _count_dropped_pool() -> int:
	var count := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and DEER_POOL.has(str(d.ItemId)):
			count += 1
	return count


func test_deerclops_stats_sprite_items_and_localization() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	for asset in ["NPC_668", "NPC_Head_Boss_39", "Extra_245",
			"Projectile_961", "Projectile_962", "Projectile_964", "Projectile_965",
			"Projectile_966", "Projectile_967", "Projectile_968", "Projectile_969",
			"Armor_Head_275", "Armor_Head_280", "Buff_47"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % asset)).override_failure_message(
			"Missing Deerclops asset " + asset).is_true()
	for item_id in ITEM_ICON_IDS.keys():
		var icon_path := "res://resources/images/Item_%d.png" % int(ITEM_ICON_IDS[item_id])
		assert_bool(ResourceLoader.exists(icon_path)).override_failure_message(
			"Missing vanilla item icon " + icon_path).is_true()

	var classic = await _spawn_boss(world, player)
	assert_object(classic).override_failure_message("Deerclops did not spawn").is_not_null()
	if classic == null:
		await Helper.dispose_world(self, world)
		return
	classic.set_physics_process(false)
	assert_str(classic.TypeId).is_equal("Deerclops")
	assert_int(classic.Health.MaxHealth).is_equal(7000)
	assert_int(classic.Health.Defense).is_equal(10)
	assert_int(classic.ContactDamage).is_equal(20)
	assert_int(classic.CurrentPhaseIndex).is_equal(0)
	assert_bool(absf(float(classic.DeerclopsHalfHeight) - 2.76) < 0.01).is_true()
	assert_object(classic.MainSprite).is_not_null()
	if classic.MainSprite != null:
		assert_str(classic.MainSprite.SpriteName).is_equal("NPC_668")
		assert_int(classic.MainSprite.TotalFrames).is_equal(25)
		assert_int(classic.MainSprite.SheetColumns).is_equal(5)
		assert_int(classic.MainSprite.SheetRows).is_equal(5)
		assert_bool(classic.MainSprite.ColumnMajorFrames).is_true()

	await _clear_boss_stuff()
	world.SetWorldDifficulty("Expert")
	var expert = await _spawn_boss(world, player)
	assert_object(expert).is_not_null()
	if expert != null:
		expert.set_physics_process(false)
		assert_int(expert.Health.MaxHealth).is_equal(11900)
		assert_int(expert.Health.Defense).is_equal(10)
		assert_int(expert.ContactDamage).is_equal(40)

	await _clear_boss_stuff()
	world.SetWorldDifficulty("Master")
	var master = await _spawn_boss(world, player)
	assert_object(master).is_not_null()
	if master != null:
		master.set_physics_process(false)
		assert_int(master.Health.MaxHealth).is_equal(15173)
		assert_int(master.Health.Defense).is_equal(10)
		assert_int(master.ContactDamage).is_equal(60)

	await _clear_boss_stuff()
	world.SetWorldDifficulty("Classic")

	var previous_locale := TranslationServer.get_locale()
	for item_id in ITEM_ICON_IDS.keys():
		for locale in ["en-US", "zh-Hans"]:
			TranslationServer.set_locale(locale)
			var name_key: String = "Items.ItemName." + str(item_id)
			assert_bool(TranslationServer.translate(name_key) != name_key).override_failure_message(
				"Missing %s name localization for %s" % [locale, item_id]).is_true()
		player.ClearMainInventory()
		player.GiveItem(item_id, 1)
		assert_int(player.CountInventoryItem(item_id)).override_failure_message(
			"Deerclops item not registered: " + item_id).is_equal(1)
		assert_bool(player.SelectItemById(item_id)).override_failure_message(
			"Could not select " + item_id).is_true()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		var boss_name := TranslationServer.translate("NPCs.NPCName.Deerclops")
		assert_bool(boss_name != "NPCs.NPCName.Deerclops").override_failure_message(
			"Missing %s Deerclops NPC name localization" % locale).is_true()
		if locale == "en-US":
			assert_bool(boss_name.contains("Deerclops")).is_true()
		else:
			assert_bool(boss_name.contains("独眼巨鹿")).is_true()
		for key in ["Game.BuffName.Slow", "Game.BuffDescription.Slow",
				"Game.BuffName.Frozen", "Game.BuffDescription.Frozen"]:
			assert_bool(TranslationServer.translate(key) != key).override_failure_message(
				"Missing %s buff localization %s" % [locale, key]).is_true()
	TranslationServer.set_locale(previous_locale)

	# Lucy the Axe base stats.
	player.ClearMainInventory()
	player.GiveItem("LucyTheAxe", 1)
	assert_bool(player.SelectItemById("LucyTheAxe")).is_true()
	assert_int(player.SelectedItemBaseDamage).is_equal(27)
	assert_int(player.SelectedItemCritBonus).is_equal(10)

	# Eyebrella and DizzyHat equip into head slot with 0 defense and armors sprites exist.
	var base_def: int = int(player.EffectiveDefense)
	for piece in ["Eyebrella", "DizzyHat"]:
		player.GiveItem(piece, 1)
		assert_bool(player.EquipSelectedArmor(piece)).override_failure_message(
			"Could not equip " + piece).is_true()
		assert_str(player.GetEquippedArmorId(0)).is_equal(piece)
		assert_int(player.EffectiveDefense).is_equal(base_def)

	# Radio Thing is a placeable TileID 733 monolith (covered in its own test case).
	assert_bool(player.SpecialEquip.RadioThingEffectActive).is_false()

	# Frozen buff (47) immobilizes by reducing effective speed to zero.
	var base_speed: float = float(player.EffectiveSpeed)
	assert_bool(base_speed > 0.0).is_true()
	player.ApplyBuff("Frozen", 1.0)
	assert_bool(player.HasBuff("Frozen")).is_true()
	assert_bool(absf(float(player.EffectiveSpeed)) < 0.001).override_failure_message(
		"Frozen should reduce movement speed to 0").is_true()
	player.RemoveBuff("Frozen")
	assert_bool(float(player.EffectiveSpeed) > 0.0).is_true()

	await Helper.dispose_world(self, world)


func test_deer_thing_summons_only_in_snow_biome() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	player.GiveItem("DeerThing", 2)
	assert_bool(player.SelectItemById("DeerThing")).is_true()
	assert_bool(player.IsInSnowZone()).override_failure_message(
		"Fresh forest test world should not be Snow").is_false()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("DeerThing")).override_failure_message(
		"Deer Thing must not be consumed outside the Snow biome").is_equal(2)
	assert_int(get_tree().get_nodes_in_group("boss").size()).is_equal(0)

	# Place a 8x8x3 Snow slab = 192 Snow blocks (threshold 150) within the biome scan.
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var snow_model: int = int(world.GetBlockModel("Snow"))
	var center: Vector3i = Vector3i(terrain.to_local(player.global_position).floor())
	for dx in range(-4, 4):
		for dz in range(-4, 4):
			for dy in range(-3, 0):
				tool.set_voxel(center + Vector3i(dx, dy, dz), snow_model)
	await get_tree().physics_frame
	assert_bool(player.IsInSnowZone()).override_failure_message(
		"Snow slab should resolve to Snow biome (needs 150+ blocks)").is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("DeerThing")).override_failure_message(
		"Deer Thing should be consumed when summoning in Snow").is_equal(1)
	var boss = null
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "Deerclops":
			boss = node
	assert_object(boss).override_failure_message(
		"Deer Thing did not summon Deerclops in Snow").is_not_null()
	await Helper.dispose_world(self, world)


func test_deerclops_ai_attacks_and_timings() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Natural close-range state 0 -> ForwardSpikes: 20 spikes (4 every 4 ticks from tick 36)
	# and Projectile 961 applies Frozen buff 47 on hit.
	var boss = await _spawn_boss(world, player, Vector3(2.8, 2.8, -0.5))
	assert_object(boss).is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	var deadline: int = Engine.get_physics_frames() + 120
	while Engine.get_physics_frames() < deadline and int(boss.DeerclopsState) != 1:
		await get_tree().physics_frame
	assert_int(boss.DeerclopsState).override_failure_message(
		"Deerclops should naturally select ForwardSpikes when close").is_equal(1)
	assert_str(boss.LastDeerclopsAttack).is_equal("ForwardSpikes")
	var health_before: int = int(player.Health)
	var saw_frozen := false
	var saw_spike := false
	var t0: int = Engine.get_physics_frames()
	while Engine.get_physics_frames() < t0 + 68:
		if player.HasBuff("Frozen"):
			saw_frozen = true
		for p in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(p) and str(p.Kind) == "IceSpike":
				saw_spike = true
				assert_int(p.Damage).is_equal(13)
				assert_str(p.SpriteName).is_equal("Projectile_961")
				assert_bool(absf(float(p.Radius) - 0.45) < 0.01).is_true()
				break
		await get_tree().physics_frame
	assert_bool(saw_spike).override_failure_message("ForwardSpikes spawned no IceSpike projectiles").is_true()
	assert_bool(saw_frozen).override_failure_message(
		"Projectile 961 should apply Frozen (buff 47) on hit").is_true()
	assert_bool(int(player.Health) < health_before).override_failure_message(
		"ForwardSpike should damage the player").is_true()
	assert_int(boss.DeerclopsSpikesSpawned).is_equal(20)
	await _clear_boss_stuff()
	player.RemoveBuff("Frozen")

	# GroundSlam: 20 Projectile 962 chunks one per tick 32..51, 18 damage, gravity.
	boss = await _spawn_boss(world, player)
	boss.ForceDeerclopsAttack("GroundSlam")
	deadline = Engine.get_physics_frames() + 80
	while Engine.get_physics_frames() < deadline and int(boss.DeerclopsChunksSpawned) < 20:
		await get_tree().physics_frame
	assert_int(boss.DeerclopsChunksSpawned).override_failure_message(
		"GroundSlam should spawn 20 IceChunks").is_equal(20)
	var saw_chunk := false
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p) and str(p.Kind) == "IceChunk":
			saw_chunk = true
			assert_int(p.Damage).is_equal(18)
			assert_str(p.SpriteName).is_equal("Projectile_962")
			assert_bool(float(p.Gravity) > 10.0).is_true()
			break
	assert_bool(saw_chunk).is_true()
	await _clear_boss_stuff()

	# BothSidesSpikes: 15 offsets x both sides = 30 spikes from tick 56.
	boss = await _spawn_boss(world, player)
	boss.ForceDeerclopsAttack("BothSidesSpikes")
	deadline = Engine.get_physics_frames() + 100
	while Engine.get_physics_frames() < deadline and int(boss.DeerclopsSpikesSpawned) < 30:
		await get_tree().physics_frame
	assert_int(boss.DeerclopsSpikesSpawned).override_failure_message(
		"BothSidesSpikes should spawn 30 spikes").is_equal(30)
	await _clear_boss_stuff()

	# SlowRoar: applies Slow (buff 32) for 720 ticks (12 s) at ticks 28..60.
	boss = await _spawn_boss(world, player)
	boss.ForceDeerclopsAttack("SlowRoar")
	for _i in range(50):
		await get_tree().physics_frame
	assert_bool(player.HasBuff("Slow")).override_failure_message(
		"SlowRoar did not apply Slow").is_true()
	assert_int(boss.DeerclopsSlowApplications).is_equal(1)
	assert_bool(float(player.GetBuffRemainingTime("Slow")) > 10.0).is_true()
	player.RemoveBuff("Slow")
	await _clear_boss_stuff()

	# ShadowHands: 6 Projectile 965 spawn at tick 30, wait then dash; 10 classic damage.
	for _i in range(45):
		await get_tree().physics_frame
	boss = await _spawn_boss(world, player)
	boss.ForceDeerclopsAttack("ShadowHands")
	for _i in range(36):
		await get_tree().physics_frame
	assert_int(boss.DeerclopsShadowHandsSpawned).override_failure_message(
		"ShadowHands should spawn 6 Insanity Shadows").is_equal(6)
	var hand_count := 0
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p) and str(p.Kind) == "ShadowHand":
			hand_count += 1
			assert_int(p.Damage).is_equal(10)
			assert_str(p.SpriteName).is_equal("Projectile_965")
	assert_int(hand_count).override_failure_message(
		"Six ShadowHand projectiles should be active after tick 30").is_equal(6)
	health_before = int(player.Health)
	deadline = Engine.get_physics_frames() + 120
	while Engine.get_physics_frames() < deadline and int(player.Health) >= health_before:
		await get_tree().physics_frame
	assert_bool(int(player.Health) < health_before).override_failure_message(
		"ShadowHand dash did not damage the player").is_true()
	await _clear_boss_stuff()

	# TeleportHome moves the boss back to its recorded home at tick 40 once.
	var home_spot: Vector3 = player.global_position + Vector3(0.0, 2.8, -9.0)
	boss = await _spawn_boss(world, player)
	boss.global_position += Vector3(9.0, 0.0, 9.0)
	boss.ForceDeerclopsAttack("TeleportHome")
	for _i in range(46):
		await get_tree().physics_frame
	assert_int(boss.DeerclopsTeleports).override_failure_message(
		"TeleportHome did not complete at tick 40").is_equal(1)
	var home_dist := Vector2(boss.global_position.x - home_spot.x, boss.global_position.z - home_spot.z).length()
	assert_bool(home_dist < 1.0).override_failure_message(
		"Deerclops did not teleport home (dist=%.2f)" % home_dist).is_true()
	await _clear_boss_stuff()

	# Despawn (state 8) removes the boss without death drops.
	boss = await _spawn_boss(world, player)
	boss.ForceDeerclopsAttack("Despawn")
	for _i in range(46):
		await get_tree().physics_frame
	await get_tree().process_frame
	assert_bool(not is_instance_valid(boss)).override_failure_message(
		"Deerclops state 8 should despawn after 40 ticks").is_true()
	assert_int(get_tree().get_nodes_in_group("dropped_item").size()).is_equal(0)
	await _clear_boss_stuff()

	# Expert: passive shadow hands every 80 ticks at full HP, hazard damage x2.
	world.SetWorldDifficulty("Expert")
	boss = await _spawn_boss(world, player)
	boss.ForceDeerclopsAttack("GroundSlam")
	deadline = Engine.get_physics_frames() + 45
	while Engine.get_physics_frames() < deadline and int(boss.DeerclopsChunksSpawned) < 1:
		await get_tree().physics_frame
	var expert_chunk_damage := -1
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p) and str(p.Kind) == "IceChunk":
			expert_chunk_damage = int(p.Damage)
	assert_int(expert_chunk_damage).is_equal(36)
	deadline = Engine.get_physics_frames() + 80
	while Engine.get_physics_frames() < deadline and int(boss.DeerclopsShadowHandsSpawned) < 1:
		await get_tree().physics_frame
	assert_bool(int(boss.DeerclopsShadowHandsSpawned) >= 1).override_failure_message(
		"Expert Deerclops did not spawn a passive shadow hand by tick 80").is_true()
	var expert_hand_damage := -1
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p) and str(p.Kind) == "ShadowHand":
			expert_hand_damage = int(p.Damage)
			break
	assert_int(expert_hand_damage).is_equal(20)
	await _clear_boss_stuff()

	# Master: hazard damage x3 (IceSpike 39).
	world.SetWorldDifficulty("Master")
	boss = await _spawn_boss(world, player)
	boss.ForceDeerclopsAttack("ForwardSpikes")
	deadline = Engine.get_physics_frames() + 55
	var master_spike_damage := -1
	while Engine.get_physics_frames() < deadline and master_spike_damage < 0:
		for p in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(p) and str(p.Kind) == "IceSpike":
				master_spike_damage = int(p.Damage)
				break
		if master_spike_damage < 0:
			await get_tree().physics_frame
	assert_int(master_spike_damage).is_equal(39)
	world.SetWorldDifficulty("Classic")
	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)


func test_deerclops_drops_and_treasure_bag() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Classic kill: exactly one of the four weapons, no treasure bag.
	var classic = await _spawn_boss(world, player)
	await _kill_boss(classic)
	assert_int(_count_dropped_pool()).override_failure_message(
		"Classic Deerclops should drop exactly one of the four weapons").is_equal(1)
	assert_int(_count_dropped("DeerclopsBossBag")).is_equal(0)
	assert_bool(_count_dropped("DeerclopsTrophy") <= 1).is_true()
	await _clear_boss_stuff()

	# Expert kill: bag replaces classic weapon/optional drops.
	world.SetWorldDifficulty("Expert")
	var expert = await _spawn_boss(world, player)
	await _kill_boss(expert)
	assert_int(_count_dropped("DeerclopsBossBag")).override_failure_message(
		"Expert Deerclops did not drop DeerclopsBossBag").is_equal(1)
	assert_int(_count_dropped_pool()).is_equal(0)
	await _clear_boss_stuff()

	# Master kill: bag + relic + 1/4 pet roll.
	world.SetWorldDifficulty("Master")
	var master = await _spawn_boss(world, player)
	await _kill_boss(master)
	assert_int(_count_dropped("DeerclopsBossBag")).is_equal(1)
	assert_int(_count_dropped("DeerclopsMasterTrophy")).override_failure_message(
		"Master Deerclops did not drop his Relic").is_equal(1)
	assert_bool(_count_dropped("DeerclopsPetItem") <= 1).is_true()
	world.SetWorldDifficulty("Classic")
	await _clear_boss_stuff()

	# Treasure bag 5111: always Bone Helm + exactly one of four weapons, plus 1/7 mask,
	# 1/14 DizzyHat, 1/3 Eye Bone, 1/3 Eyebrella, 1/3 Radio Thing.
	var seen := {}
	for _i in range(96):
		player.ClearMainInventory()
		player.GiveItem("DeerclopsBossBag", 1)
		assert_bool(player.SelectItemById("DeerclopsBossBag")).is_true()
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(player.CountInventoryItem("DeerclopsBossBag")).is_equal(0)
		assert_int(player.CountInventoryItem("BoneHelm")).override_failure_message(
			"DeerclopsBossBag must always grant Bone Helm").is_equal(1)
		var pool_found := 0
		for weapon in DEER_POOL:
			pool_found += int(player.CountInventoryItem(weapon))
		assert_int(pool_found).override_failure_message(
			"DeerclopsBossBag must grant exactly one weapon").is_equal(1)
		for optional in ["DeerclopsMask", "DizzyHat", "ChesterPetItem", "Eyebrella", "DontStarveShaderItem"]:
			var count: int = int(player.CountInventoryItem(optional))
			assert_bool(count <= 1).is_true()
			if count > 0:
				seen[optional] = true
	for optional in ["DeerclopsMask", "DizzyHat", "ChesterPetItem", "Eyebrella", "DontStarveShaderItem"]:
		assert_bool(seen.has(optional)).override_failure_message(
			"96 Deerclops bags never rolled " + optional).is_true()
	await Helper.dispose_world(self, world)


func test_deerclops_terrain_collision_jump_audio_aura_and_grounded_spikes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_boss_stuff()
	var boss = await _spawn_boss(world, player, Vector3(5.5, 2.8, 0.0))
	assert_object(boss).override_failure_message("Deerclops did not spawn for terrain test").is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	var deadline: int = Engine.get_physics_frames() + 160
	while Engine.get_physics_frames() < deadline and not bool(boss.DeerclopsGrounded):
		await get_tree().physics_frame
	assert_bool(bool(boss.DeerclopsGrounded)).override_failure_message(
		"Deerclops should land on real voxel terrain").is_true()
	var ground_y: float = float(boss.DeerclopsLastGroundY)
	var center_diff: float = absf(boss.global_position.y - (ground_y + float(boss.DeerclopsHalfHeight)))
	assert_bool(center_diff < 0.25).override_failure_message(
		"Deerclops center should rest half-height above voxel ground (diff=%.2f)" % center_diff).is_true()

	# Place a 2-block tall wall in front of the boss (toward the player): it must collide and jump.
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	var boss_local: Vector3 = terrain.to_local(boss.global_position)
	var bx: int = int(floor(boss_local.x))
	var bz: int = int(floor(boss_local.z))
	var ground_cell_y: int = int(floor(boss_local.y - float(boss.DeerclopsHalfHeight) / 0.5 - 0.01))
	for dz in range(-1, 2):
		tool.set_voxel(Vector3i(bx - 2, ground_cell_y + 1, bz + dz), stone)
		tool.set_voxel(Vector3i(bx - 2, ground_cell_y + 2, bz + dz), stone)
	deadline = Engine.get_physics_frames() + 200
	while Engine.get_physics_frames() < deadline and (int(boss.DeerclopsTerrainCollisionHits) < 1 or int(boss.DeerclopsJumps) < 1):
		await get_tree().physics_frame
	assert_bool(int(boss.DeerclopsTerrainCollisionHits) >= 1).override_failure_message(
		"Deerclops did not collide with the placed voxel wall").is_true()
	assert_bool(int(boss.DeerclopsJumps) >= 1).override_failure_message(
		"Deerclops did not jump when blocked by terrain").is_true()
	await _clear_boss_stuff()

	# Ground-scanned ForwardSpikes, dust, audio, screen shake, and Extra_245 fade aura.
	player.RemoveBuff("Frozen")
	boss = await _spawn_boss(world, player, Vector3(2.8, 2.8, -0.5))
	assert_object(boss).is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	boss.ForceDeerclopsFadeCharge(20.0)
	boss.ForceDeerclopsAttack("ForwardSpikes")
	await get_tree().physics_frame
	assert_bool(bool(boss.DeerclopsAuraVisible)).override_failure_message(
		"Extra_245 aura should be visible while Deerclops fade charge > 0").is_true()
	assert_str(str(boss.DeerclopsAuraSpriteName)).is_equal("Extra_245")
	assert_bool(int(boss.DeerclopsAuraFrame) >= 0 and int(boss.DeerclopsAuraFrame) < 25).is_true()

	# Raise a 2-block pillar on the spike path so the terrain scan places a spike on top of it.
	var flat := Vector3(player.global_position.x - boss.global_position.x, 0.0,
		player.global_position.z - boss.global_position.z)
	if flat.length() < 0.01:
		flat = Vector3.RIGHT
	flat = flat.normalized()
	var pillar_world: Vector3 = boss.global_position + flat * 5.0
	var pillar_local: Vector3 = terrain.to_local(pillar_world)
	var pillar_x: int = int(floor(pillar_local.x))
	var pillar_z: int = int(floor(pillar_local.z))
	var boss_ground_cell: int = int(round(ground_y / 0.5)) - 1
	tool.set_voxel(Vector3i(pillar_x, boss_ground_cell + 1, pillar_z), stone)
	tool.set_voxel(Vector3i(pillar_x, boss_ground_cell + 2, pillar_z), stone)
	var expected_pillar_y: float = terrain.to_global(Vector3(pillar_x + 0.5, boss_ground_cell + 3, pillar_z + 0.5)).y + 0.08
	deadline = Engine.get_physics_frames() + 80
	while Engine.get_physics_frames() < deadline and int(boss.DeerclopsSpikesSpawned) < 20:
		await get_tree().physics_frame
	assert_int(boss.DeerclopsSpikesSpawned).override_failure_message(
		"ForwardSpikes should spawn 20 terrain-grounded spikes").is_equal(20)
	var saw_pillar_spike := false
	var pillar_spike_y := -INF
	var expected_p: Vector3 = Vector3(pillar_x + 0.5, boss_ground_cell + 3, pillar_z + 0.5)
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p) and str(p.Kind) == "IceSpike":
			var local_p: Vector3 = terrain.to_local(p.global_position)
			if Vector2(local_p.x - expected_p.x, local_p.z - expected_p.z).length() < 1.1:
				saw_pillar_spike = true
				# Nearby spikes are 0.5m apart; the raised column's spike is the highest.
				pillar_spike_y = maxf(pillar_spike_y, p.global_position.y)
	assert_bool(saw_pillar_spike).override_failure_message(
		"ForwardSpikes did not ground-scan the raised voxel pillar").is_true()
	if saw_pillar_spike:
		assert_bool(absf(pillar_spike_y - expected_pillar_y) < 0.35).override_failure_message(
			"Spike on raised pillar should scan terrain top (got %.2f expected %.2f)" % [pillar_spike_y, expected_pillar_y]).is_true()
	assert_bool(int(boss.DeerclopsScreamCount) > 0).is_true()
	assert_bool(int(boss.DeerclopsIceSoundCount) > 0).is_true()
	assert_bool(int(boss.DeerclopsDustBurstsSpawned) > 0).is_true()
	assert_bool(int(boss.DeerclopsShakeEvents) > 0).is_true()
	boss.ForceDeerclopsFadeCharge(0.0)
	await get_tree().physics_frame
	assert_bool(bool(boss.DeerclopsAuraVisible)).is_false()
	boss.TakeDamage(13, Vector3.ZERO, 0.0, 0)
	assert_bool(int(boss.DeerclopsHitSoundCount) > 0).override_failure_message(
		"Deerclops hit should play the vanilla deerclops_hit sound").is_true()
	var sound_manager = world.SoundManagerNode
	assert_bool(str(sound_manager.LastSpatialSound).begins_with("deerclops_hit_")).override_failure_message(
		"Deerclops hit sound should resolve SoundID.DeerclopsHit variants").is_true()
	assert_float(float(sound_manager.LastPlayedVolumeScale)).is_equal_approx(0.3, 0.0001)
	assert_float(float(sound_manager.LastPlayedPitchJitter)).is_zero()
	var death_played_before := int(sound_manager.PlayedCount)
	boss.Health.Kill()
	assert_bool(int(boss.DeerclopsDeathSoundCount) > 0).override_failure_message(
		"Deerclops death should play the vanilla deerclops_death sound").is_true()
	# Specialized boss DeathSound must not be followed by generic NPC_Killed_1.
	assert_str(str(sound_manager.LastSpatialSound)).is_equal("deerclops_death")
	assert_int(int(sound_manager.PlayedCount)).is_equal(death_played_before + 1)
	await Helper.dispose_world(self, world)


func test_deerclops_pets_and_eyebrella_effects() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_boss_stuff()

	# Eye Bone -> Chester pet (Projectile_960 20-frame sheet) with open/close interaction.
	player.ClearMainInventory()
	player.GiveItem("ChesterPetItem", 1)
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(player.SpecialEquip.ChesterPetVisible).override_failure_message(
		"Eye Bone should show the Chester pet").is_true()
	assert_str(str(player.SpecialEquip.ChesterPetSpriteName)).is_equal("Projectile_960")
	assert_int(int(player.SpecialEquip.ChesterPetFrameCount)).is_equal(20)
	assert_bool(player.SpecialEquip.IsPlayerNearChester(5.0)).is_true()
	assert_bool(player.SpecialEquip.ToggleChesterOpen()).override_failure_message(
		"Chester should open when interacted with").is_true()
	assert_bool(bool(player.SpecialEquip.IsChesterOpen)).is_true()
	assert_bool(str(world.SoundManagerNode.LastSpatialSound) in ["chester_open_0", "chester_open_1"]).override_failure_message(
		"Chester open should resolve SoundID.ChesterOpen variants").is_true()
	assert_float(float(world.SoundManagerNode.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	for _i in range(16):
		await get_tree().physics_frame
	var chester_frame: int = int(player.SpecialEquip.ChesterCurrentFrame)
	assert_bool(chester_frame >= 13 and chester_frame <= 18).override_failure_message(
		"Open Chester animation should use vanilla frames 13..18 (got %d)" % chester_frame).is_true()
	assert_int(int(player.SpecialEquip.ChesterOpenCount)).is_equal(1)
	assert_bool(player.SpecialEquip.ToggleChesterOpen()).is_false()
	assert_bool(bool(player.SpecialEquip.IsChesterOpen)).is_false()
	assert_bool(str(world.SoundManagerNode.LastSpatialSound) in ["chester_close_0", "chester_close_1"]).override_failure_message(
		"Chester close should resolve SoundID.ChesterClose variants").is_true()
	assert_float(float(world.SoundManagerNode.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	for _i in range(14):
		await get_tree().physics_frame
	assert_int(int(player.SpecialEquip.ChesterCloseCount)).is_equal(1)
	player.ClearMainInventory()
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(player.SpecialEquip.ChesterPetVisible).is_false()

	# Deerclops pet item -> Projectile_958, hovering frames 13..16.
	player.ClearMainInventory()
	player.GiveItem("DeerclopsPetItem", 1)
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(player.SpecialEquip.DeerclopsPetVisible).override_failure_message(
		"Deerclops pet item should show its pet entity").is_true()
	assert_str(str(player.SpecialEquip.DeerclopsPetSpriteName)).is_equal("Projectile_958")
	assert_int(int(player.SpecialEquip.DeerclopsPetFrameCount)).is_equal(17)
	var pet_frame: int = int(player.SpecialEquip.DeerclopsPetFrame)
	assert_bool(pet_frame >= 13 and pet_frame <= 16).override_failure_message(
		"Deerclops pet hover should use vanilla frames 13..16 (got %d)" % pet_frame).is_true()
	var pet_node = player.SpecialEquip.get_node_or_null("DeerclopsPet")
	assert_object(pet_node).is_not_null()
	if pet_node != null:
		assert_bool(pet_node.global_position.distance_to(player.global_position) < 3.5).override_failure_message(
			"Deerclops pet should follow the player").is_true()
	player.ClearMainInventory()
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(player.SpecialEquip.DeerclopsPetVisible).is_false()

	# Eyebrella head armor -> 3-layer Projectile_238 cloud + forced local rain streaks.
	player.ClearMainInventory()
	player.GiveItem("Eyebrella", 1)
	assert_bool(player.EquipSelectedArmor("Eyebrella")).is_true()
	for _i in range(45):
		await get_tree().physics_frame
	assert_bool(player.SpecialEquip.EyebrellaCloudVisible).override_failure_message(
		"Eyebrella should show the vanilla rain cloud").is_true()
	assert_str(str(player.SpecialEquip.EyebrellaCloudSpriteName)).is_equal("Projectile_238")
	assert_int(int(player.SpecialEquip.EyebrellaCloudLayerCount)).is_equal(3)
	assert_bool(bool(player.SpecialEquip.EyebrellaSkyClear)).is_true()
	assert_bool(player.SpecialEquip.EyebrellaRainActive).override_failure_message(
		"Eyebrella should spawn local rain streaks under open sky").is_true()
	assert_bool(int(player.SpecialEquip.EyebrellaRainDropCount) > 0).is_true()
	assert_bool(int(player.SpecialEquip.EyebrellaRainParticlesSpawned) > 0).is_true()
	player.GiveItem("DizzyHat", 1)
	assert_bool(player.EquipSelectedArmor("DizzyHat")).is_true()
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(player.SpecialEquip.EyebrellaCloudVisible).is_false()
	assert_bool(player.SpecialEquip.EyebrellaRainActive).is_false()
	await Helper.dispose_world(self, world)


func test_radio_thing_monolith_placement_and_shader() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_boss_stuff()
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var player_local: Vector3 = terrain.to_local(player.global_position)
	var center := Vector3i(player_local.floor())
	var cell := center + Vector3i(3, 0, 0)
	tool.set_voxel(cell, 0)
	player.ClearMainInventory()
	player.GiveItem("DontStarveShaderItem", 1)
	assert_bool(player.SelectItemById("DontStarveShaderItem")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
		"Radio Thing should place as a TileID 733 monolith block").is_true()
	assert_int(player.CountInventoryItem("DontStarveShaderItem")).is_equal(0)
	assert_bool(player.SpecialEquip.RadioThingEffectActive).is_false()
	player.SpecialEquip.RefreshRadioThingMonolithsNow()
	for _i in range(3):
		await get_tree().physics_frame
	assert_int(int(player.SpecialEquip.RadioThingMonolithCount)).override_failure_message(
		"Placed Radio Thing should create a monolith view").is_equal(1)
	assert_bool(player.SpecialEquip.RadioThingEffectActive).override_failure_message(
		"Placed Radio Thing monolith should activate the sepia shader").is_true()
	assert_str(str(player.SpecialEquip.RadioThingMonolithTextureName)).is_equal("Tiles_733")
	assert_str(str(player.SpecialEquip.RadioThingShaderResourceName)).is_equal("RadioThingSepiaShader")
	assert_bool(float(player.SpecialEquip.RadioThingShaderProgress) > 0.0).is_true()
	assert_bool(bool(player.SpecialEquip.ToggleNearbyRadioThingMonolith())).is_true()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(player.SpecialEquip.RadioThingEffectActive).override_failure_message(
		"Inactive monolith toggle should disable the sepia shader").is_false()
	assert_bool(bool(player.SpecialEquip.ToggleNearbyRadioThingMonolith())).is_true()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(player.SpecialEquip.RadioThingEffectActive).is_true()
	tool.set_voxel(cell, 0)
	player.SpecialEquip.RefreshRadioThingMonolithsNow()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(int(player.SpecialEquip.RadioThingMonolithCount)).is_equal(0)
	assert_bool(player.SpecialEquip.RadioThingEffectActive).is_false()
	await Helper.dispose_world(self, world)


func test_deerclops_drop_items_behaviors() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Pew-matic Horn: consumes a bullet and fires 24-frame Projectile_968 for 20+7 damage.
	player.ClearMainInventory()
	player.GiveItem("MusketBall", 5)
	player.GiveItem("PewMaticHorn", 1)
	assert_bool(player.SelectItemById("PewMaticHorn")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("MusketBall")).override_failure_message(
		"Pew-matic Horn should consume one bullet").is_equal(4)
	var horn_shot = null
	for p in get_tree().get_nodes_in_group("ranged_projectile"):
		if is_instance_valid(p) and str(p.SpriteName) == "Projectile_968":
			horn_shot = p
	assert_object(horn_shot).override_failure_message(
		"Pew-matic Horn did not fire Projectile_968").is_not_null()
	if horn_shot != null:
		assert_int(horn_shot.SpriteFrames).is_equal(24)
		assert_int(horn_shot.Damage).is_equal(27)
		assert_object(horn_shot.get_node_or_null("BulletSprite")).is_not_null()
	await _clear_boss_stuff()

	# Weather Pain: 30 mana, Projectile_969 8-frame homing tornado, 15 pierce, armor pen 10.
	player.ClearMainInventory()
	player.ManaMax = 200
	player.Mana = 200
	player.GiveItem("WeatherPain", 1)
	assert_bool(player.SelectItemById("WeatherPain")).is_true()
	assert_int(player.GetMagicManaCost("WeatherPain")).is_equal(30)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.Mana).override_failure_message(
		"Weather Pain should cost 30 mana").is_equal(170)
	var tornado = null
	for p in get_tree().get_nodes_in_group("magic_projectile"):
		if is_instance_valid(p) and str(p.SpriteName) == "Projectile_969":
			tornado = p
	assert_object(tornado).override_failure_message(
		"Weather Pain did not fire Projectile_969").is_not_null()
	if tornado != null:
		assert_int(tornado.SpriteFrames).is_equal(8)
		assert_int(tornado.PierceRemaining).is_equal(15)
		assert_int(tornado.ArmorPenetration).is_equal(10)
		assert_bool(absf(float(tornado.HomingRange) - 12.5) < 0.05).is_true()
		assert_bool(absf(float(tornado.RepeatHitCooldownSeconds) - 25.0 / 60.0) < 0.01).is_true()
		assert_bool(absf(float(tornado.LifeSeconds) - 9.5) < 0.05).is_true()
		assert_bool(bool(tornado.HasWindLoop)).override_failure_message(
			"Weather Pain should attach the vanilla twister wind sound loop").is_true()
		assert_int(int(world.SoundManagerNode.GetActiveTrackedSoundCount(
			"DD2_BookStaffTwisterLoop"))).is_equal(1)
		assert_bool(bool(tornado.BounceOnTerrain)).is_true()
		# Place a stone wall in front of the tornado and verify solid-tile reflection * -0.75.
		var bp_terrain = world.Terrain
		var bp_tool = bp_terrain.get_voxel_tool()
		var stone_model: int = int(world.GetBlockModel("Stone"))
		var shell_cell := Vector3i(bp_terrain.to_local(player.global_position).floor()) + Vector3i(0, 4, -4)
		bp_tool.set_voxel(shell_cell, stone_model)
		var shell_world: Vector3 = bp_terrain.to_global(Vector3(shell_cell.x + 0.5, shell_cell.y + 0.5, shell_cell.z + 0.5))
		tornado.set_physics_process(true)
		tornado.global_position = shell_world + Vector3(0.0, 0.0, -0.95)
		tornado.Velocity = Vector3(0.0, 0.0, 4.0)
		var bounce_deadline: int = Engine.get_physics_frames() + 40
		while Engine.get_physics_frames() < bounce_deadline and int(tornado.TerrainBounceCount) < 1:
			await get_tree().physics_frame
		assert_int(tornado.TerrainBounceCount).override_failure_message(
			"Weather Pain tornado did not bounce off solid voxel terrain").is_equal(1)
		assert_bool(float(tornado.Velocity.z) < -1.5).override_failure_message(
			"Weather Pain bounce should reflect Z at roughly -0.75x (got %.2f)" % float(tornado.Velocity.z)).is_true()
		var saw_weather_dust := false
		for node in get_tree().get_nodes_in_group("deerclops_dust"):
			if is_instance_valid(node):
				saw_weather_dust = true
				break
		assert_bool(saw_weather_dust).override_failure_message(
			"Weather Pain bounce should spawn dust burst").is_true()
		bp_tool.set_voxel(shell_cell, 0)
		# Owner follow/condition removes the tracked loop after the projectile is freed.
		tornado.queue_free()
		await get_tree().process_frame
		await get_tree().process_frame
		assert_int(int(world.SoundManagerNode.GetActiveTrackedSoundCount(
			"DD2_BookStaffTwisterLoop"))).is_equal(0)
	await _clear_boss_stuff()

	# Houndius Shootius: sentry with 3-piece Projectile_966 visual, fires Projectile_967
	# after vanilla 120-tick first delay and damages a nearby hostile for 24 summon damage.
	player.ClearMainInventory()
	player.GiveItem("HoundiusShootius", 1)
	assert_bool(player.SelectItemById("HoundiusShootius")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.ActiveSentryCount).is_equal(1)
	var sentry = null
	for s in get_tree().get_nodes_in_group("player_sentry"):
		if is_instance_valid(s) and str(s.SentryKind) == "HoundiusShootius":
			sentry = s
	assert_object(sentry).override_failure_message(
		"Houndius Shootius did not summon its sentry").is_not_null()
	if sentry != null:
		assert_str(sentry.ItemId).is_equal("HoundiusShootius")
		assert_int(sentry.BaseDamage).is_equal(24)
		assert_bool(sentry.HoundiusOrbWorldPosition.distance_to(sentry.global_position + Vector3(0.0, 1.72, 0.0)) < 0.3).is_true()
		assert_bool(sentry.HoundiusPupilWorldPosition.distance_to(sentry.HoundiusOrbWorldPosition) < 0.6).is_true()
		var visual = sentry.get_node_or_null("HoundiusVisual")
		assert_object(visual).override_failure_message(
			"Houndius Shootius should build its Projectile_966 base/orb/pupil visual").is_not_null()
		if visual != null:
			assert_object(visual.get_node_or_null("HoundiusBase")).is_not_null()
			assert_object(visual.get_node_or_null("HoundiusOrb")).is_not_null()
			assert_object(visual.get_node_or_null("HoundiusPupil")).is_not_null()
		var target = world.SpawnManager.SpawnBossAt("Deerclops",
			sentry.global_position + Vector3(0.0, 0.0, 9.0))
		assert_object(target).is_not_null()
		if target != null:
			await get_tree().physics_frame
			target.set_physics_process(false)
			var target_hp: int = int(target.Health.CurrentHealth)
			var saw_blast := false
			var deadline: int = Engine.get_physics_frames() + 190
			while Engine.get_physics_frames() < deadline and not saw_blast:
				for p in get_tree().get_nodes_in_group("magic_projectile"):
					if is_instance_valid(p) and str(p.SpriteName) == "Projectile_967":
						saw_blast = true
						assert_int(p.SpriteFrames).is_equal(8)
						assert_int(p.Damage).is_equal(24)
						break
				if not saw_blast:
					await get_tree().physics_frame
			assert_bool(saw_blast).override_failure_message(
				"Houndius Shootius did not fire Projectile_967").is_true()
			deadline = Engine.get_physics_frames() + 70
			while Engine.get_physics_frames() < deadline and int(target.Health.CurrentHealth) >= target_hp:
				await get_tree().physics_frame
			assert_bool(int(target.Health.CurrentHealth) < target_hp).override_failure_message(
				"Houndius blast did not damage its target").is_true()
			assert_int(sentry.HoundiusBlastsFired).override_failure_message(
				"Houndius Shootius should have fired one Projectile_967 blast").is_equal(1)
			assert_bool(int(sentry.HoundiusSoundCount) >= 1).override_failure_message(
				"Houndius Shootius should play fire/impact audio").is_true()
			assert_bool(int(sentry.HoundiusDustBurstsSpawned) >= 1).override_failure_message(
				"Houndius Shootius should spawn launch dust").is_true()
			var saw_houndius_dust := false
			for node in get_tree().get_nodes_in_group("houndius_dust"):
				if is_instance_valid(node):
					saw_houndius_dust = true
					break
			assert_bool(saw_houndius_dust).override_failure_message(
				"Houndius projectile should leave trail/impact dust bursts").is_true()
	await _clear_boss_stuff()

	# Bone Helm: accessory spawns Projectile 964 shadow hands (18 dmg, 3 pierce, 20 armor pen).
	player.ClearMainInventory()
	player.GiveItem("BoneHelm", 1)
	assert_bool(player.EquipAccessory("BoneHelm")).is_true()
	var bone_target = world.SpawnManager.SpawnBossAt("Deerclops",
		player.global_position + Vector3(0.0, 1.4, -6.0))
	assert_object(bone_target).is_not_null()
	if bone_target != null:
		await get_tree().physics_frame
		bone_target.set_physics_process(false)
		var deadline_proc: int = Engine.get_process_frames() + 15
		while Engine.get_process_frames() < deadline_proc and int(player.BoneHelmShadowHandsSpawned) < 1:
			await get_tree().process_frame
		assert_bool(int(player.BoneHelmShadowHandsSpawned) >= 1).override_failure_message(
			"Bone Helm did not spawn a shadow hand").is_true()
		var hand = null
		for node in get_tree().get_nodes_in_group("bone_helm_shadow_hand"):
			if is_instance_valid(node):
				hand = node
				break
		assert_object(hand).override_failure_message(
			"Bone Helm shadow hand node missing").is_not_null()
		if hand != null:
			assert_int(hand.Damage).is_equal(18)
			assert_int(int(hand.PierceRemaining) + int(hand.HitsLanded)).is_equal(3)
			assert_int(hand.ArmorPenetration).is_equal(20)
			var deadline: int = Engine.get_physics_frames() + 140
			while Engine.get_physics_frames() < deadline and int(bone_target.Health.CurrentHealth) >= int(bone_target.Health.MaxHealth):
				await get_tree().physics_frame
			assert_bool(int(bone_target.Health.CurrentHealth) < int(bone_target.Health.MaxHealth)).override_failure_message(
				"Bone Helm shadow hand did not collide with its target").is_true()
	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)
