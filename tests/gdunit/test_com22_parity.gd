class_name TestCom22Parity
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-22:
# - Blood Moon fishing enemies (NPC 586/587/619/620/621-623/618) spawn from reeling
#   water during the event with authentic stats, sprites, frame counts, audio and drops.
# - Dreadnautilus AI_117 Projectile 814 barrage, three Blood Squid helpers, charge,
#   achievement DEFEAT_DREADNAUTILUS and drop rules.
# - Betsy's Egg (Item 4817) summons Projectile 901 12-frame pet; Flying Dragon / Aerial Bane
#   weapon details (Projectile 684 1 s arc, Projectile 710 5-shard downward split + trail).
# - Bestiary entries, new drop item icons/names, achievements and localized combat text.

const DROP_ITEMS := {
	"ChumBucket": 4608, "VampireFrogStaff": 4273, "BloodRainBow": 4381,
	"BloodFishingRod": 4325, "MoneyTrough": 3213, "SharpTears": 4270,
	"BloodHamaxe": 4317, "DripplerFlail": 4272, "SanguineStaff": 4269,
	"BloodMoonMonolith": 4054, "BloodMoonStarter": 4271,
}

const BESTIARY_KEYS := [
	"ZombieMerman", "EyeballFlyingFish", "BloodSquid", "GoblinShark",
	"BloodEelHead", "BloodNautilus",
]


func _spawn_world() -> Array:
	var world := Helper.spawn_world(self)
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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMoonPhaseForTest(2)
	world.WorldEvents.set_process(false)
	return [world, player]


