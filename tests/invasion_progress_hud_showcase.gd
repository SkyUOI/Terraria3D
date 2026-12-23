extends SceneTree

# Rendered Vulkan showcase for UI-INVASION-PROGRESS-HUD-VANILLA-PARITY:
# 01: Pumpkin Moon wave 10 (100/250) - Extra_12 icon, Legacy 84 title, Wave 10: 40%.
# 02: Frost Moon wave 14 (500/675) at alpha 0.4 - num = 0.5 + alpha*0.5 scaling around anchors.
# 03: Pirate Invasion cleared 30% - Extra_11 icon, Legacy 86 title, Cleared 30% bar.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _close(actual: float, expected: float, message: String, eps: float = 1.0) -> bool:
	if absf(actual - expected) <= eps:
		return true
	push_error("%s: expected %.2f got %.2f" % [message, expected, actual])
	return false

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 400
	player.HealthMax = 400
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	ui.visible = true
	await create_timer(1.5).timeout
	await process_frame
	ui.set_process(false)
	var hud: Control = ui.find_child("VanillaHudRoot", true, false)
	var w: float = hud.size.x
	var h: float = hud.size.y
	var ok := true

	# 01 Pumpkin Moon wave 10: 100/250 = 40%, Extra_12 + Legacy 84.
	ui.SetInvasionProgressPresentationForTest(2, 100, 250, 10, 1.0)
	await process_frame
	ok = ok and str(ui.InvasionProgressIconTexture).ends_with("Extra_12.png")
	ok = ok and str(ui.InvasionProgressTitleText) == str(TranslationServer.translate("Legacy.LegacyInterface.84"))
	ok = ok and str(ui.InvasionProgressWaveText).contains("40%")
	var wave_rect: Rect2 = ui.InvasionWavePanelRectForTest
	ok = ok and _close(wave_rect.position.x + wave_rect.size.x * 0.5, w - 120.0, "wave center x")
	ok = ok and _close(wave_rect.position.y + wave_rect.size.y * 0.5, h - 40.0, "wave center y")
	await shot("01_pumpkin_moon_wave")

	# 02 Frost Moon wave 14 at alpha 0.4: num = 0.5 + 0.4 * 0.5 = 0.7.
	ui.SetInvasionProgressPresentationForTest(1, 500, 675, 14, 0.4)
	await process_frame
	ok = ok and str(ui.InvasionProgressIconTexture).ends_with("Extra_8.png")
	ok = ok and str(ui.InvasionProgressTitleText) == str(TranslationServer.translate("Legacy.LegacyInterface.83"))
	wave_rect = ui.InvasionWavePanelRectForTest
	ok = ok and _close(wave_rect.size.x, 200.0 * 0.7, "alpha 0.4 scaled width", 0.2)
	ok = ok and _close(wave_rect.size.y, 45.0 * 0.7, "alpha 0.4 scaled height", 0.2)
	ok = ok and _close(wave_rect.position.x + wave_rect.size.x * 0.5, w - 120.0, "scaled wave center x")
	ok = ok and _close(wave_rect.position.y + wave_rect.size.y * 0.5, h - 40.0, "scaled wave center y")
	await shot("02_frost_moon_scaled_alpha")

	# 03 Pirate Invasion cleared 30%: Extra_11 + Legacy 86.
	ui.SetInvasionProgressPresentationForTest(6, 30, 100, 0, 1.0)
	await process_frame
	ok = ok and str(ui.InvasionProgressIconTexture).ends_with("Extra_11.png")
	ok = ok and str(ui.InvasionProgressTitleText) == str(TranslationServer.translate("Legacy.LegacyInterface.86"))
	ok = ok and str(ui.InvasionProgressWaveText).contains("30%")
	ok = ok and absf(float(ui.InvasionProgressFraction) - 0.30) < 0.001
	await shot("03_pirate_invasion_cleared")

	print("Invasion progress HUD showcase complete: ok=%s wave0=%s title0=%s waveText0=%s waveRect=%s" % [
		str(ok), str(ui.InvasionProgressIconTexture), str(ui.InvasionProgressTitleText),
		str(ui.InvasionProgressWaveText), str(ui.InvasionWavePanelRectForTest)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
