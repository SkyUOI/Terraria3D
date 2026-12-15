extends SceneTree

# Use the same file.section.key convention as the project's CSV importer.
const SOURCE := "res://vanilla-source/decompiled/Terraria/Localization/Content/"
const OUTPUT := "res://resources/locales/"

func collect(data: Dictionary, prefix: String, messages: Dictionary) -> void:
	for key in data:
		var path := prefix + "." + str(key)
		if data[key] is Dictionary:
			collect(data[key], path, messages)
		elif data[key] is String and not data[key].is_empty():
			messages[path] = data[key]

func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(OUTPUT)
	var english := FileAccess.open("res://localization/csv_convert/en-US.csv", FileAccess.READ)
	english.get_csv_line()
	var base := {}
	while not english.eof_reached():
		var row := english.get_csv_line()
		if row.size() == 2:
			base[row[0]] = row[1]
	for locale in ["de-DE", "it-IT", "fr-FR", "es-ES", "ru-RU", "pt-BR", "pl-PL", "ja-JP", "ko-KR", "zh-Hant"]:
		var messages := {}
		for section in ["Game", "Items", "Legacy", "Main", "NPCs", "Projectiles", "Town"]:
			var path: String = SOURCE + locale + "/" + section + ".json"
			var data = JSON.parse_string(FileAccess.get_file_as_string(path))
			if not data is Dictionary:
				push_error("Invalid localization file " + path)
				quit(1)
				return
			collect(data, section, messages)
		var translation := Translation.new()
		translation.locale = locale
		var count := 0
		for key in base:
			if messages.has(key):
				count += 1
			translation.add_message(key, messages.get(key, base[key]))
		if not messages.has("Legacy.LegacyMenu.12") or ResourceSaver.save(translation, OUTPUT + locale + ".translation", ResourceSaver.FLAG_COMPRESS) != OK:
			push_error("Failed to build " + locale)
			quit(1)
			return
		print(locale, " translated keys ", count, "/", base.size())
	quit()
