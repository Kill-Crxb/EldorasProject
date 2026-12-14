using UnityEngine;

// The CPU side of a modelled flame: circles and erasers born, aged and killed, written as (x, y, radius, weight)
// for the shader to merge. Weight is +1 for a flame circle and -eraseStrength for an eraser.
//
// The shapes come from FlameRig.Flame / Eraser, which FlameDensity.hlsl mirrors line for line, so the procedural
// source (no CPU at all) draws the same fire. Change one, change the other.
//
// Randomness is a hash of each circle's seed rather than UnityEngine.Random, so a rig with the same seed always
// makes the same fire and never disturbs anyone else's random state.

namespace CrabSystem
{
    public class FlameRig
    {
        public const int MaxFlames = 96;
        public const int MaxErasers = 16;
        public const int MaxEmbers = 24;

        // An emitter moving faster than this was teleported (a path restarting), so it lends no wind.
        private const float TeleportSpeed = 40f;

        private const float TwoPi = Mathf.PI * 2f;

        private struct Blob
        {
            public bool alive;
            public float age;
            public uint seed;
            public Vector3 origin;
            public Vector3 wind;
        }

        private readonly FlameProfile profile;
        private readonly Blob[] flames = new Blob[MaxFlames];
        private readonly Blob[] erasers = new Blob[MaxErasers];
        private readonly Blob[] embers = new Blob[MaxEmbers];
        private uint nextSeed;
        private float flamesDue;
        private float erasersDue;
        private float embersDue;
        private Vector3 emitter;
        private Vector3 lastEmitter;
        private Vector3 wind;
        private bool hasEmitter;

        // Off: no new circles are born, the live ones age out. A dead projectile stops emitting.
        public bool Emitting { get; set; } = true;

        // How far a stepped fire's emitter has moved since the rig was last stepped. The volume writes add it to each
        // circle, fully to newborns and fading out with age, so the head of a held fire follows its projectile
        // smoothly while the older trail stays where it was drawn. Zero for a fire stepped every frame.
        public Vector3 Follow { get; set; }

        public FlameRig(FlameProfile profile, uint seed)
        {
            this.profile = profile;
            nextSeed = seed * 7919u;
        }

        public void Warm(float seconds, float step, Vector3 emitterPosition = default)
        {
            for (float t = 0; t < seconds; t += step)
                Step(step, emitterPosition);
        }

        // The emitter is where new circles are born, in world space; circles already alive stay where they were born,
        // so a moving emitter leaves a trail. The card sources ignore it.
        // New circles take the wind of the emitter's motion at birth: a moving fire's flames stream back behind it.
        public void Step(float dt, Vector3 emitterPosition = default)
        {
            Vector3 velocity = hasEmitter && dt > 0 ? (emitterPosition - emitter) / dt : Vector3.zero;
            bool teleported = velocity.magnitude >= TeleportSpeed;
            wind = teleported ? Vector3.zero : -velocity * profile.wind;
            lastEmitter = teleported || !hasEmitter ? emitterPosition : emitter;
            emitter = emitterPosition;
            hasEmitter = true;

            // Moving fires also spawn by distance, so a fast trail stays one continuous body instead of beads.
            float travelled = (emitter - lastEmitter).magnitude;

            Age(flames, profile.lifetime, dt);
            Age(erasers, profile.eraserLifetime, dt);
            Age(embers, profile.emberLifetime, dt);
            if (!Emitting) return;
            flamesDue = Spawn(flames, flamesDue + profile.spawnRate * dt + profile.spawnPerMetre * travelled);
            erasersDue = Spawn(erasers, erasersDue + profile.eraserRate * dt);
            embersDue = Spawn(embers, embersDue + profile.emberRate * dt);
        }

        // Writes every live circle from index `at` and returns the index after the last one.
        public int Write(Vector4[] target, int at, float weight)
        {
            for (int i = 0; i < flames.Length; i++)
            {
                if (!flames[i].alive) continue;
                Vector4 blob = Flame(profile, flames[i].age, flames[i].seed);
                blob.w *= weight;
                target[at++] = blob;
            }

            for (int i = 0; i < erasers.Length; i++)
            {
                if (!erasers[i].alive) continue;
                Vector4 blob = Eraser(profile, erasers[i].age, erasers[i].seed);
                blob.w *= weight;
                target[at++] = blob;
            }

            return at;
        }

