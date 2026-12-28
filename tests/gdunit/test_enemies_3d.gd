extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const MODEL_DIR := "res://src/entities/enemies/models"

const BATCH_D1_ENEMIES := [
	"MotherSlime",
	"LavaSlime",
	"DungeonSlime",
	"CorruptSlime",
	"Slimer",
	"Gastropod",
	"IlluminantSlime",
	"ToxicSludge",
	"IceSlime",
	"Crimslime",
	"SpikedIceSlime",
	"SpikedJungleSlime",
	"UmbrellaSlime",
	"RainbowSlime",
	"SlimeMasked",
	"HoppinJack",
	"SlimeRibbonWhite",
	"SlimeRibbonYellow",
	"SlimeRibbonGreen",
	"SlimeRibbonRed",
	"SlimeSpiked",
	"SandSlime",
	"QueenSlimeMinionBlue",
	"QueenSlimeMinionPink",
	"QueenSlimeMinionPurple",
	"GoldenSlime",
	"ShimmerSlime",
	"BoundTownSlimeOld",
	"BoundTownSlimePurple",
	"DemonEye",
	"ServantofCthulhu",
	"WanderingEye",
	"CataractEye",
	"SleepyEye",
	"DialatedEye",
	"GreenEye",
	"PurpleEye",
	"DemonEyeOwl",
	"DemonEyeSpaceship",
]

const BATCH_D2_ENEMIES := [
	"Zombie",
	"DoctorBones",
	"TheGroom",
	"BaldZombie",
	"ZombieEskimo",
	"PincushionZombie",
	"SlimedZombie",
	"SwampZombie",
	"TwiggyZombie",
	"FemaleZombie",
	"ZombieRaincoat",
	"ZombieMushroom",
	"ZombieMushroomHat",
	"ZombieDoctor",
	"ZombieSuperman",
	"ZombiePixie",
	"ZombieXmas",
	"ZombieSweater",
	"ZombieElf",
	"ZombieElfBeard",
	"ZombieElfGirl",
	"ArmedZombie",
	"ArmedZombieEskimo",
	"ArmedZombiePincussion",
	"ArmedZombieSlimed",
	"ArmedZombieSwamp",
	"ArmedZombieTwiggy",
	"ArmedZombieCenx",
	"BloodZombie",
	"Drippler",
	"TheBride",
	"ZombieMerman",
	"TorchZombie",
	"ArmedTorchZombie",
	"MaggotZombie",
	"MossZombie",
]

const BATCH_D3_ENEMIES := [
	"GoblinPeon",
	"GoblinThief",
	"GoblinWarrior",
	"GoblinSorcerer",
	"GoblinScout",
	"GoblinArcher",
	"GoblinSummoner",
	"Skeleton",
	"UndeadMiner",
	"ArmoredSkeleton",
	"SkeletonArcher",
	"UndeadViking",
	"ArmoredViking",
	"HeadacheSkeleton",
	"MisassembledSkeleton",
	"PantlessSkeleton",
	"SkeletonTopHat",
	"SkeletonAstonaut",
	"SkeletonAlien",
	"BoneThrowingSkeleton",
	"BoneThrowingSkeleton2",
	"BoneThrowingSkeleton3",
	"BoneThrowingSkeleton4",
	"GreekSkeleton",
	"SporeSkeleton",
	"LibrarianSkeleton",
	"AngryBones",
	"AngryBonesBig",
	"AngryBonesBigMuscle",
	"AngryBonesBigHelmet",
	"DarkCaster",
	"Tim",
	"RuneWizard",
	"CursedSkull",
	"GiantCursedSkull",
	"DungeonSpirit",
]

const BATCH_D4_ENEMIES := [
	"RustyArmoredBonesAxe",
	"RustyArmoredBonesFlail",
	"RustyArmoredBonesSword",
	"RustyArmoredBonesSwordNoArmor",
	"BlueArmoredBones",
	"BlueArmoredBonesMace",
	"BlueArmoredBonesNoPants",
	"BlueArmoredBonesSword",
	"HellArmoredBones",
	"HellArmoredBonesSpikeShield",
	"HellArmoredBonesMace",
	"HellArmoredBonesSword",
	"RaggedCaster",
	"RaggedCasterOpenCoat",
	"Necromancer",
	"NecromancerArmored",
	"DiabolistRed",
	"DiabolistWhite",
	"BoneLee",
	"Paladin",
	"SkeletonSniper",
	"TacticalSkeleton",
	"SkeletonCommando",
	"CaveBat",
	"JungleBat",
	"Hellbat",
	"GiantBat",
	"IlluminantBat",
	"IceBat",
	"Lavabat",
	"GiantFlyingFox",
	"VampireBat",
	"SporeBat",
	"Harpy",
	"Vulture",
	"Raven",
]

