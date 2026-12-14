using UnityEngine;

// The pillar chain of a smoke cloud (the profile's Pillar chain): a fixed set of puffs tweened up a column, after the
// hand-drawn smoke pillar loop. Each link is at its own point of the trip, spaced evenly, so the chain is always full.
// A link is born from nothing at the base, climbs (fast off the base, slower near the top with the ease), grows from
// the base radius to the top radius, and shrinks away over the last share of the trip, then is born again at the
// base. The column sways in a wave that travels up it, leans at the top, and every link sits a little to one side,
// re-rolled each trip, so the silhouette is lumpy rather than a clean tube. With the alternate angle each puff sits off
// straight up from the one below, left, right, left, so the puffs chain up the column in a zigzag. Over the dissolve share at the top a
// link dies like a deployed cloud: thinned by the dither and broken up by the fade texture together (its own fade, per
// puff, to the sphere shader).
//
// A link keeps the base it was born at, so a moving emitter leaves the column behind it as a trail. The links are
// plain puffs to the shaders: they merge with each other and with the cloud's own puffs.
//
// With a frame rate the chain only moves on those frames, like drawings held on 3s. With the chain timing on, each link
// holds on the rate for its own share of the trip instead (on 2s growing off the base, 4s shrinking at the top), all
// from the one clock so the beats line up. Presentation only, on render time.

namespace CrabSystem
{
    public class SmokeChain
    {
        private const float TwoPi = Mathf.PI * 2f;
        private const float AppearShare = 0.1f;

        private struct Link
        {
            public Vector3 birth;
            public Vector2 jitter;
            public Vector3 axis;
            public float spin;
            public float angle;
            public float phase;
            public float time;
            public float side;
            public float size;
            public float growth;
            public bool born;
        }

        private readonly Link[] links = new Link[SmokeRig.MaxPuffs];
        private readonly SmokeProfile profile;
        private uint seed;
        private int linked;
        private float clock;
        private float shown = -1f;

        public SmokeChain(SmokeProfile profile, uint seed)
        {
            this.profile = profile;
            this.seed = seed;
        }

        private int Links => Mathf.Min(profile.chainLinks, SmokeRig.MaxPuffs);

        // Born: the column is already standing (a pillar). Unborn: each link appears at the base on its next trip, so
        // the column rises out of the base (a deployed cloud's plume).
        public void Restart(Vector3 at, bool born)
        {
            linked = Links;
            shown = -1f;
            for (int i = 0; i < linked; i++)
            {
                Rebirth(ref links[i], at);
                links[i].born = born;
                links[i].phase = Phase(clock, i);
                links[i].side = i % 2 == 0 ? 1f : -1f;
            }
        }

        public void Step(float dt, Vector3 basePoint)
        {
            if (Links != linked) Restart(basePoint, true);
            if (linked == 0) return;

            clock += dt;
            if (profile.chainTiming.On)
            {
                StepModulated(basePoint);
                return;
            }

            float rate = profile.chainFrameRate;
            float time = StepTime.Hold(clock, rate);
            if (time == shown) return;

            shown = time;
            for (int i = 0; i < linked; i++)
            {
                float phase = Phase(time, i);
                if (phase < links[i].phase) Rebirth(ref links[i], basePoint);
                links[i].phase = phase;
                links[i].time = time;
            }
        }

        // A link's held time never goes back, so a switch to a slower rate can't fake a rebirth.
        private void StepModulated(Vector3 basePoint)
        {
            for (int i = 0; i < linked; i++)
            {
                float rate = profile.chainTiming.Rate(Phase(clock, i));
                float time = Mathf.Max(StepTime.Hold(clock, rate), links[i].time);
                float phase = Phase(time, i);
                if (phase < links[i].phase) Rebirth(ref links[i], basePoint);
                links[i].phase = phase;
                links[i].time = time;
            }
        }

