#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using CrabSystem.Progression;
using UnityEditor;
using UnityEngine;

// Editor-only auto test. Drop one in the scene: on play (or the component's "Run" menu) it applies each trait, feat and
// status to the target one at a time, holds it, removes it, and reports what changed. Every line starts [EffectTest];
// the full table goes to Logs/EffectTest.md.
//
// Per item: stats and blackboard bools (schema keys plus every BlackboardKey constant) are snapshot before, while on and after removal. While on, the diff is the
// item's visible effect; after removal, any diff is a leak. Errors and exceptions logged while the item is on are
// pinned to it. Statuses also report resisted / saved, early expiry and health moved over the hold; a healing status
// first takes half the target's health so the heal has room to show.
//
// Results: PASS (changed something, came off clean), LEAK (something stayed after removal), ERROR (logged an error),
// NO EFFECT (only stat or flag rewards, yet nothing changed), CHECK (nothing visible, but its rewards are conditional
// - triggers, hit traits, keywords - so it needs a fight), SKIP (already on the target; left alone so the real copy
// survives).
//
// Empty lists are filled with every asset of that type when the run starts. The CC statuses share diminishing returns,
// so a third Hard CC in a row can come back resisted; raise gapSeconds past the DR window (15 s) if that matters.

namespace CrabSystem
{
    public class EffectTestProbe : MonoBehaviour
    {
        [Tooltip("Leave empty to test the player.")]
        [SerializeField] private ControllerBrain target;
        [SerializeField] private bool runOnStart = true;

        [SerializeField] private bool testTraits = true;
        [SerializeField] private bool testFeats = true;
        [SerializeField] private bool testStatuses = true;

        [Tooltip("Seconds each item stays on. Long enough for a status to tick.")]
        [SerializeField] private float holdSeconds = 2f;
        [Tooltip("Seconds after removal before the leak check, so anything that releases a frame late is caught.")]
        [SerializeField] private float settleSeconds = 0.25f;
        [SerializeField] private float gapSeconds = 0.25f;
        [Tooltip("Heal the target back to where it started after each status, so a DoT doesn't skew the next item.")]
        [SerializeField] private bool restoreHealth = true;

        [SerializeField] private List<TraitDefinition> traits = new();
        [SerializeField] private List<FeatDefinition> feats = new();
        [SerializeField] private List<StatusDefinition> statuses = new();

        private const string Tag = "[EffectTest]";
        private const string FeatKey = "debug:effecttest";

        // Rewards whose effect always shows in stats or flags. Anything else may only act in a fight.
        private static readonly HashSet<string> VisibleRewards = new() { nameof(StatBonusReward), nameof(StatRateReward), nameof(FlagReward) };

        private class Case
        {
            public string kind;
            public string id;
            public string rewards;
            public bool conditional;
            public Func<string> skipReason;
            public Action prepare;
            public Func<bool> apply;
            public Action remove;
            public Func<bool> stillOn;
        }

        private class Snapshot
        {
            public readonly Dictionary<string, float> stats = new();
            public readonly Dictionary<string, bool> facts = new();
        }

        private ControllerBrain brain;
        private StatusSystem statusSystem;
        private bool running;
        private readonly List<string> caughtErrors = new();
        private readonly List<string> statusEvents = new();
        private bool resisted;
        private readonly StringBuilder rows = new();
        private readonly Dictionary<string, int> tally = new();
        private readonly Dictionary<string, int> factKeys = new();

        private void Start()
        {
            if (runOnStart) StartCoroutine(Run());
        }

        [ContextMenu("Run")]
        private void RunFromMenu()
        {
            if (!Application.isPlaying) return;
            if (running) return;
            StartCoroutine(Run());
        }

        [ContextMenu("Fill with every trait, feat and status")]
        private void FillAll()
        {
            traits = LoadAll<TraitDefinition>();
            feats = LoadAll<FeatDefinition>();
            statuses = LoadAll<StatusDefinition>();
            EditorUtility.SetDirty(this);
        }

