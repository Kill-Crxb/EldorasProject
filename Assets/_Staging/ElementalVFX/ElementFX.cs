using System.Collections.Generic;
using UnityEngine;

// Plays one elemental effect (Elemental_VFX_Plan.md) as a timesheet: cues at set times play, stop or clear its parts
// (child GameObjects holding particle systems or ElementBolts), fly the projectile body, pop a shell and flash a
// light. Built by ElementFXBuilder; the bays loop it every loopEvery seconds.
//
// Anime timing (skill anime-animation-timing): the particle systems never run on their own clock. Each frame the
// effect's StepClock decides how much time to hand them (Simulate). With StepTime.On every layer holds its pose for
// whole beats: on 1s for onesWindow seconds after each Play cue (the impact drawings), then stepRate (12 = on 2s,
// 8 = on 3s, 0 = smooth); off (the default) it is all smooth. Shader scroll and noise read the same held time through _VfxClock. World motion (the flying body, the
// light) stays smooth so nothing judders against the camera.

namespace CrabSystem
{
    public enum CueAction { Play, StopEmitting, Clear, Travel, Flash, Glow, ShellIn, ShellOut }

    [System.Serializable]
    public struct ElementCue
    {
        public float at;
        public CueAction action;
        public GameObject part;
        [Tooltip("Travel: seconds. Flash / Glow: light intensity.")]
        public float amount;
    }

    public class ElementFX : MonoBehaviour
    {
        private const float OnesRate = 24f;

        [Tooltip("Hold rate after the impact window: 12 on 2s, 8 on 3s, 0 smooth.")]
        public float stepRate = 12f;
        [Tooltip("Seconds after each Play cue that run on 1s.")]
        public float onesWindow = 0.125f;
        [Tooltip("Bay loop length in seconds.")]
        public float loopEvery = 3f;
        public ElementCue[] cues = new ElementCue[0];

        [Header("Travel")]
        public Transform body;
        public Vector3 travelFrom;
        public Vector3 travelTo;
        public float arcHeight;
        [Tooltip("Corkscrew radius around the flight line.")]
        public float spiral;
        public float spiralTurns = 2f;

        [Header("Shell (scaled in and out)")]
        public Transform shell;
        public float shellSize = 1f;

        [Header("Light")]
        public Light glowLight;
        public float flashDecay = 0.35f;
        public float flicker = 0.15f;

        private readonly StepClock clock = new StepClock();
        private readonly List<ParticleSystem> roots = new List<ParticleSystem>();
        private readonly List<Renderer> renderers = new List<Renderer>();
        private readonly HashSet<ParticleSystem> running = new HashSet<ParticleSystem>();
        private MaterialPropertyBlock block;
        private float time;
        private int nextCue;
        private float onesUntil;
        private float travelStart, travelTime = -1f;
        private float shellStart = -1f, shellEnd = -1f;
        private float flash, flashAt, glow;
        private static readonly int ClockId = Shader.PropertyToID("_VfxClock");

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            foreach (ParticleSystem system in GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = system.main;
                main.playOnAwake = false;
                Transform parent = system.transform.parent;
                if (parent == null || parent.GetComponentInParent<ParticleSystem>() == null) roots.Add(system);
            }
            renderers.AddRange(GetComponentsInChildren<ParticleSystemRenderer>(true));
            renderers.AddRange(GetComponentsInChildren<LineRenderer>(true));
            renderers.AddRange(GetComponentsInChildren<TrailRenderer>(true));
            System.Array.Sort(cues, (a, b) => a.at.CompareTo(b.at));
        }

        private void OnEnable() => Restart();

        public void Restart()
        {
            foreach (ParticleSystem system in roots)
            {
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                system.Clear(true);
            }
            running.Clear();
            foreach (ElementBolt bolt in GetComponentsInChildren<ElementBolt>(true)) bolt.gameObject.SetActive(false);
            if (body != null) body.localPosition = travelFrom;
            foreach (TrailRenderer trail in GetComponentsInChildren<TrailRenderer>(true)) Ribbon(trail, false);
            clock.Reset();
            time = 0f;
            nextCue = 0;
            onesUntil = 0f;
            travelTime = -1f;
            shellStart = shellEnd = -1f;
            flash = glow = 0f;
            if (shell != null) shell.localScale = Vector3.zero;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            time += dt;
            if (loopEvery > 0f && time >= loopEvery)
            {
                Restart();
                return;
            }

            while (nextCue < cues.Length && cues[nextCue].at <= time) Fire(cues[nextCue++]);

            float rate = time < onesUntil ? OnesRate : stepRate;
            float step = clock.Advance(dt, rate);
            if (step > 0f)
                foreach (ParticleSystem system in running)
                    system.Simulate(step, true, false, false);

            Fly();
            Shell();
            Light();
            block.SetVector(ClockId, new Vector4(clock.Time, 1f, 0f, 0f));
            foreach (Renderer renderer in renderers) renderer.SetPropertyBlock(block);
        }

        private void Fire(ElementCue cue)
        {
            switch (cue.action)
            {
                case CueAction.Play: Play(cue.part); break;
                case CueAction.StopEmitting: Emit(cue.part, false); break;
                case CueAction.Clear: Clear(cue.part); break;
                case CueAction.Travel: travelStart = time; travelTime = Mathf.Max(cue.amount, 0.01f); break;
                case CueAction.Flash: flash = cue.amount; flashAt = time; break;
                case CueAction.Glow: glow = cue.amount; break;
                case CueAction.ShellIn: shellStart = time; shellEnd = -1f; break;
                case CueAction.ShellOut: shellEnd = time; break;
            }
        }

