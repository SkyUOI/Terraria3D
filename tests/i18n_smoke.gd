extends SceneTree

# Verifies that all custom localization keys exist in both zh-Hans and en-US CSV tables,
# no English custom text contains CJK characters, and Godot TranslationServer resolves them.

func _initialize():
	call_deferred("run")

func read_custom_keys(path: String) -> Dictionary:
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

func has_cjk(text: String) -> bool:
	for i in range(text.length()):
		var c := text.unicode_at(i)
		if c >= 0x4E00 and c <= 0x9FFF:
			return true
	return false

func run():
	var zh := read_custom_keys("res://localization/csv_convert/zh-Hans.csv")
	var en := read_custom_keys("res://localization/csv_convert/en-US.csv")
	if zh.is_empty() or en.is_empty():
		return fail("Custom localization rows missing from CSV files (zh=%d en=%d)." % [zh.size(), en.size()])
	if zh.size() != en.size():
		return fail("zh/en custom key counts differ (%d vs %d)." % [zh.size(), en.size()])
	for key in zh:
		if not en.has(key):
			return fail("Missing en-US key: " + key)
		if str(zh[key]).is_empty() or str(en[key]).is_empty():
			return fail("Empty translation for key: " + key)
		if has_cjk(str(en[key])):
			return fail("CJK characters leaked into en-US translation: " + key)

	TranslationServer.set_locale("zh-Hans")
	if TranslationServer.translate("Main.UI.Back") != "返回":
		return fail("Vanilla zh-Hans key Main.UI.Back did not resolve.")
	if TranslationServer.translate("Main.Terraria3D.MP.Title") == "Main.Terraria3D.MP.Title":
		return fail("Custom zh-Hans key did not resolve in TranslationServer.")
	TranslationServer.set_locale("en-US")
	if TranslationServer.translate("Main.UI.Back") != "Back":
		return fail("Vanilla en-US key Main.UI.Back did not resolve.")
	if TranslationServer.translate("Main.Terraria3D.MP.Title") == "Main.Terraria3D.MP.Title":
		return fail("Custom en-US key did not resolve in TranslationServer.")
	TranslationServer.set_locale("zh-Hans")

	print("i18n localization tables passed (%d custom keys in zh-Hans and en-US)." % zh.size())
	quit(0)

func fail(reason: String):
	push_error("I18N_FAIL: " + reason)
	quit(1)