func _nodes(group: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			out.append(node)
	return out


func _clear_groups(groups: Array) -> void:
	for group in groups:
		for node in get_tree().get_nodes_in_group(str(group)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _find_enemy(npc_id: int) -> Node:
	for node in _nodes("blood_moon_enemy"):
		if int(node.NpcId) == npc_id:
			return node
	return null


func _drop_total(item_id: String) -> int:
	var total := 0
	for node in _nodes("dropped_item"):
		if str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total


func _has_projectile(sprite: String, group: String = "blood_moon_projectile") -> bool:
	for node in _nodes(group):
		if str(node.get("SpriteName")) == sprite:
			return true
	return false


func test_blood_moon_fishing_spawn_rules_and_enemy_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var fishing = world.Fishing
	var base: Vector3 = player.global_position + Vector3(0.0, 0.2, -3.0)

	# Reeling water during Blood Moon with a 1/6 enemy roll surfaces the chosen enemy,
	# consumes the catch (no fish item), and records telemetry.
	player.ClearMainInventory()
	events.StartBloodMoon()
	assert_bool(bool(events.IsBloodMoon)).is_true()
	fishing.EnemyChanceRollOverrideForTest = 0
	fishing.EnemyChoiceOverrideForTest = 586
	fishing.ArmCastForTest(base)
	assert_bool(fishing.ReelIn(player)).is_true()
	assert_int(int(fishing.BloodMoonEnemiesSpawned)).is_equal(1)
	assert_int(int(fishing.LastBloodMoonEnemyNpcId)).is_equal(586)
	assert_int(player.CountInventoryItem("Bass") + player.CountInventoryItem("WoodenCrate") +
		player.CountInventoryItem("GoldenCrate")).is_equal(0)
	var surfaced := _find_enemy(586)
	assert_object(surfaced).override_failure_message(
		"Blood Moon fishing should spawn Zombie Merman 586").is_not_null()
	if surfaced != null:
		assert_bool(surfaced.is_in_group("enemy")).is_true()
		surfaced.set_physics_process(false)

	# Non-zero 1/6 roll falls back to the normal fish/crate reward without spawning.
	player.ClearMainInventory()
	fishing.EnemyChanceRollOverrideForTest = 1
	fishing.SetRollQueueForTest([1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.ArmCastForTest(base)
	assert_bool(fishing.ReelIn(player)).is_true()
	assert_int(int(fishing.BloodMoonEnemiesSpawned)).is_equal(1)
	assert_int(player.CountInventoryItem("Bass") + player.CountInventoryItem("WoodenCrate") +
		player.CountInventoryItem("GoldenCrate")).is_equal(1)

	# Lava / Honey never surface fishing enemies even during Blood Moon.
	for fluid in [2, 3]:
		fishing.EnemyChanceRollOverrideForTest = 0
		fishing.EnemyChoiceOverrideForTest = 620
		fishing.SetRollQueueForTest([1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
		fishing.ArmCastWithFluidForTest(base, fluid)
		player.ClearMainInventory()
		assert_bool(fishing.ReelIn(player)).is_true()
		assert_int(int(fishing.BloodMoonEnemiesSpawned)).is_equal(1)

	# Non-Blood-Moon water rejects even a forced 0 roll.
	events.EndBloodMoon()
	fishing.EnemyChanceRollOverrideForTest = 0
	fishing.EnemyChoiceOverrideForTest = 586
	fishing.SetRollQueueForTest([1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.ArmCastForTest(base)
	player.ClearMainInventory()
	assert_bool(fishing.ReelIn(player)).is_true()
	assert_int(int(fishing.BloodMoonEnemiesSpawned)).is_equal(1)
	fishing.EnemyChanceRollOverrideForTest = -1
	fishing.EnemyChoiceOverrideForTest = -1
	fishing.SetRollQueueForTest([])

	await _clear_groups(["blood_moon_enemy", "blood_moon_enemy_dust", "dropped_item"])

	# Authentic Classic stats / sheet frames for all six fishing enemy types.
	var rows := [
		[586, 400, 20, 40, "NPC_586", 14, 0],
		[587, 300, 18, 35, "NPC_587", 4, 0],
		[619, 750, 16, 60, "NPC_619", 6, 0],
		[620, 5000, 30, 70, "NPC_620", 21, 0],
		[621, 6000, 0, 90, "NPC_621", 1, 16],
		[618, 7000, 24, 55, "NPC_618", 4, 0],
	]
	for row in rows:
		var npc_id := int(row[0])
		var enemy = events.SpawnBloodMoonFishingEnemyForTest(
			npc_id, base + Vector3(float(npc_id % 5) * 1.1, 0.1, float(npc_id % 3)))
		assert_object(enemy).override_failure_message(
			"Failed to spawn Blood Moon enemy %d" % npc_id).is_not_null()
		if enemy == null:
			continue
		enemy.set_physics_process(false)
		assert_int(int(enemy.NpcId)).is_equal(npc_id)
		assert_int(int(enemy.Health.MaxHealth)).override_failure_message(
			"HP mismatch for NPC %d" % npc_id).is_equal(int(row[1]))
		assert_int(int(enemy.Health.Defense)).is_equal(int(row[2]))
		assert_int(int(enemy.ContactDamage)).is_equal(int(row[3]))
		var sprite = enemy.get_node("Hd2dSprite")
		assert_str(str(sprite.SpriteName)).is_equal(str(row[4]))
		assert_int(int(sprite.TotalFrames)).is_equal(int(row[5]))
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % str(row[4]))).is_true()
		assert_int(int(enemy.EelSegmentCount)).is_equal(int(row[6]))
		if npc_id == 621:
			assert_int(enemy.get_child_count()).is_greater_equal(17) # root + health + collider + head + 16 segments? at least segments
			assert_bool(enemy.has_node("EelBody_0")).is_true()
			assert_str(str(enemy.get_node("EelBody_0").SpriteName)).is_equal("NPC_622")
			assert_str(str(enemy.get_node("EelTail").SpriteName)).is_equal("NPC_623")
		if npc_id == 618:
			assert_bool(bool(enemy.IsDreadnautilus)).is_true()
			assert_int(int(enemy.AIStateCode)).is_equal(-1)
		enemy.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)


func test_blood_moon_enemy_ai_audio_and_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var base: Vector3 = player.global_position + Vector3(0.0, 0.25, -3.0)

	# NPC 586 Zombie Merman: leap attack, hurt/death sounds and all vanilla drops.
	var merman = events.SpawnBloodMoonFishingEnemyForTest(586, base + Vector3(1.6, 0.1, 0.0))
	assert_object(merman).is_not_null()
	if merman != null:
		merman.DropRollOverrideForTest = 0
		await get_tree().physics_frame
		merman.ForceAttackNowForTest()
		assert_str(str(merman.LastAttackName)).is_equal("ZombieMermanLeap")
		assert_int(int(merman.AttackCount)).is_greater_equal(1)
		assert_int(int(merman.AttackSoundCount)).is_greater_equal(1)
		merman.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		assert_int(int(merman.HurtSoundCount)).is_greater_equal(1)
		assert_bool(bool(merman.HasBloodMoonAudio)).is_true()
		assert_bool(int(merman.DustBurstsSpawned) >= 1).is_true()
		merman.Health.Kill()
		assert_int(int(merman.DeathSoundCount)).is_equal(1)
	await get_tree().process_frame
	assert_int(_drop_total("ChumBucket")).override_failure_message(
		"Zombie Merman should drop Chum Bucket").is_equal(4)
	for item_id in ["VampireFrogStaff", "BloodRainBow", "BloodFishingRod", "MoneyTrough", "BloodMoonStarter"]:
		assert_int(_drop_total(item_id)).override_failure_message(
			"Zombie Merman missing drop " + item_id).is_equal(1)
	await _clear_groups(["blood_moon_enemy", "blood_moon_enemy_dust", "dropped_item"])

	# NPC 620 Hemogoblin Shark: leap + Projectile 811 shot with DD2 Drakin audio cues.
	var shark = events.SpawnBloodMoonFishingEnemyForTest(620, base + Vector3(2.0, 0.1, 0.0))
	assert_object(shark).is_not_null()
	if shark != null:
		shark.DropRollOverrideForTest = 0
		for _i in range(180):
			await get_tree().physics_frame
			if int(shark.BloodShotsFiredCount) >= 1:
				break
		assert_int(int(shark.BloodShotsFiredCount)).override_failure_message(
			"Hemogoblin Shark should fire Projectile 811").is_greater_equal(1)
		assert_str(str(shark.LastAttackName)).is_equal("HemogoblinShot")
		assert_int(int(shark.AttackSoundCount)).is_greater_equal(2)
		assert_bool(_has_projectile("Projectile_811")).override_failure_message(
			"Shark projectile should use Projectile_811").is_true()
		shark.set_physics_process(false)
		var shark_death_played_before := int(world.SoundManagerNode.PlayedCount)
		shark.Health.Kill()
		assert_bool(str(world.SoundManagerNode.LastSpatialSound).begins_with(
			"dd2_drakin_death_")).is_true()
		assert_int(int(world.SoundManagerNode.PlayedCount)).is_equal(
			shark_death_played_before + 1)
	await get_tree().process_frame
	assert_int(_drop_total("ChumBucket")).is_equal(7)
	for item_id in ["SharpTears", "BloodHamaxe", "BloodMoonStarter"]:
		assert_int(_drop_total(item_id)).override_failure_message(
			"Hemogoblin Shark missing drop " + item_id).is_equal(1)
	await _clear_groups(["blood_moon_enemy", "blood_moon_enemy_dust", "blood_moon_projectile", "dropped_item"])

	# NPC 619 Blood Squid: forced shot uses Projectile 811, then dies silently without drops.
	var squid = events.SpawnBloodMoonFishingEnemyForTest(619, base + Vector3(0.0, 2.5, -1.0))
	assert_object(squid).is_not_null()
	if squid != null:
		squid.set_physics_process(false)
		squid.ForceAttackNowForTest()
		assert_int(int(squid.BloodShotsFiredCount)).is_equal(1)
		assert_bool(_has_projectile("Projectile_811")).is_true()
		squid.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		assert_int(int(squid.HurtSoundCount)).is_greater_equal(1)
		squid.Health.Kill()
		assert_int(int(squid.DeathSoundCount)).is_equal(1)
	await get_tree().process_frame
	assert_int(_nodes("dropped_item").size()).is_equal(0)
	await _clear_groups(["blood_moon_enemy", "blood_moon_enemy_dust", "blood_moon_projectile", "dropped_item"])

	# NPC 621 Blood Eel head: 16 visual body/tail segments, drop table on head death.
	var eel = events.SpawnBloodMoonFishingEnemyForTest(621, base + Vector3(1.0, 2.0, -1.0))
	assert_object(eel).is_not_null()
	if eel != null:
		eel.set_physics_process(false)
		eel.DropRollOverrideForTest = 0
		assert_int(int(eel.EelSegmentCount)).is_equal(16)
		assert_bool(eel.IsBloodEelHead).is_true()
		eel.TakeDamage(1, Vector3.ZERO, 0.0, 0)
		assert_int(int(eel.HurtSoundCount)).is_greater_equal(1)
		eel.Health.Kill()
		assert_int(int(eel.DeathSoundCount)).is_equal(1)
	await get_tree().process_frame
	assert_int(_drop_total("ChumBucket")).is_equal(7)
	for item_id in ["DripplerFlail", "BloodHamaxe", "BloodMoonStarter"]:
		assert_int(_drop_total(item_id)).override_failure_message(
			"Blood Eel missing drop " + item_id).is_equal(1)
	await _clear_groups(["blood_moon_enemy", "blood_moon_enemy_dust", "dropped_item"])

	# NPC 618 Dreadnautilus: AI_117 barrage + call for help + charge, achievement and drops.
	var dread = events.SpawnBloodMoonFishingEnemyForTest(618, base + Vector3(3.0, 2.4, -3.0))
	assert_object(dread).is_not_null()
	if dread != null:
		dread.ForceDreadnautilusAttackForTest("Barrage")
		assert_int(int(dread.AIStateCode)).is_equal(2)
		assert_str(str(dread.LastAttackName)).is_equal("BloodBarrage")
		assert_int(int(dread.AttackSoundCount)).is_greater_equal(1)
		for _i in range(160):
			await get_tree().physics_frame
			if int(dread.BloodShotsFiredCount) >= 5:
				break
		assert_int(int(dread.BloodShotsFiredCount)).override_failure_message(
			"Dreadnautilus barrage did not fire Projectile 814").is_greater_equal(5)
		assert_bool(_has_projectile("Projectile_814")).override_failure_message(
			"Dreadnautilus barrage should use Projectile_814").is_true()
		assert_bool(int(dread.DustBurstsSpawned) >= 1).is_true()
		await _clear_groups(["blood_moon_projectile", "blood_moon_enemy_dust"])

		dread.set_physics_process(false)
		dread.set_physics_process(true)
		dread.ForceDreadnautilusAttackForTest("Summon")
		assert_int(int(dread.AIStateCode)).is_equal(3)
		for _i in range(150):
			await get_tree().physics_frame
			if int(dread.DreadnautilusSquidsSummoned) >= 3:
				break
		assert_int(int(dread.DreadnautilusSquidsSummoned)).override_failure_message(
			"Dreadnautilus should call up to 3 Blood Squids").is_equal(3)
		var squid_count := 0
		for node in _nodes("blood_moon_enemy"):
			if is_instance_valid(node) and int(node.NpcId) == 619:
				squid_count += 1
				node.set_physics_process(false)
		assert_int(squid_count).is_equal(3)
		await _clear_groups(["blood_moon_projectile"])

		# Exact AI_117: 90-tick windup (Item172 cue at tick 90) then the
		# 16 px/tick dash begins on tick 91; keep the target >150 px away.
		dread.TeleportAi117ForTest(player.global_position + Vector3(0.0, 8.0, 0.0))
		var sounds_before := int(dread.AttackSoundCount)
		dread.ForceDreadnautilusAttackForTest("Charge")
		assert_int(int(dread.AIStateCode)).is_equal(1)
		for _i in range(130):
			await get_tree().physics_frame
			if int(dread.AttackSoundCount) > sounds_before and dread.velocity.length() > 5.0:
				break
		assert_int(int(dread.AttackSoundCount)).override_failure_message(
			"Dreadnautilus charge should play Item 172 cue").is_greater(sounds_before)
		assert_bool(dread.velocity.length() > 5.0).is_true()

		# Kill Dreadnautilus with forced drops: guaranteed Sanguine Staff / Bloody Tear,
		# Chum Bucket 7-10, Blood Moon Monolith 1/10 and DEFEAT_DREADNAUTILUS.
		await _clear_groups(["blood_moon_enemy", "blood_moon_projectile", "blood_moon_enemy_dust", "dropped_item"])
		var boss = events.SpawnBloodMoonFishingEnemyForTest(618, base + Vector3(2.0, 2.2, -3.0))
		assert_object(boss).is_not_null()
		if boss != null:
			boss.set_physics_process(false)
			boss.DropRollOverrideForTest = 0
			boss.Health.Kill()
			assert_bool(player.IsAchievementUnlocked("DEFEAT_DREADNAUTILUS")).override_failure_message(
				"Killing Dreadnautilus must unlock DEFEAT_DREADNAUTILUS").is_true()
	await get_tree().process_frame
	assert_int(_drop_total("ChumBucket")).is_equal(7)
	for item_id in ["SanguineStaff", "BloodMoonMonolith", "BloodMoonStarter"]:
		assert_int(_drop_total(item_id)).override_failure_message(
			"Dreadnautilus missing drop " + item_id).is_equal(1)
	await _clear_groups(["blood_moon_enemy", "blood_moon_enemy_dust", "blood_moon_projectile", "dropped_item"])
	await Helper.dispose_world(self, world)


func test_betsy_pet_and_weapon_details() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base: Vector3 = player.global_position

	# Betsy's Egg (Item 4817) summons Itsy Betsy: Projectile 901, 12 frames of 58x46.
	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_901.png")).is_true()
	player.ClearMainInventory()
	player.GiveItem("DD2BetsyPetItem", 1)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var spec = player.SpecialEquip
	assert_bool(bool(spec.BetsyPetVisible)).override_failure_message(
		"DD2BetsyPetItem should show Betsy pet").is_true()
	assert_str(str(spec.BetsyPetSpriteName)).is_equal("Projectile_901")
	assert_int(int(spec.BetsyPetFrameCount)).is_equal(12)
	var first_frame := int(spec.BetsyPetFrame)
	var frame_changed := false
	for _i in range(20):
		await get_tree().physics_frame
		if int(spec.BetsyPetFrame) != first_frame:
			frame_changed = true
			break
	assert_bool(frame_changed).override_failure_message(
		"Betsy pet should animate across its 12-frame sheet").is_true()
	player.ClearMainInventory()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(spec.BetsyPetVisible)).override_failure_message(
		"Betsy pet should hide when item is removed").is_false()

	# Flying Dragon: 180 damage Projectile 684 melee arc, 1 s lifetime, trail and DD2 slash SFX.
	player.ClearMainInventory()
	player.GiveItem("DD2SquireBetsySword", 1)
	assert_bool(player.SelectItemById("DD2SquireBetsySword")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var slash := []
	for node in _nodes("magic_projectile"):
		if str(node.get("SpriteName")) == "Projectile_684":
			slash.append(node)
	assert_int(slash.size()).is_equal(1)
	if slash.size() == 1:
		var sweep = slash[0]
		assert_int(int(sweep.Damage)).is_equal(180)
		assert_int(int(sweep.Kind)).is_equal(0) # DamageType.Melee
		assert_int(int(sweep.PierceRemaining)).is_equal(5)
		assert_bool(absf(float(sweep.LifeSeconds) - 1.0) <= 0.01).override_failure_message(
			"Flying Dragon Projectile 684 should live 1.0 s").is_true()
		assert_bool(bool(sweep.SpawnSoundPlayed)).is_true()
		assert_bool(sweep.TrailColor.a > 0.0).is_true()
		for _i in range(12):
			await get_tree().physics_frame
			if int(sweep.TrailDustParticlesSpawned) >= 1:
				break
		assert_int(int(sweep.TrailDustParticlesSpawned)).override_failure_message(
			"Flying Dragon arc should emit trail dust").is_greater_equal(1)
		assert_bool(_nodes("magic_projectile_trail").size() >= 1).is_true()
	await _clear_groups(["magic_projectile", "magic_projectile_trail", "boss", "boss_minion"])

	# Aerial Bane: 6 Projectile 710 arrows, gravity delay/trail/impact dust/Item 14,
	# 5 downward-fan shards with 90-degree spread on hit and 1.5x airborne damage.
	player.ClearMainInventory()
	player.GiveItem("WoodenArrow", 5)
	player.GiveItem("DD2BetsyBow", 1)
	assert_bool(player.SelectItemById("DD2BetsyBow")).is_true()
	var camera = get_viewport().get_camera_3d()
	var forward := -Vector3(camera.global_basis.z)
	var target_pos: Vector3 = camera.global_position + forward * 9.5
	var target = world.SpawnManager.SpawnBossAt("Betsy", target_pos)
	assert_object(target).override_failure_message(
		"Could not spawn Aerial Bane target").is_not_null()
	if target != null:
		target.set_physics_process(false)
	player.UseSelectedItem()
	var arrows := []
	for node in _nodes("magic_projectile"):
		if str(node.get("SpriteName")) == "Projectile_710" and not bool(node.get("IsAerialBaneShrapnel")):
			arrows.append(node)
	assert_int(arrows.size()).override_failure_message(
		"Aerial Bane should fire 6 Projectile 710 arrows").is_equal(6)
	if arrows.size() == 6:
		var arrow = arrows[0]
		var arrow_damage := int(arrow.Damage)
		assert_bool(arrow_damage == 43 or arrow_damage == 86).override_failure_message(
			"Aerial Bane arrow damage should be 43 (or 86 crit), got %d" % arrow_damage).is_true()
		assert_int(int(arrow.SplitOnHitCount)).is_equal(5)
		assert_int(int(arrow.PierceRemaining)).is_equal(1)
		assert_bool(absf(float(arrow.AirborneDamageMultiplier) - 1.5) <= 0.01).is_true()
		assert_bool(float(arrow.GravityDelaySeconds) > 0.0).is_true()
		assert_str(str(arrow.ImpactSoundName)).is_equal("Item_14")
		assert_int(int(arrow.ImpactDustCount)).is_equal(10)
		assert_bool(arrow.TrailColor.a > 0.0).is_true()

	var max_shards := 0
	var all_shards_downward := true
	for _i in range(120):
		await get_tree().physics_frame
		var shards := []
		for node in _nodes("magic_projectile"):
			if bool(node.get("IsAerialBaneShrapnel")):
				shards.append(node)
		if shards.size() > max_shards:
			max_shards = shards.size()
		for shard in shards:
			if shard.Velocity.y >= -0.1:
				all_shards_downward = false
		if max_shards >= 5:
			break
	assert_int(max_shards).override_failure_message(
		"Aerial Bane arrow hit should split into 5 Projectile 710 shards").is_greater_equal(5)
	assert_int(max_shards % 5).is_equal(0)
	assert_bool(all_shards_downward).override_failure_message(
		"Aerial Bane shrapnel should spray downward like vanilla BetsySharpnel").is_true()
	await _clear_groups(["magic_projectile", "magic_projectile_trail", "boss", "boss_minion"])
	await Helper.dispose_world(self, world)


func test_bestiary_items_achievements_and_localization() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Node = world.get_node("MainGameUI")

	# Bestiary panel registers all six Blood Moon fishing enemy entries with icons.
	for key in BESTIARY_KEYS:
		var entry := ui.find_child("Entry_" + str(key), true, false)
		assert_object(entry).override_failure_message(
			"Bestiary missing entry " + str(key)).is_not_null()
		if entry != null:
			var icon = entry.get_node_or_null("Icon")
			assert_object(icon).is_not_null()
			assert_object(icon.texture).is_not_null()

	# New drop items are registered, have vanilla icons, and resolve localized names.
	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for item_id in DROP_ITEMS.keys():
			var name_key := "Items.ItemName." + str(item_id)
			assert_bool(TranslationServer.translate(name_key) != name_key).override_failure_message(
				"Missing %s item localization for %s" % [locale, item_id]).is_true()
		for key in BESTIARY_KEYS:
			var npc_key := "NPCs.NPCName." + str(key)
			assert_bool(TranslationServer.translate(npc_key) != npc_key).override_failure_message(
				"Missing %s NPC localization for %s" % [locale, key]).is_true()
		for achievement in ["DEFEAT_DREADNAUTILUS", "DEFEAT_OLD_ONES_ARMY_TIER3"]:
			for suffix in ["Name", "Description"]:
				var ach_key := "Main.Terraria3D.Achievement.%s.%s" % [achievement, suffix]
				assert_bool(TranslationServer.translate(ach_key) != ach_key).override_failure_message(
					"Missing %s achievement localization for %s" % [locale, ach_key]).is_true()
	TranslationServer.set_locale(previous_locale)
	for item_id in DROP_ITEMS.keys():
		var path := "res://resources/images/Item_%d.png" % int(DROP_ITEMS[item_id])
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing drop icon " + path).is_true()
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(player.CountInventoryItem(str(item_id))).override_failure_message(
			"Drop item not registered: " + str(item_id)).is_equal(1)

	# Awarded sound assets for Blood Moon enemies exist locally.
	for sound_name in ["NPC_Hit_18", "NPC_Killed_21", "Item_170", "Item_172",
			"dd2_drakin_hurt_0", "dd2_drakin_death_0", "dd2_drakin_shot_0",
			"dd2_drakin_breath_in_0", "dd2_sonic_boom_blade_slash_0"]:
		assert_bool(ResourceLoader.exists("res://resources/sounds/%s.wav" % sound_name)).override_failure_message(
			"Missing sound " + sound_name).is_true()

	# Bestiary icon sanity: Dreadnautilus uses authentic NPC_618 sheet.
	var dread_entry := ui.find_child("Entry_BloodNautilus", true, false)
	if dread_entry != null:
		var icon = dread_entry.get_node_or_null("Icon")
		assert_object(icon).is_not_null()

	await Helper.dispose_world(self, world)
