using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Unity voice input client that mirrors the curl pattern:
///
///   curl -X POST https://&lt;server&gt;/llm/upload \
///        -F "file=@recording.wav"
///   → {"text": "...", "response": "..."}
///
/// 麦克风在 Awake 时以 loop 模式启动并持续运行，消除每次 Microphone.Start 的 ~1s 延迟。
/// StartRecording() 只记录当前采样位置（瞬间完成）。
/// StopRecording()  从环形缓冲区提取区间音频，上传在独立协程中运行，不阻塞下一次录音。
///
/// Setup:
///   1. Add this component to a GameObject.
///   2. Set Server URL in the Inspector.
///   3. Subscribe to OnTranscriptionReceived / OnWeaponParamsReceived / OnTranscriptionError.
///   4. Call StartRecording() / StopRecording() from your input handler.
/// </summary>
public class STTClient : MonoBehaviour
{
    // ── Constants ──────────────────────────────────────────────────────────

    const int   k_SampleRate    = 16000;
    const int   k_LoopBufferSec = 60;   // 环形缓冲区长度，需大于最长单次录音
    const float k_MinDurationSec = 0.3f;

    // ── Inspector ──────────────────────────────────────────────────────────

    [Header("Server")]
    [SerializeField, Tooltip("Base URL of the STT server, e.g. https://your-server.ngrok-free.app")]
    string m_ServerUrl = "https://your-server.ngrok-free.app";

    [Header("Recording")]
    [SerializeField, Tooltip("单次录音最长时间（秒）"), Range(5, 60)]
    int m_MaxDurationSeconds = 30;

    [Header("Debug")]
    [SerializeField] bool m_LogDebug = false;

    // ── State ──────────────────────────────────────────────────────────────

    string    m_DeviceName;
    AudioClip m_LoopClip;

    bool      m_IsRecording;
    int       m_StartSamplePos;
    float     m_RecordStartTime;
    Coroutine m_AutoStopCoroutine;

    // ── Public API ─────────────────────────────────────────────────────────

    public bool IsRecording  => m_IsRecording;
    public bool IsUploading  => false;   // 上传现在在独立协程中运行，不阻塞录音，始终可开始新录音
    public bool IsAvailable  => m_LoopClip != null;

    /// <summary>Fired when transcription is received. Payload is the transcript text.</summary>
    public event Action<string>       OnTranscriptionReceived;

    /// <summary>Fired when weapon params are received from the server.</summary>
    public event Action<WeaponParams> OnWeaponParamsReceived;

    /// <summary>Fired on any error (mic unavailable, HTTP error, empty response).</summary>
    public event Action<string>       OnTranscriptionError;

    /// <summary>Fired when recording starts.</summary>
    public event Action OnRecordingStarted;

    /// <summary>Fired immediately after StopRecording() is called, before upload begins.</summary>
    public event Action OnRecordingStopped;

    /// <summary>
    /// 标记录音起始点。麦克风持续运行，此调用瞬间完成，无帧冻结。
    /// </summary>
    public void StartRecording()
    {
        if (m_LoopClip == null)
        {
            Debug.LogError("[STTClient] No microphone available.");
            OnTranscriptionError?.Invoke("No microphone available");
            return;
        }

        if (m_IsRecording)
        {
            Log("[STTClient] Already recording — ignored.");
            return;
        }

        m_StartSamplePos  = Microphone.GetPosition(m_DeviceName);
        m_RecordStartTime = Time.realtimeSinceStartup;
        m_IsRecording     = true;

        m_AutoStopCoroutine = StartCoroutine(AutoStop());
        OnRecordingStarted?.Invoke();

        Log($"[STTClient] StartRecording (instant) — startSample={m_StartSamplePos}");
    }

    /// <summary>
    /// 提取录音区间并上传。上传在独立协程中运行，不阻塞下一次录音。
    /// </summary>
    public void StopRecording()
    {
        if (!m_IsRecording) return;

        if (m_AutoStopCoroutine != null)
        {
            StopCoroutine(m_AutoStopCoroutine);
            m_AutoStopCoroutine = null;
        }

        int   endPos  = Microphone.GetPosition(m_DeviceName);
        float elapsed = Time.realtimeSinceStartup - m_RecordStartTime;
        m_IsRecording = false;

        Log($"[STTClient] StopRecording — elapsed={elapsed:0.0}s start={m_StartSamplePos} end={endPos}");
        OnRecordingStopped?.Invoke();

        if (elapsed < k_MinDurationSec)
        {
            Log("[STTClient] Recording too short — discarding.");
            return;
        }

        StartCoroutine(ExtractAndUpload(m_StartSamplePos, endPos));
    }

    /// <summary>丢弃当前录音，不上传。</summary>
    public void CancelRecording()
    {
        if (!m_IsRecording) return;

        if (m_AutoStopCoroutine != null)
        {
            StopCoroutine(m_AutoStopCoroutine);
            m_AutoStopCoroutine = null;
        }

        m_IsRecording = false;
        Log("[STTClient] Recording cancelled.");
    }

    // ── Auto-stop ──────────────────────────────────────────────────────────

    IEnumerator AutoStop()
    {
        yield return new WaitForSeconds(m_MaxDurationSeconds);
        Log("[STTClient] Max duration reached — auto-stopping.");
        StopRecording();
    }

    // ── Extract & Upload ───────────────────────────────────────────────────

