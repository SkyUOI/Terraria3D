extends GdUnitTestSuite

# Regression for UI-MAIN-MENU-BACKGROUND-PARITY:
# Reference Menu.png uses the vanilla blue cliff/valley sky-island backdrop
# (Background_93/94), without added foreground pines or cloud bands.

func test_main_menu_reference_cliff_valley_backdrop() -> void:
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().process_frame
	var background := menu.get_node("Background") as Control
	assert_object(background).override_failure_message("Menu Background missing").is_not_null()
	var cliffs := background.find_child("Cliffs", true, false) as TextureRect
	var valley := background.find_child("Valley", true, false) as TextureRect
	assert_object(cliffs).override_failure_message("Reference cliffs layer missing").is_not_null()
	assert_object(valley).override_failure_message("Reference valley layer missing").is_not_null()
	if cliffs != null:
		assert_bool(cliffs.visible).is_true()
		assert_object(cliffs.texture).is_not_null()
		assert_str(cliffs.texture.resource_path).ends_with("Background_93.png")
	if valley != null:
		assert_bool(valley.visible).is_true()
		assert_object(valley.texture).is_not_null()
		assert_str(valley.texture.resource_path).ends_with("Background_94.png")
	for unwanted in ["HighClouds", "LowClouds", "Pines"]:
		assert_object(background.find_child(unwanted, true, false)).override_failure_message(
			"Reference Menu.png has no foreground/cloud band: " + unwanted).is_null()
	var scene_trees := background.find_child("Parallax2D", true, false) as Control
	if scene_trees != null:
		assert_bool(scene_trees.visible).override_failure_message(
			"Fallback tree parallax must be hidden when vanilla cliff assets exist").is_false()
	assert_object(menu.find_child("TerrariaSkyGradient", true, false)).is_not_null()
	menu.queue_free()
	await get_tree().process_frame
