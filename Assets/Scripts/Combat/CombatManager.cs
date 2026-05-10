using System;
using Fusion;
using UnityEngine;

/// <summary>
/// 全局战斗裁判。场景中挂一个，作为 NetworkObject。
///
/// 本地流程（Shared 模式）：
///   SpellTrigger 命中 → CombatManager.ReportHit()（静态，本地事件）
///       → 施法者机器上的 CombatManager 订阅到事件
///       → 调 player.RpcTakeDamage() 发给目标玩家自己的机器
///       → 目标玩家在自己机器上执行 ApplyDamage（HasStateAuthority=true）
/// </summary>
public class CombatManager : NetworkBehaviour
{
    // ── 单例 ──────────────────────────────────────────────────────────

    public static CombatManager Instance { get; private set; }

    // ── 本地静态事件（不跨网络）──────────────────────────────────────

    public static event Action<NetworkObject, int> OnHitDetected;

    /// <summary>施法者本地命中时调用，触发本地事件</summary>
    public static void ReportHit(NetworkObject target, int damage)
    {
        OnHitDetected?.Invoke(target, damage);
    }

    // ── 生命周期 ──────────────────────────────────────────────────────

    public override void Spawned()
    {
        Instance = this;
        OnHitDetected += HandleHitDetected;
    }

    void OnDestroy()
    {
        OnHitDetected -= HandleHitDetected;
        if (Instance == this) Instance = null;
    }

    // ── 本地事件处理 → 直接 RPC 到目标玩家 ──────────────────────────

    void HandleHitDetected(NetworkObject target, int damage)
    {
        if (target == null) return;
        var player = target.GetComponent<MyNetworkPlayer>();
        if (player == null) return;
        player.RpcTakeDamage(damage);
        Debug.Log($"[CombatManager] → RpcTakeDamage: 对 {target.name} 发送 {damage} 伤害");
    }
}
