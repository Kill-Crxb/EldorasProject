#if UNITY_EDITOR
using System.Text;
using UnityEngine;
using CrabSystem;

// Debugger only — production code stays log-free. Spawns itself on play in the editor and writes the player's wall-run
// checks to the console / Editor.log under [WallRunDebug]: why each airborne moment did or didn't start a run, the
// skill, speed, and every wall the sensor sees. Delete the folder once wall running is tuned.

public class WallRunDebugger : MonoBehaviour
{
    private const float Interval = 0.2f;

    private ParkourLocomotionHandler handler;
    private ParkourAssistant assistant;
    private Transform body;
    private float nextLog;
    private string lastRefusal;
    private bool wasRunning;
    private bool wasRunningUp;
    private bool wasGrounded = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Spawn()
    {
        var go = new GameObject("WallRunDebugger");
        go.AddComponent<WallRunDebugger>();
        DontDestroyOnLoad(go);
    }

    private void Update()
    {
        if (handler == null) Find();
        if (handler == null) return;

        bool running = handler.IsWallRunning;
        bool grounded = handler.IsGrounded;

        if (running != wasRunning) Log(running ? "START" : $"END ({handler.WallRunEnded})");
        if (handler.IsVerticalRunning != wasRunningUp)
            Log(handler.IsVerticalRunning ? $"UP START {handler.VerticalRunHeightTarget:F2} m" : $"UP END ({handler.VerticalRunEnded})");
        wasRunningUp = handler.IsVerticalRunning;
        if (grounded != wasGrounded) Log(grounded ? "landed" : "left ground");
        wasRunning = running;
        wasGrounded = grounded;

        if (running || grounded) return;

        string refusal = handler.WallRunRefusal;
        if (refusal == lastRefusal && Time.time < nextLog) return;

        lastRefusal = refusal;
        nextLog = Time.time + Interval;
        Log("air");
    }

    private void Log(string what)
    {
        Vector3 v = handler.Velocity;
        float speed = new Vector2(v.x, v.z).magnitude;
        Debug.Log($"[WallRunDebug] {what}  refusal '{handler.WallRunRefusal}'  up '{handler.VerticalRunRefusal}'  skill {handler.ParkourSkill:F2}  " +
                  $"build {handler.RunCharge:F2}  speed {speed:F2}  vy {v.y:F2}  gait {handler.CurrentGait}  walls {Walls()}");
    }

    private string Walls()
    {
        if (assistant == null) return "NO ParkourAssistant";
        if (assistant.Walls.Count == 0) return "none";

        var text = new StringBuilder();
        for (int i = 0; i < assistant.Walls.Count; i++)
        {
            ParkourContact wall = assistant.Walls[i];
            if (!wall.Detected) continue;

            float side = Vector3.Dot(-wall.Normal, body.right);
            text.Append($"[{(wall.Collider != null ? wall.Collider.name : "?")} d {wall.Distance:F2} " +
                        $"n ({wall.Normal.x:F2},{wall.Normal.y:F2},{wall.Normal.z:F2}) {(side > 0f ? "right" : "left")}] ");
        }

        return text.Length > 0 ? text.ToString() : "none detected";
    }

    private void Find()
    {
        foreach (ControllerBrain brain in FindObjectsByType<ControllerBrain>())
        {
            if (!brain.IsPlayer) continue;

            handler = brain.GetComponentInChildren<ParkourLocomotionHandler>(true);
            assistant = brain.GetModule<ParkourAssistant>();
            body = brain.EntityRoot != null ? brain.EntityRoot : brain.transform;
            if (handler == null) Debug.Log("[WallRunDebug] player has no ParkourLocomotionHandler");
            return;
        }
    }
}
#endif
