using CrabSystem;
using UnityEditor;
using UnityEngine;

// Shows the fire's profile under it, so a fire picked in the Bay can be tuned without hunting for its asset. The
// profile is shared: every fire on it changes.

[CustomEditor(typeof(ModelledFire))]
public class ModelledFireEditor : Editor
{
    private Editor profileEditor;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        FlameProfile profile = ((ModelledFire)target).Profile;
        if (profile == null) return;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"Profile: {profile.name} (shared by every fire using it)", EditorStyles.boldLabel);
        CreateCachedEditor(profile, null, ref profileEditor);
        profileEditor.OnInspectorGUI();
    }

    private void OnDisable()
    {
        if (profileEditor != null) DestroyImmediate(profileEditor);
    }
}
