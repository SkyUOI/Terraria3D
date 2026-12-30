extends GdUnitTestSuite

# Regression for AUDIO-TITLE-MUSIC-50-51:
# Vanilla Main.UpdateAudio_DecideOnNewMusic gameMenu routing:
# Current -> Music_50 (Journey's Beginning with Intro, non-loop) then immediate
# full-fade Music_51 loop (musicNoCrossFade[51]); Old -> loop Music_6;
# Console -> loop Music_60; Random resolves to one of those three.

func test_title_music_intro_then_loop_and_styles() -> void:
	get_tree().root.size = Vector2i(1536, 900)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	await get_tree().process_frame
	await get_tree().process_frame
	var music = menu.get_node_or_null("TitleMusicPlayer")
	assert_object(music).override_failure_message("StartGame missing TitleMusicPlayer").is_not_null()
	if music == null:
		menu.queue_free()
		return
	assert_object(menu.TitleMusicForTest).is_not_null()
	music.set_process(false)

	# Default Current style starts with Music_50 intro (non-loop).
	music.ConfigureForTest(0, -1)
	assert_int(int(music.ResolvedStyleId)).is_equal(0)
	assert_int(int(music.ActiveCue)).is_equal(50)
	assert_str(str(music.ActiveTrackPath)).ends_with("Music_50.ogg")
	assert_bool(bool(music.IntroPhase)).is_true()
	assert_bool(bool(music.LoopPhase)).is_false()
	assert_int(int(music.TransitionCount)).is_equal(1)
	assert_float(float(music.Fade)).is_zero()
	assert_float(float(music.ActiveVolumeLinear)).is_zero()

	var intro_voice = music.get_node("TitleIntroVoice") as AudioStreamPlayer
	var loop_voice = music.get_node("TitleLoopVoice") as AudioStreamPlayer
	assert_object(intro_voice).is_not_null()
	assert_object(loop_voice).is_not_null()
	assert_str(str(intro_voice.bus)).is_equal("Music")
	assert_str(str(loop_voice.bus)).is_equal("Music")
	assert_str(str(intro_voice.stream.resource_path)).is_equal("res://resources/music/Music_50.ogg")
	assert_str(str(loop_voice.stream.resource_path)).is_equal("res://resources/music/Music_51.ogg")
	assert_bool(bool(intro_voice.stream.loop)).is_false()
	assert_bool(bool(loop_voice.stream.loop)).is_true()

	# 0.005/tick = 0.3/s fade-in; base linear volume is 0.45.
	music.TickForTest(1.0)
	assert_float(float(music.Fade)).is_equal_approx(0.3, 0.002)
	assert_float(float(music.ActiveVolumeLinear)).is_equal_approx(0.45 * 0.3, 0.002)
	assert_float(float(intro_voice.volume_linear)).is_equal_approx(0.135, 0.002)
	assert_int(int(music.ActiveCue)).is_equal(50)
	music.TickForTest(2.0)
	assert_float(float(music.Fade)).is_equal_approx(0.9, 0.002)
	assert_bool(bool(music.IntroPhase)).is_true()

	# Intro completion switches immediately to looping Music_51 at fade 1 (no crossfade).
	music.SimulateIntroFinishedForTest()
	assert_bool(bool(music.IntroFinished)).is_true()
	assert_bool(bool(music.IntroPhase)).is_false()
	assert_bool(bool(music.LoopPhase)).is_true()
	assert_int(int(music.ActiveCue)).is_equal(51)
	assert_str(str(music.ActiveTrackPath)).ends_with("Music_51.ogg")
	assert_float(float(music.Fade)).is_equal_approx(1.0, 0.0001)
	assert_float(float(music.ActiveVolumeLinear)).is_equal_approx(0.45, 0.0001)
	assert_float(float(loop_voice.volume_linear)).is_equal_approx(0.45, 0.0001)
	assert_int(int(music.TransitionCount)).is_equal(2)
	assert_object(intro_voice.stream).is_null()
	assert_bool(bool(loop_voice.stream.loop)).is_true()
	music.TickForTest(1.0)
	assert_int(int(music.ActiveCue)).is_equal(51)
	assert_float(float(music.ActiveVolumeLinear)).is_equal_approx(0.45, 0.0001)

	# Old style: loop Music_6 "Title Classic", fading in from 0.
	music.ConfigureForTest(1, -1)
	assert_int(int(music.ResolvedStyleId)).is_equal(1)
	assert_bool(bool(music.IntroPhase)).is_false()
	assert_bool(bool(music.LoopPhase)).is_true()
	assert_int(int(music.ActiveCue)).is_equal(6)
	assert_str(str(music.ActiveTrackPath)).ends_with("Music_6.ogg")
	assert_float(float(music.Fade)).is_zero()
	assert_str(str(loop_voice.stream.resource_path)).is_equal("res://resources/music/Music_6.ogg")
	assert_bool(bool(loop_voice.stream.loop)).is_true()
	music.TickForTest(4.0)
	assert_float(float(music.Fade)).is_equal_approx(1.0, 0.001)
	assert_float(float(music.ActiveVolumeLinear)).is_equal_approx(0.45, 0.001)

	# Console style: loop Music_60 "Title Alt".
	music.ConfigureForTest(2, -1)
	assert_int(int(music.ResolvedStyleId)).is_equal(2)
	assert_int(int(music.ActiveCue)).is_equal(60)
	assert_str(str(music.ActiveTrackPath)).ends_with("Music_60.ogg")
	assert_bool(bool(music.IntroPhase)).is_false()
	assert_str(str(loop_voice.stream.resource_path)).is_equal("res://resources/music/Music_60.ogg")
	music.TickForTest(4.0)
	assert_float(float(music.ActiveVolumeLinear)).is_equal_approx(0.45, 0.001)

	# Random resolves to Current/Old/Console using the startup roll.
	music.ConfigureForTest(3, 2)
	assert_int(int(music.ResolvedStyleId)).is_equal(2)
	assert_int(int(music.ActiveCue)).is_equal(60)
	music.ConfigureForTest(3, 1)
	assert_int(int(music.ResolvedStyleId)).is_equal(1)
	assert_int(int(music.ActiveCue)).is_equal(6)
	music.ConfigureForTest(3, 0)
	assert_int(int(music.ResolvedStyleId)).is_equal(0)
	assert_int(int(music.ActiveCue)).is_equal(50)
	assert_bool(bool(music.IntroPhase)).is_true()

	music.StopForTest()
	menu.queue_free()
	await get_tree().process_frame

