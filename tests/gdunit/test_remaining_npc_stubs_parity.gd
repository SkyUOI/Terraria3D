extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for NPC-REMAINING-12-STUBS-PARITY:
# Clears the last registered_stub NPC entries against vanilla 1.4.5.8:
# - Critter variants 149 PenguinBlack, 363 Duck2, 365 DuckWhite2, 603 Seagull2
#   (plus 364 DuckWhite natural form): vanilla sheets/frames/sizes/catch items,
#   Bug Net capture, Bestiary icons and AI_068 water-bird form transforms.
# - Phantasm Dragon 455-459: exact 30-segment vanilla AI_006 layout + 36 px spacing.
# - Moon Leech Clot 401 and Pumpking Blade 328 live subsystem/visual audits.

const VARIANTS := {
	"PenguinBlack": {"sheet": 149, "frames": 12, "w": 16, "h": 34, "item": "Penguin", "biome": "Snow", "natural": true},
	"DuckWhite": {"sheet": 364, "frames": 15, "w": 22, "h": 26, "item": "Duck", "biome": "Forest", "natural": true},
	"Duck2": {"sheet": 363, "frames": 15, "w": 28, "h": 22, "item": "MallardDuck", "biome": "Forest", "natural": false},
	"DuckWhite2": {"sheet": 365, "frames": 15, "w": 28, "h": 22, "item": "Duck", "biome": "Forest", "natural": false},
	"Seagull2": {"sheet": 603, "frames": 15, "w": 28, "h": 22, "item": "Seagull", "biome": "Ocean", "natural": false},
}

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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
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

func _count_drops(item_id: String) -> int:
	var total := 0
	for drop in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(drop) and str(drop.ItemId) == item_id:
			total += int(drop.Amount)
	return total

func _place_in_front(critter: Node, camera: Camera3D) -> void:
	critter.set_physics_process(false)
	var forward: Vector3 = -camera.global_basis.z.normalized()
	critter.global_position = camera.global_position + forward * 1.5
	critter.velocity = Vector3.ZERO

