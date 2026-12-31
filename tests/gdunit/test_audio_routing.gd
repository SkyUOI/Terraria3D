extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-BIOME-EVENT-SFX-WIRE:
# - resources/sounds/*.wav (863 full vanilla catalog) and resources/music/*.ogg (104) are all
#   discoverable and resolvable through SoundManager.
# - 3D positional SFX pool + player/boss auto-origin helpers and block/hit integrations.
# - Dynamic vanilla music selection (biome/day-night/depth/weather/event/invasion/boss
#   priorities, Otherworld priority crossfades, music boxes/swap deferral, silencer gain).

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player floor.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for boss in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(boss):
			boss.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	var cycle = world.DayCycleNode
	var events = world.WorldEvents
	world.SetWorldDifficulty("Classic")
	cycle.TimeFrozen = true
	cycle.SetMinutes(600.0)
	cycle.BloodMoonActive = false
	cycle.RainActive = false
	cycle.BossActive = false
	cycle.CurrentDepth = 0
	cycle.set_process(false)
	events.AutoWeatherEnabled = false
	events.set_process(false)
	events.SetRain(false)
	if bool(events.IsBloodMoon):
		events.EndBloodMoon()
	if bool(events.IsSolarEclipse):
		events.StopEclipse()
	var sm = world.SoundManagerNode
	sm.AlternateMusicRollForTest = 0
	sm.ResetAlternateMusicStateForTest(1, 4)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, cycle, events, sm]

func _read_names(dir_path: String, extension: String) -> Array:
	var out := []
	for file in DirAccess.get_files_at(dir_path):
		if file.ends_with(extension):
			out.append(file)
	out.sort()
	return out

