using System;
using CrabSystem;
using CrabSystem.Stats;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The player's six cores on the hexagon chart, and the spend UI on the same chart (Crxb 23 Nov): while there are
// unspent core points each axis shows a "+". Presses queue as pending points (drawn as the lighter shape), Confirm
// spends them through RPGSystem, Reset drops them. A core at its cap greys its "+". Built by Tools > Crab > Stats >
// Build Core Chart.

public class CoreChartView : MonoBehaviour
{
    [Serializable]
    private class Axis
    {
        [IdRef(IdKind.Stat)] public string statId;
        public TMP_Text label;
        public TMP_Text value;
        public Button plus;
    }

    [SerializeField] private CoreRadarGraphic chart;
    [SerializeField] private Axis[] axes = new Axis[6];

    [Header("Spend")]
    [SerializeField] private GameObject spendControls;
    [SerializeField] private TMP_Text pointsLabel;
    [SerializeField] private Button confirmButton;
    [SerializeField] private Button resetButton;

    private ControllerBrain brain;
    private IStatProvider stats;
    private RPGSystem rpg;
    private float[] current;
    private float[] pending;

    private void Awake()
    {
        current = new float[axes.Length];
        pending = new float[axes.Length];

        // One listener per axis, added once; the index is the only thing that differs between them.
        for (int i = 0; i < axes.Length; i++)
        {
            int axis = i;
            if (axes[i].plus != null) axes[i].plus.onClick.AddListener(() => AddPending(axis));
        }

        if (confirmButton != null) confirmButton.onClick.AddListener(Confirm);
        if (resetButton != null) resetButton.onClick.AddListener(ClearPending);
    }

    private void OnDestroy()
    {
        foreach (Axis axis in axes)
        {
            if (axis.plus != null) axis.plus.onClick.RemoveAllListeners();
        }

        if (confirmButton != null) confirmButton.onClick.RemoveListener(Confirm);
        if (resetButton != null) resetButton.onClick.RemoveListener(ClearPending);
    }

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
        Unbind();
        ClearPendingQuietly();
    }

    private void HandleBrainReady(ControllerBrain ready)
    {
        ready.OnInitialized -= HandleBrainReady;
        Bind();
    }

    private void Bind()
    {
        stats = brain.Stats;
        rpg = brain.GetModule<RPGSystem>();
        if (stats != null) stats.OnStatChanged += HandleStatChanged;
        if (rpg != null) rpg.OnCorePointsChanged += Refresh;

        SetLabels();
        Refresh();
    }

    private void Unbind()
    {
        if (stats != null) stats.OnStatChanged -= HandleStatChanged;
        if (rpg != null) rpg.OnCorePointsChanged -= Refresh;
        stats = null;
        rpg = null;
    }

    private void HandleStatChanged(string statId, float oldValue, float newValue) => Refresh();

    private void AddPending(int axis)
    {
        if (!CanAdd(axis)) return;

        pending[axis]++;
        Refresh();
    }

    private bool CanAdd(int axis)
    {
        if (rpg == null || stats == null) return false;
        if (PendingTotal() >= rpg.UnspentCorePoints) return false;
        return current[axis] + pending[axis] < rpg.CoreCap;
    }

    private void Confirm()
    {
        if (rpg == null) return;

        for (int i = 0; i < axes.Length; i++)
        {
            for (int n = 0; n < pending[i]; n++) rpg.SpendCorePoint(axes[i].statId);
        }

        ClearPending();
    }

    private void ClearPending()
    {
        ClearPendingQuietly();
        Refresh();
    }

    private void ClearPendingQuietly()
    {
        if (pending != null) Array.Clear(pending, 0, pending.Length);
    }

    private int PendingTotal()
    {
        int total = 0;
        foreach (float points in pending) total += Mathf.RoundToInt(points);
        return total;
    }

    private void Refresh()
    {
        if (stats == null) return;

        for (int i = 0; i < axes.Length; i++)
            current[i] = stats.HasStat(axes[i].statId) ? stats.GetValue(axes[i].statId) : 0f;

        float outer = rpg != null && rpg.CorePoints != null ? rpg.CorePoints.chartMax : 20f;
        if (chart != null) chart.SetValues(current, pending, outer);

        int unspent = rpg != null ? rpg.UnspentCorePoints : 0;
        bool spending = unspent > 0;

        for (int i = 0; i < axes.Length; i++)
            RefreshAxis(axes[i], current[i], pending[i], spending, CanAdd(i));

        if (spendControls != null) spendControls.SetActive(spending);
        if (pointsLabel != null) pointsLabel.SetText("Points: {0}", unspent - PendingTotal());
        if (confirmButton != null) confirmButton.interactable = PendingTotal() > 0;
        if (resetButton != null) resetButton.interactable = PendingTotal() > 0;
    }

    private static void RefreshAxis(Axis axis, float value, float queued, bool spending, bool canAdd)
    {
        if (axis.value != null) axis.value.SetText(queued > 0f ? $"{value:0} +{queued:0}" : value.ToString("0"));
        if (axis.plus == null) return;

        axis.plus.gameObject.SetActive(spending);
        axis.plus.interactable = canAdd;
    }

    private void SetLabels()
    {
        foreach (Axis axis in axes)
        {
            if (axis.label == null) continue;

            var entry = StatsManager.Instance != null ? StatsManager.Instance.GetEntry(axis.statId) : null;
            axis.label.SetText(entry != null ? entry.displayName : axis.statId);
        }
    }
}
