extends SceneTree

# Unified localization baker for Terraria3D.
# Merges unmodified vanilla 1.4.8.5 JSONs from vanilla-source/ with project
# additions/overrides from resources/locales/overrides/<locale>.json and writes
# compressed Godot .translation resources for all 12 locales under
# resources/locales/<locale>.translation.

const SOURCE := "res://vanilla-source/decompiled/Terraria/Localization/Content/"
const OVERRIDES := "res://resources/locales/overrides/"
const OUTPUT := "res://resources/locales/"

const SECTIONS := ["Game", "Items", "Legacy", "Main", "NPCs", "Projectiles", "Town"]
const LOCALES := [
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

var _trailing_comma_re := RegEx.new()


func _parse_json_file(path: String) -> Variant:
	var text := FileAccess.get_file_as_string(path)
	if text.is_empty():
		return null
	if text.begins_with("\uFEFF"):
		text = text.substr(1)
	text = _trailing_comma_re.sub(text, "$1", true)
	return JSON.parse_string(text)


func _merge_dict(base: Dictionary, override: Dictionary) -> void:
	for key in override:
		var value = override[key]
		if value is Dictionary and base.get(key) is Dictionary:
			_merge_dict(base[key], value)
		else:
			base[key] = value


func _collect(data: Dictionary, prefix: String, messages: Dictionary) -> void:
	for key in data:
		var path := prefix + "." + str(key)
		var value = data[key]
		if value is Dictionary:
			_collect(value, path, messages)
		elif value is String and not value.is_empty():
			messages[path] = value


func _load_locale_messages(locale: String) -> Variant:
	var section_dicts := {}
	for section in SECTIONS:
		var path: String = SOURCE + locale + "/" + section + ".json"
		var data = _parse_json_file(path)
		if not data is Dictionary:
			push_error("Invalid vanilla localization file: " + path)
			return null
		section_dicts[section] = data

	var override_path: String = OVERRIDES + locale + ".json"
	if FileAccess.file_exists(override_path):
		var overrides = _parse_json_file(override_path)
		if not overrides is Dictionary:
			push_error("Invalid override localization file: " + override_path)
			return null
		for stem in overrides:
			if not section_dicts.has(stem):
				section_dicts[stem] = {}
			if overrides[stem] is Dictionary:
				_merge_dict(section_dicts[stem], overrides[stem])

	var messages := {}
	for section in section_dicts:
		_collect(section_dicts[section], section, messages)
	return messages


func _initialize() -> void:
	_trailing_comma_re.compile(",(\\s*[\\}\\]])")
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUTPUT))

	var base_messages = _load_locale_messages("en-US")
	if not base_messages is Dictionary or base_messages.is_empty():
		push_error("Failed to load en-US base localization.")
		quit(1)
		return

	for locale in LOCALES:
		var messages = base_messages if locale == "en-US" else _load_locale_messages(locale)
		if not messages is Dictionary:
			quit(1)
			return

		var translation := Translation.new()
		translation.locale = locale
		var translated_count := 0
		for key in base_messages:
			if messages.has(key):
				translated_count += 1
				translation.add_message(key, messages[key])
			else:
				translation.add_message(key, base_messages[key])
		for key in messages:
			if not base_messages.has(key):
				translation.add_message(key, messages[key])

		for required_key in ["Legacy.LegacyMenu.12", "Main.UI.Back", "Main.Terraria3D.MP.Title"]:
			if not messages.has(required_key) and not base_messages.has(required_key):
				push_error("Missing required key %s in %s" % [required_key, locale])
				quit(1)
				return

		var out_path: String = OUTPUT + locale + ".translation"
		if ResourceSaver.save(translation, out_path, ResourceSaver.FLAG_COMPRESS) != OK:
			push_error("Failed to save " + out_path)
			quit(1)
			return
		print("%s: %d/%d keys translated" % [locale, translated_count, base_messages.size()])

	quit(0)
