extends SceneTree

# Rendered Vulkan showcase for UI-WORLD-LIST-VANILLA-SEED-ICON-PARITY:
# 01: World select cards showing Drunk+FTW mixed-seed cycle with Hallow variants,
#     mixed-seed + Moon Lord completion overlays, Zenith animated icon, Hallow
#     Crimson Remix icon and base Corruption icon.
# 02: Same cards after cycling/animation update (second seed frame + glitch frame).

var output := OS.get_environment("SCREENSHOT_DIR")
var menu: Node
var worlds: Control

const WORLDS := [
	{
		"name": "IconShowcase01DrunkFTW", "evil": "Crimson",
		"drunk": true, "ftw": true, "remix": false,
		"state": {"IsHardmode": true, "DefeatedBosses": ["MoonLord"]},
	},
	{
		"name": "IconShowcase02Zenith", "evil": "Corruption",
		"drunk": false, "ftw": true, "remix": true,
		"state": null,
	},
	{
		"name": "IconShowcase03CrimsonRemix", "evil": "Crimson",
		"drunk": false, "ftw": false, "remix": true,
		"state": {"IsHardmode": true, "DefeatedBosses": []},
	},
	{
		"name": "IconShowcase04Plain", "evil": "Corruption",
		"drunk": false, "ftw": false, "remix": false,
		"state": null,
	},
]

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.3).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _write_world(entry: Dictionary) -> void:
	var world_name := str(entry["name"])
	var wld_path := ProjectSettings.globalize_path("user://Worlds/%s.wld" % world_name)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": world_name,
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": str(entry["evil"]),
		"DrunkWorld": bool(entry["drunk"]),
		"GetGoodWorld": bool(entry["ftw"]),
		"RemixWorld": bool(entry["remix"]),
		"IsFavorite": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()
	var state = entry["state"]
	if state != null:
		var state_path := ProjectSettings.globalize_path("user://Worlds/%s/world_state.json" % world_name)
		DirAccess.make_dir_recursive_absolute(state_path.get_base_dir())
		var sf := FileAccess.open(state_path, FileAccess.WRITE)
		sf.store_string(JSON.stringify(state))
		sf.close()

func _cleanup() -> void:
	for entry in WORLDS:
		var world_name := str(entry["name"])
		for path in [
			ProjectSettings.globalize_path("user://Worlds/%s.wld" % world_name),
			ProjectSettings.globalize_path("user://Worlds/%s/world_state.json" % world_name),
		]:
			if FileAccess.file_exists(path):
				DirAccess.remove_absolute(path)

func run() -> void:
	for entry in WORLDS:
		_write_world(entry)
	var default_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	if FileAccess.file_exists(default_path):
		DirAccess.remove_absolute(default_path)

	menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	await process_frame
	await process_frame
	menu.get_node("Mask").hide()
	worlds = menu.get_node("WorldChoose")
	worlds.LoadAndShow()
	await process_frame
	await process_frame

	var card1 = worlds.find_child("WorldCard_IconShowcase01DrunkFTW", true, false)
	var card2 = worlds.find_child("WorldCard_IconShowcase02Zenith", true, false)
	var card3 = worlds.find_child("WorldCard_IconShowcase03CrimsonRemix", true, false)
	var card4 = worlds.find_child("WorldCard_IconShowcase04Plain", true, false)
	var v1 = card1.find_child("WorldIcon", true, false) if card1 != null else null
	var v2 = card2.find_child("WorldIcon", true, false) if card2 != null else null
	var v3 = card3.find_child("WorldIcon", true, false) if card3 != null else null
	var v4 = card4.find_child("WorldIcon", true, false) if card4 != null else null
	# Freeze initial frames so both screenshots are deterministic across viewports.
	if v1 != null:
		v1.set_process(false)
	if v2 != null:
		v2.set_process(false)
	await shot("01_world_list_special_seed_icons")

	var ok: bool = v1 != null and v2 != null and v3 != null and v4 != null
	if ok:
		ok = ok and v1.FrameResourcesForTest() == "UI/IconHallowCorruptionCrimson,UI/IconHallowCrimsonFTW"
		ok = ok and v1.IsCyclingForTest() and v1.MixedSeedVisibleForTest() and v1.CompletionVisibleForTest()
		ok = ok and v2.IsAnimatedForTest() and v2.FrameResourcesForTest() == "UI/IconEverythingAnimated"
		ok = ok and v3.FrameResourcesForTest() == "UI/IconHallowCrimsonRemix"
		ok = ok and v4.FrameResourcesForTest() == "UI/IconCorruption"

	# Deterministically show card 1's second seed icon and Zenith's glitch frame.
	if v1 != null:
		v1.AdvanceForTest(0.80)
	if v2 != null:
		v2.AdvanceForTest(3.0)
	await process_frame
	await shot("02_world_list_cycling_animation")
	if ok:
		ok = v1.CurrentFrameIndexForTest() == 1 and v2.GlitchFrameForTest() > 0

	print("World list icon showcase complete: ok=%s frames1=%s frame1=%d glitch2=%d" % [
		str(ok),
		str(v1.FrameResourcesForTest()) if v1 != null else "",
		int(v1.CurrentFrameIndexForTest()) if v1 != null else -1,
		int(v2.GlitchFrameForTest()) if v2 != null else -1])
	_cleanup()
	menu.queue_free()
	await create_timer(0.25).timeout
	quit(0 if ok else 1)
