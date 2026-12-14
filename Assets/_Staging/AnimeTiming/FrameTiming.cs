using System;
using UnityEngine;

// The timesheet of one effect: which rate (new poses a second; 24 = on 1s, 12 = 2s, 8 = 3s, 6 = 4s) each phase is
// drawn at. Phases start at shares of the effect's life, so retuning its length keeps the sheet in step. The usual
// anime shape is modulation: the impact on 1s with wide spacing, the body on 2s as it slows, the dissipation on 3s,
// and the holds lengthening to 4s as it goes. Before the effect starts (an anticipation) it is on the impact rate.
//
// Every rate 0 = smooth, the effect as it was.

namespace CrabSystem
{
    [Serializable]
    public class FrameTiming
    {
        [Tooltip("Impact: new poses a second from the start (24 = on 1s). 0 = smooth.")]
        [Range(0, 24)] public float impactRate;
        [Tooltip("Share of the life where the body starts.")]
        [Range(0, 1)] public float bodyAt = 0.1f;
        [Tooltip("Body: new poses a second (12 = on 2s). 0 = smooth.")]
        [Range(0, 24)] public float bodyRate;
        [Tooltip("Share of the life where the dissipation starts.")]
        [Range(0, 1)] public float fadeAt = 0.6f;
        [Tooltip("Dissipation: new poses a second (8 = on 3s). 0 = smooth.")]
        [Range(0, 24)] public float fadeRate;
        [Tooltip("Share of the life where the last holds start.")]
        [Range(0, 1)] public float endAt = 0.85f;
        [Tooltip("The end: new poses a second (6 = on 4s). 0 = smooth.")]
        [Range(0, 24)] public float endRate;

        public bool On => impactRate > 0f || bodyRate > 0f || fadeRate > 0f || endRate > 0f;

        public float Rate(float share)
        {
            if (share >= endAt) return endRate;
            if (share >= fadeAt) return fadeRate;
            if (share >= bodyAt) return bodyRate;
            return impactRate;
        }

        public void Set(float impact, float body, float fade, float end)
        {
            impactRate = impact;
            bodyRate = body;
            fadeRate = fade;
            endRate = end;
        }
    }
}
