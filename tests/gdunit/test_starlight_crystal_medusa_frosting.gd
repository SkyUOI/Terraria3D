class_name TestStarlightCrystalMedusaFrosting
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 projectile weapons batch:
# - Starlight (Item 4923, internal id PiercingStarlight): useStyle 13, noMelee,
#   channel, useAnimation 18, useTime 6, damage 80, crit 10, KB 4, shoot 927,
#   shootSpeed 15. Projectile 927 aiStyle 75 held stab: scale ai1 =
#   GetAdjustedItemScale * Utils.Remap(1/attackSpeed, 1, 1/3, 1, 2), 40*scale px
#   wide sweep 0..5*width*scale px, SoundID.Item1 every 6 ticks, 4-update owner
#   immunity, dies when channel stops.
# - Crystal Serpent (Item 3209): magic mana 9, useTime/useAnimation 29, damage 40,
#   KB 4.4, shoot 521, shootSpeed 8.5, autoReuse. Projectile 521 extraUpdates 1,
#   penetrate 1, alpha -50/update; OnKill spawns 3-5 Projectile 522 (damage*0.8,
#   KB*0.8, random 7-10 px/update, gravity 0.2, Y cap 18, X drag 0.98, 40 updates,
#   tile bounce, invisible sprite + 254/255 dust trail).
# - Medusa Head (Item 3269): magic mana 15 (item use skips mana), useTime 20,
#   autoReuse, reuseDelay 10, damage 40, KB 2, channel; held Projectile 535 fires
#   up to 3 nearest LOS enemies within 320px every 15 ticks (15 mana per volley)
#   with 4 decorative rays, 20-update ray visuals, idle frames 0..7/attack 8..11.
# - Wand of Frosting (Item 5147): magic mana 2, useTime/useAnimation 26, damage 15,
#   crit 10, shoot 979, shootSpeed 7, no autoReuse; Projectile 979 penetrate 2,
#   1/2 Frostburn 1/3 60-240 ticks else 60-120 ticks, 40 updates, after update 20
#   velocity.X*0.99 and gravity 0.1 px/update, invisible sprite + DustID 135 trail.

const PX := 0.5 / 16.0
const FORWARD := Vector3.FORWARD

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 1000000
	player.HealthMax = 1000000
	player.Mana = 500
	player.ManaMax = 500
	player.set_physics_process(false)
	player.set_process(false)
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetStarlightCrystalMedusaFrostingForTest()
	player.ResetUseCooldownForTest()
	player.ClearWeaponHitImmunityForTest()
	player.UseHeldOverrideForTest = false
	player.AutoReuseAllItemsForTest = false
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _stage(player: CharacterBody3D) -> Camera3D:
	player.global_position = player.global_position + Vector3(0.0, 27.0, -10.0)
	for _i in range(4):
		await get_tree().physics_frame
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = FORWARD
	player.SetThirdPersonView(false)
	player.velocity = Vector3.ZERO
	return get_tree().root.get_camera_3d()

func _clear_combat() -> void:
	for group_name in [
		"starlight_held", "medusa_head_held", "crystal_serpent_projectile",
		"wand_of_frosting_projectile", "crystal_shard_dust",
		"wand_of_frosting_dust", "magic_projectile", "moon_event_enemy",
		"enemy", "dropped_item", "vanilla_dust",
	]:
		for node in get_tree().get_nodes_in_group(str(group_name)):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame

func _select(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.Mana = 500

func _spawn_dummy(world: Node, pos: Vector3, hp: int = 100000, npc_id: int = 305) -> Node:
	var dummy = world.WorldEvents.SpawnMoonEventEnemyForTest(npc_id, pos)
	assert_object(dummy).override_failure_message("Failed to spawn test dummy").is_not_null()
	if dummy != null:
		dummy.set_physics_process(false)
		dummy.set_process(false)
		dummy.global_position = pos
		dummy.velocity = Vector3.ZERO
		dummy.Health.Defense = 0
		dummy.Health.DefensePenalty = 0
		dummy.Health.KnockbackResistance = 0.0
		dummy.Health.MaxHealth = hp
		dummy.Health.CurrentHealth = hp
		dummy.ClearEntityDebuffsForTest()
	return dummy

func _spawn_medusa_dummy(world: Node, player: CharacterBody3D, distance: float,
		lateral: float = 0.0, hp: int = 100000) -> Node:
	var pos: Vector3 = player.global_position + Vector3.UP * 0.6 + FORWARD * distance
	pos += Vector3.RIGHT * lateral
	return _spawn_dummy(world, pos, hp)

func _spawn_camera_line_dummy(world: Node, player: CharacterBody3D, distance: float,
		lateral: float = 0.0, hp: int = 100000) -> Node:
	var pos: Vector3 = player.AimOrigin + FORWARD * distance - Vector3.UP * 0.6
	pos += Vector3.RIGHT * lateral
	return _spawn_dummy(world, pos, hp)

func _active_group(group_name: String) -> Array:
	var out: Array = []
	for node in get_tree().get_nodes_in_group(group_name):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if node.get("Finished") != null and bool(node.get("Finished")):
			continue
		out.append(node)
	return out

func _active_crystal_shards() -> Array:
	var out: Array = []
	for node in _active_group("crystal_serpent_projectile"):
		if int(node.get("ProjectileId")) == 522:
			out.append(node)
	return out

func _close(actual: float, expected: float, message: String, epsilon: float = 0.003) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func _assert_normal_or_crit(dealt: int, base_damage: int, message: String) -> void:
	var normal_ok := dealt >= int(base_damage * 0.85) and dealt <= int(base_damage * 1.15) + 1
	var crit_ok := dealt >= int(base_damage * 0.85) * 2 and dealt <= int(base_damage * 1.15) * 2 + 2
	assert_bool(normal_ok or crit_ok).override_failure_message(
		"%s: got %d for base %d" % [message, dealt, base_damage]).is_true()

func test_starlight_crystal_medusa_frosting_data_assets_localization_timings() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	for spec in [[521, 16, 16], [522, 16, 16], [535, 48, 576], [536, 20, 100], [979, 40, 40], [927, 72, 72]]:
		var path := "res://resources/images/Projectile_%d.png" % int(spec[0])
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing sprite " + path).is_true()
		var tex: Texture2D = load(path)
		assert_int(tex.get_width()).is_equal(int(spec[1]))
		assert_int(tex.get_height()).is_equal(int(spec[2]))
	for icon in ["Item_4923", "Item_3209", "Item_3269", "Item_5147"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % icon)
			).override_failure_message("Missing icon " + icon).is_true()

	var parsed: Variant = JSON.parse_string(
		FileAccess.get_file_as_string("res://resources/data/vanilla/items.json"))
	assert_object(parsed).is_not_null()
	if typeof(parsed) == TYPE_DICTIONARY:
		var items: Dictionary = parsed["items"]
		var starlight: Dictionary = items["PiercingStarlight"]
		assert_int(int(starlight.get("damage", 0))).is_equal(80)
		assert_int(int(starlight.get("critBonus", 0))).is_equal(10)
		assert_float(float(starlight.get("knockBack", 0.0))).is_equal_approx(4.0, 0.001)
		assert_bool(bool(starlight.get("channel", false))).is_true()
		var serpent: Dictionary = items["CrystalSerpent"]
		assert_int(int(serpent.get("damage", 0))).is_equal(40)
		assert_float(float(serpent.get("knockBack", 0.0))).is_equal_approx(4.4, 0.001)
		assert_bool(bool(serpent.get("autoReuse", false))).is_true()
		var medusa: Dictionary = items["MedusaHead"]
		assert_int(int(medusa.get("damage", 0))).is_equal(40)
		assert_float(float(medusa.get("knockBack", 0.0))).is_equal_approx(2.0, 0.001)
		assert_bool(bool(medusa.get("channel", false))).is_true()
		var wand: Dictionary = items["WandofFrosting"]
		assert_int(int(wand.get("damage", 0))).is_equal(15)
		assert_int(int(wand.get("critBonus", 0))).is_equal(10)
		assert_bool(bool(wand.get("autoReuse", false))).is_false()

	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in [
			"Items.ItemName.PiercingStarlight", "Items.ItemTooltip.PiercingStarlight",
			"Items.ItemName.CrystalSerpent", "Items.ItemTooltip.CrystalSerpent",
			"Items.ItemName.MedusaHead",
			"Items.ItemName.WandofFrosting", "Items.ItemTooltip.WandofFrosting",
		]:
			var text := str(TranslationServer.translate(key))
			assert_bool(text != key and not text.is_empty()).override_failure_message(
				"Missing vanilla localization %s (%s)" % [key, locale]).is_true()
	TranslationServer.set_locale(previous_locale)

	# Magic mana costs; Medusa Head reports 15 but item use skips mana.
	assert_int(int(player.GetMagicManaCost("CrystalSerpent"))).is_equal(9)
	assert_int(int(player.GetMagicManaCost("WandofFrosting"))).is_equal(2)
	assert_int(int(player.GetMagicManaCost("MedusaHead"))).is_equal(15)
	assert_int(int(player.GetMagicManaCost("PiercingStarlight"))).is_equal(-1)
	_close(float(player.StarlightScaleForMeleeSpeedForTest(1.0)), 1.0,
		"Starlight scale at meleeSpeed 1")
	_close(float(player.StarlightScaleForMeleeSpeedForTest(1.12)),
		1.0 + 1.5 * (1.0 - 1.0 / 1.12), "Starlight scale at 1.12 attack speed")
	_close(float(player.StarlightScaleForMeleeSpeedForTest(3.0)), 2.0,
		"Starlight scale at 3x attack speed")

	# Starlight timings and held projectile.
	player.UseHeldOverrideForTest = true
	_select(player, "PiercingStarlight")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).is_false()
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 6.0 / 60.0, "Starlight useTime 6")
	_close(float(player.LastSwingDuration), 18.0 / 60.0, "Starlight useAnimation 18")
	assert_int(int(player.StarlightHeldSpawnedForTest)).is_equal(1)
	var held_starlight = player.ActiveStarlightHeldForTest()
	assert_object(held_starlight).is_not_null()
	if held_starlight != null:
		held_starlight.set_physics_process(false)
		assert_int(int(held_starlight.ProjectileId)).is_equal(927)
		_close(float(held_starlight.Ai1Scale), 1.0, "Starlight scale 1")
		_close(float(held_starlight.ShootSpeedPxPerTick), 15.0, "Starlight shootSpeed 15")
		assert_bool(bool(held_starlight.ChannelActive)).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(player.StarlightHeldSpawnedForTest)).is_equal(1)
	await _clear_combat()
	# Feral Claws melee speed scales Starlight cooldown/swing animation and ai1, but
	# AI_075 keeps raw shootSpeed 15 px/tick.
	player.ClearMainInventory()
	player.GiveItem("FeralClaws", 1)
	assert_bool(player.EquipAccessory("FeralClaws")).is_true()
	_select(player, "PiercingStarlight")
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 6.0 / 60.0 / 1.12, "Starlight cooldown 1.12x")
	_close(float(player.LastSwingDuration), 18.0 / 60.0 / 1.12, "Starlight swing 1.12x")
	var held_fast = player.ActiveStarlightHeldForTest()
	if held_fast != null:
		_close(float(held_fast.Ai1Scale), 1.0 + 1.5 * (1.0 - 1.0 / 1.12),
			"Starlight ai1 scale with Feral Claws")
		_close(float(held_fast.ShootSpeedPxPerTick), 15.0,
			"Starlight shootSpeed remains 15 under melee speed")
	await _clear_combat()
	player.ClearEquippedGear()
	player.ClearMainInventory()

	# Crystal Serpent timings/mana and pulse spawn.
	_select(player, "CrystalSerpent")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).is_true()
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 29.0 / 60.0, "Crystal Serpent useTime 29")
	_close(float(player.LastSwingDuration), 29.0 / 60.0, "Crystal Serpent useAnimation 29")
	assert_int(int(player.Mana)).is_equal(491)
	assert_int(int(player.CrystalSerpentShotsFiredForTest)).is_equal(1)
	var pulses := _active_group("crystal_serpent_projectile")
	assert_int(pulses.size()).is_equal(1)
	if pulses.size() == 1:
		var pulse = pulses[0]
		pulse.set_physics_process(false)
		assert_int(int(pulse.ProjectileId)).is_equal(521)
		assert_int(int(pulse.ExtraUpdates)).is_equal(1)
		assert_int(int(pulse.PierceRemaining)).is_equal(1)
		_close(float(pulse.VelocityPxPerUpdate.length()), 8.5, "Pulse shootSpeed 8.5")
		assert_int(int(pulse.Alpha)).is_equal(255)
	await _clear_combat()

	# Wand of Frosting timings/mana/no autoReuse and bolt spawn.
	player.ResetUseCooldownForTest()
	_select(player, "WandofFrosting")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).is_false()
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 26.0 / 60.0, "Wand useTime 26")
	_close(float(player.LastSwingDuration), 26.0 / 60.0, "Wand useAnimation 26")
	assert_int(int(player.Mana)).is_equal(498)
	assert_int(int(player.WandOfFrostingShotsFiredForTest)).is_equal(1)
	var bolts := _active_group("wand_of_frosting_projectile")
	assert_int(bolts.size()).is_equal(1)
	if bolts.size() == 1:
		var bolt = bolts[0]
		bolt.set_physics_process(false)
		assert_int(int(bolt.ProjectileId)).is_equal(979)
		assert_int(int(bolt.PierceRemaining)).is_equal(2)
		_close(float(bolt.VelocityPxPerUpdate.length()), 7.0, "Wand shootSpeed 7")
	await _clear_combat()

	# Medusa Head timings: channel start spends no mana, does not auto-shoot.
	player.UseHeldOverrideForTest = true
	_select(player, "MedusaHead")
	assert_bool(bool(player.SelectedItemAllowsHeldUse)).is_true()
	player.UseSelectedItem()
	_close(float(player.GetUseCooldownForTest()), 20.0 / 60.0, "Medusa Head useTime 20")
	_close(float(player.LastSwingDuration), 20.0 / 60.0, "Medusa Head useAnimation 20")
	assert_int(int(player.Mana)).is_equal(500)
	assert_int(int(player.MedusaHeadHeldSpawnedForTest)).is_equal(1)
	var held_medusa = player.ActiveMedusaHeadHeldForTest()
	assert_object(held_medusa).is_not_null()
	if held_medusa != null:
		held_medusa.set_physics_process(false)
		assert_int(int(held_medusa.ProjectileId)).is_equal(535)
		assert_int(int(held_medusa.VolleysFired)).is_equal(0)
		assert_bool(bool(held_medusa.ChannelActive)).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(player.MedusaHeadHeldSpawnedForTest)).is_equal(1)
	await _clear_combat()
	player.UseHeldOverrideForTest = false
	await Helper.dispose_world(self, world)