        private IEnumerator Run()
        {
            running = true;
            brain = target != null ? target : FindPlayer();
            if (brain == null)
            {
                Debug.LogError($"{Tag} No target and no player brain in the scene.", this);
                running = false;
                yield break;
            }

            while (!brain.IsLoaded) yield return null;
            yield return new WaitForSeconds(0.5f);

            if (traits.Count == 0) traits = LoadAll<TraitDefinition>();
            if (feats.Count == 0) feats = LoadAll<FeatDefinition>();
            if (statuses.Count == 0) statuses = LoadAll<StatusDefinition>();

            statusSystem = brain.GetModule<StatusSystem>();
            CollectFactKeys();
            List<Case> cases = BuildCases();
            Debug.Log($"{Tag} Testing {cases.Count} items on {brain.EntityName}.", this);

            rows.Clear();
            tally.Clear();
            Application.logMessageReceived += HandleLog;
            if (statusSystem != null) statusSystem.OnStatusResisted += HandleResisted;
            if (statusSystem != null) statusSystem.OnStatusSaved += HandleSaved;

            foreach (Case item in cases) yield return RunCase(item);

            Application.logMessageReceived -= HandleLog;
            if (statusSystem != null) statusSystem.OnStatusResisted -= HandleResisted;
            if (statusSystem != null) statusSystem.OnStatusSaved -= HandleSaved;

            WriteReport();
            running = false;
        }

        private IEnumerator RunCase(Case item)
        {
            string skip = item.skipReason();
            if (skip != null)
            {
                Record("SKIP", item, "", "", skip);
                yield break;
            }

            float healthAtStart = Health();
            item.prepare?.Invoke();

            Snapshot before = Take();
            float healthBefore = Health();
            caughtErrors.Clear();
            statusEvents.Clear();
            resisted = false;

            if (!item.apply())
            {
                Record("ERROR", item, "", "", "apply was refused");
                yield break;
            }

            yield return null;
            string whileOn = Diff(before, Take());

            yield return new WaitForSeconds(holdSeconds);
            bool expiredEarly = !item.stillOn();
            float healthMoved = Health() - healthBefore;

            item.remove();
            yield return new WaitForSeconds(settleSeconds);
            string leftBehind = Diff(before, Take());

            string notes = Notes(expiredEarly, healthMoved);
            Record(Verdict(item, whileOn, leftBehind, healthMoved), item, whileOn, leftBehind, notes);

            float lost = healthAtStart - Health();
            if (restoreHealth && lost > 0f) brain.Health?.ApplyHealing(lost);
            yield return new WaitForSeconds(gapSeconds);
        }

        private string Verdict(Case item, string whileOn, string leftBehind, float healthMoved)
        {
            if (caughtErrors.Count > 0) return "ERROR";
            if (leftBehind.Length > 0) return "LEAK";
            if (resisted) return "CHECK";
            if (whileOn.Length > 0 || Mathf.Abs(healthMoved) >= 1f) return "PASS";
            return item.conditional ? "CHECK" : "NO EFFECT";
        }

        private string Notes(bool expiredEarly, float healthMoved)
        {
            var notes = new List<string>(statusEvents);
            if (expiredEarly) notes.Add($"gone before {holdSeconds}s");
            if (Mathf.Abs(healthMoved) >= 1f) notes.Add($"health {healthMoved:+0;-0}");
            foreach (string error in caughtErrors) notes.Add($"error: {error}");
            return string.Join("; ", notes);
        }

        // ---- Cases ----

        private List<Case> BuildCases()
        {
            var cases = new List<Case>();
            TraitModule traitModule = brain.GetModule<TraitModule>();
            FeatModule featModule = brain.GetModule<FeatModule>();

            if (testTraits && traitModule == null) Debug.LogError($"{Tag} {brain.EntityName} has no TraitModule.", this);
            if (testFeats && featModule == null) Debug.LogError($"{Tag} {brain.EntityName} has no FeatModule.", this);
            if (testStatuses && statusSystem == null)
                Debug.LogError($"{Tag} {brain.EntityName} has no StatusSystem.", this);

            if (testTraits && traitModule != null)
            {
                foreach (TraitDefinition trait in traits) AddTrait(cases, traitModule, trait);
            }
            if (testFeats && featModule != null)
            {
                foreach (FeatDefinition feat in feats) AddFeat(cases, featModule, feat);
            }
            if (testStatuses && statusSystem != null)
            {
                foreach (StatusDefinition status in statuses) AddStatus(cases, statusSystem, status);
            }
            return cases;
        }