    IEnumerator ExtractAndUpload(int startPos, int endPos)
    {
        int totalSamples = k_LoopBufferSec * k_SampleRate;

        // 计算本次录音长度，处理环形缓冲区绕回
        int sampleCount = endPos > startPos
            ? endPos - startPos
            : (totalSamples - startPos) + endPos;

        sampleCount = Mathf.Min(sampleCount, m_MaxDurationSeconds * k_SampleRate);

        if (sampleCount <= 0)
        {
            Log("[STTClient] Extracted 0 samples — discarding.");
            yield break;
        }

        // 主线程读取整个环形缓冲区快照（Unity API 限制）
        float[] allSamples = new float[totalSamples];
        m_LoopClip.GetData(allSamples, 0);

        // 提取目标区间，取模自动处理绕回
        float[] raw = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
            raw[i] = allSamples[(startPos + i) % totalSamples];

        int channels  = m_LoopClip.channels;
        int frequency = m_LoopClip.frequency;

        Log($"[STTClient] Extracted {sampleCount} samples, encoding in background...");

        // 后台线程编码，raw[] 是独立副本，线程安全
        Task<byte[]> encodeTask = Task.Run(() =>
            WavEncoder.EncodeFromSamples(raw, channels, frequency, sampleCount));
        yield return new WaitUntil(() => encodeTask.IsCompleted);

        if (encodeTask.IsFaulted)
        {
            string err = $"Encoding failed: {encodeTask.Exception?.GetBaseException().Message}";
            Debug.LogError($"[STTClient] {err}");
            OnTranscriptionError?.Invoke(err);
            yield break;
        }

        yield return UploadCoroutine(encodeTask.Result);
    }

    // ── Upload ─────────────────────────────────────────────────────────────

    IEnumerator UploadCoroutine(byte[] wav)
    {
        string url = m_ServerUrl.Trim().TrimEnd('/') + "/llm/upload";
        Debug.Log($"[STTClient] Raw serverUrl: '{m_ServerUrl}' → resolved: '{url}'");

        if (!Uri.TryCreate(url, UriKind.Absolute, out _))
        {
            string err = $"Invalid Server URL: '{url}'. Check the Server Url field in the Inspector.";
            Debug.LogError($"[STTClient] {err}");
            OnTranscriptionError?.Invoke(err);
            yield break;
        }

        var formSections = new List<IMultipartFormSection>
        {
            new MultipartFormFileSection("file", wav, "recording.wav", "audio/wav")
        };

        using var request = UnityWebRequest.Post(url, formSections);
        request.timeout = 30;
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");

        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            string err = $"HTTP {request.responseCode}: {request.downloadHandler.text}";
            Debug.LogError($"[STTClient] Upload failed — {err}");
            OnTranscriptionError?.Invoke(err);
            yield break;
        }

        Debug.Log($"[STTClient] Raw server response: {request.downloadHandler.text}");

        LLMUploadResponse parsed;
        try
        {
            parsed = JsonConvert.DeserializeObject<LLMUploadResponse>(request.downloadHandler.text);
            Debug.Log($"[STTClient] Parsed text='{parsed?.text}' damage={parsed?.weaponDamage} debounce={parsed?.debounceSeconds} scale={parsed?.scale}");
        }
        catch (Exception e)
        {
            string err = $"JSON parse error: {e.Message}";
            Debug.LogError($"[STTClient] {err}");
            OnTranscriptionError?.Invoke(err);
            yield break;
        }

        if (string.IsNullOrEmpty(parsed?.text))
        {
            Log("[STTClient] Empty transcription returned.");
            OnTranscriptionReceived?.Invoke(string.Empty);
        }
        else
        {
            Log($"[STTClient] Transcription: \"{parsed.text}\"");
            OnTranscriptionReceived?.Invoke(parsed.text);
        }

        if (parsed != null && (parsed.weaponDamage != 0 || parsed.debounceSeconds != 0 || parsed.scale != 0))
        {
            var p = new WeaponParams
            {
                weaponDamage    = parsed.weaponDamage,
                debounceSeconds = parsed.debounceSeconds,
                scale           = parsed.scale
            };
            Log($"[STTClient] Weapon params: damage={p.weaponDamage} debounce={p.debounceSeconds} scale={p.scale}");
            OnWeaponParamsReceived?.Invoke(p);
        }
        else
        {
            Log("[STTClient] No weapon params returned.");
        }
    }

    // ── Lifecycle ──────────────────────────────────────────────────────────

    void Awake()
    {
        if (Microphone.devices.Length == 0)
        {
            Debug.LogError("[STTClient] No microphone found.");
            return;
        }

        m_DeviceName = Microphone.devices[0];

        // 持续 loop 录音，一次性承担 Microphone.Start 的系统开销
        m_LoopClip = Microphone.Start(m_DeviceName, loop: true, lengthSec: k_LoopBufferSec, frequency: k_SampleRate);
        Log($"[STTClient] Persistent mic started: {m_DeviceName}");
    }

    void OnDestroy()
    {
        if (m_IsRecording)
            CancelRecording();

        if (m_DeviceName != null)
            Microphone.End(m_DeviceName);
    }

    // ── Helpers ────────────────────────────────────────────────────────────

    void Log(string msg) { if (m_LogDebug) Debug.Log(msg); }

    // ── Response types ─────────────────────────────────────────────────────

    class LLMUploadResponse
    {
        public string text;
        public float  weaponDamage;
        public float  debounceSeconds;
        public float  scale;
    }

    public class WeaponParams
    {
        public float weaponDamage;
        public float debounceSeconds;
        public float scale;
    }
}
