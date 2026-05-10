using System.Collections.Generic;
using Fusion;
using UnityEngine;

/// <summary>
/// Blast combat effect. Applies one instant area hit at the blast center.
/// </summary>
public class BlastDamageEffect : MonoBehaviour, ISpellEffect
{
    [Header("Combat")]
    [SerializeField] int damage = 20;
    [SerializeField] float radius = 5f;
    [SerializeField] LayerMask hitMask = ~0;

    public void OnSpellActivate(SpellPayload payload)
    {
        var casterPlayer = CombatTargeting.GetCasterPlayer(payload.HandInput);
        var reportedTargets = new HashSet<NetworkObject>();

        var hits = Physics.OverlapSphere(
            payload.Source,
            Mathf.Max(0.01f, radius),
            hitMask,
            QueryTriggerInteraction.Collide);

        foreach (var hit in hits)
        {
            CombatTargeting.TryReportHit(hit, casterPlayer, damage, reportedTargets);
            hit.GetComponentInParent<NPCDummy>()?.TakeDamage(damage);
        }
    }

    public void OnSpellUpdate(SpellPayload payload) { }

    public void OnSpellDeactivate() { }
}