const BATCH_D4_WINGED := [
	"CaveBat",
	"JungleBat",
	"Hellbat",
	"GiantBat",
	"IlluminantBat",
	"IceBat",
	"Lavabat",
	"GiantFlyingFox",
	"VampireBat",
	"SporeBat",
	"Harpy",
	"Vulture",
	"Raven",
]

const LIVE_SPAWN_ENEMIES := [
	"MotherSlime",
	"LavaSlime",
	"DungeonSlime",
	"CorruptSlime",
	"ToxicSludge",
	"Gastropod",
	"UmbrellaSlime",
	"RainbowSlime",
	"HoppinJack",
	"SlimeMasked",
	"SlimeRibbonRed",
	"BoundTownSlimeOld",
	"BoundTownSlimePurple",
	"DemonEye",
	"ServantofCthulhu",
	"WanderingEye",
	"CataractEye",
	"DemonEyeOwl",
	"DemonEyeSpaceship",
	"Zombie",
	"DoctorBones",
	"TheGroom",
	"TheBride",
	"ZombieEskimo",
	"ZombieRaincoat",
	"ZombieMushroom",
	"ZombieMushroomHat",
	"BloodZombie",
	"Drippler",
	"ArmedZombie",
	"TorchZombie",
	"MaggotZombie",
	"MossZombie",
	"GoblinPeon",
	"GoblinThief",
	"GoblinWarrior",
	"GoblinSorcerer",
	"GoblinScout",
	"GoblinArcher",
	"GoblinSummoner",
	"UndeadMiner",
	"ArmoredSkeleton",
	"SkeletonArcher",
	"ArmoredViking",
	"SkeletonTopHat",
	"SporeSkeleton",
	"LibrarianSkeleton",
	"AngryBones",
	"AngryBonesBigHelmet",
	"DarkCaster",
	"Tim",
	"RuneWizard",
	"CursedSkull",
	"GiantCursedSkull",
	"DungeonSpirit",
	"RustyArmoredBonesAxe",
	"RustyArmoredBonesFlail",
	"BlueArmoredBones",
	"BlueArmoredBonesNoPants",
	"HellArmoredBones",
	"HellArmoredBonesSpikeShield",
	"RaggedCaster",
	"NecromancerArmored",
	"DiabolistRed",
	"BoneLee",
	"Paladin",
	"SkeletonSniper",
	"TacticalSkeleton",
	"SkeletonCommando",
	"JungleBat",
	"Hellbat",
	"IceBat",
	"Lavabat",
	"GiantFlyingFox",
	"VampireBat",
	"SporeBat",
	"Vulture",
	"Raven",
	# Batch D5-D12 highlights across biomes, events, Lunar & worms
	"Demon",
	"VoodooDemon",
	"RedDevil",
	"EaterOfSouls",
	"FaceMonster",
	"Pixie",
	"Unicorn",
	"ChaosElemental",
	"EnchantedSword",
	"Wraith",
	"Reaper",
	"Mummy",
	"BigMimicCorruption",
	"GiantFungiBulb",
	"BlackRecluse",
	"Medusa",
	"RockGolem",
	"GraniteGolem",
	"HornetFatty",
	"MossHornet",
	"IceGolem",
	"PigronHallow",
	"AngryNimbus",
	"Orca",
	"Gnome",
	"WalkingAntlion",
	"FlyingAntlion",
	"DesertDjinn",
	"SandElemental",
	"Werewolf",
	"Clown",
	"TargetDummy",
	"Vampire",
	"Frankenstein",
	"Eyezor",
	"DeadlySphere",
	"SolarFlare",
	"SolarGoop",
	"CultistArcherBlue",
	"CultistTablet",
	"WyvernHead",
	"BoneSerpentHead",
	"BlazingWheel",
	"Sharkron",
	"ShadowFlameApparition",
]

func _assert_enemy_models(names: Array, check_winged: bool = false) -> void:
	for name in names:
		var path := "%s/%s.scn" % [MODEL_DIR, name]
		assert_bool(ResourceLoader.exists(path)).override_failure_message(name).is_true()
		var ps: PackedScene = load(path)
		assert_object(ps).override_failure_message(name).is_not_null()
		var inst: Node3D = ps.instantiate()
		assert_object(inst).is_not_null()
		var mesh_count := 0
		for child in inst.get_children():
			if child is MeshInstance3D and child.mesh != null:
				mesh_count += 1
				assert_float(child.mesh.get_aabb().size.length()).is_greater(0.15)
		assert_int(mesh_count).override_failure_message("No mesh in " + name).is_greater(0)
		if check_winged and name in BATCH_D4_WINGED:
			for wing in ["WingL", "WingR"]:
				assert_object(inst.get_node_or_null(wing)).override_failure_message(
					"Missing %s on %s" % [wing, name]).is_not_null()
		inst.free()

