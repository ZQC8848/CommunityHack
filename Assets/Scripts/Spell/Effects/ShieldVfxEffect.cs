using Fusion;
using PixPlays.ElementalVFX;
using UnityEngine;

/// <summary>
/// Shield 的 VFX 效果组件。
/// 挂载在与 ShieldBehaviour 相同的 GameObject 上，由 SpellBehaviour 自动驱动。
/// 负责：根据元素选取 Prefab → 生成持续型盾牌特效 → 每帧通过 OnSpellUpdate 跟随玩家位置 → 手势结束时立即销毁。
///
/// Scale 机制：ShieldVfx 内部以 Radius 控制 localScale（_RadiusFactor * Radius），
/// 因此传入 radius * scale，NetworkedScale 固定为 Vector3.one。
///
/// 音效：在对应 VFX Prefab 上挂 AudioSource，Spawn 时自动在所有客户端播放，无需额外 RPC。
/// </summary>
public class ShieldVfxEffect : MonoBehaviour, ISpellEffect
{
    [Header("各元素 Shield Prefab（Fire / Wind / Water / Earth）")]
    [SerializeField] BaseVfx firePrefab;
    [SerializeField] BaseVfx windPrefab;
    [SerializeField] BaseVfx waterPrefab;
    [SerializeField] BaseVfx earthPrefab;

    [Header("视觉参数")]
    [SerializeField] float radius   = 0.8f;
    [SerializeField] float scale    = 1f;
    [SerializeField] float duration = 5f;

    BaseVfx              _activeShield;
    NetworkVfxController _netCtrl;

    // ── ISpellEffect ──────────────────────────────────────────────────

    public void OnSpellActivate(SpellPayload payload)
    {
        DeactivateInternal(); // 防止重复激活叠加

        var prefab = GetPrefab(payload.Element);
        if (prefab == null)
        {
            Debug.LogWarning($"[ShieldVfxEffect] 未配置 {payload.Element} 对应的 Prefab");
            return;
        }

        var hi           = payload.HandInput;
        bool isNetActive = hi != null && hi.Object != null && hi.Object.IsValid
                        && hi.Runner != null && hi.Runner.IsRunning;
        var networkPrefab = prefab.GetComponent<NetworkObject>();

        Vector3 spawnPos  = payload.Source;
        float   dur       = duration;
        float   vfxRadius = radius * scale; // ShieldVfx 用 Radius 驱动 localScale

        Debug.Log($"[ShieldVfxEffect] isNetActive={isNetActive} networkPrefab={networkPrefab != null} prefab={prefab.name}");
        if (isNetActive && networkPrefab != null)
        {
            var spawnedNo = hi.Runner.Spawn(
                networkPrefab,
                spawnPos,
                Quaternion.identity,
                hi.Object.InputAuthority,
                (runner, obj) =>
                {
                    var ctrl = obj.GetComponent<NetworkVfxController>();
                    if (ctrl == null) return;
                    ctrl.NetworkedSource   = spawnPos;
                    ctrl.NetworkedTarget   = spawnPos;
                    ctrl.NetworkedDuration = dur;
                    ctrl.NetworkedRadius   = vfxRadius;
                    ctrl.NetworkedScale    = Vector3.one;
                    ctrl.IsTracking        = true; // 持续型，每帧同步位置
                });

            _netCtrl      = spawnedNo?.GetComponent<NetworkVfxController>();
            _activeShield = null;
        }
        else
        {
            _activeShield = Instantiate(prefab);
            _activeShield.Play(new VfxData(spawnPos, spawnPos, duration, radius * scale));
            _netCtrl = null;
        }
    }

    public void OnSpellUpdate(SpellPayload payload)
    {
        if (_activeShield != null)
            _activeShield.transform.position = payload.Source;

        if (_netCtrl != null)
            _netCtrl.NetworkedSource = payload.Source;
    }

    public void OnSpellDeactivate()
    {
        DeactivateInternal();
    }

    // ── 内部实现 ──────────────────────────────────────────────────────

    void DeactivateInternal()
    {
        _netCtrl?.NetworkDespawn(); // 网络模式：立即 Despawn，所有客户端同步移除
        _netCtrl = null;

        _activeShield?.Stop();
        _activeShield = null;
    }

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
