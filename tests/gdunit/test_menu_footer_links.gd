extends GdUnitTestSuite

# Regression for UI-MAIN-MENU-FOOTER-SOCIAL-LINKS:
# Reference resources/references/Menu.png bottom-left places the version label above
# eight vanilla 1.4.5.8 TitleLinkButtons icons (Discord/Instagram/Reddit/Twitter/Bluesky/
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

func _drain_wrappers() -> void:
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()

func test_main_menu_footer_social_link_row_and_version_layout() -> void:
	get_tree().root.size = Vector2i(1536, 900)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	await get_tree().process_frame
	await get_tree().process_frame
	menu.PinTitleBackgroundForTest(13, 0)
	await get_tree().process_frame
	var footer = menu.find_child("MenuFooter", true, false)
	assert_object(footer).override_failure_message("MenuFooter missing").is_not_null()
	if footer == null:
		menu.queue_free()
		return
	assert_bool(bool(footer.visible)).is_true()
	assert_int(int(footer.LinkButtonCountForTest)).is_equal(8)
	assert_str(str(footer.VersionTextForTest)).is_equal("v1.4.6.2")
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
	_drain_wrappers()

func test_footer_tooltip_matches_vanilla_mouse_text_draw_item_tooltip() -> void:
	get_tree().root.size = Vector2i(1536, 900)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	await get_tree().process_frame
	await get_tree().process_frame
	menu.PinTitleBackgroundForTest(13, 0)
	await get_tree().process_frame
	var footer = menu.find_child("MenuFooter", true, false)
	assert_object(footer).is_not_null()
	if footer == null:
		menu.queue_free()
		return

	# Native Control tooltip is disabled; TitleLinkButton.DrawTooltip paints MouseText.
	for i in range(8):
		assert_str(str(footer.LinkNativeTooltipForTest(i))).is_equal("")
		assert_str(str(footer.LinkTooltipForTest(i))).is_equal(
			str(TranslationServer.translate(str(EXPECTED[i][3]))))

	# Fake item: rare=8 yellow name + opaque Inventory_Back13 box at (X-14, Y-9).
	footer.ShowLinkTooltipForTest(0, Vector2(100.0, 100.0))
	assert_bool(bool(footer.TooltipVisibleForTest)).is_true()
	assert_int(int(footer.HoveredLinkIndexForTest)).is_equal(0)
	assert_str(str(footer.TooltipTextForTest)).is_equal(
		str(TranslationServer.translate("Main.TitleLinks.Discord")))
	assert_str(str(footer.TooltipBackgroundTexturePathForTest)).ends_with("Inventory_Back13.png")
	var name_color: Color = footer.TooltipNameColorForTest
	assert_float(name_color.r).is_equal_approx(1.0, 0.002)
	assert_float(name_color.g).is_equal_approx(1.0, 0.002)
	assert_float(name_color.b).is_equal_approx(10.0 / 255.0, 0.002)
	var bg_color: Color = footer.TooltipBackgroundColorForTest
	assert_float(bg_color.r).is_equal_approx(23.0 / 255.0 * 0.925, 0.002)
	assert_float(bg_color.g).is_equal_approx(25.0 / 255.0 * 0.925, 0.002)
	assert_float(bg_color.b).is_equal_approx(81.0 / 255.0 * 0.925, 0.002)
	assert_float(bg_color.a).is_equal_approx(0.925, 0.002)

	# MouseText X=mouse+14, +toolTipDistance 6, +opaque box 8; Y=+14+6+2.
	# Panel is DrawInvBG(X-14, Y-9, int(textW)+28, int(textH)+13).
	var panel: Rect2 = footer.TooltipPanelLogicalRectForTest
	var label_pos: Vector2 = footer.TooltipLabelLogicalPositionForTest
	assert_float(panel.position.x).is_equal_approx(114.0, 0.6)
	assert_float(panel.position.y).is_equal_approx(113.0, 0.6)
	assert_float(label_pos.x).is_equal_approx(128.0, 0.6)
	assert_float(label_pos.y).is_equal_approx(122.0, 0.6)
	assert_float(panel.position.x).is_equal_approx(label_pos.x - 14.0, 0.6)
	assert_float(panel.position.y).is_equal_approx(label_pos.y - 9.0, 0.6)
	assert_bool(float(panel.size.x) >= 28.0 + 10.0).is_true()
	assert_bool(float(panel.size.y) >= 13.0 + 18.0).is_true()

	# Bottom-right clamp: X <= screenW - textW - 18, Y <= screenH - textH - 18,
	# which puts panel right at W-4 and panel bottom at H-14.
	footer.ShowLinkTooltipForTest(7, Vector2(1535.0, 899.0))
	var clamped: Rect2 = footer.TooltipPanelLogicalRectForTest
	var text_size := Vector2(clamped.size.x - 28.0, clamped.size.y - 13.0)
	assert_float(clamped.end.x).is_equal_approx(1536.0 - 4.0, 0.8)
	assert_float(clamped.end.y).is_equal_approx(900.0 - 14.0, 0.8)
	assert_float(clamped.position.x).is_equal_approx(1536.0 - text_size.x - 32.0, 0.8)
	assert_float(clamped.position.y).is_equal_approx(900.0 - text_size.y - 27.0, 0.8)
	assert_str(str(footer.TooltipTextForTest)).is_equal(
		str(TranslationServer.translate("Main.TitleLinks.Wiki")))

	footer.HideLinkTooltipForTest()
	assert_bool(bool(footer.TooltipVisibleForTest)).is_false()
	get_tree().root.size = Vector2i(1536, 900)
	menu.queue_free()
	await get_tree().process_frame
	_drain_wrappers()
