# Liar's Den — Art Direction Brief

For the artist and for whoever builds the Presentation layer. The style itself isn't locked yet: section 2 has three directions to choose from. Everything else holds regardless of which one wins.

## 1. The approach: 3D room, 2D characters

- **3D:** the bar, the table, props (the revolver on the felt, chip stacks, bottles), lighting, and the camera. The room is a backdrop and should never compete with the characters.
- **2D:** characters, cards, UI, speech bubbles, and effects like the "BANG!" flag.
- Characters sit in fixed seats facing the camera, so each needs **one angle only**, with a full set of expressions and reactions. That keeps art costs low.
- Animate characters with **2D skeletal animation** (Unity's 2D Animation package or Spine), so they sweat, flinch, smirk, and slump instead of sitting as stills.
- **Technique reference only:** MOUSE: P.I. For Hire (Unity) uses a fully 3D world with 2D characters, objects, and UI. Borrow the structure, not the 1930s rubber-hose look. Note their discipline: interactive things are styled to pop, background 3D is muted and outline-free, and characters ignore scene lighting so they always read the same.

**Why not full 3D:** cost and time per character, it'd look like a Liar's Bar knockoff (theirs is a 3D first-person bar), and flat bold art reads better shrunk into a stream window or on a phone.

## 2. Style directions (pick one, then write its rules down)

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
