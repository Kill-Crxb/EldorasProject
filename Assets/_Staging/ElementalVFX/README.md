# Elemental VFX: build notes (13 Dec 2026)

Ten element bays, six takes each (2 shots, 2 blasts, 2 auras) = 60 effects, built as particle shells on one shader.
Everything is under `Assets/_Staging/ElementalVFX/` and uncommitted. Cartoon FX 2 Remaster was studied, not used: no CFX asset is referenced.

## Run it
1. Focus Unity so it imports and compiles (the shader `Crab/ElementFX` and the editor scripts).
2. **Tools > Crab > VFX > Build Elemental Bays**: makes the art (textures, meshes, materials) once, then one bay per element on the Zoo layout ("Element Water", "Element Ice", ...).
3. Facility Apply (or Rebuild All) to place the bays in the scene.
4. **Tools > Crab > VFX > Rebuild Elemental Art and Bays** regenerates textures, meshes and materials too (this overwrites any inspector tuning on the `M_EFX_*` materials).

Each bay is 2x2 cells. Row 1 (south): the two shots, each fired from a caster pedestal at a training dummy 10 m away. Row 2: the two blasts on the floor. Row 3: the two auras on a dummy. Every take loops on its own and has a sign.

## How it is made
- `Shaders/ElementFX.shader` (`Crab/ElementFX`): toon-cut value field, three flat tones plus an HDR bright, dissolve map (noise, value, V), double dissolve, shadow sweep, toon light on mesh normals or a fake sphere normal, rim band, edge colour, stepped time from `_VfxClock`. Particle Custom1 = dissolve, band, sweep, seed.
- `ElementFX.cs`: runtime timesheet. Cues (Play, StopEmitting, Clear, Travel, Flash, Glow, ShellIn, ShellOut), anime timing (12 steps a second, 24 for the first 1/8 s after a hit), flight with arc and corkscrew, light flash and flicker.
- `ElementBolt.cs`: jagged LineRenderer lightning with forks, redrawn on 2s.
- `Editor/ElementArt.cs`: generated textures (orb, puff, splat, streak, shard, spear, star, burst, ring, tongue, leaf, petal, snowflake, bubble, bolt sheet, crack, rune, stripes, blade, feather) and meshes (rings, disc, dome, cylinder, funnel, helices, crescent, crystal, spike, thorn, rocks).
- `Editor/ElementLayers.cs`: the fluent particle layer `L`, looks, materials (`Data/Materials/M_EFX_<Element>_<Key>.mat`; a key reused with a different look gets its own numbered material).
- `Editor/ElementDesigns*.cs`: palettes, the shot / blast / aura skeletons, shared recipes, and one file per element.
- `Editor/ElementBayBuilder.cs`: menus and bay layout.

