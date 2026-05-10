using UnityEngine;

/// <summary>
/// 单手食指发射 Projectile 法术 — 触发层。
///
/// 触发条件：单手 GunPoint 手势
/// 职责：校验条件 → Raycast 确定终点 → 计算飞行时间（distance / speed） → 构建 SpellPayload → FireEffects()
/// VFX 与伤害分别由同 GameObject 上的 ProjectileVfxEffect / ProjectileDamageEffect 负责。
/// </summary>
public class ProjectileBehaviour : SpellBehaviour
{
    [Header("触发参数")]
    [Tooltip("弹丸飞行速度（m/s），飞行时间由 distance / speed 自动计算")]
    [SerializeField] float projectileSpeed = 7.5f;
    [SerializeField] float maxDistance     = 15f;

    // ── 激活条件 ──────────────────────────────────────────────────────

    public override MagicElement RequiredElement => MagicElement.Unknown;
    public override bool         IsTwoHanded     => false;
    public override HandPose     TriggerPose     => HandPose.GunPoint;

    // ── 法术逻辑 ──────────────────────────────────────────────────────

    protected override void OnExecute()
    {
        var indexTip = handInput.GetJointPosition(HandJoint.IndexTip);
        if (indexTip == null) return;

        Vector3 source = indexTip.position;
        Vector3 target = GetTarget(indexTip);

        FireEffects(new SpellPayload
        {
            Element       = trailResult.element,
            Source        = source,
            Target        = target,
            Duration      = Vector3.Distance(source, target) / Mathf.Max(projectileSpeed, 0.01f),
            HandInput     = handInput,
        });
    }

    // ── 工具方法 ──────────────────────────────────────────────────────

    Vector3 GetTarget(Transform indexTip)
    {
        Ray ray = new Ray(indexTip.position, indexTip.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
            return hit.point;

        return indexTip.position + indexTip.forward * maxDistance;
    }
}
