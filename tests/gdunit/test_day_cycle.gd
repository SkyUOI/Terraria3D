class_name TestDayCycle
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func _music_players(clock: Node) -> Array:
	var players: Array = []
	for child in clock.get_children():
		if child is AudioStreamPlayer:
			players.append(child)
	return players


func _music_matches(clock: Node, index: int) -> bool:
	if not (
		ResourceLoader.exists("res://resources/music/01 Overworld Night.ogg")
		and ResourceLoader.exists("res://resources/music/03 Overworld Day.ogg")
	):
		return true
	# DayCycle also owns non-audio children (e.g. TerrariaSkyBackdrop); only the two
	# day/night music players participate in vanilla track selection state.
	var players := _music_players(clock)
	if players.size() != 2 or int(clock.ActiveMusicIndex) != index:
		return false
	if DisplayServer.get_name() == "headless":
		# Headless audio has no listener; DayCycle keeps the track selection state
		# without starting playback streams.
		return true
	return (
		players[index].playing
		and not players[1 - index].playing
	)


func test_day_night_sky_and_music_cycle() -> void:
	var world := Helper.spawn_world(self, true)
	var clock = world.get_node("DayCycle")
	var sky = world.get_node("WorldEnvironment").environment.sky.sky_material
	var day: Color = sky.sky_top_color
	clock.set_process(false)

	clock._process(675.0) # 08:15 to 19:30
	clock._process(60.0)
	assert_float(sky.sky_top_color.v).is_less(day.v)
	assert_bool(_music_matches(clock, 1)).is_true()

	await get_tree().create_timer(0.1).timeout
	clock._process(705.0) # Return to 08:15 after midnight
	assert_bool(sky.sky_top_color.is_equal_approx(day)).is_true()
	assert_bool(_music_matches(clock, 0)).is_true()

	await get_tree().create_timer(0.1).timeout
	await Helper.dispose_world(self, world)
