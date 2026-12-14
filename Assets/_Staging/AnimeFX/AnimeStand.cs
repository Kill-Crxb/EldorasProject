using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// One stand of the Anime FX Bay: a model attacking a dummy (or dodging) on a loop, playing its effects from the move
// itself. Attacks fire on the clip's own Strike events (skill §8: keyed off the clip event, never a timer); a dodge
// fires as it starts. The model is posed on 2s through its own PlayableGraph (the runtime snap's 12 fps), the strike
// freezes it for the move's hit-stop frames while the dummy shakes and the effects play through the freeze, then it
// rests and goes again with the next move and the next take.
//
// Only the stand nearest the camera, within its view radius, runs, so one stand's screen effects never play over
// another's. Set Lock Take in play to hold one take; -1 cycles them.
//
// A test rig, not the game: in play, AbilitySystem.HitStop owns animator.speed and juice plays from the hit events.

namespace CrabSystem
{
    public class AnimeStand : MonoBehaviour
    {
        private const string StrikeEvent = "OnStrike";
        private const float ShakeAmplitude = 0.04f;
        private static readonly List<AnimeStand> Stands = new List<AnimeStand>();

        [Serializable]
        public class Move
        {
            public AnimationClip clip;
            [Tooltip("0 light, 1 heavy.")]
            [Range(0, 1)] public float strength = 0.3f;
            [Tooltip("Hit-stop at 60 fps; 10 or more to show under the 12 fps snap (skill §5).")]
            [Range(0, 30)] public int hitStop = 10;
            [Tooltip("A dodge: the effects fire as it starts and the model slides aside instead of striking.")]
            public bool dodge;
        }

        [SerializeField] private string title = "Effect";
        [SerializeField] private Animator model;
        [SerializeField] private Transform dummy;
        [SerializeField] private Move[] moves = new Move[0];
        [Tooltip("The effects under test: each plays the stand's current take.")]
        [SerializeField] private AnimeEffect[] effects = new AnimeEffect[0];
        [Tooltip("Context effects that always play their first take (a spark under an impact frame).")]
        [SerializeField] private AnimeEffect[] extras = new AnimeEffect[0];
        [SerializeField] private TextMeshPro label;
        [Tooltip("-1 cycles the takes, one per move; 0 and up holds that take.")]
        [SerializeField] private int lockTake = -1;
        [Tooltip("Poses a second: 12 = on 2s, the runtime snap.")]
        [Range(1, 60)] [SerializeField] private float poseRate = 12;
        [SerializeField] private float rest = 0.9f;
        [SerializeField] private float viewRadius = 9f;
        [Header("Dodge")]
        [SerializeField] private float dodgeDistance = 2.4f;
        [SerializeField] private float dodgeTime = 0.3f;

        private readonly StepClock clock = new StepClock();
        private PlayableGraph graph;
        private AnimationPlayableOutput output;
        private AnimationClipPlayable playable;
        private AnimationEvent[] events = new AnimationEvent[0];
        private Renderer[] subjects = new Renderer[0];
        private Move current;
        private Vector3 modelHome;
        private Vector3 dummyHome;
        private Vector3 dodgeFrom;
        private Vector3 dodgeTo;
        private int moveIndex = -1;
        private int take = -1;
        private int side = 1;
        private float clipTime;
        private float dodgeAge;
        private float freeze;
        private float resting;

        private void OnEnable()
        {
            Stands.Add(this);
            if (model == null)
            {
                Debug.LogError("[AnimeStand] No model set.", this);
                enabled = false;
                return;
            }

            modelHome = model.transform.localPosition;
            if (dummy != null) dummyHome = dummy.localPosition;
            subjects = Subjects();
            model.runtimeAnimatorController = null;
            model.applyRootMotion = false;
            graph = PlayableGraph.Create($"AnimeStand {title}");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            output = AnimationPlayableOutput.Create(graph, "Stand", model);
            current = null;
            resting = rest;
        }

        private void OnDisable()
        {
            Stands.Remove(this);
            if (graph.IsValid()) graph.Destroy();
        }

        private void Update()
        {
            if (!IsLive()) return;

            float dt = Time.deltaTime;
            if (freeze > 0f)
            {
                Freeze(dt);
                return;
            }

            if (resting > 0f)
            {
                Rest(dt);
                return;
            }

            if (current == null) return;

            Slide(dt);
            float step = clock.Advance(dt, poseRate);
            if (step > 0f) Pose(step);
        }

        private void Rest(float dt)
        {
            resting -= dt;
            if (resting <= 0f) Next();
        }

        private void Freeze(float dt)
        {
            freeze -= dt;
            float jitter = Time.frameCount % 2 == 0 ? ShakeAmplitude : -ShakeAmplitude;
            if (dummy != null) dummy.localPosition = dummyHome + Vector3.right * (freeze > 0f ? jitter : 0f);
        }

