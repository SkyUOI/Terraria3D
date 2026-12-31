extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-INSTRUMENT-KITE-GAMEPLAY-WIRING:
# - Magical Harp casts set SoundManager.MusicPitch = Projectile ai[0] (cursor distance
#   pitch) and play Legacy Item26 instead of the generic Item_8 fallback.
# - All 24 kite items spawn a held KiteProjectile; reeling changes the line length and
#   plays Legacy Item192 at the vanilla KiteLogic pitch formula with 30-tick cooldown.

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
	world.get_node("SpawnManager").set_process(false)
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
	player.ManaMax = 200
	player.set_physics_process(false)
	player.set_process(false)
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
	events.SetWindForTest(0.0, 0.0)
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.AutoMusicRouting = false
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, sm, events]

func _select_item(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func test_magical_harp_cast_uses_music_pitch_and_item26() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	_select_item(player, "MagicalHarp")
	player.Mana = 50
	sm.MusicPitch = 0.0
	var played_before := int(sm.PlayedCount)
	var spatial_before := int(sm.SpatialPlayedCount)

	player.UseSelectedItem()

	assert_str(str(sm.LastSpatialSound)).override_failure_message(
		"Magical Harp note cast must play Item26 instead of generic Item_8").is_equal("Item_26")
	assert_int(int(sm.PlayedCount)).is_equal(played_before + 1)
	assert_int(int(sm.SpatialPlayedCount)).is_equal(spatial_before + 1)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.75, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()
	assert_int(int(player.Mana)).is_equal(45)
	var music_pitch := float(sm.MusicPitch)
	assert_bool(music_pitch >= -1.0 and music_pitch <= 1.0).is_true()
	assert_float(float(sm.LastPlayedPitchOffset)).override_failure_message(
		"Item26 must use Main.musicPitch = Magical Harp ai[0]").is_equal_approx(music_pitch, 0.0001)

	# Another magic weapon no longer routes through the Magical Harp Item26 branch.
	_select_item(player, "MagicMissile")
	player.Mana = 50
	player.UseSelectedItem()
	assert_bool(str(sm.LastSpatialSound) != "Item_26").override_failure_message(
		"Non-harp magic weapon must not play the harp Item26 note").is_true()
	await Helper.dispose_world(self, world)

func test_kite_spawns_with_wind_and_plays_item192_on_reel_pitch() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var events = holder[3]
	events.SetWindForTest(0.6, 0.6)
	_select_item(player, "KiteBlue")

	player.UseSelectedItem()
	assert_bool(bool(player.HasActiveKite)).override_failure_message(
		"KiteBlue should spawn its held KiteProjectile").is_true()
	assert_int(int(player.KiteSpawns)).is_equal(1)
	var kite = world.get_node_or_null("Kite_766")
	assert_object(kite).override_failure_message("Missing Kite_766 projectile node").is_not_null()
	if kite == null:
		await Helper.dispose_world(self, world)
		return
	kite.set_process(false)
	assert_str(str(kite.ItemId)).is_equal("KiteBlue")
	assert_int(int(kite.VanillaProjectileId)).is_equal(766)
	assert_int(int(kite.SpriteFrames)).is_equal(4)
	assert_str(str(kite.SpriteName)).is_equal("Projectile_766")
	assert_float(float(kite.LineLengthPx)).is_equal_approx(250.0, 0.001)
	assert_int(int(kite.SoundCount)).is_equal(0)

	var start_pos: Vector3 = kite.global_position
	kite.AdvanceTicksForTest(60)
	assert_bool(kite.global_position.y > start_pos.y + 0.2).override_failure_message(
		"Windy KiteLogic should lift the kite upward").is_true()
	var anchor_distance: float = kite.global_position.distance_to(kite.AnchorWorld)
	assert_bool(anchor_distance <= float(kite.LineLengthPx) / 32.0 + 0.6).override_failure_message(
		"Kite must stay within its line length, dist=%f" % anchor_distance).is_true()
	assert_int(int(kite.SoundCount)).is_equal(0)

	# Letting line out by 5 px arms a 30-tick soundDelay and plays Item192 with KiteLogic pitch.
	kite.ReelInputForTest = 1
	var played_before := int(sm.PlayedCount)
	kite.AdvanceTicksForTest(1)
	assert_float(float(kite.LineLengthPx)).is_equal_approx(255.0, 0.001)
	assert_int(int(kite.SoundCount)).is_equal(1)
	assert_int(int(kite.SoundDelayTicks)).is_equal(29)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_192")
	assert_str(str(kite.LastSoundName)).is_equal("Item_192")
	assert_int(int(sm.PlayedCount)).is_equal(played_before + 1)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()
	var expected_255 := (255.0 - 4.0) / (500.0 - 4.0) * -0.12 + 0.06
	assert_float(float(kite.LastSoundPitch)).is_equal_approx(expected_255, 0.0001)
	assert_float(float(sm.KiteSoundPitch)).is_equal_approx(expected_255, 0.0001)
	assert_float(float(sm.LastPlayedPitchOffset)).is_equal_approx(expected_255, 0.0001)

	# Inside the cooldown the line still changes but no second sound fires.
	kite.ReelInputForTest = 0
	kite.AdvanceTicksForTest(29)
	assert_int(int(kite.SoundDelayTicks)).is_equal(0)
	kite.ReelInputForTest = 1
	kite.AdvanceTicksForTest(1)
	assert_float(float(kite.LineLengthPx)).is_equal_approx(260.0, 0.001)
	assert_int(int(kite.SoundCount)).is_equal(2)
	var expected_260 := (260.0 - 4.0) / (500.0 - 4.0) * -0.12 + 0.06
	assert_float(float(kite.LastSoundPitch)).is_equal_approx(expected_260, 0.0001)
	assert_bool(expected_260 < expected_255).override_failure_message(
		"Longer kite line must lower Item192 pitch").is_true()
	assert_float(float(sm.LastPlayedPitchOffset)).is_equal_approx(expected_260, 0.0001)
	assert_int(int(sm.PlayedCount)).is_equal(played_before + 2)

	# Reeling in raises the pitch (line -> 255 again after cooldown).
	kite.ReelInputForTest = 0
	kite.AdvanceTicksForTest(29)
	kite.ReelInputForTest = -1
	kite.AdvanceTicksForTest(1)
	assert_float(float(kite.LineLengthPx)).is_equal_approx(255.0, 0.001)
	assert_int(int(kite.SoundCount)).is_equal(3)
	assert_float(float(kite.LastSoundPitch)).is_equal_approx(expected_255, 0.0001)
	assert_bool(float(kite.LastSoundPitch) > expected_260).is_true()

	# Line length clamps to the vanilla 4..500 px range.
	kite.ReelInputForTest = 1
	kite.AdvanceTicksForTest(100)
	assert_float(float(kite.LineLengthPx)).is_less_equal(500.0)
	kite.ReelInputForTest = 0

	# Switching away from the kite item despawns the held projectile.
	player.GiveItem("CopperShortsword", 1)
	assert_bool(player.SelectItemById("CopperShortsword")).is_true()
	kite.AdvanceTicksForTest(1)
	assert_bool(bool(kite.Despawned)).is_true()
	assert_bool(bool(player.HasActiveKite)).is_false()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_bell_harp_and_guitars_play_vanilla_notes_and_chords() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]

	# Bell (Item 507 -> SoundID.Item35) with MusicPitch quantized to 1/6.
	_select_item(player, "Bell")
	player.InstrumentRangeOverrideForTest = 0.0
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_35")
	assert_float(float(sm.MusicPitch)).is_equal_approx(-1.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchOffset)).is_equal_approx(-1.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.75, 0.0001)
	player.ResetUseCooldownForTest()
	player.InstrumentRangeOverrideForTest = 0.55
	player.UseSelectedItem()
	assert_float(float(sm.MusicPitch)).is_equal_approx(1.0 / 6.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchOffset)).is_equal_approx(1.0 / 6.0, 0.0001)

	# Harp (Item 508 -> default SoundID.Item26) shares the same Main.musicPitch rule.
	_select_item(player, "Harp")
	player.InstrumentRangeOverrideForTest = 1.0
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_26")
	assert_float(float(sm.MusicPitch)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.75, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_zero()

	# Midpoint pitch quantization uses vanilla Math.Round ToEven: -2.5 rounds to -2.
	_select_item(player, "Harp")
	player.InstrumentRangeOverrideForTest = 0.29166667
	player.UseSelectedItem()
	assert_float(float(sm.MusicPitch)).override_failure_message(
		"musicPitch quantization must use banker's rounding at -2.5").is_equal_approx(
		-2.0 / 6.0, 0.0001)

	# Guitars: PlayGuitarChord range bands -> legacy 47..52 = Item_133..138.
	player.InstrumentLuckRollOverrideForTest = 1
	_select_item(player, "CarbonGuitar")
	player.InstrumentRangeOverrideForTest = 0.9
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_135")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.45, 0.0001)
	assert_float(float(sm.LastPlayedPitchOffset)).is_zero()
	player.ResetUseCooldownForTest()
	player.InstrumentRangeOverrideForTest = 0.6
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_133")
	player.ResetUseCooldownForTest()
	player.InstrumentRangeOverrideForTest = 0.1
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_136")

	_select_item(player, "IvyGuitar")
	player.InstrumentRangeOverrideForTest = 0.7
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_134")
	player.InstrumentRangeOverrideForTest = 0.2
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_138")
	player.ResetUseCooldownForTest()
	player.InstrumentRangeOverrideForTest = 0.0
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_136")
	player.InstrumentRangeOverrideForTest = 0.8
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_134")
	await Helper.dispose_world(self, world)

func test_theaxe_sparkleguitar_and_drumstick_paths() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]

	# TheAxe: Item47 with quantized Main.musicPitch, then tool use still continues.
	_select_item(player, "TheAxe")
	player.InstrumentRangeOverrideForTest = 0.55
	player.UseSelectedItem()
	assert_str(str(player.LastInstrumentSoundName)).is_equal("Item_47")
	assert_float(float(sm.MusicPitch)).is_equal_approx(1.0 / 6.0, 0.0001)
	assert_int(int(player.InstrumentUseCount)).is_equal(1)
	# Held autoReuse continues the axe attack but does not replay Item47.
	player.ResetUseCooldownForTest()
	assert_bool(player.ProcessHeldUseForTest()).is_true()
	assert_int(int(player.InstrumentUseCount)).override_failure_message(
		"TheAxe Item47 must only play on the fresh click, not held autoReuse").is_equal(1)

	# SparkleGuitar: guitar chord plays and generic Item8 fallback is suppressed.
	_select_item(player, "SparkleGuitar")
	player.ManaMax = 200
	player.Mana = 200
	player.InstrumentLuckRollOverrideForTest = 1
	player.InstrumentRangeOverrideForTest = 0.9
	player.UseSelectedItem()
	assert_str(str(player.LastInstrumentSoundName)).is_equal("Item_135")
	assert_str(str(sm.LastSpatialSound)).override_failure_message(
		"SparkleGuitar chord must not be overwritten by generic Item_8").is_equal("Item_135")
	assert_int(int(player.InstrumentUseCount)).is_equal(2)

	# DrumStick without a placed DrumSet consumes the use silently.
	_select_item(player, "DrumStick")
	player.InstrumentRangeOverrideForTest = 0.95
	var drum_uses_before := int(player.InstrumentUseCount)
	player.UseSelectedItem()
	assert_int(int(player.InstrumentUseCount)).is_equal(drum_uses_before)

	# Place a DrumSet floor model near the player and verify PlayDrums range bands.
	var tool = world.Terrain.get_voxel_tool()
	var cell: Vector3i = Vector3i((player.global_position / 0.5).floor()) + Vector3i(0, 8, -4)
	var stone_model := int(world.GetBlockModel("Stone"))
	for dx in range(-2, 3):
		for dy in range(-1, 4):
			tool.set_voxel(cell + Vector3i(dx, dy, 0), 0)
		tool.set_voxel(cell + Vector3i(dx, -1, 0), stone_model)
	player.ClearMainInventory()
	player.GiveItem("DrumSet", 1)
	assert_bool(player.SelectItemById("DrumSet")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
		"DrumSet should place on stone support").is_true()
	var drum_set: Node3D = null
	for node in get_tree().get_nodes_in_group("floor_models"):
		if is_instance_valid(node) and str(node.FurnitureId) == "DrumSet" and node.VoxelPos == cell:
			drum_set = node
			break
	assert_object(drum_set).is_not_null()

	# Proximity alone is not enough: two voxels along Z (outside the finalized
	# 3x2x3 interaction volume) is silent even though the old 2.5u distance check
	# would have matched.
	if drum_set != null:
		player.global_position = drum_set.global_position + Vector3(0.0, 0.5, 1.0)
	_select_item(player, "DrumStick")
	player.InstrumentRangeOverrideForTest = 0.95
	var outside_uses_before := int(player.InstrumentUseCount)
	player.UseSelectedItem()
	assert_int(int(player.InstrumentUseCount)).override_failure_message(
		"Player center tile outside DrumSet footprint must not play drums").is_equal(
		outside_uses_before)

	# Player center tile inside the DrumSet footprint plays PlayDrums range bands.
	if drum_set != null:
		player.global_position = drum_set.global_position + Vector3(0.0, 0.5, 0.0)
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_str(str(player.LastInstrumentSoundName)).is_equal("Item_145")
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_145")
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(0.7, 0.0001)
	player.ResetUseCooldownForTest()
	player.InstrumentRangeOverrideForTest = 0.0
	player.UseSelectedItem()
	assert_str(str(player.LastInstrumentSoundName)).is_equal("Item_146")
	assert_float(float(player.GetUseCooldownForTest())).is_equal_approx(12.0 / 60.0, 0.001)

	# Fresh right-click at the DrumSet center also triggers PlayDrums, while held
	# autoReuse does not replay it.
	player.ResetUseCooldownForTest()
	player.InstrumentRangeOverrideForTest = 0.95
	var before_right_drum := int(player.InstrumentUseCount)
	assert_bool(player.TryPlayDrumStickRightClick()).is_true()
	assert_int(int(player.InstrumentUseCount)).is_equal(before_right_drum + 1)
	assert_str(str(player.LastInstrumentSoundName)).is_equal("Item_145")
	player.ResetUseCooldownForTest()
	var before_held_drum := int(player.InstrumentUseCount)
	assert_bool(player.ProcessHeldUseForTest()).is_true()
	assert_int(int(player.InstrumentUseCount)).override_failure_message(
		"Held autoReuse must not replay DrumStick PlayDrums").is_equal(before_held_drum)

	# Final 3D TileID 486 Style3x2 mapping: the 3x2 X/Y footprint in the model's
	# Z slice and one voxel directly in front/behind (dz=-1..1) all trigger;
	# X/Y outside cells and |dz| >= 2 stay silent.
	for dx in range(-1, 2):
		for dy in range(0, 2):
			for dz in range(-1, 2):
				player.global_position = world.Terrain.to_global(
					Vector3(cell.x + dx + 0.5, cell.y + dy + 0.5, cell.z + dz + 0.5))
				_select_item(player, "DrumStick")
				player.InstrumentRangeOverrideForTest = 0.95
				var inside_before := int(player.InstrumentUseCount)
				player.UseSelectedItem()
				assert_int(int(player.InstrumentUseCount)).override_failure_message(
					"DrumSet footprint cell (%d,%d,%d) should trigger drums" % [dx, dy, dz]).is_equal(
					inside_before + 1)
	var outside_offsets := [
		Vector3i(-2, 0, 0), Vector3i(2, 0, 0),
		Vector3i(-2, 1, 0), Vector3i(2, 1, 0),
		Vector3i(0, -1, 0), Vector3i(0, 2, 0),
		Vector3i(-1, -1, 0), Vector3i(1, 2, 0),
		Vector3i(0, 0, -2), Vector3i(0, 1, -2),
		Vector3i(0, 0, 2), Vector3i(0, 1, 2),
		Vector3i(-1, 0, -2), Vector3i(1, 1, 2),
	]
	for offset in outside_offsets:
		var outside_cell: Vector3i = cell + offset
		player.global_position = world.Terrain.to_global(
			Vector3(outside_cell.x + 0.5, outside_cell.y + 0.5, outside_cell.z + 0.5))
		_select_item(player, "DrumStick")
		player.InstrumentRangeOverrideForTest = 0.95
		var outside_before := int(player.InstrumentUseCount)
		player.UseSelectedItem()
		assert_int(int(player.InstrumentUseCount)).override_failure_message(
			"DrumSet neighbor offset %s must stay silent" % str(offset)).is_equal(outside_before)
	await Helper.dispose_world(self, world)
