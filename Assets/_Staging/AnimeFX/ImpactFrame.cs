using System;
using UnityEngine;

// Impact frames (skill anime-animation-timing §2.5): a few stylised frames dropped in at the hit, mostly monochrome or
// inverted, then a hard cut back to colour with no fade. Each take is a timesheet: one letter per drawing at the
// take's rate (24 = on 1s), played from the Strike, so it lands inside the hit-stop it pays off.
//
//   K ink (fighters and the spark black on white)   N negative (white on black)   R ink on red
//   I invert the frame                                W white flash   B black flash   - a normal frame
//
// A view effect: it writes AnimeScreen's impact channel.

namespace CrabSystem
{
    public class ImpactFrame : AnimeEffect
    {
        [Serializable]
        public class Take
        {
            public string name = "Ink";
            [Tooltip("One letter per drawing: K ink, N negative, R red ink, I invert, W white, B black, - normal.")]
            public string sheet = "KK";
            [Tooltip("Drawings a second: 24 = on 1s, 12 = on 2s.")]
            [Range(1, 24)] public float rate = 24;
            public Color ink = Color.black;
            public Color paper = Color.white;
        }

        [SerializeField] private Take[] takes = { new Take() };

        private Take playing;
        private float age;

        public override int TakeCount => takes.Length;
        public override string TakeName(int take) => takes[Wrap(take, takes.Length)].name;

        // For the bay builder.
        public void SetTakes(Take[] value) => takes = value;

        public override void Play(AnimeHit hit, int take)
        {
            playing = takes[Wrap(take, takes.Length)];
            age = 0f;
            AnimeScreen.Aim(hit);
            Show();
        }

        private void Update()
        {
            if (playing == null) return;

            age += Time.deltaTime;
            Show();
        }

        private void Show()
        {
            int drawing = Mathf.FloorToInt(age * playing.rate);
            if (drawing >= playing.sheet.Length)
            {
                Stop();
                return;
            }

            AnimeScreen.Impact = Look(playing.sheet[drawing]);
            AnimeScreen.Ink = playing.ink;
            AnimeScreen.Paper = playing.paper;
        }

        private void Stop()
        {
            playing = null;
            AnimeScreen.Impact = ImpactLook.None;
        }

        private void OnDisable()
        {
            if (playing != null) Stop();
        }

        private static ImpactLook Look(char letter)
        {
            switch (char.ToUpperInvariant(letter))
            {
                case 'K': return ImpactLook.Ink;
                case 'N': return ImpactLook.Negative;
                case 'R': return ImpactLook.Red;
                case 'I': return ImpactLook.Invert;
                case 'W': return ImpactLook.White;
                case 'B': return ImpactLook.Black;
                default: return ImpactLook.None;
            }
        }
    }
}
