# The Racket — Art Direction Brief

For the artist and for whoever builds the Presentation layer. The current direction is an original cartoon cast rendered from Blender, in a ramshackle barn repurposed as a makeshift casino. The user's latest theme steering supersedes the earlier lounge options below.

## 1. The approach: 3D room, 2D characters

- **3D:** the bar, the table, props (the revolver on the felt, chip stacks, bottles), lighting, and the camera. The room is a backdrop and should never compete with the characters.
- **2D:** characters, cards, UI, speech bubbles, and effects like the "BANG!" flag.
- Current actors use eight camera-relative Blender renders, each with neutral/blink/worried/smug/shocked expressions. The active lineup has eight selectable players, three House bots and the Devil; retired characters and all original Blender sources remain available.
- Body motion and reactions are composed in Unity: individual breathing/sway rhythms, attention toward the active player, speaking nods, accusation lean, caught recoil, relief, victory, folds and floating ghosts. Skeletal animation remains an optional later improvement.
- **Technique reference only:** MOUSE: P.I. For Hire (Unity) uses a fully 3D world with 2D characters, objects, and UI. Borrow the structure, not the 1930s rubber-hose look. Note their discipline: interactive things are styled to pop, background 3D is muted and outline-free, and characters ignore scene lighting so they always read the same.

**Why not full 3D:** cost and time per character, it'd look like a Liar's Bar knockoff (theirs is a 3D first-person bar), and flat bold art reads better shrunk into a stream window or on a phone.

## 2. Style directions (pick one, then write its rules down)

### Current direction: the barn casino (user steering, 2026-11-30)

Four degenerates are trying to look classy in a building that is falling apart. The setting is a neglected barn converted into an improvised gambling den: weathered crooked boards, exposed beams, cold moonlight through gaps, a warm pool of light over patched felt, scavenged furniture, a crooked sign and salvaged casino curiosities. It should feel shady, funny and strangely cozy. Decay is theatrical rather than realistic horror; no gore or cute farm theme.

Keep the room's timber, rust, faded cloth and cold recesses muted. Warm amber, cream, teal and raspberry belong to the actors, table and important interactions. Preserve clear silhouettes and readable hands. Environmental motion stays slow and local; card actions and character reactions carry the rhythm. All character sprites are unlit for consistent readability.

The December 2026 polish follows a public-stakes rhythm: calm room motion, brief card anticipation, a single reaction, then recovery. During a revolver spin the ensemble stills, the score ducks and room fill dims without hiding the table. Cards turn before the verdict lands. Window lightning stays localized, with delayed thunder; do not use repeated full-screen flashes. Dice and jukebox interactions are optional little discoveries. Classic, Moonshine and Gilded are conventional playing cards at the true 512:712 aspect, with modest paper corners; House remains the illustrated alternative.

The active score now uses five officially downloaded Suno Pro takes, edited into level-matched loops: Rain Checks After Midnight for normal play, Cheap Suits, Good Cards for the menu/lobby, a voice-free excerpt of Everyone Is Watching for sustained high public stakes, Last Call for the final stretch, and House Wins for the completed match. The sparse high-stakes take is still warm rather than frightening; restrained ducking under the punishment supplies contrast while keeping the score audible. Independent arrangements crossfade as complete mixes on two AudioSources, with hysteresis and dwell to avoid rapid song changes. They never stack as synchronized stems. The original procedural stems remain a missing-asset fallback and their short result cues remain active. Loop wraps were checked numerically and by Suno's music-listening model; final human taste review remains useful. Editable source WAVs, paid-download provenance and exact edit points live in ArtSource/Music/Suno/.

The following A/B/C options are historical exploration references, not the current room brief.

### A. Smoky noir casino
Dim, desaturated room in smoky browns and greys. Only the things that matter get color: cards, chips, the revolver, and characters' eyes, in saturated red and gold. Grain and cigarette haze. Moody, classy, sinister.

### B. Neon hell lounge
Deep purple-black room lit by red and pink neon signs ("NO REFUNDS", "LIARS WELCOME"). Characters are flat-lit and bold with thick outlines. Loud, funny, very streamable.

### C. Vintage matchbook / playing-card ephemera
Everything looks printed on old casino matchbooks and card boxes: limited colors (2–4 inks), halftone and grain, slightly misregistered printing. Distinctive in a Steam thumbnail.

**Whichever wins, define these rules (one page max):**
- What gets saturated color (gameplay-critical things) vs what stays muted (background).
- Outline rules (thickness, color, which layer gets them).
- What moves (characters idle-breathe, cards bounce, the background stays still).
- Lighting rules (2D characters are unlit and never change with scene lighting).
- A max palette (6–8 named colors).

## 3. Prototype placeholders (current web build, not final)

