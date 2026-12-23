extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-FANCYCLASSIC-RESOURCE-BARS-PARITY:
# Vanilla FancyClassicPlayerResourcesDisplaySet / PlayerStatsSnapshot / ResourceDrawSettings.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100
	player.HealthMax = 100
	player.Mana = 20
	player.ManaMax = 20
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _close(actual: float, expected: float, message: String, epsilon: float = 0.01) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()


func _vec_close(actual: Vector2, expected: Vector2, message: String, epsilon: float = 0.01) -> void:
	_close(actual.x, expected.x, message + ".x", epsilon)
	_close(actual.y, expected.y, message + ".y", epsilon)


func _rect_close(actual: Rect2, expected: Rect2, message: String, epsilon: float = 0.01) -> void:
	_vec_close(actual.position, expected.position, message + ".position", epsilon)
	_vec_close(actual.size, expected.size, message + ".size", epsilon)


func test_fancyclassic_hearts_stars_layout_textures_and_hover() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = world.get_node("MainGameUI")
	var hearts = ui.Hearts
	var stars = ui.Stars
	assert_object(hearts).is_not_null()
	assert_object(stars).is_not_null()
	if hearts == null or stars == null:
		await Helper.dispose_world(self, world)
		return

	var viewport_size: Vector2 = get_viewport().get_visible_rect().size
	var ui_scale: float = float(hearts.scale.x)
	assert_bool(is_equal_approx(ui_scale, float(stars.scale.x))).override_failure_message(
		"Hearts and Stars must share the virtual UI scale").is_true()
	assert_bool(hearts.texture_filter == CanvasItem.TEXTURE_FILTER_NEAREST).is_true()
	assert_bool(stars.texture_filter == CanvasItem.TEXTURE_FILTER_NEAREST).is_true()
	# Vanilla vectors: life (screenWidth - 296, 15), mana (screenWidth - 40, 22).
	var hearts_anchor := Vector2(viewport_size.x - 296.0 * ui_scale, 15.0 * ui_scale).round()
	var stars_anchor := Vector2(viewport_size.x - 40.0 * ui_scale, 22.0 * ui_scale).round()
	_vec_close(hearts.position, hearts_anchor, "Hearts anchor", 1.01)
	_vec_close(stars.position, stars_anchor, "Stars anchor", 1.01)

	# 400 max HP: 20 red hearts, two rows of 10 with exact FancyClassic relative pieces.
	hearts.SetVitals(400, 400, 400)
	_vec_close(hearts.position, hearts_anchor, "Hearts anchor after row growth", 1.01)
	assert_int(int(hearts.Row1CountForTest)).is_equal(10)
	assert_int(int(hearts.Row2CountForTest)).is_equal(10)
	assert_int(int(hearts.PanelCommandCountForTest)).is_equal(20)
	_close(float(hearts.LifePerSegmentForTest), 20.0, "400 HP life per heart")
	assert_int(int(hearts.LifeFruitCountForTest)).is_equal(0)
	assert_str(str(hearts.PanelSpriteAtForTest(0))).is_equal("Heart_Left")
	_rect_close(hearts.PanelRectAtForTest(0), Rect2(0, 0, 28, 30), "Heart_Left")
	assert_str(str(hearts.PanelSpriteAtForTest(1))).is_equal("Heart_Middle")
	_rect_close(hearts.PanelRectAtForTest(1), Rect2(28, 0, 24, 30), "Heart_Middle #1")
	assert_str(str(hearts.PanelSpriteAtForTest(8))).is_equal("Heart_Middle")
	_rect_close(hearts.PanelRectAtForTest(8), Rect2(196, 0, 24, 30), "Heart_Middle #8")
	assert_str(str(hearts.PanelSpriteAtForTest(9))).is_equal("Heart_Right")
	_rect_close(hearts.PanelRectAtForTest(9), Rect2(220, 0, 26, 30), "Heart_Right row 1")
	assert_str(str(hearts.PanelSpriteAtForTest(10))).is_equal("Heart_Left")
	_rect_close(hearts.PanelRectAtForTest(10), Rect2(0, 28, 28, 30), "Heart_Left row 2")
	assert_str(str(hearts.PanelSpriteAtForTest(19))).is_equal("Heart_Right_Fancy")
	_rect_close(hearts.PanelRectAtForTest(19), Rect2(212, 24, 36, 38), "Heart_Right_Fancy row 2")
	assert_int(int(hearts.DrawnFillCountForTest)).is_equal(20)
	assert_str(str(hearts.FillSpriteAtForTest(0))).is_equal("Heart_Fill")
	_rect_close(hearts.FillRectAtForTest(0), Rect2(4, 4, 22, 22), "first Heart_Fill")
	_rect_close(hearts.FillRectAtForTest(19), Rect2(220, 32, 22, 22), "last Heart_Fill")
	_vec_close(hearts.size, Vector2(248, 62), "20-heart panel bounds")

	# 100 max HP: one row of 5, last piece is Heart_Right_Fancy offset (-8,-4).
	hearts.SetVitals(100, 100, 100)
	assert_int(int(hearts.Row1CountForTest)).is_equal(5)
	assert_int(int(hearts.Row2CountForTest)).is_equal(0)
	assert_int(int(hearts.PanelCommandCountForTest)).is_equal(5)
	assert_str(str(hearts.PanelSpriteAtForTest(4))).is_equal("Heart_Right_Fancy")
	_rect_close(hearts.PanelRectAtForTest(4), Rect2(92, -4, 36, 38), "five-heart fancy right")
	_vec_close(hearts.size, Vector2(128, 34), "five-heart panel bounds")

	# 20 max HP: Heart_Single_Fancy offset (-4,-4).
	hearts.SetVitals(20, 20, 20)
	assert_int(int(hearts.PanelCommandCountForTest)).is_equal(1)
	assert_str(str(hearts.PanelSpriteAtForTest(0))).is_equal("Heart_Single_Fancy")
	_rect_close(hearts.PanelRectAtForTest(0), Rect2(-4, -4, 36, 38), "single fancy heart")
	_rect_close(hearts.FillRectAtForTest(0), Rect2(4, 4, 22, 22), "single heart fill")

	# 500 base HP (20 Life Fruits): 20 golden hearts, LifePerSegment 25 and Heart_Fill_B.
	hearts.SetVitals(500, 500, 500)
	_close(float(hearts.LifePerSegmentForTest), 25.0, "500 HP life per heart")
	assert_int(int(hearts.LifeFruitCountForTest)).is_equal(20)
	assert_int(int(hearts.PanelCommandCountForTest)).is_equal(20)
	assert_int(int(hearts.DrawnFillCountForTest)).is_equal(20)
	assert_str(str(hearts.FillSpriteAtForTest(0))).is_equal("Heart_Fill_B")
	assert_str(str(hearts.FillSpriteAtForTest(19))).is_equal("Heart_Fill_B")
	_rect_close(hearts.FillRectAtForTest(0), Rect2(4, 4, 22, 22), "full golden fill")

	# Base 400 + 20 bonus max HP: lifePerHeart = 20 + (20 / 20) = 21; 410 HP leaves
	# fill index 19 at 11/21 with cursorAlpha pulse added (vanilla GetLerpValue + cursorScale-1).
	hearts.SetVitals(410, 400, 420)
	_close(float(hearts.LifePerSegmentForTest), 21.0, "health bonus segment formula")
	assert_int(int(hearts.LifeFruitCountForTest)).is_equal(0)
	assert_int(int(hearts.Row1CountForTest)).is_equal(10)
	assert_int(int(hearts.Row2CountForTest)).is_equal(10)
	assert_int(int(hearts.LastFillingIndexForTest)).is_equal(19)
	assert_str(str(hearts.FillSpriteAtForTest(19))).is_equal("Heart_Fill")
	var partial_scale: float = float(hearts.FillRectAtForTest(19).size.x) / 22.0
	assert_bool(partial_scale > 0.48 and partial_scale < 0.65).override_failure_message(
		"Partial heart fill expected 11/21 plus cursor pulse, got scale %.3f" % partial_scale).is_true()

	# Hover MouseText: "life/max" at cursor + (14,14) in virtual pixels, 40px right/bottom clamp.
	var heart_origin_virtual: Vector2 = hearts.position / hearts.scale
	hearts.RefreshHoverForTest(Vector2(5, 5), heart_origin_virtual + Vector2(5, 5), Vector2(1536, 900))
	assert_bool(bool(hearts.HoverLabelVisibleForTest)).is_true()
	assert_str(str(hearts.HoverLabelTextForTest)).is_equal("410/420")
	_vec_close(hearts.HoverLabelPositionForTest, Vector2(19, 19), "heart hover local position", 1.01)
	var heart_label_size: Vector2 = hearts.HoverLabelSizeForTest
	hearts.RefreshHoverForTest(Vector2(5, 5), Vector2(1532, 897), Vector2(1536, 900))
	var clamped_x: float = 1536.0 - heart_label_size.x - 40.0 - heart_origin_virtual.x
	var clamped_y: float = 900.0 - heart_label_size.y - 40.0 - heart_origin_virtual.y
	_vec_close(hearts.HoverLabelPositionForTest, Vector2(clamped_x, clamped_y).round(),
		"heart hover clamp", 1.01)
	hearts.RefreshHoverForTest(Vector2(-100, -100), Vector2.ZERO, Vector2(1536, 900))
	assert_bool(bool(hearts.HoverLabelVisibleForTest)).is_false()

	# Mana: 200 max = 10 vertical stars with variable Star_A/B/C heights (26/22/28).
	stars.SetMana(200, 200)
	_vec_close(stars.position, stars_anchor, "Stars anchor after column growth", 1.01)
	assert_int(int(stars.StarCountForTest)).is_equal(10)
	assert_int(int(stars.PanelCommandCountForTest)).is_equal(10)
	assert_str(str(stars.PanelSpriteAtForTest(0))).is_equal("Star_A")
	_rect_close(stars.PanelRectAtForTest(0), Rect2(0, 0, 30, 26), "Star_A")
	assert_str(str(stars.PanelSpriteAtForTest(1))).is_equal("Star_B")
	_rect_close(stars.PanelRectAtForTest(1), Rect2(0, 26, 30, 22), "Star_B #1")
	assert_str(str(stars.PanelSpriteAtForTest(8))).is_equal("Star_B")
	_rect_close(stars.PanelRectAtForTest(8), Rect2(0, 180, 30, 22), "Star_B #8")
	assert_str(str(stars.PanelSpriteAtForTest(9))).is_equal("Star_C")
	_rect_close(stars.PanelRectAtForTest(9), Rect2(0, 202, 30, 28), "Star_C")
	_rect_close(stars.FillRectAtForTest(0), Rect2(4, 4, 22, 24), "first Star_Fill")
	_rect_close(stars.FillRectAtForTest(9), Rect2(4, 202, 22, 24), "last Star_Fill")
	_vec_close(stars.size, Vector2(30, 230), "10-star panel bounds")

	stars.SetMana(20, 20)
	assert_int(int(stars.StarCountForTest)).is_equal(1)
	assert_int(int(stars.PanelCommandCountForTest)).is_equal(1)
	assert_str(str(stars.PanelSpriteAtForTest(0))).is_equal("Star_Single")
	_rect_close(stars.PanelRectAtForTest(0), Rect2(0, 0, 30, 32), "Star_Single")
	_rect_close(stars.FillRectAtForTest(0), Rect2(4, 4, 22, 24), "single star fill")
	_vec_close(stars.size, Vector2(30, 32), "single star panel bounds")

	stars.SetMana(50, 100)
	assert_int(int(stars.StarCountForTest)).is_equal(5)
	assert_int(int(stars.LastFillingIndexForTest)).is_equal(2)
	assert_int(int(stars.DrawnFillCountForTest)).is_equal(3)
	var star_partial_scale: float = float(stars.FillRectAtForTest(2).size.x) / 22.0
	assert_bool(star_partial_scale > 0.48 and star_partial_scale < 0.65).override_failure_message(
		"Partial star fill expected 0.5 plus cursor pulse, got %.3f" % star_partial_scale).is_true()
	var star_origin_virtual: Vector2 = stars.position / stars.scale
	stars.RefreshHoverForTest(Vector2(5, 5), star_origin_virtual + Vector2(5, 5), Vector2(1536, 900))
	assert_bool(bool(stars.HoverLabelVisibleForTest)).is_true()
	assert_str(str(stars.HoverLabelTextForTest)).is_equal("50/100")
	_vec_close(stars.HoverLabelPositionForTest, Vector2(19, 19), "star hover local position", 1.01)
	stars.RefreshHoverForTest(Vector2(-100, -100), Vector2.ZERO, Vector2(1536, 900))
	assert_bool(bool(stars.HoverLabelVisibleForTest)).is_false()

	# Live Player linkage: MainGameUi pushes base/effective values into the ported widgets.
	player.HealthMax = 200
	player.Health = 150
	player.ManaMax = 100
	player.Mana = 60
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(hearts.Row1CountForTest)).is_equal(10)
	assert_int(int(hearts.Row2CountForTest)).is_equal(0)
	assert_int(int(hearts.LastFillingIndexForTest)).is_equal(7)
	assert_int(int(stars.StarCountForTest)).is_equal(5)
	assert_int(int(stars.LastFillingIndexForTest)).is_equal(3)

	await Helper.dispose_world(self, world)