## The 60 takes
## Water
- **Water Ball** (Shot): A wobbling toon ball, two drops orbiting it, foam and falling drops behind; splash crown, puddle, ripples
- **Bubble Barrage** (Shot): Three bubbles corkscrew in; each pops in turn into foam dots and spray
- **Geyser** (Blast): Ground bubbles and an inward ring (wind-up), then a column of drops and balls, foam crown, rain
- **Tidal Ring** (Blast): A water wall rings outward from a slam, crowned with drops and foam, breaking up as it goes
- **Aqua Veil** (Aura): The water sphere shield pops round the body; drops orbit, bubbles rise; it bursts on expiry
- **Tide Ward** (Aura): Two counter-turning water helices wind up the body, dripping; ripples pulse at the feet
## Ice
- **Ice Shard** (Shot): A faceted crystal with a glowing heart, frost mist and glitter behind; shatters into tumbling shards
- **Icicle Volley** (Shot): Seven icicles fired one per frame; each one that hits the dummy bursts into chips on contact
- **Glacial Spikes** (Blast): Frost spreads, then two rings of crystals stab up (outer, then inner) and shatter on the way out
- **Blizzard** (Blast): A lingering zone: snowflakes and wind streaks circle, low cold mist rolls, the frost sigil turns, on 3s
- **Frost Armour** (Aura): Crystal plates snap on round the body, glitter and mist; the armour shatters off on expiry
- **Chill** (Aura): Debuff read: frost ring at the feet, snow falling, cold breath sinking, ice creeping in round the feet
## Lightning
- **Ball Lightning** (Shot): A white-hot orb in a spinning halo, arcs snapping round it, sparks bouncing behind; a radial discharge
- **Lightning Bolt** (Shot): Charge pulls into the hand, then the bolt cuts straight to the dummy, redrawn every 2 frames, twice
- **Thunder Strike** (Blast): A sigil spins up under a dark puff, then two bolts from the sky; ground arcs, sparks, smoke, scorch
- **Storm Field** (Blast): A charged zone: arcs snapping inside the sigil, sparks rising, three random strikes, on 3s
- **Static Charge** (Aura): Arcs crackle over the body, sparks orbit, hair-raising streaks rise; it discharges in a burst on expiry
- **Overload** (Aura): Speed buff read: yellow speed lines shooting up the body, pulse rings at the feet, sparks dripping
## Fire
- **Fireball** (Shot): A banded ball licked by tongues, embers and dark smoke behind; bursts into fire balls cooling to smoke
- **Flame Crescent** (Shot): A flying crescent shedding flame along its edge; an X-cut, a flame burst and a burning line on the floor
- **Eruption** (Blast): Cracks glow and rumble, then a pillar of tongues and fire balls, smoke cap, embers raining back
- **Burning Ground** (Blast): A lingering zone: flames lick over a scorched circle, embers and smoke wisps rise, on 3s
- **Blazing Aura** (Aura): Flames climb the body's outline, a ring of fire at the feet, embers spiral up; smoke puff on expiry
- **Burning** (Aura): Debuff read: small flames catch at random spots, smoke rises, a flare on each tick
## Wind
- **Gale Crescent** (Shot): A flying crescent with two ghosts behind it, speed lines and leaves; cuts into a ring of streaks
- **Cyclone Bolt** (Shot): A spinning helix drilling a corkscrew path; hits as a small twister throwing leaves up
- **Tornado** (Blast): Dust swirls in, the funnel snaps up in two counter-spinning layers, debris orbits, then collapses
- **Gust Burst** (Blast): A crouch of inward lines, then a flat blast: broken rings, crescents and dust shoved outward
- **Tailwind** (Aura): Speed buff: arcs sweep round the legs, lines stream up the body, feathers ride the draft
- **Wind Barrier** (Aura): Three gyroscope rings of wind round the body, leaves caught in the spin; flung outward on expiry
## Earth
- **Boulder** (Shot): A tumbling rock lobbed on an arc, shedding pebbles and dust; bursts into bouncing chunks
- **Stone Spears** (Shot): A dust plough runs along the floor raising a wake of spikes; a spear cluster erupts under the target
- **Quake** (Blast): Three stomps: cracks glow out, rocks hop, low dust waves roll across the floor
- **Rock Pillar** (Blast): Pebbles hop on a glowing crack, then a crown of stone spires bursts up, holds, and crumbles
- **Stoneskin** (Aura): Rock plates fly in and lock onto the body, pebbles circle; plates crumble off on expiry
- **Grounded** (Aura): Debuff: rocks slam down round the feet, pull-down lines and a cracked floor hold them
## Growth
- **Seed Bolt** (Shot): A glowing seed in a spiral of leaves; bursts into a petal bloom and leaves sprouts on the floor
- **Thorn Shot** (Shot): Three thorns flying in a twist with leaf wake; they stick in the target, splinters and leaves spray
- **Thicket** (Blast): Vines spiral up out of the floor, thorns pop between them, then the lot withers and drops petals
- **Bloom Field** (Blast): Healing zone: grass and flowers pop up, three soft pulses roll out, pollen and light rise
- **Renew** (Aura): Heal over time: leaves spiral up the body, petals drift, a small bloom on each tick
- **Barkskin** (Aura): Vines grow up and wrap the body, leaves sprout on them; they wither back and drop on expiry
## Shadow
- **Shadow Orb** (Shot): An ink ball with a magenta eye, wisps pulled back; sucks in on hit, then bursts and pools
- **Shadow Tendril** (Shot): An ink blob slides along the floor leaving pools; tendrils and spikes lash up under the target
- **Abyss Pool** (Blast): A pool opens with a magenta rim; tendrils rise, motes are dragged down, then it closes inward
- **Eclipse Burst** (Blast): A dark dome swells with crescents circling it, holds a beat, and pops into ink and broken rings
- **Shroud** (Aura): Stealth buff: ink smoke wraps and rolls over the body, wisps rise, a magenta glint now and then
- **Fear** (Aura): Debuff: dark rings tighten round the head, ink drips and shakes; a lash of spikes on apply
## Holy
- **Light Lance** (Shot): A rune spins open, a crystal lance of light flies dead straight; a cross flash and rays on hit
- **Star Volley** (Shot): Four stars wheel round a bright core on a corkscrew; they scatter into a shower of small stars
- **Judgement Pillar** (Blast): A rune circle turns and gathers motes, then a shaft of light slams down; rays, feathers, rings
- **Sanctuary** (Blast): A golden dome on a turning rune; rings climb the dome, motes and feathers drift inside
- **Blessing** (Aura): A light shaft drops on the target, a halo locks above the head, rays and feathers while it holds
- **Radiance** (Aura): A turning sun disc behind the body, rays sweeping, pulses of light rolling out; sparkles fall
## Rot
- **Toxic Glob** (Shot): A jiggling glob lobbed on an arc, dripping; splats flat, bubbles pop and an acid puddle smokes
- **Spore Bolt** (Shot): A slow lumpy cloud weaving in, spores trailing; blooms into a gas puff hung with purple spores
- **Plague Cloud** (Blast): A low gas cloud rolls out and lingers: shading creeps over the puffs, spores drift, on 3s
- **Acid Pool** (Blast): Globs rain in and splat into a pool that bubbles and pops, fumes curling up off it
- **Poisoned** (Aura): Debuff: bubbles swell and pop on the body, drips fall and splat, a green gulp on each tick
- **Plague Carrier** (Aura): Aura: flies buzz round, fumes trail up, the floor stains, spore puffs on a pulse

## Status
- Signed off 14 Dec 2026 (Crxb: "a great start to build upon"). All 60 takes run in Unity.
- Tweaks to come later: Crxb will flag the takes that need them. Then pick favourites and wire them into abilities and statuses (M10).
- Still uncommitted.
