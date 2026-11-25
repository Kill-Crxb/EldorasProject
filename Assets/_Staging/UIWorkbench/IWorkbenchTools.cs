using UnityEngine;

// A window's test tools inside the UI workbench. Put the component on the workbench object; the
// workbench draws each one under a heading with its own IMGUI controls.

namespace CrabSystem
{
    public interface IWorkbenchTools
    {
        string Title { get; }
        void DrawTools();
    }

    public static class WorkbenchGUI
    {
        public static int Stepper(string label, int value, int min, int max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(70f));
            if (GUILayout.Button("−", GUILayout.Width(24f))) value--;
            GUILayout.Label(value.ToString(), GUILayout.Width(32f));
            if (GUILayout.Button("+", GUILayout.Width(24f))) value++;
            GUILayout.EndHorizontal();

            return Mathf.Clamp(value, min, max);
        }

        public static float Slider(string label, float value, float min, float max, string format)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(70f));
            value = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.Label(value.ToString(format), GUILayout.Width(40f));
            GUILayout.EndHorizontal();

            return value;
        }
    }
}
