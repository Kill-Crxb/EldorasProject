using UnityEngine;

// The puffs of one smoke cloud, simulated on the CPU in world space, so a moving emitter leaves its older puffs
// behind. Puffs grow, rise and drift, then shrink away.
//
// Packing is why the cloud billows: after moving, every pair of neighbours is eased like sticky balls. A pair
// sunk deeper into each other than the profile's overlap eases apart; a pair with a small gap eases in until it sits
// at that overlap. The easing is a rate per second, not a snap, so the clump shifts smoothly instead of jittering.
// Bigger puffs move less. PhysX colliders would bounce instead of stick, and 64 puffs is cheap enough to check
// every pair.
//
// A cloud has main bodies and smaller puffs: a burst's first puff is its main body, left at the centre for the rest
// to pack round, and a steady stream makes every Nth puff one. The others take one of a few size variants of it.
//
// Deployed (a smoke grenade): no stream. One main body sits on the ground, sunk part-way in, and a handful of
// smaller satellites puff out with it, all from nothing at once: fast to most of their size, then easing slowly to
// full and holding for the smoke's whole duration. Dying, they don't shrink: they lose their stickiness, weight
// and opacity together and drift apart. The satellites stay stuck to a host's surface, roll slowly round
// it, and pack against each other with the same sticky easing. They have weight: the heavier ones settle on the
// ground round the main body, and the light ones try to sit on top of a heavier satellite.
//
// Each puff also turns about its own random axis; the shaders sample their noise in the puff's turned frame, so the
// noise spins with it. Presentation only, on render time.
//
// A profile with a pillar chain adds a SmokeChain: puffs tweened up a column after the drawn smoke pillar loop. Deployed,
// the chain grows out of the main body and climbs from its top on each deploy; otherwise it is the whole smoke.

namespace CrabSystem
{
    public class SmokeRig
    {
        public const int MaxPuffs = 64;
        private const float TwoPi = Mathf.PI * 2f;

        private struct Puff
        {
            public Vector3 position;
            public Vector3 velocity;
            public Vector3 axis;
            public float spin;
            public float angle;
            public float age;
            public float life;
            public float startRadius;
            public float endRadius;
            public float radius;
            public Vector3 direction;
            public Vector3 orbit;
            public float roll;
            public float size;
            public int host;
            public float lag;
        }

        private readonly Puff[] puffs = new Puff[MaxPuffs];
        private readonly SmokeProfile profile;
        private uint seed;
        private int count;
        private float spawnDebt;
        private float burstTimer;
        private int streamed;
        private float deployAge;
        private float hold = 1f;
        private readonly Vector3[] previous = new Vector3[MaxPuffs];
        private Vector3 anchor;
        private readonly SmokeChain chain;

        // Share of a deployed smoke's duration gone, for the timesheet; a steady stream has no life and stays at 0.
        public float Life => profile.deploy ? deployAge / profile.duration : 0f;

        // Deployed smoke's opacity: 1 until it starts to die, then down to 0.
        public float Fade => profile.deploy ? hold : 1f;

        public SmokeRig(SmokeProfile profile, uint seed)
        {
            this.profile = profile;
            this.seed = seed;
            chain = new SmokeChain(profile, seed ^ 0x9E3779B9u);
        }

        public void Burst(Vector3 origin)
        {
            if (profile.deploy)
            {
                Deploy(origin);
                return;
            }

            if (profile.burstCount > 0) Add(origin, 0f, 1f);
            for (int i = 1; i < profile.burstCount; i++)
                Add(origin, profile.burstSpeed, Variant());
            burstTimer = profile.burstInterval;
        }

        public void Step(float dt, Vector3 origin)
        {
            if (dt <= 0) return;
            if (profile.deploy)
            {
                StepDeployed(dt, origin);
                return;
            }

            Spawn(dt, origin);
            Age(dt);
            Move(dt);
            Pack(dt);
            chain.Step(dt, origin);
        }

