using System;
using UnityEngine;

// Background colour washes: on a big hit the world behind the fighters drops out to flat colour while they keep
// theirs, the anime "the background goes red" beat. Flat floods one colour; Duotone posterises the background into
// two; Radial blooms a disc of colour out from the hit over a second colour. Amount and radius ease over the take's
// holds (held steps only with StepTime.On), and the wash cuts at the end.
//
// A view effect: it writes AnimeScreen's wash channel.

namespace CrabSystem
{
    public class ColourWash : AnimeEffect
    {
        [Serializable]
        public class Take
        {
            public string name = "Red";
            public WashLook look = WashLook.Flat;
            public Color colour = new Color(0.8f, 0.08f, 0.1f);
            [Tooltip("Duotone: the dark tone. Radial: the colour outside the disc.")]
            public Color colourB = new Color(0.08f, 0.05f, 0.12f);
            [Tooltip("How much of the background is washed at the first hold and the last.")]
            public Vector2 amount = new Vector2(1f, 1f);
            [Tooltip("Radial: the disc's radius at the first hold and the last, as a share of the screen height.")]
            public Vector2 radius = new Vector2(0.05f, 1.2f);
            [Tooltip("Holds a second: 12 = on 2s, 8 = on 3s.")]
            [Range(1, 24)] public float rate = 12;
            [Range(1, 24)] public int holds = 4;
        }

        [SerializeField] private Take[] takes = { new Take() };

        private readonly StepClock clock = new StepClock();
        private Take playing;
        private float hold;

        public override int TakeCount => takes.Length;
        public override string TakeName(int take) => takes[Wrap(take, takes.Length)].name;

        // For the bay builder.
        public void SetTakes(Take[] value) => takes = value;

        public override void Play(AnimeHit hit, int take)
        {
            playing = takes[Wrap(take, takes.Length)];
            hold = 0f;
            clock.Reset();
            AnimeScreen.Aim(hit);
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
            AnimeScreen.Wash = playing.look;
            AnimeScreen.WashColour = playing.colour;
            AnimeScreen.WashColourB = playing.colourB;
            AnimeScreen.WashAmount = Mathf.Lerp(playing.amount.x, playing.amount.y, share);
            AnimeScreen.WashRadius = Mathf.Lerp(playing.radius.x, playing.radius.y, EaseOut(share));
        }

        private static float EaseOut(float t) => 1f - (1f - t) * (1f - t);

        private void Stop()
        {
            playing = null;
            AnimeScreen.Wash = WashLook.None;
            AnimeScreen.WashAmount = 0f;
        }

        private void OnDisable()
        {
            if (playing != null) Stop();
        }
    }
}
