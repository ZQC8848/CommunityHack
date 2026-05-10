using Fusion;
using PixPlays.ElementalVFX;
using UnityEngine;

/// <summary>
/// Beam 的 VFX 效果组件。
/// 挂载在与 BeamBehaviour 相同的 GameObject 上，由 SpellBehaviour 自动驱动。
/// 负责：根据元素选取 Prefab → 持续型特效生成（IsTracking = true）
///        → 每帧通过 OnSpellUpdate 更新 Source / Target → 手势结束时清理引用。
/// 音效：在对应 VFX Prefab 上挂 AudioSource，Spawn 时自动在所有客户端播放，无需额外 RPC。
/// </summary>
public class BeamVfxEffect : MonoBehaviour, ISpellEffect
{
    [Header("各元素 Beam Prefab（Fire / Wind / Water / Earth）")]
    [SerializeField] BaseVfx firePrefab;
    [SerializeField] BaseVfx windPrefab;
    [SerializeField] BaseVfx waterPrefab;
    [SerializeField] BaseVfx earthPrefab;

    [Header("视觉参数")]
    [SerializeField] float scale    = 1f;
    [SerializeField] float duration = 3f;

    BaseVfx              _activeVfx;
    NetworkVfxController _netCtrl;

    // ── ISpellEffect ──────────────────────────────────────────────────

    public void OnSpellActivate(SpellPayload payload)
    {
        var prefab = GetPrefab(payload.Element);
        if (prefab == null)
        {
            Debug.LogWarning($"[BeamVfxEffect] 未配置 {payload.Element} 对应的 Prefab");
            return;
        }

        var hi           = payload.HandInput;
        bool isNetActive = hi != null && hi.Object != null && hi.Object.IsValid
                        && hi.Runner != null && hi.Runner.IsRunning;
        var networkPrefab = prefab.GetComponent<NetworkObject>();

        Vector3 src = payload.Source;
        Vector3 tgt = payload.Target;
        float   dur = duration;
        float   s   = scale;

        Debug.Log($"[BeamVfxEffect] isNetActive={isNetActive} networkPrefab={networkPrefab != null} prefab={prefab.name}");
        if (isNetActive && networkPrefab != null)
        {
            var spawnedNo = hi.Runner.Spawn(
                networkPrefab,
                src,
                Quaternion.identity,
                hi.Object.InputAuthority,
                (runner, obj) =>
                {
                    var ctrl = obj.GetComponent<NetworkVfxController>();
                    if (ctrl == null) return;
                    ctrl.NetworkedSource   = src;
                    ctrl.NetworkedTarget   = tgt;
                    ctrl.NetworkedDuration = dur;
                    ctrl.NetworkedRadius   = 0.1f;
                    ctrl.NetworkedScale    = Vector3.one * s;
                    ctrl.IsTracking        = true; // 持续型，每帧同步位置
                });

            _netCtrl   = spawnedNo?.GetComponent<NetworkVfxController>();
            _activeVfx = null;
        }
        else
        {
            _activeVfx = Instantiate(prefab);
            _activeVfx.transform.localScale = Vector3.one * scale;
            _activeVfx.Play(new VfxData(src, tgt, duration, 0.1f));
            _netCtrl = null;
        }
    }

    public void OnSpellUpdate(SpellPayload payload)
    {
        _activeVfx?.UpdateLivePositions(payload.Source, payload.Target);

        if (_netCtrl != null)
        {
            _netCtrl.NetworkedSource = payload.Source;
            _netCtrl.NetworkedTarget = payload.Target;
        }
    }

    public void OnSpellDeactivate()
    {
        // 停止写入位置；NetworkVfxController 的 DespawnAfter 协程负责到期后网络销毁
        _netCtrl   = null;
        _activeVfx = null;
    }

    // ── 内部实现 ──────────────────────────────────────────────────────

    BaseVfx GetPrefab(MagicElement element)
    {
        switch (element)
        {
            case MagicElement.Fire:  return firePrefab;
            case MagicElement.Wind:  return windPrefab;
            case MagicElement.Water: return waterPrefab;
            case MagicElement.Earth: return earthPrefab;
            default:                 return null;
        }
    }
}