        // Writes each puff as (centre, radius), its turn as (axis, angle in radians), its mesh matrix and its own fade
        // (1 = solid; only the chain's links dissolve on their own).
        public int Write(Vector4[] spheres, Vector4[] spins, Matrix4x4[] matrices, float[] fades)
        {
            for (int i = 0; i < count; i++)
            {
                Puff puff = puffs[i];
                spheres[i] = new Vector4(puff.position.x, puff.position.y, puff.position.z, puff.radius);
                spins[i] = new Vector4(puff.axis.x, puff.axis.y, puff.axis.z, puff.angle);
                Quaternion turn = Quaternion.AngleAxis(puff.angle * Mathf.Rad2Deg, puff.axis);
                matrices[i] = Matrix4x4.TRS(puff.position, turn, Vector3.one * puff.radius * 2f);
                fades[i] = 1f;
            }

            if (profile.deploy && count == 0) return 0;
            return chain.Write(count, Fade, spheres, spins, matrices, fades);
        }

        // The anime dissolve, after Write: each puff's dissolve (0 = whole, 1 = gone) and its shadow-pocket sweep.
        // Stream puffs dissolve over the end of their own life. Deployed puffs dissolve over the dying fade, each
        // starting at its own lag so they go one after another; the pockets creep over the cloud's whole life. The
        // chain's links (after the cloud's own puffs) dissolve on their own fade.
        public void WriteAnime(int written, float[] fades, float[] dissolves, float[] sweeps)
        {
            float stagger = profile.dissolveStagger;
            for (int i = 0; i < written; i++)
            {
                float life;
                float dissolve;
                if (i >= count)
                {
                    dissolve = 1f - fades[i];
                    life = dissolve;
                }
                else if (profile.deploy)
                {
                    life = Life;
                    dissolve = Mathf.Clamp01((1f - hold - puffs[i].lag * stagger) / Mathf.Max(1f - stagger, 1e-3f));
                }
                else
                {
                    life = Mathf.Clamp01(puffs[i].age / puffs[i].life);
                    dissolve = Mathf.Clamp01((life - profile.dissolveFrom) / Mathf.Max(1f - profile.dissolveFrom, 1e-3f));
                }

                dissolves[i] = dissolve;
                sweeps[i] = Mathf.Lerp(profile.sweep.x, profile.sweep.y, life);
            }
        }

        private void Spawn(float dt, Vector3 origin)
        {
            spawnDebt += profile.spawnRate * dt;
            for (; spawnDebt >= 1f; spawnDebt -= 1f)
                Add(origin, profile.emitSpeed, streamed++ % profile.mainEvery == 0 ? 1f : Variant());

            if (profile.burstInterval <= 0) return;
            burstTimer -= dt;
            if (burstTimer > 0) return;
            Burst(origin);
        }

        // The main body goes in first, at the anchor; the satellites start inside it, at nothing. Then the light ones
        // pick a heavier satellite to sit on.
        private void Deploy(Vector3 origin)
        {
            count = 0;
            deployAge = 0;
            anchor = origin;
            burstTimer = profile.duration + profile.burstInterval;
            Add(origin, 0f, 1f);
            puffs[0].direction = Vector3.up;
            for (int i = 0; i < profile.satellites; i++)
                AddSatellite(origin);
            for (int i = 1; i < count; i++)
                puffs[i].host = Host(puffs[i].size);
            chain.Restart(origin, false);
        }

        private void AddSatellite(Vector3 origin)
        {
            if (count >= MaxPuffs) return;

            float size = Variant();
            Add(origin, 0f, size);
            Vector3 direction = RandomDirection();
            direction.y = Mathf.Abs(direction.y);
            puffs[count - 1].size = size;
            puffs[count - 1].direction = direction.normalized;
            puffs[count - 1].orbit = Vector3.Cross(direction, RandomDirection()).normalized;
            puffs[count - 1].roll = Mathf.Lerp(profile.rollSpeed.x, profile.rollSpeed.y, Next()) * Mathf.Deg2Rad;
        }

        // A light satellite sits on a random heavier one; anything else, or a light one with none to sit on, sits on
        // the main body (index 0).
        private int Host(float size)
        {
            if (size > profile.stackSize) return 0;

            int heavier = 0;
            for (int i = 1; i < count; i++)
                heavier += puffs[i].size > profile.stackSize ? 1 : 0;
            if (heavier == 0) return 0;

            int pick = Mathf.Min((int)(Next() * heavier), heavier - 1);
            for (int i = 1; i < count; i++)
            {
                if (puffs[i].size <= profile.stackSize) continue;
                if (pick-- == 0) return i;
            }

            return 0;
        }

