# Level 3 audio sources and credits

## CC0 recordings from OpenGameArt (rubberduck)
All of these packs are released under **CC0 1.0 (public domain)**. No credit is required; it is given here anyway.
Author: rubberduck, opengameart.org (all packs: https://opengameart.org/content/cc0-audio-uploader-rubberduck). Packs used:
- 80 CC0 creature SFX: https://opengameart.org/content/80-cc0-creature-sfx
- 80 CC0 RPG SFX: https://opengameart.org/content/80-cc0-rpg-sfx
- 100 CC0 metal and wood SFX: https://opengameart.org/node/85875
- 75 CC0 breaking / falling / hit sfx: https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx
- 25 CC0 mud sfx: https://opengameart.org/node/87193
- 40 CC0 water / splash / slime SFX (water-splash-slime-sfx.zip): listed on the rubberduck page above

The original clips were trimmed, slightly lowered in pitch where noted, layered and level-matched (peaks between -7 and -12 dBFS, so effects stay under dialogue).

| File | Made from (pack file names) | Used by | Plays when |
| --- | --- | --- | --- |
| SFX/Log Place | wood_slam_04 + wood_hit_08 | RiverCrossing.placeClip | the six logs drop into place (played once) |
| SFX/Log Break | wood_breaking_01 + bfh1_wood_breaking_03 | RiverCrossing.breakClip | a river log breaks |
| SFX/River Splash 2, 3 | splash_02 / splash_10 | RiverCrossing.splashClips (with River Splash) | log breaks or Ryu falls in |
| SFX/Ground Collapse | bfh1_rock_breaking_01 + bfh1_rock_falling_01 + 03 | CrackedGround.collapseClip | cave ground gives way |
| SFX/Bear Wake Growl | creature roar_02 (lowered) | SleepingBear.warningClip | bear wakes |
| SFX/Bear Charge Roar | RPG creature_roar_03 (lowered) | SleepingBear.chargeClip | bear charges |
| SFX/Torch On | RPG spell_fire_07 | PlayerTorch.onClip | pressing F (torch lights) |
| SFX/Eye Warn | RPG spell_02 | Gloom Eye prefabs, ForestEnemy.attackSound | a Gloom Eye warns before diving |
| SFX/Dialogue Open | RPG book_02 (one page turn, trimmed) | TeaRestConversation.openClip | a conversation box opens (quiet) |
| SFX/Dialogue Line | RPG book_04 (short page sound, trimmed) | TeaRestConversation.lineClip | a new dialogue line starts (quiet) |
| SFX/Lantern Light | RPG spell_fire_02 (lowered, trimmed) | ForestCheckpoint.lightClip | a checkpoint lantern lights (once) |
| SFX/Seesaw Tip | wood_slam_02 + RPG stones_02 + wood_squeak_01 | LogSeesaw.tipClip | the pushed rock tips the board (once) |
| SFX/Trail Gate Open | wood_squeak_02 + wood_slam_03 | BadawyEncounter.gateOpenClip | the trail gate opens after Badawy's fight |

## ElevenLabs sound effects
Generated with ElevenLabs text to sound effects (model eleven_text_to_sound_v3).
Use follows the ElevenLabs terms of service for the account that generated them; credit line if required: "Sound effects generated with ElevenLabs."

| File | Used by | Plays when |
| --- | --- | --- |
| SFX/Box Open | ChimePuzzle.chestOpenSound | first puzzle box opens: soft wooden creak and latch, played once |

## Sounds made for this project (no outside licence)
Made by a Python script (numpy/scipy) from noise, sine waves and filters. No recordings or third-party samples.

| File | Used by | Plays when |
| --- | --- | --- |
| Katana Swing 1–3 | BambooPlayerController.swingSounds | each katana swing |
| Hit Body 1–2 | ForestEnemy.hitSounds (Badawy) | katana hits Badawy |
| Chime Sun / Moon / Leaf | each chime's AudioSource | ringing that chime |
| Puzzle Wrong | ChimePuzzle.wrongSound, RiverCrossing.notReadyClip | wrong chime order; E at the river cradle without all five logs |
| Torch Pickup / Torch Off | TorchPickup.pickupClip / PlayerTorch.offClip | taking the torch / putting it out |
| UI Click | ForestHudButton, DialogueSkipButton | pause, mute and Skip buttons |

## Reused existing project sounds
Forest Pickup (log pickup), Writing Tick (quest scroll ticks, and the quiet dialogue typing tick every 4th letter), River Splash, Forest Player Hurt.
Badawy uses the older Swamp Emerge / Swamp Hurt / Swamp Slam clips and the Gloom Eyes use Swamp Hurt / Swamp Death
(kept in Audio/Swamp Thing even though Swamp Thing himself was removed from the level).

## Hallucination voice (Assets/Level3_Bamboo/Audio/Hallucinations/Boy Calling Otousan (JA).wav)
「お父さん……どこにいるの？」 (Otōsan… doko ni iru no?) — a frightened fictional boy.
Generated with ElevenLabs text to speech (model eleven_v4) using the ElevenLabs voice library voice
"chinyaku – Cute Japanese Voice Actress" (an adult voice actress who also voices boyish characters).
No real child's voice was cloned. Use follows the ElevenLabs terms of service for the account that generated it;
credit line if required: "Voice generated with ElevenLabs."

## Tea rest conversation voices (Assets/Level3_Bamboo/Audio/Tea Rest Voices/)
Japanese voice acting for the four existing tea rest lines (English subtitles unchanged). Generated once on 2 Dec 2026 with ElevenLabs text to speech, model eleven_v4, stored locally; nothing is called during gameplay.
| Clip | Speaker | ElevenLabs library voice | Line |
|---|---|---|---|
| Tea Voice 1 Woman.wav | Woman | "Kyon - Calm Japanese Narration" | 気の毒に……子供たちを捜しているんだね。 |
| Tea Voice 2 Man.wav | Man | "PiropiroRX - Anime attractive male" (replaced the first JUN takes on 2 Dec 2026) | あの男のせいで、今も親を捜している子供たちだっている。 |
| Tea Voice 3 Woman.wav | Woman | "Kyon - Calm Japanese Narration" | しっ……聞こえるよ。 |
| Tea Voice 4 Man.wav | Man | "PiropiroRX - Anime attractive male" (replaced the first JUN takes on 2 Dec 2026) | 聞いたほうがいいのかもしれないな。 |

Processing: trimmed to ~0.12 s lead / 0.25 s tail, speech loudness matched (about -20 dBFS RMS), mono, Vorbis 0.6, Decompress On Load.
Terms: generated on an ElevenLabs Free plan, which allows non-commercial use only and requires attribution: "Voice generated with ElevenLabs." A paid plan is needed before any commercial release.
