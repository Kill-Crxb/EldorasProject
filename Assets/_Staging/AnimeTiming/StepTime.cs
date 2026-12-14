using UnityEngine;

// Anime timing for real-time effects (skill: anime-animation-timing). Effects hold each pose for whole beats of a
// 24 fps timesheet instead of moving every frame: on 1s (24 new poses a second), 2s (12), 3s (8) or 4s (6). The
// stepped look comes from quantising time, not from fewer particles, so every layer of an effect reads one clock.
//
// StepClock is that clock. The sim is advanced only on its ticks, by the whole held step, and the held state is drawn
// between them; running the sim smoothly and quantising the output instead reads as jitter. The rate is the one
// chosen at the last tick, so changing it never skips a hold. Rate 0 is smooth: every frame advances by its delta,
// exactly as before the clock existed.
//
// Holds are opt-in: StepTime.On is off by default, so every rate in every profile, take and material reads as smooth
// and only the shapes (anticipation, burst, ease, overshoot) are kept. Set On to bring the frame holds back everywhere;
// it also sets the shaders' _VfxStepping, which VfxHold reads.

namespace CrabSystem
{
    public static class StepTime
    {
        private static readonly int SteppingId = Shader.PropertyToID("_VfxStepping");
        private static bool on;

        public static bool On
        {
            get => on;
            set
            {
                on = value;
                Shader.SetGlobalFloat(SteppingId, value ? 1f : 0f);
            }
        }

        // Beats of the timesheet in t: whole beats while held, the exact count when smooth.
        public static float Beats(float t, float rate)
        {
            return on ? Mathf.Floor(t * rate) : t * rate;
        }

        public static float Hold(float t, float rate)
        {
            if (rate <= 0f) return t;
            return Beats(t, rate) / rate;
        }

        // Whether a beat boundary passed, held or not: for spacing things out at a rate (spawns), never for holds.
        public static bool Ticked(float tPrev, float tNow, float rate)
        {
            return Mathf.Floor(tNow * rate) != Mathf.Floor(tPrev * rate);
        }
    }

    public class StepClock
    {
        private float clock;
        private float shown;

        // The held time every layer reads: the sim, the shader's noise and scroll, the light flicker.
        public float Time => shown;

        public void Reset()
        {
            clock = 0f;
            shown = 0f;
        }

        // Moves on by dt and returns how far to advance the sim: the held steps on a tick, 0 between ticks.
        public float Advance(float dt, float rate)
        {
            clock += dt;
            if (!StepTime.On || rate <= 0f) return Catch();

            float holds = Mathf.Floor((clock - shown) * rate);
            if (holds < 1f) return 0f;

            float step = holds / rate;
            shown += step;
            return step;
        }

        // The same, counted in beats of the rate: whole beats while held, fractions when smooth.
        public float AdvanceBeats(float dt, float rate)
        {
            float beats = Advance(dt, rate) * rate;
            return StepTime.On ? Mathf.Round(beats) : beats;
        }

        private float Catch()
        {
            float step = clock - shown;
            shown = clock;
            return step;
        }
    }
}