        private void StepDeployed(float dt, Vector3 origin)
        {
            deployAge += dt;
            burstTimer -= dt;
            if (profile.burstInterval > 0 && burstTimer <= 0) Deploy(origin);
            if (deployAge >= profile.duration) count = 0;
            if (count == 0) return;

            hold = Hold(deployAge);
            float size = DeployedSize(deployAge);
            for (int i = 0; i < count; i++)
            {
                previous[i] = puffs[i].position;
                puffs[i].radius = puffs[i].endRadius * size;
                puffs[i].angle += puffs[i].spin * dt;
            }

            float sunk = puffs[0].radius * (1f - 2f * profile.sink);
            puffs[0].position = new Vector3(anchor.x, anchor.y + sunk, anchor.z);

            // Satellites on the main body first, so the light ones sitting on them follow this frame.
            for (int i = 1; i < count; i++)
                if (puffs[i].host == 0) Roll(ref puffs[i], dt);
            for (int i = 1; i < count; i++)
                if (puffs[i].host != 0) Roll(ref puffs[i], dt);
            for (int i = 1; i < count; i++)
                for (int j = i + 1; j < count; j++)
                    PackPair(ref puffs[i], ref puffs[j], dt * hold);
            for (int i = 1; i < count; i++)
                if (puffs[i].host == 0) Stick(ref puffs[i]);
            for (int i = 1; i < count; i++)
                if (puffs[i].host != 0) Stick(ref puffs[i]);

            Loosen(dt);
            chain.Step(dt, puffs[0].position);
        }

        // Dying: each puff's stuck place counts for less, and it drifts on from where it was, rising with the wind
        // and spreading away from the main body.
        private void Loosen(float dt)
        {
            if (hold >= 1f) return;

            Vector3 drift = (Vector3.up * profile.riseSpeed + profile.wind) * dt;
            for (int i = 0; i < count; i++)
            {
                Vector3 away = (previous[i] - anchor).normalized * profile.dissipate * dt;
                puffs[i].position = Vector3.Lerp(previous[i] + drift + away, puffs[i].position, hold);
            }
        }

        // 1 while the smoke holds, easing to 0 over its last fade share: stickiness, weight and opacity all follow it.
        private float Hold(float age)
        {
            float fadeTime = profile.fadeOut * profile.duration;
            if (fadeTime <= 0) return 1f;
            float left = Mathf.Clamp01((profile.duration - age) / fadeTime);
            return left * left * (3f - 2f * left);
        }

        // Fast to the puff share of full size with an ease-out, then a slow ease up to full, and held. The overshoot
        // bends the ease-out into an ease-out-back; at 0 it is the plain cubic ease-out.
        private float DeployedSize(float age)
        {
            float left = Mathf.Clamp01(age / Mathf.Max(profile.puffTime, 1e-3f)) - 1f;
            float puffed = 1f + (profile.puffOvershoot + 1f) * left * left * left + profile.puffOvershoot * left * left;
            float settling = Mathf.Clamp01((age - profile.puffTime) / Mathf.Max(profile.settleTime, 1e-3f));
            float settled = 1f - (1f - settling) * (1f - settling);
            return profile.puffShare * puffed + (1f - profile.puffShare) * settled;
        }

        // The roll carries a satellite round its host; its weight eases it back to the height it rests at.
        private void Roll(ref Puff puff, float dt)
        {
            puff.direction = Quaternion.AngleAxis(puff.roll * dt * Mathf.Rad2Deg, puff.orbit) * puff.direction;
            puff.direction.y += (RestHeight(puff) - puff.direction.y) * (1f - Mathf.Exp(-profile.weight * hold * dt));
            puff.direction.Normalize();
            puff.position = OnHost(puff);
        }

        // Height on its host as the direction's y (1 = on top). A satellite on the main body settles where it sits on
        // the ground, sunk like the main body; a light one stacked on a satellite rests on top of it.
        private float RestHeight(Puff puff)
        {
            if (puff.host != 0) return profile.stackHeight;

            float reach = Mathf.Max(puffs[0].radius + puff.radius * (1f - profile.overlap), 1e-4f);
            float grounded = anchor.y + puff.radius * (1f - 2f * profile.sink);
            return Mathf.Clamp((grounded - puffs[0].position.y) / reach, -1f, 1f);
        }

