using UnityEngine;

/// <summary>
/// 所有法术行为的抽象基类。
///
/// 职责（触发层）：
///   声明激活条件（元素 / 手势 / 单双手）→ 由 MagicManager 路由匹配 →
///   构建 SpellPayload → 调用 FireEffects() 广播给同 GameObject 上的所有 ISpellEffect。
///
/// 效果层（VFX / SFX / 伤害）由 ISpellEffect 实现组件负责，触发层与效果层完全解耦：
///   无需修改 SpellBehaviour 子类，只需在 GameObject 上增减 Effect 组件即可扩展。
///
/// 激活流程（单手）：
///   画 Trail → 识别 Element → 做 TriggerPose → Execute() → OnExecute() → FireEffects()
///   手势结束 → OnDeactivate()（广播给所有 ISpellEffect.OnSpellDeactivate）
///
/// 激活流程（双手）：
///   画 Trail → 识别 Element → 双手同时满足 Pose → Execute() → OnExecute() → FireEffects()
///   任意手势结束 → OnDeactivate()
/// </summary>
public abstract class SpellBehaviour : MonoBehaviour
{
    // ── 激活条件（子类必须声明）────────────────────────────────────

    public abstract MagicElement RequiredElement { get; }
    public virtual  bool         IsTwoHanded     => false;

    // ── 单手激活条件 ──────────────────────────────────────────────

    public virtual HandPose TriggerPose => HandPose.None;

    // ── 双手激活条件 ──────────────────────────────────────────────

    public virtual HandPose LeftTriggerPose  => HandPose.None;
    public virtual HandPose RightTriggerPose => HandPose.None;

    // ── 运行时数据（由 MagicManager 通过 Execute 注入）────────────

    protected HandInput   handInput;
    protected HandInput   leftHandInput;
    protected HandInput   rightHandInput;
    protected TrailResult trailResult;

    bool _effectsFired;

    // ── 网络工具属性 ──────────────────────────────────────────────

    protected bool IsNetworkActive =>
        handInput            != null &&
        handInput.Object     != null &&
        handInput.Object.IsValid     &&
        handInput.Runner     != null &&
        handInput.Runner.IsRunning;

    protected Fusion.NetworkRunner Runner         => handInput?.Runner;
    protected Fusion.PlayerRef     InputAuthority => handInput.Object.InputAuthority;

    // ── 公开接口（由 MagicManager 调用）──────────────────────────

    public bool Execute(HandInput hand, TrailResult trail)
    {
        handInput     = hand;
        trailResult   = trail;
        _effectsFired = false;
        OnExecute();
        return _effectsFired;
    }

    public bool Execute(HandInput left, HandInput right, TrailResult trail)
    {
        leftHandInput  = left;
        rightHandInput = right;
        handInput      = trail.handSide == HandSide.Left ? left : right;
        trailResult    = trail;
        _effectsFired  = false;
        OnExecute();
        return _effectsFired;
    }

    protected abstract void OnExecute();

    /// <summary>触发手势结束时由 MagicManager 调用，向所有 ISpellEffect 广播 OnSpellDeactivate。子类重写时需调用 base。</summary>
    public virtual void OnDeactivate()
    {
        foreach (var effect in GetComponents<ISpellEffect>())
            effect.OnSpellDeactivate();
    }

    // ── 效果广播 ──────────────────────────────────────────────────

    /// <summary>向同 GameObject 上所有 ISpellEffect 广播激活事件。子类在 OnExecute 末尾调用。</summary>
    protected void FireEffects(SpellPayload payload)
    {
        _effectsFired = true;
        foreach (var effect in GetComponents<ISpellEffect>())
            effect.OnSpellActivate(payload);
    }
}