        // Writes the born links after the cloud's own puffs, from start; size scales every radius, and each link's own
        // fade goes to fades. Returns the new end.
        public int Write(int start, float size, Vector4[] spheres, Vector4[] spins, Matrix4x4[] matrices, float[] fades)
        {
            int end = start;
            for (int i = 0; i < linked && end < SmokeRig.MaxPuffs; i++)
            {
                Link link = links[i];
                if (!link.born) continue;

                float radius = Radius(link) * size;
                if (radius < 1e-3f) continue;

                float time = link.time;
                Vector3 position = Position(link, time, radius);
                spheres[end] = new Vector4(position.x, position.y, position.z, radius);
                float angle = link.angle + link.spin * time;
                spins[end] = new Vector4(link.axis.x, link.axis.y, link.axis.z, angle);
                Quaternion turn = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, link.axis);
                matrices[end] = Matrix4x4.TRS(position, turn, Vector3.one * radius * 2f);
                fades[end] = Dissolve(link.phase);
                end++;
            }

            return end;
        }

        private float Phase(float time, int index)
        {
            float phase = time / Mathf.Max(profile.chainTrip, 1e-3f) + index / (float)Mathf.Max(linked, 1);
            return phase - Mathf.Floor(phase);
        }

        // From nothing while it is the newest link (at most the first tenth of the trip), so the base stays packed with
        // only one puff growing at a time; base to top radius, then shrinking away over the fade share.
        // Each link grows to its own full size at its own speed: a growth power below 1 gets there early in the climb.
        private float Radius(Link link)
        {
            float phase = link.phase;
            float appearShare = Mathf.Min(AppearShare, 1.5f / Mathf.Max(linked, 1));
            float appear = Mathf.SmoothStep(0f, 1f, phase / appearShare);
            float vanish = Mathf.Sqrt(Mathf.Clamp01((1f - phase) / profile.chainFadeTop));
            float grown = Mathf.Pow(phase, link.growth);
            return Mathf.Lerp(profile.chainRadius.x, profile.chainRadius.y * link.size, grown) * appear * vanish;
        }

        // 1 until the dissolve share at the top, then easing down to 0 at the end of the trip.
        private float Dissolve(float phase)
        {
            if (profile.chainDissolve <= 0) return 1f;
            float left = Mathf.Clamp01((1f - phase) / profile.chainDissolve);
            return left * left * (3f - 2f * left);
        }

        // Neighbours are one link apart in the trip, so the climb's slope gives the height between them; sitting the
        // given angle off straight up, alternately left and right, each is half the swing either side of the middle.
        private float Alternate(float phase)
        {
            if (profile.chainAlternate <= 0) return 0f;
            float slope = profile.chainEase * Mathf.Pow(1f - phase, profile.chainEase - 1f);
            float rise = slope * profile.chainHeight / Mathf.Max(linked, 1);
            return 0.5f * rise * Mathf.Tan(profile.chainAlternate * Mathf.Deg2Rad);
        }

        // Up the column by the eased climb; the sway and lean grow with height, so the base stays put.
        private Vector3 Position(Link link, float time, float radius)
        {
            float height = 1f - Mathf.Pow(1f - link.phase, profile.chainEase);
            float wave = TwoPi * (height * profile.chainWaves - time * profile.chainSwaySpeed);
            float sway = profile.chainSway * height;
            var side = new Vector3(Mathf.Sin(wave), 0, Mathf.Sin(wave * 0.7f + 1.3f) * 0.5f) * sway;
            side.x += link.side * Alternate(link.phase);
            var jitter = new Vector3(link.jitter.x, 0, link.jitter.y) * radius * profile.chainJitter;
            return link.birth + Vector3.up * (height * profile.chainHeight) + side + profile.chainLean * (height * height) + jitter;
        }

        private void Rebirth(ref Link link, Vector3 at)
        {
            float around = Next() * TwoPi;
            link.birth = at;
            link.jitter = new Vector2(Mathf.Cos(around), Mathf.Sin(around)) * Next();
            link.axis = RandomDirection();
            link.spin = Mathf.Lerp(profile.spinSpeed.x, profile.spinSpeed.y, Next()) * Mathf.Deg2Rad * (Next() < 0.5f ? -1f : 1f);
            link.angle = Next() * TwoPi;
            link.size = 1f + (Next() * 2f - 1f) * profile.chainSizeVariance;
            link.growth = Mathf.Pow(2f, (Next() * 2f - 1f) * profile.chainGrowthVariance * 1.5f);
            link.born = true;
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