func test_all_487_enemy_models_and_torchgod_load_with_valid_meshes() -> void:
	assert_int(
		BATCH_D1_ENEMIES.size() + BATCH_D2_ENEMIES.size() + BATCH_D3_ENEMIES.size() + BATCH_D4_ENEMIES.size()
	).is_equal(147)
	_assert_enemy_models(BATCH_D1_ENEMIES, false)
	_assert_enemy_models(BATCH_D2_ENEMIES, false)
	_assert_enemy_models(BATCH_D3_ENEMIES, false)
	_assert_enemy_models(BATCH_D4_ENEMIES, true)

	# Verify EVERY packed enemy .scn across all batches D1-D12 (487 enemy models + TorchGod boss)
	var all_scn: Array = []
	var dir := DirAccess.open(MODEL_DIR)
	assert_object(dir).is_not_null()
	dir.list_dir_begin()
	var fname := dir.get_next()
	while fname != "":
		if not dir.current_is_dir() and fname.ends_with(".scn"):
			all_scn.append(fname.trim_suffix(".scn"))
		fname = dir.get_next()
	dir.list_dir_end()
	all_scn.sort()
	assert_int(all_scn.size()).is_equal(487)
	_assert_enemy_models(all_scn, false)

	# Verify winged flyers across D5-D12 also carry detached WingL/WingR flapping nodes
	for flyer in [
		"Demon", "VoodooDemon", "RedDevil", "Pixie", "Moth", "Mothron", "MothronSpawn",
		"Hornet", "MossHornet", "Bee", "PigronHallow", "Parrot", "DD2WyvernT2",
		"DD2KoboldFlyerT3", "DD2LightningBugT3", "VortexHornet", "VortexHornetQueen",
		"Slimer", "QueenSlimeMinionPurple",
	]:
		var fp := "%s/%s.scn" % [MODEL_DIR, flyer]
		var fps: PackedScene = load(fp)
		var finst: Node3D = fps.instantiate()
		for wing in ["WingL", "WingR"]:
			assert_object(finst.get_node_or_null(wing)).override_failure_message(
				"Missing %s on %s" % [wing, flyer]).is_not_null()
		finst.free()

	var tg_path := "res://src/entities/bosses/models/TorchGod.scn"
	assert_bool(ResourceLoader.exists(tg_path)).is_true()
	var tg_ps: PackedScene = load(tg_path)
	var tg_inst: Node3D = tg_ps.instantiate()
	var tg_meshes := 0
	for child in tg_inst.get_children():
		if child is MeshInstance3D and child.mesh != null:
			tg_meshes += 1
			assert_float(child.mesh.get_aabb().size.length()).is_greater(0.15)
	assert_int(tg_meshes).is_greater(0)
	tg_inst.free()