        // World-space spheres for the volume takes: (centre, radius), the radius negative for an eraser. Distances
        // in the profile are in flame heights (across: in quad widths), scaled here by `height` metres.
        // An explosion: circles thrown out in every direction from one point. Their outward speed is wind, so drag
        // slows them into a ball that then rises and burns out like any flame.
        public void Burst(Vector3 at, int count, float speed)
        {
            Throw(flames, at, count, speed);
            Throw(embers, at, count / 2, speed * 1.5f);
        }

        private void Throw(Blob[] blobs, Vector3 at, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                int slot = FreeSlot(blobs);
                if (slot < 0) return;
                uint seed = nextSeed++;
                float angle = Hash01(seed * 7u) * TwoPi;
                float up = Hash01(seed * 7u + 1u) * 2f - 1f;
                float around = Mathf.Sqrt(1f - up * up);
                var direction = new Vector3(Mathf.Cos(angle) * around, up, Mathf.Sin(angle) * around);
                float push = speed * (0.5f + Hash01(seed * 7u + 2u));
                blobs[slot] = new Blob { alive = true, age = 0f, seed = seed, origin = at, wind = direction * push };
            }
        }

        // `motion` gets each flame's velocity (m/s) and age fraction, for stretching it along its travel.
        public int WriteWorld(Vector4[] target, Vector4[] motion, float height)
        {
            int at = 0;
            for (int i = 0; i < flames.Length; i++)
            {
                if (!flames[i].alive) continue;
                float age = flames[i].age;
                Vector3 velocity = Vector3.up * (profile.riseSpeed + profile.buoyancy * age) * height
                    + flames[i].wind * Mathf.Exp(-profile.windDrag * age);
                motion[at] = new Vector4(velocity.x, velocity.y, velocity.z, flames[i].age / profile.lifetime);
                target[at++] = WorldFlame(profile, flames[i], height) + Followed(flames[i].age, profile.lifetime);
            }

            for (int i = 0; i < erasers.Length; i++)
            {
                if (!erasers[i].alive) continue;
                target[at++] = WorldEraser(profile, erasers[i], height) + Followed(erasers[i].age, profile.eraserLifetime);
            }

            return at;
        }

        // Embers: (centre, size). Small, quick, outliving the flame and drifting with the wind.
        public int WriteEmbers(Vector4[] target, float height)
        {
            int at = 0;
            for (int i = 0; i < embers.Length; i++)
            {
                if (!embers[i].alive) continue;
                target[at++] = WorldEmber(profile, embers[i], height) + Followed(embers[i].age, profile.emberLifetime);
            }

            return at;
        }

        private Vector4 Followed(float age, float life)
        {
            return Follow * (1f - Mathf.Clamp01(age / life));
        }

        private static Vector4 WorldEmber(FlameProfile p, Blob blob, float height)
        {
            float t = blob.age / p.emberLifetime;
            float angle = Hash01(blob.seed * 3u) * TwoPi + blob.age * TwoPi;
            float reach = (0.3f + Hash01(blob.seed * 3u + 1u)) * p.emberSpread * height * p.aspect;
            float rise = (0.6f + 0.8f * Hash01(blob.seed * 3u + 2u)) * p.emberRise * height;

            Vector3 centre = blob.origin + Drift(p, blob) + new Vector3(
                Mathf.Cos(angle) * reach,
                p.baseHeight * height + blob.age * rise,
                Mathf.Sin(angle) * reach);
            return new Vector4(centre.x, centre.y, centre.z, p.emberSize * height * (1f - t));
        }

        private static Vector4 WorldFlame(FlameProfile p, Blob blob, float height)
        {
            float t = blob.age / p.lifetime;
            float width = height * p.aspect;
            float angle = Hash01(blob.seed * 3u) * TwoPi;
            float reach = Mathf.Sqrt(Hash01(blob.seed * 5u + 3u)) * p.spread * width;
            float swayPhase = Hash01(blob.seed * 3u + 2u) * TwoPi + blob.age * p.swayFrequency * TwoPi;
            float sway = p.sway * t * width;
            float r = Mathf.Lerp(Mathf.Lerp(p.startRadius.x, p.startRadius.y, Hash01(blob.seed * 3u + 1u)), p.endRadius, t) * height;

            Vector3 centre = blob.origin + Drift(p, blob) + new Vector3(
                Mathf.Cos(angle) * reach + Mathf.Sin(swayPhase) * sway,
                (p.baseHeight + blob.age * p.riseSpeed + 0.5f * p.buoyancy * blob.age * blob.age) * height,
                Mathf.Sin(angle) * reach + Mathf.Cos(swayPhase) * sway);
            return new Vector4(centre.x, centre.y, centre.z, r);
        }

