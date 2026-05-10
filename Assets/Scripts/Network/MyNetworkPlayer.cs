using System.Collections.Generic;
using Fusion;
using UnityEngine;

public class MyNetworkPlayer : NetworkBehaviour
{
    [SerializeField] private List<Animator> animator;

    // ── 战斗状态 ──────────────────────────────────────────────────────

    public const int MAX_HP = 1000;

    [Networked, OnChangedRender(nameof(OnHPChanged))]
    public int HP { get; set; }

    [Networked, OnChangedRender(nameof(OnAliveChanged))]
    public bool IsAlive { get; set; }

    [Networked, OnChangedRender(nameof(OnBlockingChanged))]
    public bool IsBlocking { get; set; }

    float _blockDamageMultiplier = 1f;

    // ── 生命周期 ──────────────────────────────────────────────────────

    public override void Spawned()
    {
        base.Spawned();

        if (HasStateAuthority)
        {
            HP      = MAX_HP;
            IsAlive = true;
            IsBlocking = false;
            _blockDamageMultiplier = 1f;
        }

        if (animator == null || animator.Count == 0) return;

        bool isLocalPlayer  = Object != null && Object.HasInputAuthority;
        bool enableAnimators = !isLocalPlayer;

        foreach (var animatorItem in animator)
        {
            if (animatorItem == null) continue;
            animatorItem.enabled = enableAnimators;
        }
    }

    // ── 战斗接口 ──────────────────────────────────────────────────────

    /// <summary>任意客户端调用，RPC 转发到目标玩家自己的机器执行</summary>
    [Rpc(RpcSources.All, RpcTargets.InputAuthority)]
    public void RpcTakeDamage(int damage) => ApplyDamage(damage);

    /// <summary>GameManager 重开时调用，重置到目标玩家的 StateAuthority 机器执行</summary>
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RpcResetHP()
    {
        HP                     = MAX_HP;
        IsAlive                = true;
        IsBlocking             = false;
        _blockDamageMultiplier = 1f;
    }

    public void SetBlocking(bool isBlocking, float damageMultiplier = 0f)
    {
        if (!HasStateAuthority) return;

        IsBlocking = isBlocking;
        _blockDamageMultiplier = isBlocking ? Mathf.Clamp01(damageMultiplier) : 1f;
    }

    void ApplyDamage(int damage)
    {
        if (!HasStateAuthority || !IsAlive) return;

        int finalDamage = damage;
        if (IsBlocking)
            finalDamage = Mathf.RoundToInt(damage * _blockDamageMultiplier);

        if (finalDamage <= 0)
        {
            Debug.Log($"[MyNetworkPlayer] 格挡伤害 {damage}");
            return;
        }

        HP = Mathf.Max(0, HP - finalDamage);
        if (HP <= 0) IsAlive = false;
        Debug.Log($"[MyNetworkPlayer] 受到伤害 {finalDamage}，剩余 HP={HP}");
    }

    // ── 状态变化回调（所有客户端）────────────────────────────────────

    void OnHPChanged()
    {
        Debug.Log($"[MyNetworkPlayer] HP 同步: {HP}");
    }

    void OnAliveChanged()
    {
        if (!IsAlive)
        {
            Debug.Log("[MyNetworkPlayer] 玩家死亡");
            // TODO: 播放死亡动画
        }
    }

    void OnBlockingChanged()
    {
        Debug.Log($"[MyNetworkPlayer] Blocking 同步: {IsBlocking}");
    }
}
