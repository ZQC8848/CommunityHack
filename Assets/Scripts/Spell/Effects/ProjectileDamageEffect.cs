using UnityEngine;

/// <summary>
/// Projectile 的战斗效果组件。
/// 与 ProjectileVfxEffect 并列挂载，由 SpellBehaviour 自动驱动。
/// 负责：按 ProjectileBehaviour 计算出的 Source / Target / Duration 创建独立伤害触发体。
/// </summary>
public class ProjectileDamageEffect : MonoBehaviour, ISpellEffect
{
    [Header("战斗参数")]
    [SerializeField] int damage = 10;
    [SerializeField] float triggerRadius = 0.15f;

    public void OnSpellActivate(SpellPayload payload)
    {
        if (payload.Duration <= 0f)
        {
            Debug.LogWarning("[ProjectileDamageEffect] Projectile duration 非法，跳过伤害触发体创建。");
            return;
        }

        SpellTrigger.CreateProjectile(
            payload.Source,
            payload.Target,
            payload.Duration,
            damage,
            CombatTargeting.GetCasterPlayer(payload.HandInput),
            triggerRadius);
    }

    public void OnSpellUpdate(SpellPayload payload) { }

    public void OnSpellDeactivate() { }
}