        private static Vector4 WorldEraser(FlameProfile p, Blob blob, float height)
        {
            float t = blob.age / p.eraserLifetime;
            float angle = Hash01(blob.seed * 3u) * TwoPi;
            float reach = (p.eraserSide - p.eraserDrift * t) * height * p.aspect;
            float y = (p.eraserHeight + Hash01(blob.seed * 3u + 1u) * p.eraserJitter + blob.age * p.eraserRise) * height;
            float r = p.eraserRadius * Mathf.Sin(Mathf.PI * t) * height;

            Vector3 centre = blob.origin + Drift(p, blob) + new Vector3(Mathf.Cos(angle) * reach, y, Mathf.Sin(angle) * reach);
            return new Vector4(centre.x, centre.y, centre.z, -Mathf.Max(r, 1e-4f));
        }

        // How far the wind has carried a circle: it starts at the birth wind and slows as the air drags it, so older
        // flames stop streaming back and climb instead.
        private static Vector3 Drift(FlameProfile p, Blob blob)
        {
            if (p.windDrag < 1e-3f) return blob.wind * blob.age;
            return blob.wind * ((1f - Mathf.Exp(-p.windDrag * blob.age)) / p.windDrag);
        }

        public static Vector4 Flame(FlameProfile p, float age, uint seed)
        {
            float t = age / p.lifetime;
            float h0 = Hash01(seed * 3u);
            float h1 = Hash01(seed * 3u + 1u);
            float h2 = Hash01(seed * 3u + 2u);
            float x = 0.5f + (h0 - 0.5f) * 2f * p.spread + Mathf.Sin(h2 * TwoPi + age * p.swayFrequency * TwoPi) * p.sway * t;
            float y = p.baseHeight + age * p.riseSpeed;
            float r = Mathf.Lerp(Mathf.Lerp(p.startRadius.x, p.startRadius.y, h1), p.endRadius, t);
            return new Vector4(x, y, r, 1f);
        }

        public static Vector4 Eraser(FlameProfile p, float age, uint seed)
        {
            float t = age / p.eraserLifetime;
            float side = Hash01(seed * 3u) < 0.5f ? -1f : 1f;
            float x = 0.5f + side * (p.eraserSide - p.eraserDrift * t);
            float y = p.eraserHeight + Hash01(seed * 3u + 1u) * p.eraserJitter + age * p.eraserRise;
            float r = p.eraserRadius * Mathf.Sin(Mathf.PI * t);
            return new Vector4(x, y, r, -p.eraseStrength);
        }

        // Wang hash, the same as the shader's.
        public static float Hash01(uint n)
        {
            n = (n ^ 61u) ^ (n >> 16);
            n *= 9u;
            n ^= n >> 4;
            n *= 0x27d4eb2du;
            n ^= n >> 15;
            return n * (1f / 4294967296f);
        }

        private static void Age(Blob[] blobs, float life, float dt)
        {
            for (int i = 0; i < blobs.Length; i++)
            {
                if (!blobs[i].alive) continue;
                blobs[i].age += dt;
                blobs[i].alive = blobs[i].age < life;
            }
        }

        // Births this step are spread along the emitter's path since the last step, not stacked on its new spot.
        // A full rig drops the extra births rather than queueing them.
        private float Spawn(Blob[] blobs, float due)
        {
            int births = Mathf.FloorToInt(due);
            for (int i = 1; i <= births; i++)
            {
                int slot = FreeSlot(blobs);
                if (slot < 0) return 0f;
                Vector3 origin = Vector3.Lerp(lastEmitter, emitter, i / (float)births);
                blobs[slot] = new Blob { alive = true, age = 0f, seed = nextSeed++, origin = origin, wind = wind };
            }

            return due - births;
        }

        private static int FreeSlot(Blob[] blobs)
        {
            for (int i = 0; i < blobs.Length; i++)
                if (!blobs[i].alive) return i;
            return -1;
        }
    }
}
