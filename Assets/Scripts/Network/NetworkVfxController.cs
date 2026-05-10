using System.Collections;
using Fusion;
using PixPlays.ElementalVFX;
using UnityEngine;

/// <summary>
/// 网络 VFX 桥接器，挂载在所有带 NetworkObject 的特效 Prefab 上。
///
/// 职责：
///   · Spawned()  → 读取 [Networked] 初始参数，在本地客户端调用 BaseVfx.Play()
///   · Render()   → 对于持续型特效（IsTracking = true），每帧将
///                  InputAuthority 写入的 NetworkedSource / NetworkedTarget
///                  同步给所有客户端，驱动本地 VFX 更新位置
///
/// 挂载位置：所有 VFX Prefab（需同时挂有 NetworkObject 和 BaseVfx 子类）
///
/// 使用方：
///   · 一次性特效（Blast / Projectile）：IsTracking = false，生成后自动到期销毁
///   · 持续型特效（Beam / Shield）    ：IsTracking = true，
///     由 BeamBehaviour / ShieldBehaviour 在 Update() 中持续写入
///     NetworkedSource / NetworkedTarget，Render() 同步给所有客户端
/// </summary>
public class NetworkVfxController : NetworkBehaviour
{
    // ── [Networked] 初始化参数（onBeforeSpawned 中由 InputAuthority 写入）────

    [Networked] public Vector3     NetworkedSource   { get; set; }
    [Networked] public Vector3     NetworkedTarget   { get; set; }
    [Networked] public float       NetworkedDuration { get; set; }
    [Networked] public float       NetworkedRadius   { get; set; }
    [Networked] public Vector3     NetworkedScale    { get; set; }

    /// <summary>
    /// true = 持续型特效，Render() 每帧把 NetworkedSource/Target 写入本地 VFX。
    /// false = 一次性特效，Spawned() 后无需逐帧同步位置。
    /// </summary>
    [Networked] public NetworkBool IsTracking        { get; set; }

    // ── 内部引用 ─────────────────────────────────────────────────────────────

    BaseVfx        _vfx;
    ChangeDetector _changes;

    // ── Fusion 生命周期 ───────────────────────────────────────────────────────

    public override void Spawned()
    {
        _vfx     = GetComponent<BaseVfx>();
        _changes = GetChangeDetector(ChangeDetector.Source.SimulationState);

        if (_vfx == null)
        {
            Debug.LogError($"[NetworkVfxController] {gameObject.name} 上未找到 BaseVfx 组件，请检查 Prefab 配置。");
            return;
        }

        // 初始缩放
        transform.localScale = NetworkedScale;

        // 所有客户端：用网络同步的初始参数在本地播放 VFX
        var data = new VfxData(NetworkedSource, NetworkedTarget, NetworkedDuration, NetworkedRadius);
        _vfx.Play(data);

        // 持续型特效：将初始位置也设置到 transform（ShieldVfx 等依赖 transform.position）
        if (IsTracking)
            transform.position = NetworkedSource;

        // InputAuthority 负责在 VFX 到期后网络销毁
        // 时间 = Duration + 2s 缓冲（覆盖 BaseVfx 内部的 SafetyDestroy）
        if (Object.HasInputAuthority && NetworkedDuration > 0)
            StartCoroutine(DespawnAfter(NetworkedDuration + 2f));
    }

    public override void Render()
    {
        if (!IsTracking || _vfx == null) return;

        foreach (var change in _changes.DetectChanges(this))
        {
            if (change == nameof(NetworkedSource) || change == nameof(NetworkedTarget))
            {
                // 更新 VfxData 内部坐标（BeamVfx 协程每帧读取此值驱动粒子位置）
                _vfx.UpdateLivePositions(NetworkedSource, NetworkedTarget);

                // 更新 transform.position（ShieldVfx 等跟随 transform 移动的 VFX）
                transform.position = NetworkedSource;
                break;
            }
        }
    }

    // ── 网络销毁 ──────────────────────────────────────────────────────────────

    /// <summary>InputAuthority 在 VFX 到期后通过 Runner.Despawn 统一销毁，
    /// 替代 BaseVfx 内部的 Destroy(gameObject) 以保证跨客户端正确清理。</summary>
    IEnumerator DespawnAfter(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (Object != null && Object.IsValid && Runner != null)
            Runner.Despawn(Object);
    }

    /// <summary>由 ShieldBehaviour.OnDeactivate() 主动提前销毁（手势退出时）。</summary>
    public void NetworkDespawn()
    {
        if (Object.HasInputAuthority && Object.IsValid && Runner != null)
            Runner.Despawn(Object);
    }
}
