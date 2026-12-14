using System;
using UnityEngine;

// Focus and speed lines (skill §2.6: straight, snappy lines). Focus lines close in on the hit like a manga panel;
// speed lines streak along the travel direction, optionally behind the fighters. Both re-roll on every hold, which
// is what makes them read as drawn: on 2s the lines boil 12 times a second, on 3s 8. The inner radius opens or
// closes smoothly over the holds (in steps only with StepTime.On), so the lines retreat to the frame edge or crowd
// in. Hard cut at the end.
//
// A view effect: it writes AnimeScreen's lines channel.

namespace CrabSystem
{
    public class SpeedLines : AnimeEffect
    {
        [Serializable]
        public class Take
        {
            public string name = "Focus";
            public LinesLook look = LinesLook.Focus;
            public Color colour = Color.white;
            [Tooltip("Focus: wedges around the circle. Speed: rows across the screen.")]
            [Range(8, 200)] public float count = 90;
            [Tooltip("Focus: the clear radius around the hit at the first hold and the last, as a share of the screen height.")]
            public Vector2 inner = new Vector2(0.2f, 0.45f);
            [Tooltip("Holds a second: 12 = on 2s, 8 = on 3s.")]
            [Range(1, 24)] public float rate = 12;
            [Range(1, 24)] public int holds = 6;
            [Tooltip("Speed lines only on the background, not over the fighters.")]
            public bool behind;
        }

        [SerializeField] private Take[] takes = { new Take() };

        private readonly StepClock clock = new StepClock();
        private Take playing;
        private float hold;
        private float seed;

        public override int TakeCount => takes.Length;
        public override string TakeName(int take) => takes[Wrap(take, takes.Length)].name;

        // For the bay builder.
        public void SetTakes(Take[] value) => takes = value;

        public override void Play(AnimeHit hit, int take)
        {
            playing = takes[Wrap(take, takes.Length)];
            hold = 0f;
            seed = UnityEngine.Random.value * 10f;
            clock.Reset();
            AnimeScreen.Aim(hit);
            AnimeScreen.LinesDirection = hit.direction;
            Show();
        }

        private void Update()
        {
            if (playing == null) return;

            float beats = clock.AdvanceBeats(Time.deltaTime, playing.rate);
            if (beats <= 0f) return;

            hold += beats;
            Show();
        }

        private void Show()
        {
            if (hold >= playing.holds)
            {
                Stop();
                return;
            }

            float share = playing.holds > 1 ? Mathf.Min(hold / (playing.holds - 1f), 1f) : 0f;
            AnimeScreen.Lines = playing.look;
            AnimeScreen.LinesColour = playing.colour;
            AnimeScreen.LinesCount = playing.count;
            AnimeScreen.LinesInner = Mathf.Lerp(playing.inner.x, playing.inner.y, share);
            AnimeScreen.LinesSeed = Mathf.Floor(hold) * 1.618f + seed;
            AnimeScreen.LinesBehind = playing.behind;
        }

        private void Stop()
        {
            playing = null;
            AnimeScreen.Lines = LinesLook.None;
            AnimeScreen.LinesBehind = false;
        }

        private void OnDisable()
        {
            if (playing != null) Stop();
        }
    }
}
