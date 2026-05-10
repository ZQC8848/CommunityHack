using System.Collections.Generic;
using Fusion;
using UnityEngine;

/// <summary>
/// Combat hit filtering shared by damage effects.
/// Keeps VFX scripts free of damage decisions and centralizes caster/self filtering.
/// </summary>
public static class CombatTargeting
{
    public static MyNetworkPlayer GetCasterPlayer(HandInput handInput)
    {
        return handInput != null ? handInput.GetComponentInParent<MyNetworkPlayer>() : null;
    }

    public static bool TryGetDamageTarget(
        Collider collider,
        MyNetworkPlayer casterPlayer,
        out NetworkObject target)
    {
        target = null;
        if (collider == null) return false;

        var player = collider.GetComponentInParent<MyNetworkPlayer>();
        if (player == null) return false;
        if (player == casterPlayer) return false;

        target = GetNetworkObject(player);
        return target != null;
    }

    public static bool TryReportHit(
        Collider collider,
        MyNetworkPlayer casterPlayer,
        int damage,
        HashSet<NetworkObject> reportedTargets)
    {
        if (!TryGetDamageTarget(collider, casterPlayer, out var target)) return false;
        if (reportedTargets != null && !reportedTargets.Add(target)) return false;

        CombatManager.ReportHit(target, damage);
        return true;
    }

    static NetworkObject GetNetworkObject(MyNetworkPlayer player)
    {
        if (player == null) return null;
        if (player.Object != null && player.Object.IsValid) return player.Object;
        return player.GetComponent<NetworkObject>();
    }
}