func test_enemies_attach_3d_models_and_suppress_2d_quad() -> void:
	var world = Helper.spawn_world(self)
	var player = world.Player
	assert_bool(await Helper.wait_for_player_floor(self, player)).is_true()
	world.SpawnManager.SpawnTimer.stop()
	var pos: Vector3 = player.global_position + Vector3(0.0, 1.0, -4.0)

	for type_id in LIVE_SPAWN_ENEMIES:
		world.SpawnManager.SpawnMinion(type_id, pos)
		var enemy: Node = null
		for n in get_tree().get_nodes_in_group("enemy"):
			if is_instance_valid(n) and n.TypeId == type_id:
				enemy = n
				break
		assert_object(enemy).override_failure_message("Failed to spawn " + type_id).is_not_null()
		if enemy != null:
			assert_object(enemy.get_node_or_null("Enemy3dModel")).override_failure_message(
				"Missing Enemy3dModel on " + type_id).is_not_null()
			var hd = enemy.get_node_or_null("Hd2dSprite")
			if hd != null:
				var quad = hd.get_node_or_null("Hd2dQuad")
				if quad != null:
					assert_bool(quad.visible).override_failure_message(type_id).is_false()
			enemy.queue_free()
			await get_tree().process_frame

	for kind in ["Crystal", "Bouncy", "Heavenly"]:
		var minion = world.SpawnManager.SpawnQueenSlimeMinion(null, kind, pos)
		assert_object(minion).override_failure_message(kind).is_not_null()
		if minion != null:
			assert_object(minion.get_node_or_null("Enemy3dModel")).override_failure_message(
				"Missing Enemy3dModel on QueenSlimeMinion " + kind).is_not_null()
			minion.queue_free()
			await get_tree().process_frame

	# Specialized event enemy classes: Blood Moon Fishing, Mothron, Old One's Army DD2, Lunar Pillars
	for bm_id in [618, 620, 621]:
		var bm = world.WorldEvents.SpawnBloodMoonFishingEnemyForTest(bm_id, pos)
		assert_object(bm).override_failure_message("BloodMoon %d" % bm_id).is_not_null()
		if bm != null:
			assert_object(bm.get_node_or_null("Enemy3dModel")).override_failure_message(
				"Missing Enemy3dModel on BloodMoon %d" % bm_id).is_not_null()
			if bm_id == 621:
				for seg_name in ["EelBody_0", "EelBody_14", "EelTail"]:
					var seg = bm.get_node_or_null(seg_name)
					assert_object(seg).override_failure_message("Missing " + seg_name).is_not_null()
					assert_object(seg.get_node_or_null("Enemy3dModel")).override_failure_message(
						"Missing 3D model on BloodEel " + seg_name).is_not_null()
					var seg_quad = seg.get_node_or_null("Hd2dQuad")
					if seg_quad != null:
						assert_bool(seg_quad.visible).override_failure_message(seg_name).is_false()
			bm.queue_free()
			await get_tree().process_frame

	var mothron = world.WorldEvents.SpawnMothronEnemyForTest(477, pos)
	assert_object(mothron).is_not_null()
	if mothron != null:
		assert_object(mothron.get_node_or_null("Enemy3dModel")).is_not_null()
		mothron.queue_free()
		await get_tree().process_frame

	for dd2_id in [552, 568, 570, 578]:
		var dd2 = world.WorldEvents.SpawnDd2EnemyForTest(dd2_id, pos)
		assert_object(dd2).override_failure_message("DD2 %d" % dd2_id).is_not_null()
		if dd2 != null:
			assert_object(dd2.get_node_or_null("Enemy3dModel")).override_failure_message(
				"Missing Enemy3dModel on DD2 %d" % dd2_id).is_not_null()
			dd2.queue_free()
			await get_tree().process_frame

	for lunar_id in [
		"SolarSolenian", "SolarDrakanian", "SolarCrawltipede",
		"VortexRifleman", "Vortexian", "NebulaBrain", "NebulaPredictor",
		"StardustFlowInvader", "StardustStargazer", "StardustMilkywayWeaver",
	]:
		var lun = world.SpawnManager.SpawnLunarEnemy(lunar_id, pos, "")
		assert_object(lun).override_failure_message("Lunar " + lunar_id).is_not_null()
		if lun != null:
			assert_object(lun.get_node_or_null("Enemy3dModel")).override_failure_message(
				"Missing Enemy3dModel on Lunar " + lunar_id).is_not_null()
			if lunar_id in ["SolarCrawltipede", "StardustMilkywayWeaver"]:
				for t_name in ["Trail_0", "Trail_6"]:
					var tnode = lun.get_node_or_null(t_name)
					assert_object(tnode).override_failure_message(lunar_id + " " + t_name).is_not_null()
					assert_object(tnode.get_node_or_null("Enemy3dModel")).override_failure_message(
						"Missing 3D model on %s %s" % [lunar_id, t_name]).is_not_null()
					var tquad = tnode.get_node_or_null("Hd2dQuad")
					if tquad != null:
						assert_bool(tquad.visible).override_failure_message(lunar_id + " " + t_name).is_false()
			lun.queue_free()
			await get_tree().process_frame

	# Newly wired boss minions, trailing dragon segments & NPC-sprite hazards
	var wyvern = world.SpawnManager.SpawnBetsyWyvern(null, pos)
	assert_object(wyvern).is_not_null()
	if wyvern != null:
		assert_object(wyvern.get_node_or_null("Enemy3dModel")).is_not_null()
		var wquad = wyvern.get_node("Hd2dSprite").get_node_or_null("Hd2dQuad")
		if wquad != null:
			assert_bool(wquad.visible).is_false()
		wyvern.queue_free()
		await get_tree().process_frame

	var destroyer = world.SpawnManager.SpawnBossAt("TheDestroyer", pos + Vector3(0.0, 6.0, -8.0))
	var probe = world.SpawnManager.SpawnDestroyerProbe(destroyer, pos)
	assert_object(probe).is_not_null()
	if probe != null:
		assert_object(probe.get_node_or_null("Enemy3dModel")).is_not_null()
		var pquad = probe.get_node("Hd2dSprite").get_node_or_null("Hd2dQuad")
		if pquad != null:
			assert_bool(pquad.visible).is_false()
	if destroyer != null:
		destroyer.queue_free()
	await get_tree().process_frame

	var plantera = world.SpawnManager.SpawnBossAt("Plantera", pos + Vector3(0.0, 6.0, -8.0))
	var hook = world.SpawnManager.SpawnPlanteraHook(plantera, 0, pos)
	var tentacle = world.SpawnManager.SpawnPlanteraTentacle(plantera, 0, pos)
	for app in [hook, tentacle]:
		assert_object(app).is_not_null()
		if app != null:
			assert_object(app.get_node_or_null("Enemy3dModel")).is_not_null()
			var aquad = app.get_node("Hd2dSprite").get_node_or_null("Hd2dQuad")
			if aquad != null:
				assert_bool(aquad.visible).is_false()
	if plantera != null:
		plantera.queue_free()
	await get_tree().process_frame

	var cultist = world.SpawnManager.SpawnBossAt("LunaticCultist", pos + Vector3(0.0, 6.0, -8.0))
	var clone = world.SpawnManager.SpawnCultistClone(cultist, 0, pos)
	assert_object(clone).is_not_null()
	if clone != null:
		assert_object(clone.get_node_or_null("Model3D")).is_not_null()
		var cquad = clone.get_node("Hd2dSprite").get_node_or_null("Hd2dQuad")
		if cquad != null:
			assert_bool(cquad.visible).is_false()
	var dragon = world.SpawnManager.SpawnCultistDragon(cultist, pos)
	assert_object(dragon).is_not_null()
	if dragon != null:
		assert_object(dragon.get_node_or_null("Enemy3dModel")).is_not_null()
		for d_seg in ["DragonSegment_0", "DragonSegment_6", "DragonSegment_12"]:
			var dnode = dragon.get_node_or_null(d_seg)
			assert_object(dnode).is_not_null()
			assert_object(dnode.get_node_or_null("Enemy3dModel")).override_failure_message(
				"Missing 3D model on " + d_seg).is_not_null()
			var dquad = dnode.get_node_or_null("Hd2dQuad")
			if dquad != null:
				assert_bool(dquad.visible).override_failure_message(d_seg).is_false()
	if cultist != null:
		cultist.queue_free()
	await get_tree().process_frame

	var SporeScript = load("res://src/entities/bosses/PlanteraSpore.cs")
	var spore = SporeScript.new()
	spore.TargetPlayer = player
	world.add_child(spore)
	spore.global_position = pos
	var sp_sprite = spore.get_node_or_null("SporeSprite")
	assert_object(sp_sprite).is_not_null()
	assert_object(sp_sprite.get_node_or_null("Enemy3dModel")).override_failure_message(
		"Missing 3D model on PlanteraSpore").is_not_null()
	var sp_quad = sp_sprite.get_node_or_null("Hd2dQuad")
	if sp_quad != null:
		assert_bool(sp_quad.visible).is_false()
	spore.queue_free()
	await get_tree().process_frame

	var HazardScript = load("res://src/items/BossHazardProjectile.cs")
	for npc_hazard_sprite in ["NPC_522", "NPC_523", "NPC_521", "NPC_371"]:
		var hz = HazardScript.new()
		hz.SpriteName = npc_hazard_sprite
		hz.SpriteFrames = 1
		hz.DisableTerrainCollision = true
		hz.TargetPlayer = player
		world.add_child(hz)
		hz.global_position = pos
		var hs = hz.get_node_or_null("HazardSprite")
		assert_object(hs).override_failure_message(npc_hazard_sprite).is_not_null()
		assert_object(hs.get_node_or_null("Enemy3dModel")).override_failure_message(
			"Missing 3D hazard model for " + npc_hazard_sprite).is_not_null()
		var hquad = hs.get_node_or_null("Hd2dQuad")
		if hquad != null:
			assert_bool(hquad.visible).override_failure_message(npc_hazard_sprite).is_false()
		hz.queue_free()
		await get_tree().process_frame

	for grp in ["boss", "boss_minion", "boss_part", "boss_projectile"]:
		for n in get_tree().get_nodes_in_group(grp):
			if is_instance_valid(n) and not n.is_queued_for_deletion():
				n.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await Helper.dispose_world(self, world)