        private void AddTrait(List<Case> cases, TraitModule module, TraitDefinition trait)
        {
            if (trait == null) return;

            int level = brain.RPG != null ? brain.RPG.CurrentLevel : 1;
            cases.Add(new Case
            {
                kind = "Trait",
                id = trait.traitId,
                rewards = Summarise(trait.rewards),
                conditional = IsConditional(trait.rewards) || trait.IsDormantAt(level),
                skipReason = () => module.Has(trait.traitId) ? "already on the target" : null,
                apply = () => module.Grant(trait.traitId),
                remove = () => module.Remove(trait.traitId),
                stillOn = () => module.Has(trait.traitId)
            });
        }

        private void AddFeat(List<Case> cases, FeatModule module, FeatDefinition feat)
        {
            if (feat == null) return;

            cases.Add(new Case
            {
                kind = "Feat",
                id = feat.featId,
                rewards = Summarise(feat.rewards),
                conditional = IsConditional(feat.rewards),
                skipReason = () => module.Has(feat.featId) && !feat.repeatable ? "already on the target" : null,
                apply = () => GrantFeat(module, feat),
                remove = () => module.Withdraw(FeatKey),
                stillOn = () => module.Has(feat.featId)
            });
        }

        private void AddStatus(List<Case> cases, StatusSystem module, StatusDefinition status)
        {
            if (status == null) return;

            cases.Add(new Case
            {
                kind = "Status",
                id = status.id,
                rewards = $"{status.contributions.Count} stat, {status.blackboardFlags.Count} flag{(status.Ticks ? ", ticks" : "")}",
                conditional = status.contributions.Count == 0 && status.blackboardFlags.Count == 0 && !status.Ticks,
                skipReason = () => module.Has(status.id) ? "already on the target" : null,
                prepare = status.tickHeals ? HalveHealth : null,
                apply = () => ApplyStatus(module, status),
                remove = () => RemoveStatus(module, status),
                stillOn = () => module.Has(status.id)
            });
        }

        private static bool GrantFeat(FeatModule module, FeatDefinition feat)
        {
            module.Grant(feat, FeatKey);
            return true;
        }

        // A resisted or saved status still counts as applied: the note says what happened.
        private static bool ApplyStatus(StatusSystem module, StatusDefinition status)
        {
            module.Apply(status);
            return true;
        }

        // A save can land the downgrade instead, so both come off.
        private static void RemoveStatus(StatusSystem module, StatusDefinition status)
        {
            module.Remove(status.id);
            if (status.saveDowngrade != null) module.Remove(status.saveDowngrade.id);
        }

        private void HalveHealth() => brain.Health?.ApplyDamage(Health() * 0.5f);

        // ---- Snapshots ----

        // Facts code raises without a schema entry (SprintGranted) only show through the BlackboardKey constants.
        private void CollectFactKeys()
        {
            factKeys.Clear();
            BlackboardSystem blackboard = brain.GetModule<BlackboardSystem>();
            if (blackboard != null && blackboard.Schema != null)
            {
                foreach (BlackboardSchema.KeyDefinition key in blackboard.Schema.keys)
                {
                    if (key.type == BlackboardValueType.Bool) factKeys[key.keyName] = BlackboardKey.Hash(key.keyName);
                }
            }

            foreach (FieldInfo field in typeof(BlackboardKey).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.FieldType == typeof(int)) factKeys.TryAdd(field.Name, (int)field.GetValue(null));
            }
        }

        private Snapshot Take()
        {
            var snapshot = new Snapshot();
            StatSystem stats = brain.Stats;
            if (stats != null)
            {
                foreach (string statId in stats.GetStatIds()) snapshot.stats[statId] = stats.GetValue(statId);
            }

            Blackboard blackboard = brain.Blackboard;
            if (blackboard == null) return snapshot;

            foreach (KeyValuePair<string, int> key in factKeys) snapshot.facts[key.Key] = blackboard.GetBool(key.Value);
            return snapshot;
        }