        private void Play(GameObject part)
        {
            if (part == null) return;
            onesUntil = time + onesWindow;
            foreach (ParticleSystem system in part.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (!roots.Contains(system)) continue;
                SetEmission(system, true);
                system.Simulate(0f, true, true, false);
                running.Add(system);
            }
            foreach (ElementBolt bolt in part.GetComponentsInChildren<ElementBolt>(true))
                bolt.gameObject.SetActive(true);
            foreach (TrailRenderer trail in part.GetComponentsInChildren<TrailRenderer>(true)) Ribbon(trail, true);
        }

        // Ribbons start clean at their emitter, so a looping body never draws a line back to its start.
        private static void Ribbon(TrailRenderer trail, bool on)
        {
            trail.Clear();
            trail.emitting = on;
        }

        private void Emit(GameObject part, bool on)
        {
            if (part == null) return;
            foreach (ParticleSystem system in part.GetComponentsInChildren<ParticleSystem>(true)) SetEmission(system, on);
            foreach (ElementBolt bolt in part.GetComponentsInChildren<ElementBolt>(true)) bolt.gameObject.SetActive(on);
            foreach (TrailRenderer trail in part.GetComponentsInChildren<TrailRenderer>(true)) trail.emitting = on;
        }

        private void Clear(GameObject part)
        {
            if (part == null) return;
            foreach (ParticleSystem system in part.GetComponentsInChildren<ParticleSystem>(true))
            {
                system.Clear(true);
                SetEmission(system, false);
            }
            foreach (ElementBolt bolt in part.GetComponentsInChildren<ElementBolt>(true)) bolt.gameObject.SetActive(false);
            foreach (TrailRenderer trail in part.GetComponentsInChildren<TrailRenderer>(true)) Ribbon(trail, false);
        }

        // Emission on a root also covers its children; sub-emitters are fed by their parent, so they stay on.
        private static void SetEmission(ParticleSystem system, bool on)
        {
            foreach (ParticleSystem child in system.GetComponentsInChildren<ParticleSystem>(true))
            {
                var emission = child.emission;
                if (IsSubEmitter(child)) continue;
                emission.enabled = on;
            }
        }

        private static bool IsSubEmitter(ParticleSystem system)
        {
            Transform parent = system.transform.parent;
            ParticleSystem owner = parent != null ? parent.GetComponentInParent<ParticleSystem>() : null;
            if (owner == null) return false;
            var subs = owner.subEmitters;
            if (!subs.enabled) return false;
            for (int i = 0; i < subs.subEmittersCount; i++)
                if (subs.GetSubEmitterSystem(i) == system) return true;
            return false;
        }

        // The body flies smoothly from travelFrom to travelTo, on an arc and an optional corkscrew round the line, and
        // faces along its flight so meshes and trails point the right way.
        private void Fly()
        {
            if (body == null || travelTime < 0f) return;
            float u = Mathf.Clamp01((time - travelStart) / travelTime);
            Vector3 line = travelTo - travelFrom;
            Vector3 at = Vector3.Lerp(travelFrom, travelTo, u) + Vector3.up * (arcHeight * 4f * u * (1f - u));
            if (spiral > 0f)
            {
                Vector3 forward = line.normalized;
                Vector3 side = Vector3.Cross(Vector3.up, forward).normalized;
                float angle = u * spiralTurns * Mathf.PI * 2f;
                at += (side * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)) * spiral * Mathf.Sin(u * Mathf.PI);
            }
            Vector3 before = body.localPosition;
            body.localPosition = at;
            Vector3 heading = at - before;
            if (heading.sqrMagnitude > 1e-6f) body.localRotation = Quaternion.LookRotation(heading, Vector3.up);
        }

        // Pops in over 4 frames with an overshoot, wobbles a touch while held, shrinks out over 3 frames.
        private void Shell()
        {
            if (shell == null || shellStart < 0f) return;
            float size;
            if (shellEnd >= 0f)
            {
                float u = Mathf.Clamp01((time - shellEnd) / (3f / 24f));
                size = Mathf.Lerp(1f, 0f, u * u);
            }
            else
            {
                float u = Mathf.Clamp01((time - shellStart) / (4f / 24f));
                float pop = 1f + Mathf.Sin(u * Mathf.PI) * 0.18f;
                float held = StepTime.Hold(time, 8f);
                size = Mathf.SmoothStep(0f, 1f, u) * pop * (1f + Mathf.Sin(held * 9f) * 0.02f);
            }
            shell.localScale = Vector3.one * shellSize * size;
        }

        private void Light()
        {
            if (glowLight == null) return;
            float since = StepTime.Hold(time - flashAt, 12f);
            float burst = flash * Mathf.Exp(-since / Mathf.Max(flashDecay, 0.01f));
            float jitter = 1f + (Mathf.PerlinNoise(StepTime.Hold(time, 12f) * 7f, 0.3f) - 0.5f) * 2f * flicker;
            glowLight.intensity = (glow + burst) * jitter;
            glowLight.enabled = glowLight.intensity > 0.01f;
        }
    }
}
