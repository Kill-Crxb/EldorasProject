using UnityEngine;

// The puffs of one anime explosion, simulated on the CPU in world space. The smoke rig's packing, made violent: a
// main body and its satellites all blast out from nothing at once, the satellites thrown hard and dragged to a stop,
// pulled back round the main body and eased against each other like sticky balls. Every puff carries its own heat,
// which falls from fire to smoke (the main body last), and its own fade, staggered so the small puffs dissolve first.
// Cooling puffs swell and rise faster; dying ones lose their stickiness and drift apart, as the deployed smoke does.
//
// The anime timing (profile Timing) adds a wind-up before the blast (a hot core pulling in), a bigger first drawing
// and an optional spring for the blast's overshoot. The caller steps the rig on its StepClock's ticks.
//
// Presentation only, on render time.

namespace CrabSystem
{
    public class ExplosionRig
    {
        public const int MaxPuffs = 64;
        private const float TwoPi = Mathf.PI * 2f;
        private const float HotRise = 0.5f;

        private struct Puff
        {
            public Vector3 position;
            public Vector3 velocity;
            public Vector3 axis;
            public float spin;
            public float angle;
            public float fullRadius;
            public float radius;
            public float size;
            public float coolAt;
            public float heat;
            public float fade;
        }

        private readonly Puff[] puffs = new Puff[MaxPuffs];
        private readonly ExplosionProfile profile;
        private uint seed;
        private int count;
        private float age;
        private float hold = 1f;
        private Vector3 anchor;
        private SecondOrder spring;

        // Share of the duration gone, for the timesheet; below 0 in the wind-up, above 1 between explosions.
        public float Life => age / profile.duration;

        public ExplosionRig(ExplosionProfile profile, uint seed)
        {
            this.profile = profile;
            this.seed = seed;
        }

        // The main body goes in first; the satellites start inside it, at nothing, and are thrown out.
        public void Burst(Vector3 origin)
        {
            count = 0;
            age = -profile.anticipation;
            spring = new SecondOrder(Mathf.Max(profile.springFrequency, 0.01f), profile.springDamping, profile.springResponse, Vector3.one * profile.blastStart);
            anchor = origin + Vector3.up * profile.height;
            Add(1f, 0f);
            for (int i = 0; i < profile.satellites; i++)
                Add(Variant(), Mathf.Lerp(profile.blastSpeed.x, profile.blastSpeed.y, Next()));
        }

        public void Step(float dt, Vector3 origin)
        {
            if (dt <= 0) return;

            age += dt;
            if (profile.interval > 0 && age >= profile.duration + profile.interval) Burst(origin);
            if (age >= profile.duration) count = 0;
            if (count == 0) return;
            if (age < 0)
            {
                Anticipate();
                return;
            }

            hold = Hold(age);
            float blast = BlastScale(dt);
            for (int i = 0; i < count; i++)
                Age(ref puffs[i], dt, blast);
            Move(dt);
            for (int i = 0; i < count; i++)
                for (int j = i + 1; j < count; j++)
                    PackPair(ref puffs[i], ref puffs[j], dt * hold);
        }

        // Writes each live puff as (centre, radius), its turn as (axis, angle in radians), its mesh matrix, and its
        // look as (heat, fade). A dissolved puff is left out, so it stops bending its neighbours' joins.
        public int Write(Vector4[] spheres, Vector4[] spins, Matrix4x4[] matrices, Vector4[] looks)
        {
            int written = 0;
            for (int i = 0; i < count; i++)
            {
                Puff puff = puffs[i];
                if (puff.fade <= 0 || puff.radius <= 0) continue;

                spheres[written] = new Vector4(puff.position.x, puff.position.y, puff.position.z, puff.radius);
                spins[written] = new Vector4(puff.axis.x, puff.axis.y, puff.axis.z, puff.angle);
                looks[written] = new Vector4(puff.heat, puff.fade, 0, 0);
                Quaternion turn = Quaternion.AngleAxis(puff.angle * Mathf.Rad2Deg, puff.axis);
                matrices[written] = Matrix4x4.TRS(puff.position, turn, Vector3.one * puff.radius * 2f);
                written++;
            }

            return written;
        }

        private void Add(float size, float speed)
        {
            if (count >= MaxPuffs) return;

            Vector3 direction = RandomDirection();
            direction.y = Mathf.Lerp(direction.y, Mathf.Abs(direction.y), profile.upBias);
            float soonerBy = 1f - profile.coolJitter * Next();
            puffs[count++] = new Puff
            {
                position = anchor,
                velocity = direction.normalized * speed,
                axis = RandomDirection(),
                spin = Mathf.Lerp(profile.spinSpeed.x, profile.spinSpeed.y, Next()) * Mathf.Deg2Rad * (Next() < 0.5f ? -1f : 1f),
                angle = Next() * TwoPi,
                fullRadius = Mathf.Lerp(profile.radius.x, profile.radius.y, Next()) * size,
                size = size,
                coolAt = profile.coolStart * Mathf.Lerp(0.5f, 1f, size) * (size < 1f ? soonerBy : 1f),
                heat = 1f,
                fade = 1f
            };
        }

