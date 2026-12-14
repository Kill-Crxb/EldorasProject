using System;
using UnityEngine;

// Camera punch-ins, done the way anime compositing does them: a digital zoom on the finished frame toward the hit,
// eased between the timesheet's values (held in steps only with StepTime.On), so the CameraModule and Feel's shaker keep sole ownership of the camera (Juice.md §2). Each take is
// a timesheet of zoom values, one per hold at the take's rate: a snap in and step out, a push in on 2s, or a punch
// with the frame knocked about on each hold. Hard cut back to 1 at the end.
//
// A view effect: it writes AnimeScreen's zoom channel.

namespace CrabSystem
{
    public class PunchIn : AnimeEffect
    {
        [Serializable]
        public class Take
        {
            public string name = "Snap";
            [Tooltip("Zoom per hold, 1 = none.")]
            public float[] zooms = { 1.3f, 1.3f, 1.18f, 1.08f };
            [Tooltip("Holds a second: 24 = on 1s, 12 = on 2s.")]
            [Range(1, 24)] public float rate = 12;
            [Tooltip("How far the zoom centre moves from the screen centre toward the hit.")]
            [Range(0, 1)] public float follow = 0.6f;
            [Tooltip("Random knock of the frame on each hold, as a share of the screen.")]
            [Range(0, 0.05f)] public float shake;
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
            if (hold >= playing.zooms.Length)
            {
                Stop();
                return;
            }

            int at = (int)hold;
            float next = playing.zooms[Mathf.Min(at + 1, playing.zooms.Length - 1)];
            AnimeScreen.Zoom = Mathf.Max(1f, Mathf.Lerp(playing.zooms[at], next, hold - at));
            AnimeScreen.ZoomFollow = playing.follow;
            AnimeScreen.ZoomNudge = UnityEngine.Random.insideUnitCircle * playing.shake;
        }

        private void Stop()
        {
            playing = null;
            AnimeScreen.Zoom = 1f;
            AnimeScreen.ZoomNudge = Vector2.zero;
        }

        private void OnDisable()
        {
            if (playing != null) Stop();
        }
    }
}
