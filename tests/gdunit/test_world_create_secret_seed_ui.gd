extends GdUnitTestSuite

# Regression for UI-WORLD-CREATE-SECRET-SEED-DESCRIPTIONS:
# World creation seed input displays vanilla Main.UI.Seed_*_Title + Seed_* text
# for recognized secret seed texts and restores the generic seed description otherwise.

func _open_new_world_dialog() -> Array:
	if DisplayServer.get_name() == "headless":
		get_tree().root.size = Vector2i(1536, 900)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	get_tree().root.add_child(menu)
	get_tree().current_scene = menu
	await get_tree().process_frame
	await get_tree().process_frame
	menu.get_node("Mask").hide()
	var worlds = menu.get_node("WorldChoose")
	worlds.LoadAndShow()
	await get_tree().process_frame
	worlds.OnNewWorldPressed()
	await get_tree().process_frame
	await get_tree().process_frame
	return [menu, worlds]

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _set_seed(seed: LineEdit, text: String) -> void:
	seed.text = text
	seed.emit_signal("text_changed", text)
	await get_tree().process_frame

func test_world_create_seed_input_shows_vanilla_secret_seed_descriptions() -> void:
	var holder: Array = await _open_new_world_dialog()
	var menu: Node = holder[0]
	var worlds: Control = holder[1]
	var seed := worlds.find_child("SeedInput", true, false) as LineEdit
	var desc := worlds.find_child("DescriptionLabel", true, false) as Label
	assert_object(seed).override_failure_message("Missing SeedInput").is_not_null()
	assert_object(desc).override_failure_message("Missing DescriptionLabel").is_not_null()
	if seed == null or desc == null:
		menu.queue_free()
		return
	await _set_seed(seed, "")
	assert_str(desc.text).is_equal(_tr("Main.Terraria3D.WorldCreate.SeedDesc"))

	await _set_seed(seed, "05162020")
	assert_str(desc.text).is_equal(_tr("Main.UI.Seed_Drunk_Title") + "\n" + _tr("Main.UI.Seed_Drunk"))
	await _set_seed(seed, "drunk")
	assert_str(desc.text).is_equal(_tr("Main.UI.Seed_Drunk_Title") + "\n" + _tr("Main.UI.Seed_Drunk"))
	await _set_seed(seed, "for the worthy")
	assert_str(desc.text).is_equal(_tr("Main.UI.Seed_ForTheWorthy_Title") + "\n" + _tr("Main.UI.Seed_ForTheWorthy"))
	await _set_seed(seed, "don't dig up")
	assert_str(desc.text).is_equal(_tr("Main.UI.Seed_Remix_Title") + "\n" + _tr("Main.UI.Seed_Remix"))
	await _set_seed(seed, "get fixed boi")
	assert_str(desc.text).is_equal(_tr("Main.UI.Seed_Everything_Title") + "\n" + _tr("Main.UI.Seed_Everything"))
	await _set_seed(seed, "get fixed boi!")
	assert_bool(desc.text.begins_with(_tr("Main.UI.Seed_Everything_Title"))).is_true()
	await _set_seed(seed, "12345")
	assert_str(desc.text).is_equal(_tr("Main.Terraria3D.WorldCreate.SeedDesc"))

	# Randomize seed button resets to a generic numeric seed description.
	await _set_seed(seed, "get fixed boi")
	var rand_btn := worlds.find_child("RandSeedBtn", true, false) as BaseButton
	assert_object(rand_btn).is_not_null()
	if rand_btn != null:
		rand_btn.emit_signal("pressed")
		await get_tree().process_frame
		assert_str(desc.text).is_equal(_tr("Main.Terraria3D.WorldCreate.SeedDesc"))
		assert_bool(seed.text.is_valid_int()).is_true()

	# Opening a fresh creation dialog clears seed and shows the generic description.
	await _set_seed(seed, "05162020")
	worlds.OnNewWorldPressed()
	await get_tree().process_frame
	assert_bool(seed.text.is_empty()).is_true()
	await _set_seed(seed, "")
	assert_str(desc.text).is_equal(_tr("Main.Terraria3D.WorldCreate.SeedDesc"))

	worlds.OnCreateCancel()
	menu.queue_free()
	await get_tree().process_frame