        // The wind-up: only the main body, hot, pulling in from the anticipation size to the blast's first drawing.
        private void Anticipate()
        {
            float pulled = 1f + age / Mathf.Max(profile.anticipation, 1e-3f);
            puffs[0].radius = puffs[0].fullRadius * Mathf.Lerp(profile.anticipationSize, profile.blastStart, pulled * pulled);
        }

        // The blast size this step: the curves, or the spring when the profile has one.
        private float BlastScale(float dt)
        {
            if (profile.springFrequency <= 0) return Blast(age);
            return Mathf.Max(spring.Update(dt, Vector3.one).x, profile.blastStart * 0.5f);
        }

        private void Age(ref Puff puff, float dt, float blast)
        {
            puff.angle += puff.spin * dt;
            puff.heat = 1f - Mathf.Clamp01((age - puff.coolAt) / profile.coolTime);
            puff.fade = PuffFade(age, puff.size);
            float cooled = 1f - puff.heat;
            puff.radius = puff.fullRadius * blast * Mathf.Lerp(1f, profile.smokeGrowth, cooled * (2f - cooled));
        }

        // From a sliver to the overshoot with a hard ease-out, then an ease back to full.
        private float Blast(float t)
        {
            if (t < profile.blastTime)
            {
                float out3 = 1f - Mathf.Pow(1f - t / profile.blastTime, 3f);
                return Mathf.Lerp(profile.blastStart, profile.overshoot, out3);
            }

            float settling = Mathf.Clamp01((t - profile.blastTime) / profile.settleTime);
            return Mathf.Lerp(profile.overshoot, 1f, settling * settling * (3f - 2f * settling));
        }

        // The whole explosion's hold: 1, easing to 0 over the fade. Stickiness and cohesion follow it.
        private float Hold(float t)
        {
            float fadeTime = profile.fadeOut * profile.duration;
            float left = Mathf.Clamp01((profile.duration - t) / fadeTime);
            return left * left * (3f - 2f * left);
        }

        // One puff's fade: the fade window staggered by size, so the smallest puff starts first and the main body
        // (size 1) finishes at the duration.
        private float PuffFade(float t, float size)
        {
            float fadeTime = profile.fadeOut * profile.duration;
            float spread = fadeTime * profile.fadeSpread;
            float start = profile.duration - fadeTime + spread * Mathf.Clamp01(size);
            float left = Mathf.Clamp01((start + fadeTime - spread - t) / Mathf.Max(fadeTime - spread, 1e-3f));
            return left * left * (3f - 2f * left);
        }

        // Thrown puffs settle to the rise and wind; hot ones rise slower. The cohesion pulls them back round the
        // main body, and dying ones drift apart from it.
        private void Move(float dt)
        {
            Vector3 middle = puffs[0].position;
            float settle = 1f - Mathf.Exp(-profile.drag * dt);
            for (int i = 0; i < count; i++)
            {
                float rise = profile.riseSpeed * Mathf.Lerp(HotRise, 1f, 1f - puffs[i].heat);
                Vector3 drift = Vector3.up * rise + profile.wind;
                Vector3 velocity = puffs[i].velocity;
                velocity += (drift - velocity) * settle;
                if (i > 0) velocity += (middle - puffs[i].position) * profile.cohesion * hold * dt;
                puffs[i].velocity = velocity;

                Vector3 away = i > 0 ? (puffs[i].position - middle).normalized * profile.dissipate * (1f - hold) : Vector3.zero;
                puffs[i].position += (velocity + away) * dt;
            }
        }

        private void PackPair(ref Puff a, ref Puff b, float dt)
        {
            Vector3 offset = b.position - a.position;
            float gap = offset.magnitude;
            float smaller = Mathf.Min(a.radius, b.radius);
            float touch = a.radius + b.radius;
            if (gap < 1e-5f || gap > touch + smaller * profile.stickRange) return;

            float error = gap - (touch - smaller * profile.overlap);
            float strength = 1f - Mathf.Exp(-(error < 0 ? profile.push : profile.stick) * dt);
            Vector3 fix = offset / gap * (error * strength);
            float share = a.radius / Mathf.Max(touch, 1e-5f);
            a.position += fix * (1f - share);
            b.position -= fix * share;
        }

        private float Variant()
        {
            float[] sizes = profile.sizeVariants;
            if (sizes == null || sizes.Length == 0) return 1f;
            return sizes[Mathf.Min((int)(Next() * sizes.Length), sizes.Length - 1)];
        }

        private float Next() => FlameRig.Hash01(seed++ * 747796405u + 2891336453u);

        private Vector3 RandomDirection()
        {
            float z = Next() * 2f - 1f;
            float around = Next() * TwoPi;
            float flat = Mathf.Sqrt(1f - z * z);
            return new Vector3(flat * Mathf.Cos(around), z, flat * Mathf.Sin(around));
        }
    }
}
