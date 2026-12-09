using CrabSystem;
using TMPro;
using UnityEngine;

// One of the player's stats on a GlowBar. First use (Crxb 3 Dec): the PlayerPanel's Load Bar — equip.load, empty at
// nothing worn, full at the most the player can carry and still move; over that they can't move at all and the bar
// pulses. Full comes from Max Stat when one is set, otherwise Max Value (no carry-cap stat exists yet). Binds while
// the panel is open, like CoreChartView. Built by Tools > Crab > UI > Build Stat Bar.

public class StatBarView : MonoBehaviour
{
    [SerializeField] private GlowBar bar;
    [SerializeField] private TMP_Text valueText;

    [Tooltip("Written before the numbers. Empty shows the numbers alone.")]
    [SerializeField] private string label = "Load";

    [Tooltip("The stat the bar fills with.")]
    [IdRef(IdKind.Stat)] [SerializeField] private string statId = StatIds.EquipLoad;

    [Tooltip("The stat that sets full. Empty uses Max Value.")]
    [IdRef(IdKind.Stat)] [SerializeField] private string maxStatId = "";

    [Tooltip("Full when no Max Stat is set. equip.load clamps at 30.")]
    [Min(0.01f)] [SerializeField] private float maxValue = 30f;

    private ControllerBrain brain;
    private IStatProvider stats;
    private int shownCurrent = -1;
    private int shownMax = -1;

    private void OnEnable()
    {
        brain = PlayerBrainAccess.Find();
        if (brain == null) return;

        if (!brain.IsInitialized)
        {
            brain.OnInitialized += HandleBrainReady;
            return;
        }

        Bind();
    }

    private void OnDisable()
    {
        if (brain != null) brain.OnInitialized -= HandleBrainReady;
        if (stats != null) stats.OnStatChanged -= HandleStatChanged;
        stats = null;
    }

    private void HandleBrainReady(ControllerBrain ready)
    {
        ready.OnInitialized -= HandleBrainReady;
        Bind();
    }

    private void Bind()
    {
        stats = brain.Stats;
        if (stats == null)
        {
            Debug.LogError("[StatBarView] The player has no stats.", this);
            return;
        }

        stats.OnStatChanged += HandleStatChanged;
        Refresh();
    }

    private void HandleStatChanged(string changed, float oldValue, float newValue)
    {
        if (changed != statId && changed != maxStatId) return;
        Refresh();
    }

    private void Refresh()
    {
        float current = stats.GetValue(statId);
        float max = string.IsNullOrEmpty(maxStatId) ? maxValue : stats.GetValue(maxStatId, maxValue);

        if (bar != null) bar.Set(current, max);
        ShowValue(Mathf.RoundToInt(current), Mathf.RoundToInt(max));
    }

    // Text is rebuilt only when the whole numbers change.
    private void ShowValue(int current, int max)
    {
        if (valueText == null || (current == shownCurrent && max == shownMax)) return;

        shownCurrent = current;
        shownMax = max;
        valueText.text = string.IsNullOrEmpty(label) ? $"{current} / {max}" : $"{label}  {current} / {max}";
    }
}
