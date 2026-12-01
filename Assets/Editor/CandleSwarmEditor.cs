using UnityEditor;
using UnityEngine;

// Adds the "Scatter Candles" and "Remove Candles" buttons to the CandleSwarm Inspector.
[CustomEditor(typeof(CandleSwarm))]
public class CandleSwarmEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var swarm = (CandleSwarm)target;
        EditorGUILayout.Space();
        if (GUILayout.Button("Scatter Candles", GUILayout.Height(28))) Scatter(swarm);
        if (GUILayout.Button("Remove Candles")) Clear(swarm);
    }

    public static void Clear(CandleSwarm swarm)
    {
        for (int i = swarm.transform.childCount - 1; i >= 0; i--)
            Undo.DestroyObjectImmediate(swarm.transform.GetChild(i).gameObject);
    }

    public static void Scatter(CandleSwarm swarm)
    {
        if (swarm.candlePrefab == null)
        {
            EditorUtility.DisplayDialog("Candle Swarm", "Drag a candle prefab (MagicCandle) into Candle Prefab first.", "OK");
            return;
        }
        Clear(swarm);
        var positions = swarm.PickPositions();
        for (int i = 0; i < positions.Count; i++)
        {
            var c = (MagicCandle)PrefabUtility.InstantiatePrefab(swarm.candlePrefab, swarm.transform);
            Undo.RegisterCreatedObjectUndo(c.gameObject, "Scatter Candles");
            c.transform.localPosition = positions[i];
            c.transform.localRotation = Quaternion.Euler(0f, i * 47f, 0f);
            c.transform.localScale = Vector3.one * swarm.SizeFor(i);
            c.floatHeight = swarm.floatHeight;
            c.sparklesOn = swarm.sparklesOn;
            c.lightOn = i < swarm.candlesWithLight;
            c.ApplySettings();
            PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
        EditorUtility.SetDirty(swarm);
    }
}