func test_starlight_held_sweep_scale_immunity_and_channel() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	# Close target in the 200*scale px sweep; sound every 6 ticks; 4-tick immunity.
	var dummy = _spawn_dummy(world,
		player.global_position + Vector3.UP * 0.6 + FORWARD * 2.2, 100000)
	player.UseHeldOverrideForTest = true
	_select(player, "PiercingStarlight")
	player.UseSelectedItem()
	var held = player.ActiveStarlightHeldForTest()
	assert_object(held).is_not_null()
	if held == null:
		await Helper.dispose_world(self, world)
		return
	held.set_physics_process(false)
	held.StepTicksForTest(1)
	assert_int(int(held.TicksProcessed)).is_equal(1)
	assert_int(int(held.Ai0)).is_equal(1)
	assert_int(int(held.CurrentItemAnimation)).is_equal(8)
	assert_int(int(held.SoundCount)).is_equal(1)
	assert_int(int(held.HitsRegistered)).is_equal(1)
	assert_str(str(held.LastHitTypeId)).is_equal(str(dummy.TypeId))
	var dealt := 100000 - int(dummy.Health.CurrentHealth)
	_assert_normal_or_crit(dealt, 80, "Starlight hit damage")
	assert_int(int(dummy.Health.CurrentHealth)).is_less(100000)
	# 4-tick owner immunity: blocked on ticks 2-4, hit again on tick 5.
	held.StepTicksForTest(3)
	assert_int(int(held.HitsRegistered)).is_equal(1)
	held.StepTicksForTest(1)
	assert_int(int(held.HitsRegistered)).is_equal(2)
	# Sound interval 6 ticks: tick 7 plays second sound; ai[0] wraps at tick 8.
	held.StepTicksForTest(2)
	assert_int(int(held.SoundCount)).is_equal(2)
	held.StepTicksForTest(1)
	assert_int(int(held.Ai0)).is_equal(0)
	assert_int(int(held.CurrentItemAnimation)).is_equal(9)

	# Target outside the sweep segment is not hit; side target within radius is hit.
	var side = _spawn_dummy(world,
		player.global_position + Vector3.UP * 0.6 + FORWARD * 2.2 + Vector3.RIGHT * 1.5,
		100000)
	held.StepTicksForTest(5)
	assert_int(int(side.Health.CurrentHealth)).is_equal(100000)
	var far = _spawn_dummy(world,
		player.global_position + Vector3.UP * 0.6 + FORWARD * 8.5, 100000)
	held.StepTicksForTest(6)
	assert_int(int(far.Health.CurrentHealth)).override_failure_message(
		"Target beyond 200*scale px sweep must not be hit").is_equal(100000)

	# Releasing use kills the held stab; deselection also kills it.
	player.UseHeldOverrideForTest = false
	held.StepTicksForTest(1)
	assert_bool(bool(held.ChannelActive)).is_false()
	assert_bool(bool(held.Finished)).is_true()
	await _clear_combat()

	player.UseHeldOverrideForTest = true
	_select(player, "PiercingStarlight")
	player.UseSelectedItem()
	var held2 = player.ActiveStarlightHeldForTest()
	assert_object(held2).is_not_null()
	if held2 != null:
		held2.set_physics_process(false)
		player.GiveItem("Meowmere", 1)
		player.SelectItemById("Meowmere")
		held2.StepTicksForTest(1)
		assert_bool(bool(held2.Finished)).override_failure_message(
			"Starlight must die when deselected").is_true()
	await _clear_combat()
	player.UseHeldOverrideForTest = false
	await Helper.dispose_world(self, world)