func test_critter_variants_spawn_capture_transform_bestiary_and_pools() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawner = world.SpawnManager
	var ui = world.get_node("MainGameUI")
	var camera := get_tree().root.get_camera_3d()
	assert_object(camera).override_failure_message("Missing player camera").is_not_null()
	if camera == null:
		await Helper.dispose_world(self, world)
		return
	var all_types: Array = Array(spawner.CritterCatalogTypesForTest())
	assert_int(all_types.size()).is_equal(42)
	assert_bool(all_types.has("PenguinBlack")).is_true()
	assert_bool(all_types.has("DuckWhite")).is_true()
	assert_str(str(spawner.CritterCatchItemForTest("Duck2"))).is_equal("MallardDuck")
	assert_str(str(spawner.CritterCatchItemForTest("DuckWhite2"))).is_equal("Duck")
	assert_str(str(spawner.CritterCatchItemForTest("Seagull2"))).is_equal("Seagull")

	player.ClearMainInventory()
	player.GiveItem("BugNet", 1)
	assert_bool(player.SelectItemById("BugNet")).is_true()
	for type_id in VARIANTS:
		var spec: Dictionary = VARIANTS[type_id]
		# Sprite sheet, item, Bestiary entity and localization are present.
		assert_bool(ResourceLoader.exists("res://resources/images/NPC_%d.png" % int(spec["sheet"]))).override_failure_message(
			"Missing NPC_%d sprite for %s" % [int(spec["sheet"]), str(type_id)]).is_true()
		var name_key := "NPCs.NPCName." + str(type_id)
		var translated := str(TranslationServer.translate(name_key))
		assert_bool(translated != name_key and not translated.is_empty() and not translated.contains("{$")).override_failure_message(
			"Missing vanilla NPC name for " + str(type_id)).is_true()
		var before_drop := _count_drops(str(spec["item"]))
		var critter = spawner.SpawnAmbientCritterForTest(
			str(type_id), player.global_position + Vector3(0.0, 1.0, -2.0))
		assert_object(critter).override_failure_message("Could not spawn " + str(type_id)).is_not_null()
		if critter == null:
			continue
		assert_str(str(critter.TypeId)).is_equal(str(type_id))
		assert_int(int(critter.Health.MaxHealth)).is_equal(5)
		assert_bool(bool(critter.Catchable)).is_true()
		var sprite = critter.get_node("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("NPC_%d" % int(spec["sheet"]))
			assert_int(int(sprite.TotalFrames)).is_equal(int(spec["frames"]))
		var collider = critter.get_node("HitCollider")
		assert_object(collider).is_not_null()
		if collider != null and collider.shape is BoxShape3D:
			var expected := Vector3(float(spec["w"]), float(spec["h"]), min(float(spec["w"]), float(spec["h"]))) * 0.03125
			assert_float(collider.shape.size.x).is_equal_approx(expected.x, 0.001)
			assert_float(collider.shape.size.y).is_equal_approx(expected.y, 0.001)
			assert_float(collider.shape.size.z).is_equal_approx(expected.z, 0.001)
		assert_bool(world.WorldEvents.HasBestiarySighted(str(type_id))).override_failure_message(
			"Spawning should record Bestiary sight for " + str(type_id)).is_true()
		var model_path := "res://src/entities/critters/models/%s.scn" % str(type_id)
		if ResourceLoader.exists(model_path):
			assert_object(critter.get_node_or_null("Critter3dModel")).override_failure_message(
				"Missing Critter3dModel for " + str(type_id)).is_not_null()

		# Capture with the Bug Net drops the vanilla catch item (MallardDuck for 363,
		# Duck for 365, Seagull for 603, Penguin for 149/364).
		_place_in_front(critter, camera)
		assert_bool(player.SelectItemById("BugNet")).is_true()
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(_count_drops(str(spec["item"])) - before_drop).override_failure_message(
			"Bug Net did not catch %s -> %s" % [str(type_id), str(spec["item"])]).is_equal(1)
		assert_bool(not is_instance_valid(critter) or critter.is_queued_for_deletion()).override_failure_message(
			"Caught critter %s should be removed" % str(type_id)).is_true()
		for drop in get_tree().get_nodes_in_group("dropped_item"):
			if is_instance_valid(drop):
				drop.queue_free()
		await get_tree().process_frame

	# Vanilla AI_068 form transitions: falling/wet base bird -> flying variant -> base bird.
	var pairs := [["Duck", "Duck2", "NPC_363"], ["DuckWhite", "DuckWhite2", "NPC_365"], ["Seagull", "Seagull2", "NPC_603"]]
	for pair in pairs:
		var base_id := str(pair[0])
		var fly_id := str(pair[1])
		var fly_sheet := str(pair[2])
		var bird = spawner.SpawnAmbientCritterForTest(base_id, player.global_position + Vector3(2.0, 1.0, 0.0))
		assert_object(bird).override_failure_message("Missing base bird " + base_id).is_not_null()
		if bird == null:
			continue
		bird.set_physics_process(false)
		assert_bool(bird.TryTransformForWaterOrFall(true, true)).override_failure_message(
			"%s should transform to %s when wet/falling" % [base_id, fly_id]).is_true()
		assert_str(str(bird.TypeId)).is_equal(fly_id)
		assert_str(str(bird.get_node("Hd2dSprite").SpriteName)).is_equal(fly_sheet)
		assert_int(int(bird.FormTransformCount)).is_equal(1)
		assert_str(str(bird.LastTransformFrom)).is_equal(base_id)
		assert_str(str(bird.LastTransformTo)).is_equal(fly_id)
		assert_bool(bool(bird.IsFlying)).is_true()
		assert_bool(bird.TryTransformForWaterOrFall(false, false)).override_failure_message(
			"%s should return to %s when dry" % [fly_id, base_id]).is_true()
		assert_str(str(bird.TypeId)).is_equal(base_id)
		assert_int(int(bird.FormTransformCount)).is_equal(2)
		assert_bool(bool(bird.IsFlying)).is_false()
		bird.queue_free()
		await get_tree().process_frame

	# Bestiary entries show the new critter sheets.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book := ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null:
		book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var search := ui.find_child("BestiarySearch", true, false) as LineEdit
	var selected := ui.find_child("SelectedEntry", true, false) as Label
	var icon := ui.find_child("SelectedIcon", true, false) as TextureRect
	assert_object(search).is_not_null()
	assert_object(selected).is_not_null()
	assert_object(icon).is_not_null()
	if search != null and selected != null and icon != null:
		for type_id in VARIANTS:
			var spec: Dictionary = VARIANTS[type_id]
			search.text = str(type_id)
			search.emit_signal("text_changed", str(type_id))
			await get_tree().process_frame
			var entry := ui.find_child("Entry_" + str(type_id), true, false) as TextureButton
			assert_object(entry).override_failure_message("Missing Bestiary entry " + str(type_id)).is_not_null()
			if entry == null:
				continue
			assert_bool(entry.is_visible_in_tree()).is_true()
			entry.emit_signal("pressed")
			await get_tree().process_frame
			assert_str(selected.text).is_equal(str(TranslationServer.translate("NPCs.NPCName." + str(type_id))))
			var atlas := icon.texture as AtlasTexture
			assert_object(atlas).override_failure_message("Missing icon atlas for " + str(type_id)).is_not_null()
			if atlas != null:
				assert_str(atlas.atlas.resource_path.get_file()).is_equal("NPC_%d.png" % int(spec["sheet"]))
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)

