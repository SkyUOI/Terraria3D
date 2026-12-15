class_name TestI18n
extends GdUnitTestSuite

# Verifies that all custom localization keys exist in both zh-Hans and en-US CSV tables,
# no English custom text contains CJK characters, and Godot TranslationServer resolves them.


func _read_custom_keys(path: String) -> Dictionary:
	var result := {}
	var file := FileAccess.open(path, FileAccess.READ)
	if file == null:
		return result
	file.get_csv_line() # header
	while not file.eof_reached():
		var row := file.get_csv_line()
		if row.size() >= 2 and row[0].begins_with("Main.Terraria3D."):
			result[row[0]] = row[1]
	return result


func _has_cjk(text: String) -> bool:
	for i in range(text.length()):
		var c := text.unicode_at(i)
		if c >= 0x4E00 and c <= 0x9FFF:
			return true
	return false


func test_custom_csv_tables_match_between_zh_and_en() -> void:
	var zh := _read_custom_keys("res://localization/csv_convert/zh-Hans.csv")
	var en := _read_custom_keys("res://localization/csv_convert/en-US.csv")

	assert_bool(zh.is_empty()).is_false()
	assert_bool(en.is_empty()).is_false()
	assert_int(zh.size()).is_equal(en.size())

	for key in zh:
		assert_bool(en.has(key)).override_failure_message("Missing en-US key: %s" % key).is_true()
		assert_str(str(zh[key])).override_failure_message("Empty zh-Hans value: %s" % key).is_not_empty()
		assert_str(str(en[key])).override_failure_message("Empty en-US value: %s" % key).is_not_empty()
		assert_bool(_has_cjk(str(en[key]))).override_failure_message(
			"CJK leaked into en-US translation: %s" % key
		).is_false()


func test_translation_server_resolves_vanilla_and_custom_keys() -> void:
	var previous_locale := TranslationServer.get_locale()

	TranslationServer.set_locale("zh-Hans")
	assert_str(TranslationServer.translate("Main.UI.Back")).is_equal("返回")
	assert_str(TranslationServer.translate("Main.Terraria3D.MP.Title")).is_not_equal(
		"Main.Terraria3D.MP.Title"
	)

	TranslationServer.set_locale("en-US")
	assert_str(TranslationServer.translate("Main.UI.Back")).is_equal("Back")
	assert_str(TranslationServer.translate("Main.Terraria3D.MP.Title")).is_not_equal(
		"Main.Terraria3D.MP.Title"
	)

	TranslationServer.set_locale(previous_locale)