func test_crystal_serpent_pulse_shards_gravity_and_mana() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	# Mana gate: 8 mana cannot cast a 9-mana weapon and does not spawn a pulse.
	_select(player, "CrystalSerpent")
	player.Mana = 8
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(player.CrystalSerpentShotsFiredForTest)).is_equal(0)
	assert_int(int(player.Mana)).is_equal(8)
	assert_int(_active_group("crystal_serpent_projectile").size()).is_equal(0)

	# Pulse alpha fades -50 per update (extraUpdates 1 -> 2 updates/tick) with no enemy.
	player.Mana = 500
	_select(player, "CrystalSerpent")
	player.UseSelectedItem()
	assert_int(int(player.Mana)).is_equal(491)
	var pulse_only := _active_group("crystal_serpent_projectile")
	assert_int(pulse_only.size()).is_equal(1)
	if pulse_only.size() == 1:
		var p = pulse_only[0]
		p.set_physics_process(false)
		p.StepTicksForTest(1)
		assert_int(int(p.Alpha)).is_equal(155)
		_close(float(p.CurrentOpacity), 100.0 / 255.0, "pulse opacity after 2 updates")
		p.StepTicksForTest(1)
		assert_int(int(p.Alpha)).is_equal(55)
		p.StepTicksForTest(1)
		assert_int(int(p.Alpha)).is_equal(0)
		_close(float(p.CurrentOpacity), 1.0, "pulse fully visible after 6 updates")
	await _clear_combat()

	# Pulse hits a dummy after 3 ticks, dies, and bursts 3 forced shards (32 damage,
	# 3.52 knockback, 9 px/tick forced speed).
	player.ResetStarlightCrystalMedusaFrostingForTest()
	player.CrystalSerpentShardCountOverrideForTest = 3
	player.CrystalSerpentShardSpeedOverrideForTest = 9.0
	player.CrystalSerpentShardDirectionOverrideForTest = FORWARD
	var dummy1 = _spawn_camera_line_dummy(world, player, 2.4, 0.0, 100000)
	_select(player, "CrystalSerpent")
	player.UseSelectedItem()
	var pulse = _active_group("crystal_serpent_projectile")[0]
	pulse.set_physics_process(false)
	pulse.StepTicksForTest(3)
	assert_bool(bool(pulse.Finished)).override_failure_message(
		"Pulse 521 should die on first target hit").is_true()
	assert_int(int(pulse.HitsRegistered)).is_equal(1)
	var pulse_dealt := 100000 - int(dummy1.Health.CurrentHealth)
	_assert_normal_or_crit(pulse_dealt, 40, "Crystal Serpent pulse damage")
	_close(float(pulse.Knockback), 4.4, "Pulse knockback 4.4")
	assert_int(_active_crystal_shards().size()).is_equal(3)
	assert_int(int(player.CrystalSerpentShardsSpawnedForTest)).is_equal(3)
	var shards := _active_crystal_shards()
	for shard in shards:
		shard.set_physics_process(false)
		assert_int(int(shard.ProjectileId)).is_equal(522)
		assert_int(int(shard.Damage)).is_equal(32)
		_close(float(shard.Knockback), 3.52, "Shard knockback = 0.8x", 0.004)
		_close(float(shard.VelocityPxPerUpdate.length()), 9.0, "Forced shard speed 9")
		_close(float(shard.VelocityPxPerUpdate.dot(FORWARD)), 9.0, "Shard direction forward")

	# Shard 522 gravity + drag + max fall clamp + 40-update lifetime.
	var test_shard = shards[1]
	test_shard.VelocityPxPerUpdate = Vector3(5.0, 0.0, 0.0)
	test_shard.StepTicksForTest(1)
	_close(float(test_shard.VelocityPxPerUpdate.x), 5.0 * 0.98, "Shard X drag 0.98")
	_close(float(test_shard.VelocityPxPerUpdate.y), -0.2, "Shard gravity -0.2")
	test_shard.VelocityPxPerUpdate = Vector3(5.0, -20.0, 0.0)
	test_shard.StepTicksForTest(1)
	_close(float(test_shard.VelocityPxPerUpdate.y), -18.0, "Shard max fall 18 px/tick", 0.01)
	test_shard.ForceFinishForTest()

	# Second target downrange: forward shard hits it, pierce 1 kills the shard, and
	# Frost? no shard status. It should register one hit.
	var dummy2 = _spawn_camera_line_dummy(world, player, 4.6, 0.0, 100000)
	var moving_shard = shards[0]
	moving_shard.StepTicksForTest(12)
	assert_int(int(moving_shard.HitsRegistered)).override_failure_message(
		"Forward-moving shard should hit second dummy").is_equal(1)
	assert_bool(bool(moving_shard.Finished)).is_true()
	assert_int(int(dummy2.Health.CurrentHealth)).is_less(100000)
	# Shard lifetime: survives 40 updates and dies on update 41.
	var lifetime_shard = shards[2]
	lifetime_shard.VelocityPxPerUpdate = Vector3.UP * 1.0
	lifetime_shard.StepTicksForTest(40)
	assert_bool(bool(lifetime_shard.Finished)).override_failure_message(
		"Shard must survive through update 40").is_false()
	lifetime_shard.StepTicksForTest(1)
	assert_bool(bool(lifetime_shard.Finished)).override_failure_message(
		"Shard must die when ai[1] > 40").is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_medusa_head_channel_volley_mana_range_rays_and_targets() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	# No enemy: no volley, no mana spent; idle frame cycles 0..7 every 5 ticks.
	player.UseHeldOverrideForTest = true
	_select(player, "MedusaHead")
	player.UseSelectedItem()
	var held = player.ActiveMedusaHeadHeldForTest()
	assert_object(held).is_not_null()
	if held == null:
		await Helper.dispose_world(self, world)
		return
	held.set_physics_process(false)
	held.StepTicksForTest(5)
	assert_int(int(held.VolleysFired)).is_equal(0)
	assert_int(int(player.Mana)).is_equal(500)
	assert_int(int(held.Frame)).is_equal(1)
	assert_int(int(held.ActiveRayCount)).is_equal(0)
	assert_int(int(player.MedusaHeadHeldSpawnedForTest)).is_equal(1)

	# Enemy in range and LOS: first tick fires a volley (1 targeted + 4 decorative),
	# consumes exactly 15 mana, sets ai0=60, and damages the target once.
	var dummy = _spawn_medusa_dummy(world, player, 3.0, 0.0, 100000)
	await get_tree().physics_frame
	await get_tree().physics_frame
	held.StepTicksForTest(1)
	assert_int(int(held.VolleysFired)).is_equal(1)
	assert_int(int(held.TargetedRaysSpawned)).is_equal(1)
	assert_int(int(held.DecorativeRaysSpawned)).is_equal(4)
	assert_int(int(held.RaysSpawnedTotal)).is_equal(5)
	assert_int(int(held.ActiveRayCount)).is_equal(5)
	assert_int(int(player.Mana)).is_equal(485)
	assert_int(int(held.Ai0)).is_equal(60)
	assert_int(int(held.HitsRegistered)).is_equal(1)
	var dealt := 100000 - int(dummy.Health.CurrentHealth)
	assert_bool(dealt >= 34 and dealt <= 46).override_failure_message(
		"Medusa Head ray damage should be 40 +- 15%% (0 crit), got %d" % dealt).is_true()
	assert_int(int(player.MedusaHeadVolleysFiredForTest)).is_equal(1)
	assert_int(int(player.MedusaHeadRaysFiredForTest)).is_equal(5)

	# Next tick enters firing mode: attack frame 8, sound plays once, ai0 decrements.
	held.StepTicksForTest(1)
	assert_int(int(held.Ai0)).is_equal(59)
	assert_int(int(held.Frame)).is_greater_equal(8)
	assert_int(int(held.SoundCount)).is_equal(1)
	assert_int(int(held.ActiveRayCount)).is_equal(5)

	# 15-tick cadence: ai0 45 at tick +15 fires second volley; same target can be
	# hit again because the vanilla owner immunity is 10 ticks, not 0.66s.
	held.StepTicksForTest(13)
	assert_int(int(held.VolleysFired)).is_equal(1)
	held.StepTicksForTest(1)
	assert_int(int(held.VolleysFired)).is_equal(2)
	assert_int(int(player.Mana)).is_equal(470)
	assert_int(int(held.HitsRegistered)).is_equal(2)
	var hp_after_second := int(dummy.Health.CurrentHealth)
	assert_int(hp_after_second).is_less(100000 - dealt)
	await _clear_combat()

	# Ray visual lifetime: lethal 1 HP target, no second volley; rays vanish after 20.
	player.Mana = 500
	player.ResetStarlightCrystalMedusaFrostingForTest()
	player.UseHeldOverrideForTest = true
	_select(player, "MedusaHead")
	player.UseSelectedItem()
	held = player.ActiveMedusaHeadHeldForTest()
	if held != null:
		held.set_physics_process(false)
		var frail = _spawn_medusa_dummy(world, player, 2.5, 0.0, 1)
		await get_tree().physics_frame
		await get_tree().physics_frame
		held.StepTicksForTest(1)
		assert_bool(bool(frail.IsDead)).is_true()
		assert_int(int(held.ActiveRayCount)).is_equal(5)
		held.StepTicksForTest(19)
		assert_int(int(held.ActiveRayCount)).is_equal(5)
		held.StepTicksForTest(1)
		assert_int(int(held.ActiveRayCount)).is_equal(0)
		held.ForceFinish()
	await _clear_combat()

	# Range: 320 px = 10 world units; target at 11 is ignored, at 9 fires.
	player.Mana = 500
	player.UseHeldOverrideForTest = true
	_select(player, "MedusaHead")
	player.UseSelectedItem()
	held = player.ActiveMedusaHeadHeldForTest()
	if held != null:
		held.set_physics_process(false)
		var far_dummy = _spawn_medusa_dummy(world, player, 11.0, 0.0, 100000)
		await get_tree().physics_frame
		await get_tree().physics_frame
		held.StepTicksForTest(1)
		assert_int(int(held.VolleysFired)).is_equal(0)
		assert_int(int(far_dummy.Health.CurrentHealth)).is_equal(100000)
		var near_dummy = _spawn_medusa_dummy(world, player, 9.0, 0.0, 100000)
		await get_tree().physics_frame
		await get_tree().physics_frame
		held.StepTicksForTest(1)
		assert_int(int(held.VolleysFired)).is_equal(1)
		assert_int(int(near_dummy.Health.CurrentHealth)).is_less(100000)
		held.ForceFinish()
	await _clear_combat()

	# Insufficient mana (14 < 15): no volley, no rays; at 15 mana fires to 0.
	player.Mana = 14
	player.UseHeldOverrideForTest = true
	_select(player, "MedusaHead")
	player.Mana = 14
	player.UseSelectedItem()
	held = player.ActiveMedusaHeadHeldForTest()
	if held != null:
		held.set_physics_process(false)
		var mana_dummy = _spawn_medusa_dummy(world, player, 3.0, 0.0, 100000)
		await get_tree().physics_frame
		await get_tree().physics_frame
		held.StepTicksForTest(1)
		assert_int(int(held.VolleysFired)).is_equal(0)
		assert_int(int(held.RaysSpawnedTotal)).is_equal(0)
		assert_int(int(player.Mana)).is_equal(14)
		player.Mana = 15
		held.StepTicksForTest(1)
		assert_int(int(held.VolleysFired)).is_equal(1)
		assert_int(int(player.Mana)).is_equal(0)
		assert_int(int(mana_dummy.Health.CurrentHealth)).is_less(100000)
		held.ForceFinish()
	await _clear_combat()

	# Up to 3 nearest targets in one volley; 4th farther target unharmed, 4 decorative.
	player.Mana = 500
	player.UseHeldOverrideForTest = true
	_select(player, "MedusaHead")
	player.UseSelectedItem()
	held = player.ActiveMedusaHeadHeldForTest()
	if held != null:
		held.set_physics_process(false)
		var d2 = _spawn_medusa_dummy(world, player, 2.0, 0.0, 100000)
		var d3 = _spawn_medusa_dummy(world, player, 3.0, 0.0, 100000)
		var d4 = _spawn_medusa_dummy(world, player, 4.0, 0.0, 100000)
		var d5 = _spawn_medusa_dummy(world, player, 5.0, 0.0, 100000)
		await get_tree().physics_frame
		await get_tree().physics_frame
		held.StepTicksForTest(1)
		assert_int(int(held.TargetedRaysSpawned)).is_equal(3)
		assert_int(int(held.DecorativeRaysSpawned)).is_equal(4)
		assert_int(int(player.Mana)).is_equal(485)
		assert_int(int(d2.Health.CurrentHealth)).is_less(100000)
		assert_int(int(d3.Health.CurrentHealth)).is_less(100000)
		assert_int(int(d4.Health.CurrentHealth)).is_less(100000)
		assert_int(int(d5.Health.CurrentHealth)).override_failure_message(
			"Only the 3 nearest targets are hit per volley").is_equal(100000)
		# Release kills held head.
		player.UseHeldOverrideForTest = false
		held.StepTicksForTest(1)
		assert_bool(bool(held.Finished)).override_failure_message(
			"Medusa Head held projectile must die on release").is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_wand_of_frosting_bolt_movement_frostburn_and_mana() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _stage(player)
	await _clear_combat()

	# Mana gate: 1 mana cannot cast a 2-mana wand.
	_select(player, "WandofFrosting")
	player.Mana = 1
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_int(int(player.WandOfFrostingShotsFiredForTest)).is_equal(0)
	assert_int(int(player.Mana)).is_equal(1)
	assert_int(_active_group("wand_of_frosting_projectile").size()).is_equal(0)

	# Spawn with aim into empty air: no gravity for 19 updates, then X*0.99 and
	# Y -= 0.1 from update 20; dies at update 40; emits DustID 135 puffs.
	player.Mana = 500
	_select(player, "WandofFrosting")
	player.UseSelectedItem()
	assert_int(int(player.Mana)).is_equal(498)
	var bolts := _active_group("wand_of_frosting_projectile")
	assert_int(bolts.size()).is_equal(1)
	if bolts.size() == 1:
		var bolt = bolts[0]
		bolt.set_physics_process(false)
		bolt.StepTicksForTest(3)
		assert_int(int(bolt.DustPuffsSpawned)).is_equal(0)
		bolt.StepTicksForTest(1)
		assert_int(int(bolt.DustPuffsSpawned)).is_equal(1)
		bolt.StepTicksForTest(15)
		assert_int(int(bolt.TicksProcessed)).is_equal(19)
		assert_int(int(bolt.GravityUpdatesApplied)).is_equal(0)
		_close(float(bolt.VelocityPxPerUpdate.dot(FORWARD)), 7.0,
			"Wand speed unchanged before update 20")
		bolt.StepTicksForTest(1)
		assert_int(int(bolt.GravityUpdatesApplied)).is_equal(1)
		_close(float(bolt.VelocityPxPerUpdate.dot(FORWARD)), 7.0 * 0.99,
			"Wand X*0.99 from update 20")
		_close(float(bolt.VelocityPxPerUpdate.y), -0.1,
			"Wand Y+0.1 downward from update 20")
		bolt.StepTicksForTest(19)
		assert_int(int(bolt.TicksProcessed)).is_equal(39)
		assert_bool(bool(bolt.Finished)).is_false()
		bolt.StepTicksForTest(1)
		assert_bool(bool(bolt.Finished)).override_failure_message(
			"Wand of Frosting bolt dies at update 40").is_true()
	await _clear_combat()

	# Hit two aligned targets: penetrates 2, applies forced long Frostburn (180 ticks),
	# second hit consumes the last pierce and finishes the bolt.
	var dummy1 = _spawn_camera_line_dummy(world, player, 2.4, 0.0, 100000)
	var dummy2 = _spawn_camera_line_dummy(world, player, 4.6, 0.0, 100000)
	_select(player, "WandofFrosting")
	player.UseSelectedItem()
	bolts = _active_group("wand_of_frosting_projectile")
	assert_int(bolts.size()).is_equal(1)
	if bolts.size() == 1:
		var bolt = bolts[0]
		bolt.set_physics_process(false)
		bolt.FrostburnChanceRollOverrideForTest = 0
		bolt.FrostburnLongRollOverrideForTest = 0
		bolt.FrostburnDurationRollOverrideForTest = 180
		bolt.StepTicksForTest(8)
		assert_int(int(bolt.HitsRegistered)).is_equal(1)
		assert_int(int(bolt.PierceRemaining)).is_equal(1)
		assert_bool(bool(dummy1.HasDebuff("Frostburn"))).override_failure_message(
			"Wand of Frosting 1/2 chance should apply Frostburn").is_true()
		_close(float(dummy1.GetDebuffRemaining("Frostburn")), 3.0,
			"Forced 180-tick Frostburn", 0.02)
		assert_int(int(bolt.FrostburnProcs)).is_equal(1)
		assert_str(str(bolt.LastAppliedBuffId)).is_equal("Frostburn")
		var dealt1 := 100000 - int(dummy1.Health.CurrentHealth)
		_assert_normal_or_crit(dealt1, 15, "Wand bolt damage")
		assert_bool(bool(bolt.Finished)).is_false()
		# Continue through dummy1 to dummy2 (fresh target, no invincibility).
		bolt.StepTicksForTest(12)
		assert_int(int(bolt.HitsRegistered)).is_equal(2)
		assert_int(int(bolt.PierceRemaining)).is_equal(0)
		assert_bool(bool(bolt.Finished)).is_true()
		assert_int(int(dummy2.Health.CurrentHealth)).is_less(100000)
		assert_bool(bool(dummy2.HasDebuff("Frostburn"))).is_true()
	await _clear_combat()

	# Failed 1/2 chance: no Frostburn applied.
	var no_buff_dummy = _spawn_camera_line_dummy(world, player, 2.4, 0.0, 100000)
	_select(player, "WandofFrosting")
	player.UseSelectedItem()
	bolts = _active_group("wand_of_frosting_projectile")
	if bolts.size() == 1:
		var bolt = bolts[0]
		bolt.set_physics_process(false)
		bolt.FrostburnChanceRollOverrideForTest = 1
		bolt.StepTicksForTest(8)
		assert_int(int(bolt.HitsRegistered)).is_equal(1)
		assert_int(int(bolt.FrostburnProcs)).is_equal(0)
		assert_bool(bool(no_buff_dummy.HasDebuff("Frostburn"))).is_false()
		bolt.ForceFinishForTest()
	await _clear_combat()
	await Helper.dispose_world(self, world)
