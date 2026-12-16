class_name TestI18n
extends GdUnitTestSuite

# Verifies the unified localization pipeline:
# 1. zh-Hans and en-US override JSONs stay in sync with no CJK leaked into en-US.
# 2. All 12 baked .translation packs exist under resources/locales/ and stay in sync with overrides.
# 3. TranslationServer resolves preloaded (zh-Hans, en-US) and dynamically loaded packs.

const ALL_LOCALES := [
	"en-US",
	"zh-Hans",
	"de-DE",
	"it-IT",
	"fr-FR",
	"es-ES",
	"ru-RU",
	"pt-BR",
	"pl-PL",
	"ja-JP",
	"ko-KR",
	"zh-Hant",
]


func _flatten_dict(data: Dictionary, prefix: String, out: Dictionary) -> void:
	for key in data:
		var path := "%s.%s" % [prefix, str(key)] if not prefix.is_empty() else str(key)
		var value = data[key]
		if value is Dictionary:
			_flatten_dict(value, path, out)
		else:
			out[path] = str(value)


func _read_override_keys(locale: String) -> Dictionary:
	var path := "res://resources/locales/overrides/%s.json" % locale
	var text := FileAccess.get_file_as_string(path)
	if text.is_empty():
		return {}
	if text.begins_with("\uFEFF"):
		text = text.substr(1)
	var parsed = JSON.parse_string(text)
	if not parsed is Dictionary:
		return {}
	var out := {}
	_flatten_dict(parsed, "", out)
	return out


func _has_cjk(text: String) -> bool:
	for i in range(text.length()):
		var c := text.unicode_at(i)
		if c >= 0x4E00 and c <= 0x9FFF:
			return true
	return false


func test_override_tables_match_between_zh_and_en() -> void:
	var zh := _read_override_keys("zh-Hans")
	var en := _read_override_keys("en-US")

	assert_bool(zh.is_empty()).is_false()
	assert_bool(en.is_empty()).is_false()
	assert_int(zh.size()).is_equal(en.size())

	for key in zh:
		assert_bool(en.has(key)).override_failure_message("Missing en-US override key: %s" % key).is_true()
		assert_str(str(zh[key])).override_failure_message("Empty zh-Hans value: %s" % key).is_not_empty()
		assert_str(str(en[key])).override_failure_message("Empty en-US value: %s" % key).is_not_empty()
		assert_bool(_has_cjk(str(en[key]))).override_failure_message(
			"CJK leaked into en-US override: %s" % key
		).is_false()


func test_all_twelve_locale_packs_exist_and_stay_in_sync() -> void:
	var en_overrides := _read_override_keys("en-US")
	var zh_overrides := _read_override_keys("zh-Hans")

	for locale in ALL_LOCALES:
		var path := "res://resources/locales/%s.translation" % locale
		assert_bool(ResourceLoader.exists(path)).override_failure_message("Missing pack: %s" % path).is_true()
		var pack := load(path) as Translation
		assert_object(pack).override_failure_message("Failed to load pack: %s" % path).is_not_null()
		assert_str(pack.get_message("Main.UI.Back")).override_failure_message(
			"Missing vanilla key Main.UI.Back in %s" % locale
		).is_not_empty()
		assert_str(pack.get_message("Legacy.LegacyMenu.12")).override_failure_message(
			"Missing vanilla key Legacy.LegacyMenu.12 in %s" % locale
		).is_not_empty()

		for key in en_overrides:
			var msg := pack.get_message(key)
			assert_str(msg).override_failure_message(
				"Baked pack %s is missing override key %s (rerun scripts/bake_locales.gd)" % [locale, key]
			).is_not_empty()
			if locale == "en-US":
				assert_str(msg).override_failure_message(
					"en-US pack out of sync with overrides for %s" % key
				).is_equal(str(en_overrides[key]))
			elif locale == "zh-Hans":
				assert_str(msg).override_failure_message(
					"zh-Hans pack out of sync with overrides for %s" % key
				).is_equal(str(zh_overrides[key]))


func test_translation_server_resolves_preloaded_and_dynamic_locales() -> void:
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

	var ja_pack := load("res://resources/locales/ja-JP.translation") as Translation
	assert_object(ja_pack).is_not_null()
	TranslationServer.add_translation(ja_pack)
	TranslationServer.set_locale("ja-JP")
	assert_str(TranslationServer.translate("Main.UI.Back")).is_not_equal("Main.UI.Back")
	assert_str(TranslationServer.translate("Main.Terraria3D.MP.Title")).is_not_equal(
		"Main.Terraria3D.MP.Title"
	)
	TranslationServer.remove_translation(ja_pack)

	TranslationServer.set_locale(previous_locale)