        private static string Diff(Snapshot from, Snapshot to)
        {
            var changes = new List<string>();
            foreach (KeyValuePair<string, float> stat in to.stats)
            {
                from.stats.TryGetValue(stat.Key, out float old);
                float delta = stat.Value - old;
                if (Mathf.Abs(delta) > 0.0001f) changes.Add($"{stat.Key} {delta:+0.##;-0.##}");
            }
            foreach (KeyValuePair<string, bool> fact in to.facts)
            {
                from.facts.TryGetValue(fact.Key, out bool old);
                if (fact.Value != old) changes.Add($"{fact.Key} {(fact.Value ? "on" : "off")}");
            }
            return string.Join(", ", changes);
        }

        private float Health() => brain.Health != null ? brain.Health.GetCurrentHealth() : 0f;

        // ---- Reporting ----

        private void Record(string result, Case item, string whileOn, string leftBehind, string notes)
        {
            tally.TryGetValue(result, out int count);
            tally[result] = count + 1;

            rows.AppendLine($"| {result} | {item.kind} | {item.id} | {Cell(whileOn)} | {Cell(leftBehind)} | {Cell(notes)} | {Cell(item.rewards)} |");

            string line = $"{Tag} {result} {item.kind} {item.id}: {(whileOn.Length > 0 ? whileOn : "no visible change")}";
            if (leftBehind.Length > 0) line += $" | LEFT BEHIND: {leftBehind}";
            if (notes.Length > 0) line += $" | {notes}";

            if (result == "ERROR" || result == "LEAK") Debug.LogError(line, this);
            else if (result == "NO EFFECT") Debug.LogWarning(line, this);
            else Debug.Log(line, this);
        }

        private void WriteReport()
        {
            var summary = new List<string>();
            foreach (KeyValuePair<string, int> entry in tally) summary.Add($"{entry.Value} {entry.Key}");
            string totals = string.Join(", ", summary);

            var report = new StringBuilder();
            report.AppendLine($"# Effect test - {brain.EntityName} - {DateTime.Now:yyyy-MM-dd HH:mm}");
            report.AppendLine();
            report.AppendLine(totals);
            report.AppendLine();
            report.AppendLine("| Result | Kind | Id | While on | Left behind | Notes | Rewards |");
            report.AppendLine("|---|---|---|---|---|---|---|");
            report.Append(rows);

            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "EffectTest.md"));
            File.WriteAllText(path, report.ToString());
            Debug.Log($"{Tag} Done: {totals}. Report: {path}", this);
        }

        private static string Cell(string text) => text.Replace("|", "/").Replace("\n", " ");

        private static string Summarise(List<Reward> rewards)
        {
            var lines = new List<string>();
            foreach (Reward reward in rewards)
            {
                if (reward != null) lines.Add(reward.DisplayName);
            }
            return string.Join("; ", lines);
        }

        private static bool IsConditional(List<Reward> rewards)
        {
            foreach (Reward reward in rewards)
            {
                if (reward != null && !VisibleRewards.Contains(reward.GetType().Name)) return true;
            }
            return false;
        }

        // ---- Hooks ----

        private void HandleLog(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (message.StartsWith(Tag)) return;
            caughtErrors.Add(message.Length > 120 ? message.Substring(0, 120) : message);
        }

        private void HandleResisted(StatusDefinition status)
        {
            resisted = true;
            statusEvents.Add($"resisted {status.id}");
        }

        private void HandleSaved(StatusDefinition status) => statusEvents.Add($"saved vs {status.id}");

        // ---- Lookup ----

        private static ControllerBrain FindPlayer()
        {
            foreach (ControllerBrain candidate in FindObjectsByType<ControllerBrain>())
            {
                if (candidate.IsPlayer) return candidate;
            }
            return null;
        }

        private static List<T> LoadAll<T>() where T : ScriptableObject
        {
            var assets = new List<T>();
            foreach (string guid in AssetDatabase.FindAssets($"t:{typeof(T).Name}"))
            {
                T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) assets.Add(asset);
            }
            return assets;
        }
    }
}
#endif