func test_catalog_and_spatial_sfx():
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var sm = holder[4]

	var sound_files := _read_names("res://resources/sounds", ".wav")
	var music_files := _read_names("res://resources/music", ".ogg")
	assert_int(sound_files.size()).is_equal(863)
	assert_bool(bool(sm.ContainsSound("Item_166"))).override_failure_message(
		"Music box recording sound Item_166 should be imported").is_true()
	assert_int(music_files.size()).is_equal(104)
	assert_int(int(sm.SoundCatalogCount)).is_equal(sound_files.size())
	assert_int(int(sm.MusicCatalogCount)).is_equal(music_files.size())
	var sound_catalog = sm.GetSoundCatalog()
	var music_catalog = sm.GetMusicCatalog()
	assert_int(sound_catalog.size()).is_equal(sound_files.size())
	assert_int(music_catalog.size()).is_equal(music_files.size())
	for i in range(sound_files.size()):
		var base := str(sound_files[i]).get_basename()
		assert_str(str(sound_catalog[i])).override_failure_message("Sound catalog mismatch at %d" % i).is_equal(base)
		assert_bool(bool(sm.ContainsSound(base))).override_failure_message("ContainsSound false for " + base).is_true()
	for i in range(music_files.size()):
		var file_name := str(music_files[i])
		assert_str(str(music_catalog[i])).override_failure_message("Music catalog mismatch at %d" % i).is_equal(file_name)
		assert_bool(bool(sm.ContainsMusicFile(file_name))).override_failure_message("ContainsMusicFile false for " + file_name).is_true()

	# Every cue-backed music file resolves through the vanilla MusicID table.
	var resolved := {}
	for cue in range(1, 105):
		var file := str(sm.ResolveMusicCueFile(cue))
		if file == "":
			continue
		assert_bool(bool(sm.ContainsMusicFile(file))).override_failure_message("Cue %d resolved to missing %s" % [cue, file]).is_true()
		resolved[file] = true
	assert_int(resolved.size()).is_equal(104)
	assert_str(str(sm.ResolveMusicCueFile(1))).is_equal("03 Overworld Day.ogg")
	assert_str(str(sm.ResolveMusicCueFile(3))).is_equal("01 Overworld Night.ogg")
	assert_str(str(sm.ResolveMusicCueFile(24))).is_equal("Music_24.ogg")
	assert_str(str(sm.ResolveMusicCueFile(28))).is_equal("Music_28.ogg")
	assert_str(str(sm.ResolveMusicCueFile(45))).is_equal("Music_45.ogg")
	assert_str(str(sm.ResolveMusicCueFile(50))).is_equal("Music_50.ogg")
	assert_str(str(sm.ResolveMusicCueFile(62))).is_equal("Music_62.ogg")
	assert_str(str(sm.ResolveMusicCueFile(102))).is_equal("Music_102.ogg")
	assert_str(str(sm.ResolveMusicCueFile(104))).is_equal("Music_104.ogg")
	assert_str(str(sm.ResolveMusicCueFile(0))).is_equal("")
	assert_object(load("res://resources/sounds/Dig_0.wav")).is_not_null()
	assert_object(load("res://resources/music/Music_2.ogg")).is_not_null()

	# 3D spatial SFX pool: position/max distance telemetry, ring-buffer voices, wrappers.
	assert_int(int(sm.SpatialPoolSize)).is_equal(24)
	assert_float(float(sm.DefaultSpatialDistance)).is_equal(42.0)
	var root_3d: Node = sm.get_node("SpatialSfxRoot")
	assert_object(root_3d).is_not_null()
	# 24 pooled one-shot voices + 2 persistent Liquid_0/Liquid_1 loop channels.
	assert_int(root_3d.get_child_count()).is_equal(26)
	var probe_voice: AudioStreamPlayer3D = root_3d.get_child(0)
	assert_str(str(probe_voice.bus)).is_equal("Effects")
	assert_float(float(probe_voice.unit_size)).is_equal(4.0)
	assert_float(float(probe_voice.max_distance)).is_equal(42.0)
	assert_int(int(probe_voice.attenuation_model)).is_equal(0)
	var spatial_before := int(sm.SpatialPlayedCount)
	var played_before := int(sm.PlayedCount)
	var pos := Vector3(2.5, 3.25, -4.75)
	sm.PlaySound3D("Dig_0", pos, -4.0, 0.0, 25.0)
	assert_int(int(sm.SpatialPlayedCount)).is_equal(spatial_before + 1)
	assert_int(int(sm.PlayedCount)).is_equal(played_before + 1)
	assert_str(str(sm.LastSpatialSound)).is_equal("Dig_0")
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(pos))).is_true()
	assert_float(float(sm.LastSpatialMaxDistance)).is_equal(25.0)
	for _i in range(25):
		sm.PlaySound3D("Dig_1", pos + Vector3(float(_i), 0.0, 0.0), -4.0, 0.08, 0.0)
	assert_int(int(sm.SpatialPlayedCount)).is_equal(spatial_before + 26)
	assert_int(int(sm.SpatialVoiceCursor)).is_equal(2)

	# Semantic wrappers resolve explicit positions or automatic player/boss origins.
	sm.PlayNpcHit(pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Hit_1")
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(pos))).is_true()
	sm.PlayDig("Stone", pos)
	assert_bool(str(sm.LastSpatialSound).begins_with("Tink_")).is_true()
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(pos))).is_true()
	sm.PlayNpcKill(pos)
	assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Killed_1")
	sm.PlaySwing()
	var player_pos: Vector3 = world.Player.global_position
	assert_bool(str(sm.LastSpatialSound) in ["Item_1", "Item_18", "Item_19"]).override_failure_message(
		"Vanilla Item style 1 swing must resolve Item_1/18/19, got " + str(sm.LastSpatialSound)).is_true()
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(player_pos))).is_true()

	# MiningSystem block break and Entity hit/death flow into 3D SFX telemetry.
	var block := Vector3i((player_pos / 0.5).floor()) + Vector3i(2, 2, 2)
	var tool = world.Terrain.get_voxel_tool()
	for dx in 2:
		for dy in 2:
			for dz in 2:
				tool.set_voxel(block + Vector3i(dx, dy, dz), 0)
	world.Player.ClearMainInventory()
	world.Player.GiveItem("StoneBlock", 1)
	assert_bool(world.Player.SelectItemById("StoneBlock")).is_true()
	assert_bool(world.Player.PlaceSelectedBlockAt(block)).is_true()
	var spatial_before_mine := int(sm.SpatialPlayedCount)
	assert_bool(world.Player.HitVoxelWithTool(block, "CopperPickaxe")).is_false()
	assert_bool(world.Player.HitVoxelWithTool(block, "CopperPickaxe")).is_false()
	assert_bool(world.Player.HitVoxelWithTool(block, "CopperPickaxe")).is_true()
	assert_int(int(sm.SpatialPlayedCount)).is_equal(spatial_before_mine + 3)
	var expected_block_pos: Vector3 = world.Terrain.to_global(Vector3(block) + Vector3(0.5, 0.5, 0.5))
	assert_bool(str(sm.LastSpatialSound).begins_with("Tink_")).is_true()
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(expected_block_pos))).is_true()

	var spawn_pos: Vector3 = player_pos + Vector3(4.0, 1.0, 2.0)
	world.SpawnManager.SpawnMinion("GoblinPeon", spawn_pos)
	await get_tree().process_frame
	var enemy = null
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "GoblinPeon":
			enemy = node
			break
	assert_object(enemy).is_not_null()
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.velocity = Vector3.ZERO
		var spatial_before_hit := int(sm.SpatialPlayedCount)
		enemy.TakeDamage(10, Vector3.ZERO, 0.0, 0)
		assert_int(int(sm.SpatialPlayedCount)).is_equal(spatial_before_hit + 1)
		assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Hit_1")
		assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(enemy.global_position))).is_true()
		await get_tree().create_timer(0.8).timeout
		# The broken block's drop can be collected during the wait (Grab SFX),
		# so measure the lethal hit's own SFX delta.
		var spatial_before_kill := int(sm.SpatialPlayedCount)
		enemy.TakeDamage(999, Vector3.ZERO, 0.0, 0)
		var kill_delta := int(sm.SpatialPlayedCount) - spatial_before_kill
		if kill_delta == 2:
			# First kill also unlocks First Blood, whose tracked achievement_complete
			# cue follows NPC_Killed_1 (vanilla SoundID.AchievementComplete).
			assert_str(str(sm.PreviousSpatialSound)).is_equal("NPC_Killed_1")
			assert_str(str(sm.LastSpatialSound)).is_equal("achievement_complete")
		else:
			assert_str(str(sm.LastSpatialSound)).is_equal("NPC_Killed_1")
			assert_int(kill_delta).is_equal(1)

	assert_bool(bool(sm.ContainsSound("__missing_audio__"))).is_false()
	var missing_before := int(sm.SpatialMissingCount)
	sm.PlaySound3D("__missing_audio__", pos, -4.0, 0.08, 0.0)
	assert_int(int(sm.SpatialMissingCount)).is_equal(missing_before + 1)
	await Helper.dispose_world(self, world)