        // Back onto its host's surface after packing, sunk in by the overlap, and lifted if it would sink into the
        // ground deeper than the main body does.
        private void Stick(ref Puff puff)
        {
            Vector3 hostAt = puffs[puff.host].position;
            Vector3 away = puff.position - hostAt;
            if (away.sqrMagnitude > 1e-8f) puff.direction = away.normalized;
            puff.position = OnHost(puff);

            float lowest = anchor.y + puff.radius * (1f - 2f * profile.sink);
            float reach = Mathf.Max((puff.position - hostAt).magnitude, 1e-4f);
            if (puff.position.y >= lowest) return;

            puff.direction.y += (lowest - puff.position.y) / reach;
            puff.direction.Normalize();
            puff.position = OnHost(puff);
        }

        private Vector3 OnHost(Puff puff)
        {
            Puff host = puffs[puff.host];
            return host.position + puff.direction * (host.radius + puff.radius * (1f - profile.overlap));
        }

        private float Variant()
        {
            float[] sizes = profile.sizeVariants;
            if (sizes == null || sizes.Length == 0) return 1f;
            return sizes[Mathf.Min((int)(Next() * sizes.Length), sizes.Length - 1)];
        }

        // Size scales the main body's radii.
        private void Add(Vector3 origin, float speed, float size)
        {
            if (count >= MaxPuffs) return;

            Vector3 direction = RandomDirection();
            puffs[count++] = new Puff
            {
                position = origin + direction * profile.spawnSpread * Next(),
                velocity = direction * speed,
                axis = RandomDirection(),
                spin = Mathf.Lerp(profile.spinSpeed.x, profile.spinSpeed.y, Next()) * Mathf.Deg2Rad * (Next() < 0.5f ? -1f : 1f),
                angle = Next() * TwoPi,
                life = profile.lifetime * (1f - profile.lifeJitter * Next()),
                startRadius = Mathf.Lerp(profile.startRadius.x, profile.startRadius.y, Next()) * size,
                endRadius = Mathf.Lerp(profile.endRadius.x, profile.endRadius.y, Next()) * size,
                lag = FlameRig.Hash01(seed ^ ((uint)count * 2654435761u))
            };
        }

        // A dead puff swaps with the last, so the live ones stay packed at the front.
        private void Age(float dt)
        {
            for (int i = count - 1; i >= 0; i--)
            {
                puffs[i].age += dt;
                puffs[i].angle += puffs[i].spin * dt;
                puffs[i].radius = Radius(puffs[i]);
                if (puffs[i].age < puffs[i].life) continue;
                puffs[i] = puffs[--count];
            }
        }

        // With the anime dissolve on, a puff grows on through its fade instead of shrinking: the dissolve takes it.
        private float Radius(Puff puff)
        {
            float t = puff.age / puff.life;
            if (profile.animeDissolve)
            {
                float grownAll = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), profile.growthPower);
                return Mathf.Lerp(puff.startRadius, puff.endRadius, grownAll);
            }

            float growing = Mathf.Clamp01(t / Mathf.Max(1f - profile.fadeOut, 1e-3f));
            float grown = 1f - Mathf.Pow(1f - growing, profile.growthPower);
            float shrink = profile.fadeOut > 0 ? Mathf.Clamp01((1f - t) / profile.fadeOut) : 1f;
            return Mathf.Lerp(puff.startRadius, puff.endRadius, grown) * Mathf.Sqrt(shrink);
        }

        private void Move(float dt)
        {
            Vector3 centre = Centre();
            Vector3 drift = Vector3.up * profile.riseSpeed + profile.wind;
            float settle = 1f - Mathf.Exp(-profile.drag * dt);

            for (int i = 0; i < count; i++)
            {
                Vector3 velocity = puffs[i].velocity;
                velocity += (drift - velocity) * settle;
                velocity += (centre - puffs[i].position) * profile.cohesion * dt;
                puffs[i].velocity = velocity;
                puffs[i].position += velocity * dt;
            }
        }

        private Vector3 Centre()
        {
            Vector3 sum = Vector3.zero;
            float weight = 0;
            for (int i = 0; i < count; i++)
            {
                sum += puffs[i].position * puffs[i].radius;
                weight += puffs[i].radius;
            }

            return weight > 0 ? sum / weight : Vector3.zero;
        }

        private void Pack(float dt)
        {
            for (int i = 0; i < count; i++)
                for (int j = i + 1; j < count; j++)
                    PackPair(ref puffs[i], ref puffs[j], dt);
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