        private void Pose(float step)
        {
            float from = clipTime;
            clipTime += step;
            playable.SetTime(clipTime);
            graph.Evaluate(0f);
            Strikes(from, clipTime);
            if (clipTime >= current.clip.length) resting = rest;
        }

        private void Strikes(float from, float to)
        {
            foreach (AnimationEvent clipEvent in events)
                if (clipEvent.functionName == StrikeEvent && clipEvent.time > from && clipEvent.time <= to) Strike();
        }

        private void Strike()
        {
            freeze = current.hitStop / 60f;
            Play(StrikeHit());
        }

        // The next move, the next take, the pose back at its start. First called after a rest, so the effects on the
        // stand are awake before anything plays.
        private void Next()
        {
            if (moves.Length == 0) return;

            moveIndex = (moveIndex + 1) % moves.Length;
            take = lockTake >= 0 ? lockTake : take + 1;
            current = moves[moveIndex];
            if (current.clip == null)
            {
                Debug.LogError($"[AnimeStand] Move {moveIndex} of {title} has no clip.", this);
                current = null;
                return;
            }

            events = current.clip.events;
            clipTime = 0f;
            clock.Reset();
            if (playable.IsValid()) playable.Destroy();
            playable = AnimationClipPlayable.Create(graph, current.clip);
            playable.SetApplyFootIK(false);
            output.SetSourcePlayable(playable);
            graph.Evaluate(0f);
            ShowTake();
            if (current.dodge) StartDodge();
        }

        private void StartDodge()
        {
            side = -side;
            dodgeAge = 0f;
            dodgeFrom = model.transform.localPosition;
            dodgeTo = modelHome + Vector3.right * (dodgeDistance * 0.5f * side);
            Vector3 away = model.transform.parent != null ? model.transform.parent.TransformDirection(dodgeTo - dodgeFrom) : dodgeTo - dodgeFrom;
            Play(new AnimeHit
            {
                point = model.transform.position + Vector3.up,
                direction = away.normalized,
                ground = model.transform.position,
                strength = current.strength,
                attacker = model.transform,
                subjects = subjects
            });
        }

        // The body slides on smoothly while its pose steps, like the character root under snap.
        private void Slide(float dt)
        {
            if (!current.dodge) return;

            dodgeAge += dt;
            float t = Mathf.Clamp01(dodgeAge / dodgeTime);
            float eased = 1f - (1f - t) * (1f - t);
            model.transform.localPosition = Vector3.Lerp(dodgeFrom, dodgeTo, eased);
        }

        private AnimeHit StrikeHit()
        {
            Vector3 target = dummy != null ? dummy.position : model.transform.position + model.transform.forward;
            Vector3 toward = (model.transform.position - target);
            toward.y = 0f;
            return new AnimeHit
            {
                point = target + Vector3.up * 1.1f + toward.normalized * 0.3f,
                direction = model.transform.forward,
                ground = target + toward.normalized * 0.4f,
                strength = current.strength,
                attacker = model.transform,
                subjects = subjects
            };
        }

        private void Play(AnimeHit hit)
        {
            foreach (AnimeEffect effect in effects)
                if (effect != null) effect.Play(hit, take);
            foreach (AnimeEffect extra in extras)
                if (extra != null) extra.Play(hit, 0);
        }

        // For the bay builder.
        public void Setup(string standTitle, Animator standModel, Transform standDummy, Move[] standMoves, AnimeEffect[] tested, AnimeEffect[] context, TextMeshPro standLabel)
        {
            title = standTitle;
            model = standModel;
            dummy = standDummy;
            moves = standMoves;
            effects = tested;
            extras = context;
            label = standLabel;
        }

        private void ShowTake()
        {
            if (label == null || effects.Length == 0 || effects[0] == null) return;

            int count = Mathf.Max(1, effects[0].TakeCount);
            int shown = ((take % count) + count) % count;
            label.text = $"<b>{title}</b>\nTake {(char)('A' + shown)}: {effects[0].TakeName(take)}";
        }

        private Renderer[] Subjects()
        {
            var found = new List<Renderer>(model.GetComponentsInChildren<Renderer>());
            if (dummy != null) found.AddRange(dummy.GetComponentsInChildren<Renderer>());
            return found.ToArray();
        }

        private bool IsLive()
        {
            Camera camera = Camera.main;
            if (camera == null) return true;

            Vector3 eye = camera.transform.position;
            float mine = (transform.position - eye).sqrMagnitude;
            if (mine > viewRadius * viewRadius) return false;

            foreach (AnimeStand other in Stands)
                if (other != this && (other.transform.position - eye).sqrMagnitude < mine) return false;
            return true;
        }
    }
}
