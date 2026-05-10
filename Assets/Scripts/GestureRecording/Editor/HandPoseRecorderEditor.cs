using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(HandPoseRecorder))]
public class HandPoseRecorderEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space();

        GUI.enabled = Application.isPlaying;
        if (GUILayout.Button("Capture Snapshot", GUILayout.Height(36)))
        {
            var recorder = (HandPoseRecorder)target;
            recorder.Capture();
        }
        if (!Application.isPlaying)
            EditorGUILayout.HelpBox("进入 Play 模式后才能截取快照", MessageType.Info);

        GUI.enabled = true;
    }
}
