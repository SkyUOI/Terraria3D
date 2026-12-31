# Manual Audio Listening Acceptance Checklist

Automated gdUnit/Dummy/headless runs verify routing, resolution, volume math and lifetimes
but cannot verify real device output. Run this checklist on a desktop session with a working
audio output device (speakers or headphones), then record every difference from vanilla
Terraria 1.4.6.2 in the log table at the end.

## 1. Environment & baseline

- [ ] Use a real audio device; confirm the OS mixer is unmuted and Godot is not using a Dummy driver.
- [ ] Launch the game normally (not `--headless`): `python specified_godot.py run` or the exported build.
- [ ] In Settings, set Music / Sound / Ambient to 100% for the first pass.
- [ ] Record build commit (`git rev-parse --short HEAD`), viewport size, OS, and audio device.

## 2. Global volume & sliders

- [ ] Music slider scales music only; at 0% no music is audible.
- [ ] Sound slider scales Effects/UI/item/combat SFX; Ambient slider scales rain, wind,
      thunder, waterfall/lavafall, critters and ambient legacy cues.
- [ ] Set Ambient to 0%: ambient loops/critters/waterfalls fade or stop without affecting combat SFX.
- [ ] Change sliders during playback: no clicks/pops, loops update volume smoothly.
- [ ] Window focus loss mutes ambient loops (`StopAmbientSounds` / quiet-ambient behavior);
      refocus restores them.

## 3. Music routing & transitions

- [ ] Title music (Music 50/51) plays and loops; starting a world fades out title music.
- [ ] Day/night alternate overworld cues switch at vanilla transitions, not abruptly.
- [ ] Biome cues: Forest, Desert, Snow, Jungle, Ocean, Corruption, Crimson, Hallow,
      Dungeon, Underground, Underworld; verify no wrong or missing track.
- [ ] Events: Rain, Morning Rain (before 7:30 AM), Storm, Sandstorm, Graveyard, Meteor,
      Blood Moon, Pumpkin Moon, Frost Moon, Solar Eclipse, Pirate Invasion, Martian Madness,
      Old One's Army, DD2, Moon Lord, Rainbow Boulder 102 -> 103 handoff.
- [ ] Music crossfades at ~0.3/s; outgoing track does not cut early or overlap audibly after fade-out.
- [ ] Town music is suppressed on windy day where vanilla requires; Party Girl Otherworld swap works.
- [ ] Music boxes record/play the currently audible cue; Shimmer transforms/silencer behavior works.

## 4. Core legacy SFX & volume parity

- [ ] Digging/hitting blocks: stone/metal Tink variants, dirt/stone Dig variants, grass/plant
      Grass variants, wood/ice/glass/coin/flesh tile cues; breaking plays extra shatter/flesh cue.
- [ ] Hammering walls: glass/translucent Shatter, grass walls Grass, Jellyfish wall NPC_Hit_25,
      ordinary walls Dig variants; no generic loudness mismatch or double cue.
- [ ] Melee swing/bow/magic cast, player hurt/death, NPC hit/death sounds use vanilla volume
      balance and random pitch variation (no obvious 4 dB quirk or robotic repetition).
- [ ] NPC custom hit/death sounds: each hit plays exactly one cue (no generic NPC_Hit_1 underneath
      custom NPC_Hit_X), including Martian/Pirate/DD2/Moon/Frost/Mothron/Blood Moon enemies,
      Martian Probe/Force Bubble, Saucer/Pirate Ship parts, Deerclops and event bosses.
- [ ] Item.UseSound for representative weapons/tools/consumables matches vanilla pitch/loudness,
      including Item_1/18/19 random swings and Item_53/55/52/210 volume-multiplied cues.
- [ ] Weather Pain twister loop starts/updates/fades out; DD2 sentry/tracked sounds obey max instances.
- [ ] Boss death: specialized boss death cue plays once without generic NPC_Killed_1 following.

## 5. Instruments

- [ ] Bell (Item 507) and Harp (Item 508) produce correct notes/pitch over cursor range.
- [ ] Guitars (Rain Song / Ivy / SparkleGuitar) select correct chord bands and random extreme pitch.
- [ ] TheAxe, DrumStick/DrumSet footprint, Kite reel pitch, Magical Harp note pitch.
- [ ] Holding auto-reuse does not retrigger fresh-click-only cues incorrectly.

## 6. Environment, liquids & critters

- [ ] Rain and wind layers fade smoothly with storm strength; indoor/outdoor blizzard loops change.
- [ ] Thunder/lightning strike cue plays at the right distance/ambient volume and not on every flash if skipped.
- [ ] Waterfall and lavafall loops: start near falling unsupported vertical streams, update in place,
      stop when stream ends or Shimmer alpha fully covers; still pools are silent.
- [ ] Critter ambience probability: owl at night, seagull/duck by day, frog at rest night/underground,
      morning bird/parrot, mouse/rat; rare variants; no constant spam.
- [ ] Dolphin spout plays Zombie_109-type ambient cue at correct volume/position.

## 7. Palworld / special content

- [ ] Palworld distressed Cattiva/Foxparks pain and rescue joy cues use vanilla volume/pitch.
- [ ] Palworld mount/pet interaction sounds (if content is implemented) match `PalChillet` / `PalChilletJoy`.
- [ ] Chester open/close, Statue Mimic scare/jump/laugh, Deerclops hit/scream/ice/death.

## 8. Deviation log

Record any issue with: build commit, scenario, expected vanilla cue, observed behavior, severity.

| # | Scenario | Expected (vanilla 1.4.6.2) | Observed | Severity | Notes |
|---|----------|---------------------------|----------|----------|-------|
| 1 |          |                           |          |          |       |
| 2 |          |                           |          |          |       |
| 3 |          |                           |          |          |       |

Manual acceptance status: `PASS / FAIL / PARTIAL` (circle one) —
Reviewer: ____________ Date: ____________ Audio device: ____________________
