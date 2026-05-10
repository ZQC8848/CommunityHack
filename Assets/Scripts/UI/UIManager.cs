using System.Collections;
using TMPro;
using UnityEngine;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("Win")]
    [SerializeField] CanvasGroup winPanel;
    [SerializeField] TextMeshProUGUI winCountdownText;

    [Header("Lose")]
    [SerializeField] CanvasGroup losePanel;
    [SerializeField] TextMeshProUGUI loseCountdownText;

    [Header("设置")]
    [SerializeField] float fadeDuration = 0.6f;

    Coroutine _winFade;
    Coroutine _loseFade;

    void Awake()
    {
        Instance = this;
        InitPanel(winPanel);
        InitPanel(losePanel);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ── 公开接口 ──────────────────────────────────────────────────────

    public void ShowWin()
    {
        _winFade  = StartFadeIn(winPanel,  _winFade);
        _loseFade = StartFadeOut(losePanel, _loseFade);
    }

    public void ShowLose()
    {
        _loseFade = StartFadeIn(losePanel,  _loseFade);
        _winFade  = StartFadeOut(winPanel,  _winFade);
    }

    public void HideAll()
    {
        _winFade  = StartFadeOut(winPanel,  _winFade);
        _loseFade = StartFadeOut(losePanel, _loseFade);
    }

    public void UpdateCountdown(float seconds)
    {
        string text = $"Restarting in {Mathf.CeilToInt(Mathf.Max(0f, seconds))}...";
        if (winCountdownText  != null) winCountdownText.text  = text;
        if (loseCountdownText != null) loseCountdownText.text = text;
    }

    // ── 淡入淡出 ──────────────────────────────────────────────────────

    Coroutine StartFadeIn(CanvasGroup group, Coroutine existing)
    {
        if (group == null) return null;
        if (existing != null) StopCoroutine(existing);
        group.gameObject.SetActive(true);
        return StartCoroutine(FadeRoutine(group, group.alpha, 1f, false));
    }

    Coroutine StartFadeOut(CanvasGroup group, Coroutine existing)
    {
        if (group == null || !group.gameObject.activeSelf) return null;
        if (existing != null) StopCoroutine(existing);
        return StartCoroutine(FadeRoutine(group, group.alpha, 0f, true));
    }

    IEnumerator FadeRoutine(CanvasGroup group, float from, float to, bool deactivateOnDone)
    {
        float elapsed  = 0f;
        float duration = fadeDuration * Mathf.Abs(to - from);
        duration = Mathf.Max(duration, 0.05f);

        while (elapsed < duration)
        {
            if (group == null) yield break;
            elapsed    += Time.deltaTime;
            group.alpha = Mathf.Lerp(from, to, elapsed / duration);
            yield return null;
        }

        if (group == null) yield break;
        group.alpha = to;
        if (deactivateOnDone)
            group.gameObject.SetActive(false);
    }

    static void InitPanel(CanvasGroup group)
    {
        if (group == null) return;
        group.alpha          = 0f;
        group.blocksRaycasts = false;
        group.gameObject.SetActive(false);
    }
}
