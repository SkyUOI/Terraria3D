extends GdUnitTestSuite

# Regression for UI-MAIN-MENU-FOOTER-SOCIAL-LINKS:
# Reference resources/references/Menu.png bottom-left places the version label above
# eight vanilla 1.4.8.5 TitleLinkButtons icons (Discord/Instagram/Reddit/Twitter/Bluesky/
# Forums/Merch/Wiki) centered at (18+30*i, height-26), with gold hover frame and real
# URL clicks. Legacy low Version label is hidden.

const EXPECTED := [
	["TitleLink_Discord", 0, "https://discord.gg/terraria", "Main.TitleLinks.Discord"],
	["TitleLink_Instagram", 1, "https://www.instagram.com/terraria_logic/", "Main.TitleLinks.Instagram"],
	["TitleLink_Reddit", 2, "https://www.reddit.com/r/Terraria/", "Main.TitleLinks.Reddit"],
	["TitleLink_Twitter", 3, "https://twitter.com/Terraria_Logic", "Main.TitleLinks.Twitter"],
	["TitleLink_Bluesky", 4, "https://bsky.app/profile/terraria.bsky.social", "Main.TitleLinks.Bluesky"],
	["TitleLink_Forums", 5, "https://forums.terraria.org/index.php", "Main.TitleLinks.Forums"],
	["TitleLink_Merch", 6, "https://terraria.org/store", "Main.TitleLinks.Merch"],
	["TitleLink_Wiki", 7, "https://terraria.wiki.gg/", "Main.TitleLinks.Wiki"],
]

func test_main_menu_footer_social_link_row_and_version_layout() -> void:
	get_tree().root.size = Vector2i(1536, 900)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().process_frame
	var footer = menu.find_child("MenuFooter", true, false)
	assert_object(footer).override_failure_message("MenuFooter missing").is_not_null()
	if footer == null:
		menu.queue_free()
		return
	assert_bool(bool(footer.visible)).is_true()
	assert_int(int(footer.LinkButtonCountForTest)).is_equal(8)
	assert_str(str(footer.VersionTextForTest)).is_equal("v0.1.0")
	var legacy = menu.find_child("Version", true, false) as Label
	if legacy != null:
		assert_bool(legacy.visible).override_failure_message(
			"Legacy low Version label must be hidden behind MenuFooter").is_false()

	# Reference icon anchors: centers at x=18+30*i, y=900-26=874, frame 29x25.
	footer.SuppressExternalLinksForTest = true
	for i in range(EXPECTED.size()):
		var entry: Array = EXPECTED[i]
		var button := footer.find_child(str(entry[0]), true, false) as TextureButton
		assert_object(button).override_failure_message("Missing " + str(entry[0])).is_not_null()
		if button == null:
			continue
		assert_int(int(button.get_meta("link_frame_column"))).is_equal(int(entry[1]))
		assert_str(str(button.get_meta("link_url"))).is_equal(str(entry[2]))
		assert_str(str(footer.LinkUrlForTest(i))).is_equal(str(entry[2]))
		assert_str(str(footer.LinkTooltipForTest(i))).is_equal(
			str(TranslationServer.translate(str(entry[3]))))
		assert_bool(str(footer.LinkTooltipForTest(i)) == str(entry[3])).is_false()
		assert_vector(button.size).is_equal_approx(Vector2(29, 25), Vector2(0.01, 0.01))
		var center: Vector2 = footer.LinkCenterForTest(i)
		assert_float(center.x).is_equal_approx(18.0 + 30.0 * i, 0.6)
		assert_float(center.y).is_equal_approx(900.0 - 26.0, 0.6)
		# Atlas texture uses the 8x2 sheet at column*30, row 0 normal / row 26 hover.
		var normal := button.texture_normal as AtlasTexture
		var hover := button.texture_hover as AtlasTexture
		assert_object(normal).is_not_null()
		assert_object(hover).is_not_null()
		if normal != null and hover != null:
			assert_str(normal.atlas.resource_path).ends_with("TitleLinkButtons.png")
			assert_int(int(normal.region.position.x)).is_equal(int(entry[1]) * 30)
			assert_int(int(normal.region.position.y)).is_equal(0)
			assert_int(int(normal.region.size.x)).is_equal(29)
			assert_int(int(normal.region.size.y)).is_equal(25)
			assert_int(int(hover.region.position.y)).is_equal(26)
		button.emit_signal("pressed")
		assert_str(str(footer.LastOpenedLinkForTest)).override_failure_message(
			"Clicking " + str(entry[0]) + " must open its URL").is_equal(str(entry[2]))

	# Version label sits above icon row at vanilla logical x=10 / y=height-76.
	var vrect: Rect2 = footer.VersionRectForTest
	assert_float(vrect.position.x).is_equal_approx(10.0, 0.6)
	assert_float(vrect.position.y).is_equal_approx(900.0 - 76.0, 0.6)
	var first_center: Vector2 = footer.LinkCenterForTest(0)
	assert_bool(vrect.position.y + 36.0 <= first_center.y - 10.0).override_failure_message(
		"Version label must sit above social icon row").is_true()

	# Footer hides outside the main menu and returns when navigating back.
	var single := menu.get_node("MainButtons/SinglePlayer") as Button
	single.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(footer.visible)).override_failure_message(
		"Vanilla footer only draws on menuMode == 0 (main menu)").is_false()
	var ui = menu.get_node("UIManager")
	ui.GoBack()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(footer.visible)).is_true()

	# Responsive 1024x768: anchors follow viewport bottom, spacing unchanged.
	get_tree().root.size = Vector2i(1024, 768)
	await get_tree().process_frame
	await get_tree().process_frame
	for i in range(EXPECTED.size()):
		var center: Vector2 = footer.LinkCenterForTest(i)
		assert_float(center.x).is_equal_approx(18.0 + 30.0 * i, 0.6)
		assert_float(center.y).is_equal_approx(768.0 - 26.0, 0.6)
	var vrect2: Rect2 = footer.VersionRectForTest
	assert_float(vrect2.position.y).is_equal_approx(768.0 - 76.0, 0.6)

	get_tree().root.size = Vector2i(1536, 900)
	menu.queue_free()
	await get_tree().process_frame
