using UnityEngine;

/// <summary>
/// 双手握拳 Shield 法术 — 触发层。
///
/// 触发条件：双手 Fist 手势（IsTwoHanded = true）
/// 职责：校验 playerTransform → 计算初始生成位置 → 构建 SpellPayload（含 LivePositionProvider） → FireEffects()
///        激活期间每帧广播 OnSpellUpdate（当前玩家位置），由 ShieldVfxEffect 跟随移动。
///        重复触发时先广播 OnSpellDeactivate 清理旧盾，再激活新盾。
///        手势结束时 OnDeactivate 停止每帧广播并通知所有 Effect 清理资源。
/// VFX 由同 GameObject 上的 ShieldVfxEffect 负责，触发层不感知特效细节。
/// </summary>
public class ShieldBehaviour : SpellBehaviour
{
    [Header("玩家自身 Transform（盾牌跟随此节点）")]
    [SerializeField] Transform playerTransform;

    [Header("位置偏移")]
    [SerializeField] float yOffset = 0f;

    // ── 激活条件 ──────────────────────────────────────────────────────

    public override MagicElement RequiredElement  => MagicElement.Unknown;
    public override bool         IsTwoHanded      => true;
    public override HandPose     LeftTriggerPose  => HandPose.Fist;
    public override HandPose     RightTriggerPose => HandPose.Fist;

    // ── 内部状态 ──────────────────────────────────────────────────────

    bool _isActive;

    // ── 法术逻辑 ──────────────────────────────────────────────────────

    protected override void OnExecute()
    {
        // 重复触发时先清理旧盾（广播 OnSpellDeactivate 给所有 Effect）
        if (_isActive) base.OnDeactivate();

        if (playerTransform == null)
        {
            Debug.LogWarning("[ShieldBehaviour] playerTransform 未配置，请在 Inspector 中拖入玩家节点");
            return;
        }

        Vector3 spawnPos = playerTransform.position + Vector3.up * yOffset;
        _isActive = true;

        FireEffects(new SpellPayload
        {
            Element              = trailResult.element,
            Source               = spawnPos,
            Target               = spawnPos,
            HandInput            = handInput,
            LivePositionProvider = () =>
            {
                Vector3 p = playerTransform != null
                    ? playerTransform.position + Vector3.up * yOffset
                    : Vector3.zero;
                return (p, p);
            },
        });
    }

    void Update()
    {
        if (!_isActive || playerTransform == null) return;

        Vector3 pos           = playerTransform.position + Vector3.up * yOffset;
        var     updatePayload = new SpellPayload { Source = pos, Target = pos, HandInput = handInput };
        foreach (var effect in GetComponents<ISpellEffect>())
            effect.OnSpellUpdate(updatePayload);
    }

    public override void OnDeactivate()
    {
        _isActive = false;
        base.OnDeactivate(); // 广播 OnSpellDeactivate 给所有 Effect
    }
}