| Token | Hex | Use |
|---|---|---|
| Oxblood | `#3a1016` | Background |
| Felt green | `#1f6a4c` / `#134733` | Table |
| Brass | `#f2b632` | Highlights, buttons, active seat |
| Bone / ivory | `#fff3dc` | Cards, speech bubbles |
| Hell red | `#e0342b` | "Liar!", danger, red suits |
| Wood | `#5a2a17` | Table rim |

Fonts in the prototype: **Lilita One** (chunky display) and **Nunito** (body). Placeholders; the final logo and type should match the chosen direction.

## 4. Cast

All characters are cartoon degenerates at the Devil's table: funny, sleazy, a bit pathetic, never gory. No ethnic or national caricatures.

**Lucky Lou 🐀 (rat).** Small-time hustler in a too-big pinstripe suit and a toothpick. Bluffs constantly, talks fast, survives by luck. Lines: "Easy money.", "Trust me, pal.", "Can't kill a rat."

**Madame Vex 🐍 (snake).** Fortune-teller diva with jewelry, a turban or veil, and a crystal ball by her chips. Suspicious, theatrical, calls liars often. Lines: "Darling, you're lying.", "I can see your soul, and it's lying.", "The spirits favor me."

**Big Tony 🐷 (pig).** Big tough guy in a tight suit, easily insulted, reckless gambler. Generic tough-guy talk, not an Italian stereotype. Lines: "You're lyin' to Tony?!", "Tony don't lie.", "Ha! Bulletproof."

**The Devil (the House) 😈.** The host and dealer. Charming, smug, delighted by bad liars. Appears at round starts and at deaths. Lines: "Place your lies, sinners.", "The House always collects.", "Lie well, or lie down."

**Player characters.** Prototype uses emoji avatars (🦝 🦊 🐸 🦉 🐻 🐙 🐔 🦄 🐺 🐵). Final: a roster of 6–10 pickable animal sinners in the same style, later a cosmetic system if the game takes off.

### Expression and animation set (per character)
Idle (breathing, fidgets) · Thinking · Smug (just played) · Sweating (being stared at) · Calling "Liar!" (pointing, slamming the table) · Caught lying · Picking up the gun (gulp) · Surviving (relief or bravado) · Death gag · Ghost (floating, translucent, still reacting) · Winning.

### Facial anatomy and acting
Expressions must belong to the character's existing face. Rudy and Professor Plumage open their beaks at a hinge; neither has a second smile, lips or a tongue pasted across the outside. Pockets keeps a broad frog mouth and soft throat, and Eight-Ball uses a small soft fold rather than human teeth. Lou's long incisors remain rooted in his muzzle, Dorian retains his distinctive canine, and Tony's tusk stays attached to his jaw. Ruby's lipstick follows her muzzle instead of floating in front of it. Vex's mouth follows her scaled lower face. Brows, eyelids and modest head motion should carry most of the expression; every reaction does not need an open mouth.

Review front, both three-quarter views and profiles before rendering all eight directions. Mouth corners must follow the face surface, cavities must have depth behind the opening, and teeth must remain attached through the pose. A mouth that looks acceptable from the front but becomes a floating strip in profile is unfinished. Keep versioned editable facial scenes separate from the original Blender files.

For a challenged hand, the public cards flip first. Outcome-specific acting, dialogue and sound follow the completed reveal, with smaller staggered witness reactions. Repeated snapshots must not replay the beat, and leaving or replacing a scene cancels pending reactions.

## 5. The revolver moment (the trailer shot)

This is the most important 3–5 seconds in the game. Storyboard:
1. **Cut** to the loser; camera pushes in, room dims, other characters lean in.
2. The Devil slides the revolver across the felt.
3. **Spin:** cylinder clicks, the character sweats and shakes, heartbeat audio, odds shown on screen.
4. **Beat of silence.**
5. **Result:** `*click*` → huge exhale, comic relief, others groan or cheer. **BANG** → the "BANG!" flag pops out of the barrel, screen flash, the character's soul floats up as a ghost, the Devil cackles.

Juice: camera shake, slow motion on the spin, a hit-stop frame on the result. Keep it cartoon; no blood.

## 6. Cards

- **Liar's Deck:** King 👑, Queen 💋, Ace ♠, and a wild Joker that's a little devil. Custom faces in the game's style. Card back: the Devil's casino crest.
- **Liar's Poker:** a standard 52-card deck in the same style, red suits clearly red. Readability first: rank and suit readable on a phone at about 40 px wide.
- Animations: deal, flip (reveal), slide face-down into the pile, highlight truthful (green) vs lie (red) on reveal.

## 7. UI

