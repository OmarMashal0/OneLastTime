# Temple props · Final sprite collection

Fourteen dressing props for *Echoes of the Past*. The combined file `TempleProps_Final.png` is a 293 × 226 transparent sprite sheet with 34 named Unity slices. Fourteen are base sprites and twenty are individual glow frames for five lit props. Expand the texture in the Project window to select a sprite. The individual PNGs and four-cell glow strips are also included.

Light positions use pixel coordinates in a single frame. The origin is the bottom-left pixel, with Y increasing upward.

| File | Pixel size | PPU | Pivot | Area | Purpose | Story hook | Lit | Light position | Needs-check notes |
|---|---|---|---|---|---|---|---|---|---|
| Prop_Entrance_BasinAndLadle.png | 49 × 28 | 15 | Bottom center | Entrance | Low stone wash basin with a resting ladle | A worn lip marks the ladle’s usual resting place | N | — | Floor placement |
| Prop_Entrance_GuardsTeaTray.png | 37 × 20 | 15 | Bottom center | Entrance | Footed tray, iron kettle and two cups | Both guards have poured their tea | N | — | Fits on a bench or sill |
| Prop_Entrance_HoodedSillLamp.png | 27 × 24 | 15 | Bottom center | Entrance | Hood shields a shallow oil dish | Everyday equipment at the watch post | Y | (14, 10) | Pair with sill-lamp overlay |
| Prop_Entrance_HoodedSillLamp_Glow.png | 108 × 24 strip, 27 × 24 cell | 15 | Bottom center | Entrance | Oil flame | Shares the lamp beat | Y | (14, 10) | Four frames, left to right |
| Prop_Temple_PairedServiceTokens.png | 36 × 23 | 15 | Center | Temple | Wall case with two fitted recesses | A token beside an empty socket echoes the comrade who never came home | N | — | Environmental suggestion; owner unidentified |
| Prop_Temple_BoundClapperBell.png | 39 × 53 | 15 | Top center | Temple | Suspended bell with a cracked lip and restrained clapper | A cord keeps the cracked bell quiet | N | — | Hang by its upper rail |
| Prop_Temple_UnevenVigilCandles.png | 31 × 31 | 15 | Bottom center | Temple | A tall candle and a stub share a metal tray | Two places receive unequal attention | Y | Tall (10, 26), short (23, 13) | Pair with vigil overlay |
| Prop_Temple_UnevenVigilCandles_Glow.png | 124 × 31 strip, 31 × 31 cell | 15 | Bottom center | Temple | Two slightly out-of-phase flames | Shares the vigil beat | Y | Tall (10, 26), short (23, 13) | Four frames, left to right |
| Prop_Both_RepairStrapAndWedge.png | 32 × 20 | 15 | Center | Both | Iron strap across a timber joint | Fresh wood exposed by a slipped wedge foreshadows the collapse | N | — | Align across an existing beam joint |
| Prop_Entrance_SandalCubbies.png | 49 × 31 | 15 | Bottom center | Entrance | Low shoe shelf at the threshold | One pair is aligned and another hurriedly discarded. | N | — | Stand against a wall. |
| Prop_Entrance_PiercedHandWarmer.png | 22 × 19 | 15 | Bottom center | Entrance | Small copper coal warmer for the guard post | The coals are still alive after the guards leave. | Y | (10, 10) | Center the light between the pierced vents. |
| Prop_Entrance_PiercedHandWarmer_Glow.png | 88 × 19 strip, 22 × 19 cell | 15 | Bottom center | Entrance | Separate unlit overlay | The coals are still alive after the guards leave. | Y | (10, 10) | Four frames, left to right. |
| Prop_Entrance_RainCapePegs.png | 41 × 42 | 15 | Top center | Entrance | Peg rail carrying a straw cape | Two pegs are worn and only one holds a cape. | N | — | Align the rail with a wall beam. |
| Prop_Temple_ChildsSpinningTop.png | 28 × 18 | 15 | Bottom center | Temple | Wooden top and its loosely coiled pull-cord | An anonymous child’s toy echoes the later revelation about Yami. | N | — | Leave its owner ambiguous. |
| Prop_Temple_AshClock.png | 35 × 22 | 15 | Bottom center | Temple | Footed incense tray with a winding trail in ash | The warm tip marks time passing in a quiet hall. | Y | (20, 12) | Light sits at the inner end of the trail. |
| Prop_Temple_AshClock_Glow.png | 140 × 22 strip, 35 × 22 cell | 15 | Bottom center | Temple | Separate unlit overlay | The warm tip marks time passing in a quiet hall. | Y | (20, 12) | Four frames, left to right. |
| Prop_Temple_TiedBeddingRoll.png | 41 × 29 | 15 | Bottom center | Temple | Adult and child blankets secured by one sling | The two sizes quietly suggest displaced families. | N | — | Tuck it into a recess. |
| Prop_Both_CarpentersClampCandle.png | 26 × 26 | 15 | Center | Both | A candle held by a jaw and screw on a short bracket | Wax has run onto the unfinished peg where a repair stopped. | Y | (18, 22) | Align the left clamp jaw with a post. |
| Prop_Both_CarpentersClampCandle_Glow.png | 104 × 26 strip, 26 × 26 cell | 15 | Center | Both | Separate unlit overlay | Wax has run onto the unfinished peg where a repair stopped. | Y | (18, 22) | Four frames, left to right. |

## Unity import and placement

The supplied Unity metadata sets the fourteen base PNGs to Sprite (2D and UI), Single. The flame and ember PNGs use Multiple with four equal cells, Full Rect meshes, Point filtering, no compression and mipmaps off. All use 15 PPU, matching the COLOR (2) interior prop sheet. The pack’s standalone animated lantern uses 16 PPU.

For a lit prop, assign the base to a renderer using the existing lit sprite material. Place its matching unlit overlay at the same origin and scale, one sorting order above. Play the four cells in numeric order at about 5 fps on repeat. Only the flame pixels emit. The noted light positions are optional placement references. The light objects and playback setup are yours to place.

## Art and checks

- All 14 props use the COLOR (2) palette and artwork drawn at native pixel size. The final atlas uses 24 exact opaque colors from the sampled props, tiles and paper lantern.
- Verified all 34 atlas rectangles against the individual sprites. Every extracted cell matches its source pixel for pixel. Each glow has four distinct frames with the same cell size and pivot as its base. Alpha is exclusively 0 or 255.
- TempleProps_Final_Preview.png shows the full collection at native size and exact 3×. Ryu uses IDLE_0 (20 × 34 source pixels) and the armor stand uses Props (2)_5 (37 × 67). Ryu’s importer uses 100 PPU, so scene Transform scale also affects his displayed height.
- Designs contain no text or insignia. Placement and URP light response still need a Game view check.
