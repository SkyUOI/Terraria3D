extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func put_box(player, id, cell):
	player.ClearMainInventory()
	player.GiveItem(id, 1)
	assert_bool(player.SelectItemById(id)).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).is_true()
	return get_tree().get_nodes_in_group("placed_furniture").back()

func test_box_pulse_selection_and_silence():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self, player)
	var cycle = world.DayCycleNode
	cycle.set_process(false)
	cycle.TimeFrozen = true
	var origin = player.global_position
	var cell := Vector3i((origin / 0.5).floor()) + Vector3i(0, 6, -4)
	# Music boxes are small decor items: provide solid floor support beneath each cell.
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = world.GetBlockModel("Stone")
	for c in [cell, cell + Vector3i.RIGHT * 4, cell + Vector3i.LEFT * 4]:
		tool.set_voxel(c, 0)
		tool.set_voxel(c + Vector3i.DOWN, stone)
	var first = put_box(player, "MusicBoxUnderground", cell)
	var second = put_box(player, "MusicBoxConsoleTitle", cell + Vector3i.RIGHT * 4)
	var mute = put_box(player, "MusicBoxSilence", cell + Vector3i.LEFT * 4)
	assert_int(first.MusicCue).is_equal(4)
	assert_int(second.MusicCue).is_equal(60)
	assert_int(mute.MusicCue).is_equal(0)
	var switch_pos = cell + Vector3i.LEFT
	world.Wiring.AddDevice(switch_pos, "Switch")
	assert_int(world.Wiring.TriggerAt(switch_pos)).is_equal(0)
	world.Wiring.PlaceWire(cell)
	world.Wiring.PlaceWire(cell + Vector3i.UP)
	assert_int(world.Wiring.TriggerAt(switch_pos)).is_equal(1)
	assert_bool(first.MusicPlaying).is_true()
	assert_bool(second.MusicPlaying).is_false()
	cycle._process(4.0)
	assert_int(cycle.ActiveBoxCue).is_equal(4)
	var audio: AudioStreamPlayer = null
	for child in cycle.get_children():
		if child is AudioStreamPlayer and child.stream != null and \
				str(child.stream.resource_path).ends_with("Music_4.ogg"):
			audio = child
			break
	assert_object(audio).override_failure_message(
		"Active music box should play Music_4.ogg").is_not_null()
	if audio != null:
		assert_bool(audio.stream.loop).is_true()
		assert_str(audio.bus).is_equal("Music")
	if DisplayServer.get_name() != "headless" and audio != null:
		assert_bool(audio.playing).is_true()
	second.ToggleFixture()
	first.SetMusicPlaying(true)
	cycle._process(4.0)
	assert_int(cycle.ActiveBoxCue).is_equal(60)
	mute.ToggleFixture()
	cycle._process(2.0)
	assert_float(cycle.MusicGain).is_equal(0.75)
	cycle._process(2.0)
	assert_float(cycle.MusicGain).is_zero()
	mute.ToggleFixture()
	second.free()
	cycle._process(4.0)
	assert_float(cycle.MusicGain).is_equal(1.0)
	assert_int(cycle.ActiveBoxCue).is_equal(4)
	player.global_position += Vector3.BACK * 500
	cycle._process(4.0)
	assert_int(cycle.ActiveBoxCue).is_equal(-1)
	player.global_position = origin
	cycle._process(4.0)
	assert_int(cycle.ActiveBoxCue).is_equal(4)
	assert_int(world.Wiring.TriggerAt(switch_pos)).is_equal(1)
	assert_bool(first.MusicPlaying).is_false()
	cycle._process(4.0)
	assert_int(cycle.ActiveBoxCue).is_equal(-1)
	player.GiveItem("MusicBoxNight", 1)
	assert_bool(player.EquipAccessory("MusicBoxNight")).is_true()
	first.ToggleFixture()
	cycle._process(4.0)
	assert_int(cycle.ActiveBoxCue).is_equal(3)
	assert_int(cycle.ActiveMusicIndex).is_equal(1)
	mute.ToggleFixture()
	cycle._process(4.0)
	assert_float(cycle.MusicGain).is_zero()
	await Helper.dispose_world(self, world)
