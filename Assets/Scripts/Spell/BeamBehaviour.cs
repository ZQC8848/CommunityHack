using UnityEngine;

/// <summary>
/// 双手气功波 Beam 法术 — 触发层。
///
/// 触发条件：双手 ThumbsUp 手势（IsTwoHanded = true）
/// 职责：CD 校验 → 计算双掌中点 / 发射方向 → 构建 SpellPayload（含 LivePositionProvider） → FireEffects()
///        激活期间每帧广播 OnSpellUpdate，由 BeamVfxEffect 更新 Source / Target。
///        手势结束时 OnDeactivate 停止每帧广播并通知所有 Effect 清理资源。
/// VFX 由同 GameObject 上的 BeamVfxEffect 负责，触发层不感知特效细节。
/// </summary>
public class BeamBehaviour : SpellBehaviour
{
    [Header("触发参数")]
    [SerializeField] float maxBeamDistance = 15f;

    [Header("冷却")]
    [SerializeField] float cooldownDuration = 3f;

    // ── 激活条件 ──────────────────────────────────────────────────────

    public override MagicElement RequiredElement  => MagicElement.Unknown;
    public override bool         IsTwoHanded      => true;
    public override HandPose     LeftTriggerPose  => HandPose.ThumbsUp;
    public override HandPose     RightTriggerPose => HandPose.ThumbsUp;

    // ── 内部状态 ──────────────────────────────────────────────────────

    float _lastActivateTime = float.NegativeInfinity;
    bool  _isActive;

    // ── 法术逻辑 ──────────────────────────────────────────────────────

    protected override void OnExecute()
    {
        float remaining = cooldownDuration - (Time.time - _lastActivateTime);
        if (remaining > 0f)
        {
            Debug.LogWarning($"[BeamBehaviour] CD 中，剩余 {remaining:F1}s");
            return;
        }

        if (!ComputePositions(out var source, out var target)) return;

        _lastActivateTime = Time.time;
        _isActive         = true;

        FireEffects(new SpellPayload
        {
            Element              = trailResult.element,
            Source               = source,
            Target               = target,
            HandInput            = handInput,
            LivePositionProvider = () =>
            {
                ComputePositions(out var s, out var t);
                return (s, t);
            },
        });
    }

    void Update()
    {
        if (!_isActive) return;
        if (!ComputePositions(out var source, out var target)) return;

        var updatePayload = new SpellPayload { Source = source, Target = target, HandInput = handInput };
        foreach (var effect in GetComponents<ISpellEffect>())
            effect.OnSpellUpdate(updatePayload);
    }

    public override void OnDeactivate()
    {
        _isActive = false;
        base.OnDeactivate(); // 广播 OnSpellDeactivate 给所有 Effect
    }

    // ── 工具方法 ──────────────────────────────────────────────────────

    bool ComputePositions(out Vector3 source, out Vector3 target)
    {
        source = target = Vector3.zero;

        if (leftHandInput == null || rightHandInput == null) return false;

        var leftPalm  = leftHandInput.GetJointPosition(HandJoint.Palm);
        var rightPalm = rightHandInput.GetJointPosition(HandJoint.Palm);
        if (leftPalm == null || rightPalm == null) return false;

        Vector3 midpoint = (leftPalm.position + rightPalm.position) * 0.5f;
        Vector3 forward  = (leftPalm.forward + rightPalm.forward).normalized;
        if (forward == Vector3.zero) forward = Vector3.forward;

        source = midpoint;

        if (Physics.Raycast(midpoint, forward, out RaycastHit hit, maxBeamDistance))
            target = hit.point;
        else
            target = midpoint + forward * maxBeamDistance;

        return true;
    }
}