- **Phone controller:** big tap targets, your own hand only, one clear call-to-action at a time ("Your turn. Pick 1–3 cards, or call liar."). Works one-handed in portrait.
- **TV / stream view:** readable from a couch and inside a small stream window. Big table, big text, seats with state at a glance (cards left, chambers or bullets loaded, folded, ghost).
- **Seats:** avatar, name, status, chamber dots (Deck) or bullets loaded out of 8 (Poker).
- Speech bubbles for bot and player lines.

## 8. Audio direction

Lounge jazz with a sinister edge (muted trumpet, upright bass), ducked under gameplay. SFX: card slides and flips, chip clicks, the cylinder spin, the dry `click`, a big cartoon `BANG`, a crowd gasp, the Devil's laugh. Short voice barks per character later.

## 9. Artist deliverables, in priority order

1. Style frames for the chosen direction: one screenshot-quality mockup of the table with 4 characters.
2. The 3 bots + the Devil, rigged for 2D skeletal animation, with the expression set.
3. Card faces and backs (both decks).
4. The revolver and the BANG flag, ghost effect.
5. UI kit: buttons, seat frames, speech bubbles, logo.
6. 6–10 player characters.
7. Key art and capsule images for the Steam page.

## 10. Don'ts

- No realistic gore or blood. Keep it stream-safe.
- No Liar's Bar characters, names, logos, or look-alike bar.
- No store-bought characters ("asset flip" reviews kill indie games). Store assets are fine for tools, effects, SFX, and UI scaffolding.
- AI-generated art must be disclosed on Steam and tends to get backlash; prefer human art for anything players see.

## 11. Current implementation (requested 2026-11-30)

The user wants more charm than the current procedural placeholders: expressive character artwork and a UI as immediately understandable as the Exploding Kittens reference, with the 2D-character/3D-world approach associated with MOUSE: P.I. For Hire. Use these as references for discussion, not as assets to copy.

The functional base milestone passed, and the user then requested implementation and expansion of the Lucky Lou trial to the complete cast. All 14 characters now have matching original Blender models and 40 transparent sprites each (eight angles × neutral/blink/worried/smug/shocked). Principal actors use 768px renders; the additional roster uses 512px. Front is camera -Y in Blender; each successive frame moves 45 degrees toward +X. Unity billboards the plane but chooses the depicted direction independently, with hysteresis to avoid boundary flicker. The menu viewer browses every character, direction and expression, and lets the player select a solo avatar.

The scene's original table and seat anchors remain intact. The current `CasinoAtmosphere.Ensure()` set follows the barn-casino direction above, superseding the first velvet-booth/teal-arch lounge. Original Blender modules add a salvaged bar cabinet, damaged jukebox, crooked House portrait, industrial pendant, dice tray, beam, crate and barrel. The service bell springs when clicked and plays a synthesized chime/House quip. Right-drag orbits the camera within 32 degrees either side; Home recenters. The menu, custom card faces and hand controls share an ink/cream/teal/brass palette.

Distinct breathing and sway rhythms, speaking nods, attention toward the active seat, accusation leans, caught recoil, relief, gloating, folds and ghosts are composed in code. `CastReactions` sees only the public game view; a play receives the same confident expression regardless of whether its concealed cards are truthful. Physical throws remain card backs. Hand and reveal widgets animate with staggered arrival, hover tilt, selected lift and a flip that changes the face only at its midpoint. Returning a card to its back cancels any pending face reveal.

Editable `.blend` sources stay outside Assets in `ArtSource/`; Unity consumes only PNGs and the environment FBX. Builders live in `tools/art/`. Workbench studio lighting, material colors, cavity and outlines provide the shared character finish. This is an eight-direction sprite pipeline, not continuous skeletal acting. Game rules remain unchanged. The original table's coarse collider blocked the bell, so cosmetic prop picking tests the bell's own collider.

### Latest readability, cards and identity decisions

The game and establishment are now **The Racket**. Alfa Slab One supplies the title and painted sign; Barlow Semi Condensed supplies readable interface text. Both are bundled locally with their OFL licenses, including on phones.

Opaque seat boxes are replaced by small names, an active marker and essential risk/bet information. The private hand tray is smaller and translucent. Physical card backs form held fans and follow the actors; selection eases the chosen count upward, and played cards fly from the fan. Phone choice messages contain only the count, never card indices or faces.

**Classic is the default card pack**, using licensed CC0 traditional French-suited faces, a historical Joker and patterned backs on cream paper. The illustrated cast remains an optional **House** pack. Both Unity and phones have a remembered cosmetic pack toggle; switching it preserves selection and does not send a game action. See `CONTENT_SOURCES.md` and `ArtSource/ClassicCards/` for original/adapted source and license records.

The pendant carries its own warm spotlight, so the pool moves with its sway. Cool light originates outside the window and casts frame/slat shadows. Distant storm pulses are restrained and localized, with delayed thunder on a separate muted-together ambience channel. Fuller environmental animation is a later immersion pass.
