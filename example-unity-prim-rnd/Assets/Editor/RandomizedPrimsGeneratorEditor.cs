using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(RandomizedPrimsGenerator))]
public class RandomizedPrimsGeneratorEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        RandomizedPrimsGenerator gen = (RandomizedPrimsGenerator)target;

        GUILayout.Space(10);
        GUILayout.Label("Randomized Prim Controls", EditorStyles.boldLabel);

        if (GUILayout.Button("Generate Grid"))
            gen.GenerateGrid();

        if (GUILayout.Button("Start Carving"))
            gen.StartCarving();

        if (GUILayout.Button("Reset Grid Visuals"))
            gen.ResetGridVisuals();

        if (GUILayout.Button("Stop Animations"))
            gen.StopAllCoroutines();
    }
}
