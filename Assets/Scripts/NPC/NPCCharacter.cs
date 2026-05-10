using System;
using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// 单机 NPC：世界空间对话框（时间/事件混合驱动）+ 两点巡逻移动。
/// 所需组件：Rigidbody（IsKinematic = true, UseGravity = false）
/// </summary>
public class NPCCharacter : MonoBehaviour
{
    // ── 静态事件：任何地方调用 RaiseDialogueAdvance(tag) 即可尝试推进对话 ──
    public static event Action<string> OnDialogueAdvance;
    public static void RaiseDialogueAdvance(string tag) => OnDialogueAdvance?.Invoke(tag);

    [Header("对话")]
    [SerializeField] TextMeshPro  dialogueText;
    [SerializeField] Transform    dialogueCanvasRoot;
    [SerializeField] DialogueStep[] dialogueSteps;

    [Header("幽灵手")]
    [SerializeField] GhostHandPosePlayer ghostHandLeft;
    [SerializeField] GhostHandPosePlayer ghostHandRight;
    [SerializeField] GhostHandTrigger[]  ghostHandTriggers;

    [Header("音效")]
    [SerializeField] AudioSource audioSource;
    [SerializeField] AudioClip   voiceClip;

    [Header("移动")]
    [SerializeField] Transform pointA;
    [SerializeField] Transform pointB;
    [SerializeField] float     moveSpeed             = 1f;
    [SerializeField] float     waypointReachDistance = 0.15f;
    [SerializeField] float     waitAtPointA          = 5f;

    // ── 私有状态 ──────────────────────────────────────────────────────

    int       _dialogueIndex;
    float     _moveStartTime;
    bool      _arrived;
    Transform _currentTarget;
    Rigidbody _rb;
    Coroutine _timerCoroutine;

    // ── Unity 生命周期 ────────────────────────────────────────────────

    [SerializeField] float startDelay = 8f;

    void Start()
    {
        _rb = GetComponent<Rigidbody>();
        StartCoroutine(DelayedStart());
    }

    IEnumerator DelayedStart()
    {
        yield return new WaitForSeconds(startDelay);
        _currentTarget = pointB;
        _dialogueIndex = 0;
        _moveStartTime = Time.time + waitAtPointA;
        ShowCurrentStep();
    }

    void OnEnable()  => OnDialogueAdvance += OnAdvanceReceived;
    void OnDisable() => OnDialogueAdvance -= OnAdvanceReceived;

    void FixedUpdate() => MoveTowardsWaypoint();
    void Update()      => FaceCamera();

    // ── 对话驱动 ──────────────────────────────────────────────────────

    void OnAdvanceReceived(string tag)
    {
        if (dialogueSteps == null || _dialogueIndex >= dialogueSteps.Length) return;

        var step = dialogueSteps[_dialogueIndex];

        // 当前是时间推进步，不响应事件
        if (step.delay > 0) return;

        // tag 不匹配，忽略
        if (step.triggerTag != tag) return;

        DoAdvance();
    }

    void ShowCurrentStep()
    {
        if (dialogueSteps == null || _dialogueIndex >= dialogueSteps.Length) return;

        var step = dialogueSteps[_dialogueIndex];

        if (dialogueText != null)
            dialogueText.text = step.text;

        if (audioSource != null && voiceClip != null)
        {
            audioSource.Stop();
            audioSource.clip = voiceClip;
            audioSource.Play();
        }

        // 先隐藏两只手，再按匹配条目显示
        ghostHandLeft?.Hide();
        ghostHandRight?.Hide();
        if (ghostHandTriggers != null)
        {
            foreach (var t in ghostHandTriggers)
            {
                if (t.dialogueIndex != _dialogueIndex) continue;
                var hand = t.hand == HandSide.Left ? ghostHandLeft : ghostHandRight;
                hand?.ShowAt(t.snapshotIndex);
            }
        }

        if (step.delay > 0)
        {
            if (_timerCoroutine != null) StopCoroutine(_timerCoroutine);
            _timerCoroutine = StartCoroutine(TimerAdvance(step.delay));
        }
        // delay == 0 → 等待事件，什么都不启动
    }

    IEnumerator TimerAdvance(float delay)
    {
        yield return new WaitForSeconds(delay);
        DoAdvance();
    }

    void DoAdvance()
    {
        if (dialogueSteps == null || _dialogueIndex >= dialogueSteps.Length - 1) return;
        _dialogueIndex++;
        ShowCurrentStep();
    }

    // ── 移动 ──────────────────────────────────────────────────────────

    void MoveTowardsWaypoint()
    {
        if (_arrived || _currentTarget == null) return;
        if (Time.time < _moveStartTime) return;

        Vector3 toTarget = _currentTarget.position - transform.position;
        if (toTarget.magnitude < waypointReachDistance)
        {
            _arrived = true;
            return;
        }

        _rb.MovePosition(transform.position + toTarget.normalized * moveSpeed * Time.fixedDeltaTime);
    }

    // ── 朝向相机 ──────────────────────────────────────────────────────

    void FaceCamera()
    {
        if (dialogueCanvasRoot == null) return;
        var cam = Camera.main;
        if (cam == null) return;
        dialogueCanvasRoot.rotation = Quaternion.LookRotation(
            dialogueCanvasRoot.position - cam.transform.position);
    }
}

[Serializable]
public class DialogueStep
{
    [TextArea(1, 3)] public string text;
    public float  delay = 3.5f; // > 0 = 时间推进（秒）；= 0 = 等待事件
    public string triggerTag;  // delay=0 时生效；空字符串 = 最后一句不推进
}

[Serializable]
public struct GhostHandTrigger
{
    public int      dialogueIndex;
    public int      snapshotIndex;
    public HandSide hand;
}