func test_title_music_first_launch_intro_and_persisted_style() -> void:
	get_tree().root.size = Vector2i(1536, 900)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	await get_tree().process_frame
	await get_tree().process_frame
	var music = menu.get_node_or_null("TitleMusicPlayer")
	assert_object(music).is_not_null()
	if music == null:
		menu.queue_free()
		return
	music.set_process(false)

	# Default persisted style (0 Current, isolated test user dir): first menu entry in this
	# process plays the Music_50 intro once; simulated intro end hands off to Music_51 loop.
	menu.SetTitleMusicStyle(0)
	music.TitleMusicStyleId = -1
	music.PlayIntroOncePerProcess = true
	music.ResetIntroLifetimeForTest()
	music.RestartForTest()
	assert_int(int(music.ResolvedStyleId)).is_equal(0)
	assert_int(int(music.ActiveCue)).is_equal(50)
	assert_bool(bool(music.IntroPhase)).is_true()
	assert_bool(bool(music.TitleIntroPlayedInProcess)).is_true()
	music.SimulateIntroFinishedForTest()
	assert_int(int(music.ActiveCue)).is_equal(51)
	assert_bool(bool(music.LoopPhase)).is_true()

	# Re-entering the title screen in the same process skips the intro and enters
	# Music_51 directly at fade 1 (vanilla _isAsyncLoadComplete + musicNoCrossFade[51]).
	music.RestartForTest()
	assert_int(int(music.ResolvedStyleId)).is_equal(0)
	assert_int(int(music.ActiveCue)).is_equal(51)
	assert_bool(bool(music.IntroPhase)).is_false()
	assert_bool(bool(music.LoopPhase)).is_true()
	assert_float(float(music.Fade)).is_equal_approx(1.0, 0.0001)
	assert_float(float(music.ActiveVolumeLinear)).is_equal_approx(0.45, 0.0001)
	assert_str(str(music.ActiveTrackPath)).ends_with("Music_51.ogg")
	assert_int(int(music.TransitionCount)).is_equal(1)

	# Persisted TitleMusicStyle is read when TitleMusicStyleId is auto (-1).
	menu.SetTitleMusicStyle(1)
	music.TitleMusicStyleId = -1
	music.PlayIntroOncePerProcess = true
	music.RestartForTest()
	assert_int(int(music.ResolvedStyleId)).is_equal(1)
	assert_int(int(music.ActiveCue)).is_equal(6)
	assert_str(str(music.ActiveTrackPath)).ends_with("Music_6.ogg")
	assert_int(int(menu.GetTitleMusicStyle())).is_equal(1)
	menu.SetTitleMusicStyle(0)
	music.StopForTest()
	menu.queue_free()
	await get_tree().process_frame