func test_cultist_dragon_30_segment_layout_and_spacing() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var boss = world.SpawnManager.SpawnBossAt("LunaticCultist", player.global_position + Vector3(0.0, 5.0, -12.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(boss).is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	var dragon = world.SpawnManager.SpawnCultistDragon(boss, player.global_position + Vector3(0.0, 3.0, -6.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(dragon).is_not_null()
	if dragon == null:
		boss.queue_free()
		await Helper.dispose_world(self, world)
		return
	assert_int(int(dragon.SegmentCount)).override_failure_message(
		"Phantasm Dragon must have vanilla 30 trailing segments").is_equal(30)

	# Vanilla AI_006 type 454 spawn layout: 6x 455, 21x 456, then 457, 458, 459.
	var counts := {}
	var prev_pos: Vector3 = dragon.global_position
	var first_pos: Vector3 = Vector3.ZERO
	for i in range(30):
		var seg = dragon.get_node_or_null("DragonSegment_%d" % i)
		assert_object(seg).override_failure_message("Missing DragonSegment_%d" % i).is_not_null()
		if seg == null:
			continue
		var sprite_name := str(seg.SpriteName)
		counts[sprite_name] = int(counts.get(sprite_name, 0)) + 1
		if i == 0:
			first_pos = seg.global_position
		var link_dist: float = seg.global_position.distance_to(prev_pos)
		assert_float(link_dist).override_failure_message(
			"Dragon segment %d spacing expected 36 px (1.125 m), got %.4f" % [i, link_dist]
		).is_equal_approx(36.0 * 0.03125, 0.03)
		prev_pos = seg.global_position
		var model_map := {
			"NPC_455": "CultistDragonBody1", "NPC_456": "CultistDragonBody2",
			"NPC_457": "CultistDragonBody3", "NPC_458": "CultistDragonBody4",
			"NPC_459": "CultistDragonTail",
		}
		var model_path := "res://src/entities/enemies/models/%s.scn" % str(model_map.get(sprite_name, ""))
		if ResourceLoader.exists(model_path):
			assert_object(seg.get_node_or_null("Enemy3dModel")).override_failure_message(
				"Missing 3D model for %s segment %d" % [sprite_name, i]).is_not_null()
	assert_int(int(counts.get("NPC_455", 0))).is_equal(6)
	assert_int(int(counts.get("NPC_456", 0))).is_equal(21)
	assert_int(int(counts.get("NPC_457", 0))).is_equal(1)
	assert_int(int(counts.get("NPC_458", 0))).is_equal(1)
	assert_int(int(counts.get("NPC_459", 0))).is_equal(1)
	var tail = dragon.get_node_or_null("DragonSegment_29")
	assert_object(tail).is_not_null()
	if tail != null:
		assert_str(str(tail.SpriteName)).is_equal("NPC_459")
	assert_float(first_pos.distance_to(dragon.global_position)).is_equal_approx(36.0 * 0.03125, 0.03)
	boss.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_moon_leech_401_and_pumpking_blade_328_live_subsystems() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# NPC 401 Moon Leech Clot is represented by MoonLeechClot (projectile 456 + NPC_401 sprite).
	assert_bool(ResourceLoader.exists("res://resources/images/NPC_401.png")).is_true()
	var ml = world.SpawnManager.SpawnBossNearPlayer("MoonLord")
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(ml).is_not_null()
	if ml != null:
		ml.set_physics_process(false)
		for part in get_tree().get_nodes_in_group("boss_part"):
			if is_instance_valid(part):
				part.set_physics_process(false)
		var head: Node = null
		var left: Node = null
		var right: Node = null
		for part in get_tree().get_nodes_in_group("boss_part"):
			if not is_instance_valid(part):
				continue
			var kind := str(part.PartKind)
			if kind == "MoonLordHead": head = part
			elif kind == "MoonLordHandLeft": left = part
			elif kind == "MoonLordHandRight": right = part
		assert_object(head).is_not_null()
		assert_object(left).is_not_null()
		assert_object(right).is_not_null()
		if head != null and left != null and right != null:
			# Vanilla NPC 401 heal order: Head -> Core -> left Hand -> right Hand, up to 1000.
			head.Health.CurrentHealth = head.Health.MaxHealth - 500
			ml.Health.CurrentHealth = ml.Health.MaxHealth - 100
			left.Health.CurrentHealth = left.Health.MaxHealth - 1000
			right.Health.CurrentHealth = right.Health.MaxHealth - 1000
			assert_int(int(ml.HealMoonLordParts(1000))).is_equal(1000)
			assert_int(int(head.Health.CurrentHealth)).is_equal(int(head.Health.MaxHealth))
			assert_int(int(ml.Health.CurrentHealth)).is_equal(int(ml.Health.MaxHealth))
			assert_int(int(left.Health.CurrentHealth)).is_equal(int(left.Health.MaxHealth) - 600)
			assert_int(int(right.Health.CurrentHealth)).is_equal(int(right.Health.MaxHealth) - 1000)
			var leech = world.SpawnManager.SpawnMoonLeechClot(
				player.global_position + Vector3(2.0, 1.0, 0.0), Vector3.LEFT, ml, head, player)
			await get_tree().process_frame
			assert_object(leech).is_not_null()
			if leech != null:
				assert_int(int(leech.Damage)).is_equal(0)
				assert_str(str(leech.get_node("ClotSprite").SpriteName)).is_equal("NPC_401")
				assert_str(str(leech.get_node("LeechSprite").SpriteName)).is_equal("Projectile_456")
				leech.queue_free()
		ml.queue_free()
		await get_tree().process_frame
		await get_tree().process_frame
	for node in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(node) and node.is_queued_for_deletion() == false:
			node.queue_free()
	await get_tree().process_frame

	# NPC 328 Pumpking Blade: two model arms + Blades attack emitting Projectile_329.
	var pumpking = world.SpawnManager.SpawnBossAt("Pumpking", player.global_position + Vector3(0.0, 5.0, -10.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_object(pumpking).is_not_null()
	if pumpking != null:
		pumpking.set_physics_process(false)
		if ResourceLoader.exists("res://src/entities/bosses/models/PumpkingBlade.scn"):
			var model_holder = pumpking.get_node_or_null("Model/Model3D")
			assert_object(model_holder).override_failure_message("Missing Pumpking Model/Model3D").is_not_null()
			if model_holder != null:
				assert_object(model_holder.get_node_or_null("PumpkingBladeLeft")).override_failure_message(
					"Missing PumpkingBladeLeft NPC 328 arm").is_not_null()
				assert_object(model_holder.get_node_or_null("PumpkingBladeRight")).override_failure_message(
					"Missing PumpkingBladeRight NPC 328 arm").is_not_null()
		pumpking.ForceMoonEventAttack("Blades")
		assert_int(int(pumpking.MoonEventAttackMode)).is_equal(2)
		assert_str(str(pumpking.LastMoonEventAttack)).is_equal("PumpkingBlades")
		pumpking.set_physics_process(true)
		var found_blade := false
		for _i in range(20):
			await get_tree().physics_frame
			for proj in get_tree().get_nodes_in_group("moon_projectile"):
				if is_instance_valid(proj) and str(proj.SpriteName) == "Projectile_329":
					found_blade = true
					break
			if found_blade:
				break
		assert_bool(found_blade).override_failure_message(
			"PumpkingBlades mode should fire NPC 328 Projectile_329 arms").is_true()
		pumpking.queue_free()
		await get_tree().process_frame
	for proj in get_tree().get_nodes_in_group("moon_projectile"):
		if is_instance_valid(proj):
			proj.queue_free()
	await Helper.dispose_world(self, world)