func test_music_routing_priority_and_crossfade():
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cycle = holder[2]
	var events = holder[3]
	var sm = holder[4]
	sm.set_process(false)
	sm.ResetMusicRouteCache()

	# Pure vanilla selection matrix.
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", ""))).is_equal(1)
	assert_int(int(sm.SelectMusicCueForTest(true, "Forest", 0, "", "", "", ""))).is_equal(3)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "rain", "", "", ""))).is_equal(19)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "storm", "", "", ""))).is_equal(52)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "windy", "", "", ""))).is_equal(44)
	assert_int(int(sm.SelectMusicCueForTest(true, "Forest", 0, "blood", "", "", ""))).is_equal(2)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "eclipse", "", "", ""))).is_equal(27)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "slime", "", "", ""))).is_equal(48)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "torch", "", "", ""))).is_equal(101)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "credits", "", "", ""))).is_equal(89)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "silence", "", "", ""))).is_equal(0)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "graveyard", "", "", ""))).is_equal(53)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "town", "", "", ""))).is_equal(46)
	assert_int(int(sm.SelectMusicCueForTest(true, "Forest", 0, "town", "", "", ""))).is_equal(47)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "town,rain", "", "", ""))).is_equal(19)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "sandstorm", "", "", ""))).is_equal(40)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "space", "", "", ""))).is_equal(42)
	assert_int(int(sm.SelectMusicCueForTest(true, "Forest", 0, "space", "", "", ""))).is_equal(15)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 3, "", "", "", ""))).is_equal(36)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 1, "", "", "", ""))).is_equal(4)
	assert_int(int(sm.SelectMusicCueForTest(false, "Aether", 2, "", "", "", ""))).is_equal(91)
	assert_int(int(sm.SelectMusicCueForTest(false, "Desert", 0, "", "", "", ""))).is_equal(21)
	assert_int(int(sm.SelectMusicCueForTest(false, "Desert", 1, "", "", "", ""))).is_equal(61)
	assert_int(int(sm.SelectMusicCueForTest(false, "Snow", 0, "", "", "", ""))).is_equal(14)
	assert_int(int(sm.SelectMusicCueForTest(false, "Snow", 1, "", "", "", ""))).is_equal(20)
	assert_int(int(sm.SelectMusicCueForTest(false, "Jungle", 0, "", "", "", ""))).is_equal(7)
	assert_int(int(sm.SelectMusicCueForTest(true, "Jungle", 0, "", "", "", ""))).is_equal(55)
	assert_int(int(sm.SelectMusicCueForTest(false, "Jungle", 2, "", "", "", ""))).is_equal(54)
	assert_int(int(sm.SelectMusicCueForTest(false, "Corruption", 0, "", "", "", ""))).is_equal(8)
	assert_int(int(sm.SelectMusicCueForTest(false, "Corruption", 1, "", "", "", ""))).is_equal(10)
	assert_int(int(sm.SelectMusicCueForTest(false, "Crimson", 0, "", "", "", ""))).is_equal(16)
	assert_int(int(sm.SelectMusicCueForTest(false, "Crimson", 1, "", "", "", ""))).is_equal(33)
	assert_int(int(sm.SelectMusicCueForTest(false, "Hallow", 0, "", "", "", ""))).is_equal(9)
	assert_int(int(sm.SelectMusicCueForTest(false, "Hallow", 1, "", "", "", ""))).is_equal(11)
	assert_int(int(sm.SelectMusicCueForTest(false, "Hallow", 0, "windy", "", "", ""))).is_equal(44)
	assert_int(int(sm.SelectMusicCueForTest(false, "Ocean", 0, "", "", "", ""))).is_equal(22)
	assert_int(int(sm.SelectMusicCueForTest(true, "Ocean", 0, "", "", "", ""))).is_equal(43)
	assert_int(int(sm.SelectMusicCueForTest(false, "Mushroom", 0, "", "", "", ""))).is_equal(29)
	assert_int(int(sm.SelectMusicCueForTest(false, "Dungeon", 0, "", "", "", ""))).is_equal(23)
	assert_int(int(sm.SelectMusicCueForTest(false, "Temple", 1, "", "", "", ""))).is_equal(26)
	assert_int(int(sm.SelectMusicCueForTest(false, "Meteor", 0, "", "", "", ""))).is_equal(2)

	# Boss priority ladder.
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "Plantera"))).is_equal(24)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "MoonLord,Plantera"))).is_equal(38)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "EmpressOfLight"))).is_equal(57)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "DukeFishron"))).is_equal(58)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "TheDestroyer"))).is_equal(92)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "Retinazer,Spazmatism"))).is_equal(97)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "SkeletronPrime"))).is_equal(98)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "KingSlime"))).is_equal(93)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "LunaticCultist"))).is_equal(94)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "WallOfFlesh"))).is_equal(12)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "EyeOfCthulhu"))).is_equal(5)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "BrainOfCthulhu"))).is_equal(13)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "Golem"))).is_equal(17)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "Skeletron"))).is_equal(104)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "QueenBee"))).is_equal(96)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "QueenSlime"))).is_equal(56)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "EaterOfWorlds"))).is_equal(99)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "Deerclops"))).is_equal(90)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "", "SolarPillar"))).is_equal(34)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "GoblinArmy", "", ""))).is_equal(39)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "FrostLegion", "", ""))).is_equal(13)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "PirateInvasion", "", ""))).is_equal(35)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "MartianMadness", "", "Plantera"))).is_equal(37)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "OldOnesArmy", "", ""))).is_equal(41)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "PumpkinMoon", ""))).is_equal(30)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 0, "", "", "FrostMoon", "Plantera"))).is_equal(32)
	assert_int(int(sm.SelectMusicCueForTest(false, "Forest", 1, "", "", "FrostMoon", ""))).is_equal(4)

	# Scene-driven automatic routing: day -> night crossfade.
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)
	assert_str(str(sm.ActiveMusicTrack)).is_equal("03 Overworld Day.ogg")
	assert_str(str(sm.ActiveMusicStreamPath)).is_equal("res://resources/music/03 Overworld Day.ogg")
	assert_bool(bool(sm.LegacyMusicSuppressed)).is_true()
	# LegacyAudioSystem fades at 0.005/tick = 0.3/s, so 1.0 takes ~3.33 s.
	sm.TickMusicForTest(4.0)
	assert_float(float(sm.ActiveMusicFade)).is_equal_approx(1.0, 0.001)
	assert_float(float(sm.ActiveMusicVolumeLinear)).is_greater(0.0)
	cycle._process(0.1)
	sm.TickMusicForTest(0.01)
	for child in cycle.get_children():
		if child is AudioStreamPlayer:
			assert_float(float(child.volume_linear)).is_equal_approx(0.0, 0.0001)

	cycle.SetMinutes(60.0)
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(3)
	assert_str(str(sm.ActiveMusicTrack)).is_equal("01 Overworld Night.ogg")
	assert_str(str(sm.ActiveMusicStreamPath)).is_equal("res://resources/music/01 Overworld Night.ogg")
	assert_int(int(sm.OutgoingMusicCue)).is_equal(1)
	assert_str(str(sm.OutgoingMusicTrack)).is_equal("03 Overworld Day.ogg")
	# Incoming fades in at 0.3/s; outgoing waits until incoming is audible (>0.25).
	sm.TickMusicForTest(0.5)
	assert_bool(float(sm.ActiveMusicFade) > 0.0 and float(sm.ActiveMusicFade) < 0.25).is_true()
	assert_float(float(sm.OutgoingMusicFade)).is_equal_approx(1.0, 0.001)
	assert_float(float(sm.ActiveMusicVolumeLinear)).is_greater(0.0)
	assert_float(float(sm.OutgoingMusicVolumeLinear)).is_greater(0.0)
	sm.TickMusicForTest(0.5)
	assert_float(float(sm.ActiveMusicFade)).is_equal_approx(0.303, 0.001)
	assert_bool(float(sm.OutgoingMusicFade) > 0.0 and float(sm.OutgoingMusicFade) < 1.0).is_true()
	sm.TickMusicForTest(4.0)
	assert_float(float(sm.ActiveMusicFade)).is_equal_approx(1.0, 0.001)
	assert_float(float(sm.OutgoingMusicFade)).is_zero()
	assert_str(str(sm.OutgoingMusicTrack)).is_equal("")
	assert_int(int(sm.OutgoingMusicCue)).is_equal(0)

	# Depth/biome/event/boss context updates through the live scene.
	cycle.SetMinutes(600.0)
	cycle.CurrentDepth = 1
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(4)
	assert_str(str(sm.ActiveMusicTrack)).is_equal("Music_4.ogg")
	cycle.CurrentDepth = 3
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(36)
	cycle.CurrentDepth = 0
	events.StartBloodMoon()
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(2)
	assert_str(str(sm.ActiveMusicTrack)).is_equal("Music_2.ogg")
	events.EndBloodMoon()
	cycle.SetMinutes(600.0)
	events.SetRain(true)
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(19)
	events.SetRain(false)
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)

	var boss = world.SpawnManager.SpawnBossNearPlayer("Plantera")
	assert_object(boss).is_not_null()
	await get_tree().process_frame
	sm.ResetMusicRouteCache()
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(24)
	assert_str(str(sm.ActiveMusicTrack)).is_equal("Music_24.ogg")
	boss.queue_free()
	await get_tree().process_frame
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)

	# Music box ownership defers SoundManager routing (no double playback).
	var cell := Vector3i((player.global_position / 0.5).floor()) + Vector3i(0, 8, -4)
	# Small-decor music boxes require valid floor support (vanilla tile framing).
	var placement_tool = world.Terrain.get_voxel_tool()
	placement_tool.set_voxel(cell, 0)
	placement_tool.set_voxel(cell + Vector3i(0, -1, 0), int(world.GetBlockModel("Stone")))
	player.ClearMainInventory()
	player.GiveItem("MusicBoxUnderground", 1)
	assert_bool(player.SelectItemById("MusicBoxUnderground")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).is_true()
	var box = get_tree().get_nodes_in_group("placed_furniture").back()
	assert_int(int(box.MusicCue)).is_equal(4)
	box.ToggleFixture()
	cycle._process(4.0)
	assert_int(int(cycle.ActiveBoxCue)).is_equal(4)
	sm.TickMusicForTest(0.02)
	assert_bool(bool(sm.MusicRoutingDeferred)).is_true()
	assert_str(str(sm.MusicDeferReason)).is_equal("box")
	assert_bool(bool(sm.LegacyMusicSuppressed)).is_false()
	assert_int(int(sm.ActiveMusicCue)).is_equal(0)
	box.free()
	cycle._process(4.0)
	assert_int(int(cycle.ActiveBoxCue)).is_equal(-1)
	sm.TickMusicForTest(0.02)
	assert_bool(bool(sm.MusicRoutingDeferred)).is_false()
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)

	# Music box silencer gain scales SoundManager output down to zero and back.
	player.ClearMainInventory()
	player.GiveItem("MusicBoxSilence", 1)
	assert_bool(player.SelectItemById("MusicBoxSilence")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).is_true()
	var mute_box = get_tree().get_nodes_in_group("placed_furniture").back()
	mute_box.ToggleFixture()
	cycle._process(4.0)
	assert_float(float(cycle.MusicGain)).is_equal_approx(0.0, 0.001)
	sm.TickMusicForTest(0.01)
	assert_float(float(sm.CurrentMusicGain)).is_equal_approx(0.0, 0.001)
	assert_float(float(sm.ActiveMusicVolumeLinear)).is_equal_approx(0.0, 0.001)
	mute_box.free()
	cycle._process(4.0)
	assert_float(float(cycle.MusicGain)).is_equal_approx(1.0, 0.001)
	sm.TickMusicForTest(0.01)
	assert_float(float(sm.ActiveMusicVolumeLinear)).is_greater(0.0)
	await Helper.dispose_world(self, world)
