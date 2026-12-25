extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const PINKY_TINT := Color(250.0 / 255.0, 30.0 / 255.0, 90.0 / 255.0, 1.0)

# Regression for UI-BESTIARY-PINKY-SLIME-ICON-PARITY:
# Vanilla Pinky (netID -4) uses the NPC_1 slime sheet frame + SetDefaults(-4)
# pink color (250,30,90). The Bestiary grid and detail portrait must not fall
# back to Button_Filtering or show the untinted Blue Slime.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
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
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _atlas_file(texture: Texture2D) -> String:
	if texture is AtlasTexture:
		return texture.atlas.resource_path.get_file()
	return texture.resource_path.get_file()

func _assert_pinky_icon(rect: TextureRect, label: String) -> void:
	assert_object(rect).override_failure_message("%s missing" % label).is_not_null()
	if rect == null:
		return
	assert_object(rect.texture).override_failure_message("%s texture missing" % label).is_not_null()
	if rect.texture == null:
		return
	assert_str(_atlas_file(rect.texture)).override_failure_message(
		"%s should use vanilla NPC_1 slime sheet" % label).is_equal("NPC_1.png")
	assert_bool(rect.texture is AtlasTexture).is_true()
	var atlas: AtlasTexture = rect.texture
	var frame_h := atlas.atlas.get_height() / 2.0
	assert_bool(absf(atlas.region.size.y - frame_h) <= 1.0).override_failure_message(
		"%s should crop one row of NPC_1" % label).is_true()
	var tint := rect.modulate
	assert_bool(absf(tint.r - PINKY_TINT.r) < 0.01 and absf(tint.g - PINKY_TINT.g) < 0.01 \
		and absf(tint.b - PINKY_TINT.b) < 0.01).override_failure_message(
			"%s Pinky tint expected (250,30,90), got %s" % [label, str(tint)]).is_true()

func test_bestiary_pinky_uses_npc1_sheet_and_pink_tint() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Control = holder[2]
	for _i in range(50):
		world.WorldEvents.RecordBestiaryKill("Pinky")
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book_btn := ui.find_child("BestiaryButton", true, false) as BaseButton
	assert_object(book_btn).override_failure_message("Missing BestiaryButton").is_not_null()
	if book_btn != null:
		book_btn.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var search := ui.find_child("BestiarySearch", true, false) as LineEdit
	assert_object(search).override_failure_message("Missing BestiarySearch").is_not_null()
	if search != null:
		search.text = "Pinky"
		search.emit_signal("text_changed", "Pinky")
	await get_tree().process_frame
	await get_tree().process_frame
	var entry := ui.find_child("Entry_Pinky", true, false) as BaseButton
	assert_object(entry).override_failure_message(
		"Bestiary search should surface Entry_Pinky").is_not_null()
	if entry == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(entry.is_visible_in_tree()).is_true()
	var icon := entry.find_child("Icon", true, false) as TextureRect
	_assert_pinky_icon(icon, "Bestiary grid Entry_Pinky Icon")
	entry.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var face := ui.find_child("SelectedIcon", true, false) as TextureRect
	_assert_pinky_icon(face, "Bestiary SelectedIcon")
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
