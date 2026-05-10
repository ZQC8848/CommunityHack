using UnityEngine;

/// <summary>
/// Quick test harness for STTClient.
/// Add this to the same GameObject as STTClient, hit Play, use the on-screen buttons.
/// No Canvas or UI setup required — uses OnGUI.
/// </summary>
[RequireComponent(typeof(STTClient))]
public class STTClientTest : MonoBehaviour
{
    STTClient  m_Client;
    string     m_Status       = "Idle";
    string     m_LastResult   = "";
    STTClient.WeaponParams m_LastParams = null;
    string     m_LastError    = "";

    void Awake()
    {
        m_Client = GetComponent<STTClient>();

        m_Client.OnRecordingStarted      += ()    => m_Status = "Recording...";
        m_Client.OnRecordingStopped      += ()    => m_Status = "Uploading...";
        m_Client.OnTranscriptionReceived += text  =>
        {
            m_Status     = "Waiting for LLM...";
            m_LastResult = string.IsNullOrEmpty(text) ? "(empty — no speech detected)" : text;
            m_LastError  = "";
        };
        m_Client.OnWeaponParamsReceived  += p =>
        {
            m_Status     = "Done";
            m_LastParams = p;
        };
        m_Client.OnTranscriptionError    += error =>
        {
            m_Status    = "Error";
            m_LastError = error;
        };
    }

    void OnGUI()
    {
        GUILayout.BeginArea(new Rect(20, 20, 500, 400));
        GUILayout.Label($"<b>STT Client Test</b>", LabelStyle(18));
        GUILayout.Space(10);

        // Status
        GUILayout.Label($"State: <b>{m_Status}</b>",  LabelStyle(14));
        GUILayout.Space(6);

        // Record / Stop buttons
        GUI.enabled = !m_Client.IsRecording && !m_Client.IsUploading;
        if (GUILayout.Button("Start Recording", ButtonStyle(), GUILayout.Height(50)))
            m_Client.StartRecording();

        GUI.enabled = m_Client.IsRecording;
        if (GUILayout.Button("Stop & Upload", ButtonStyle(), GUILayout.Height(50)))
            m_Client.StopRecording();

        GUI.enabled = m_Client.IsRecording;
        if (GUILayout.Button("Cancel", ButtonStyle(), GUILayout.Height(35)))
        {
            m_Client.CancelRecording();
            m_Status = "Cancelled";
        }

        GUI.enabled = true;
        GUILayout.Space(10);

        // Result
        if (!string.IsNullOrEmpty(m_LastResult))
        {
            GUILayout.Label("Transcription:", LabelStyle(13));
            GUILayout.TextArea(m_LastResult, GUILayout.Height(60));
        }

        if (m_LastParams != null)
        {
            GUILayout.Label("Weapon Params:", LabelStyle(13));
            GUILayout.TextArea(
                $"Damage: {m_LastParams.weaponDamage}\nDebounce: {m_LastParams.debounceSeconds}s\nScale: {m_LastParams.scale}",
                GUILayout.Height(60));
        }

        // Error
        if (!string.IsNullOrEmpty(m_LastError))
        {
            GUI.color = Color.red;
            GUILayout.Label($"Error: {m_LastError}", LabelStyle(13));
            GUI.color = Color.white;
        }

        GUILayout.EndArea();
    }

    static GUIStyle LabelStyle(int size)
    {
        var s = new GUIStyle(GUI.skin.label);
        s.fontSize  = size;
        s.richText  = true;
        s.normal.textColor = Color.white;
        return s;
    }

    static GUIStyle ButtonStyle()
    {
        var s = new GUIStyle(GUI.skin.button);
        s.fontSize = 14;
        return s;
    }
}
