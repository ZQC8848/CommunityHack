using Fusion;
using PixPlays.ElementalVFX;
using UnityEngine;

/// <summary>
/// Blast 的 VFX 效果组件。
/// 挂载在与 BlastBehaviour 相同的 GameObject 上，由 SpellBehaviour 自动驱动。
/// 负责：根据元素选取 Prefab → 网络/本地模式生成爆炸特效。
/// 音效：在对应 VFX Prefab 上挂 AudioSource，Spawn 时自动在所有客户端播放，无需额外 RPC。
/// </summary>
public class BlastVfxEffect : MonoBehaviour, ISpellEffect
{
    [Header("各元素 Blast Prefab（Fire / Wind / Water / Earth）")]
    [SerializeField] BaseVfx firePrefab;
    [SerializeField] BaseVfx windPrefab;
    [SerializeField] BaseVfx waterPrefab;
    [SerializeField] BaseVfx earthPrefab;

    [Header("视觉参数")]
    [SerializeField] float duration = 2f;
    [SerializeField] float radius   = 1f;
    [SerializeField] float scale    = 1f;

    // ── ISpellEffect ──────────────────────────────────────────────────

    public void OnSpellActivate(SpellPayload payload)
    {
        var prefab = GetPrefab(payload.Element);
        if (prefab == null)
        {
            Debug.LogWarning($"[BlastVfxEffect] 未配置 {payload.Element} 对应的 Prefab");
            return;
        }
        SpawnVfx(prefab, payload);
    }

    public void OnSpellUpdate(SpellPayload payload) { }

    public void OnSpellDeactivate() { }

    // ── 内部实现 ──────────────────────────────────────────────────────

    void SpawnVfx(BaseVfx prefab, SpellPayload payload)
    {
        var hi           = payload.HandInput;
        bool isNetActive = hi != null && hi.Object != null && hi.Object.IsValid
                        && hi.Runner != null && hi.Runner.IsRunning;
        var networkPrefab = prefab.GetComponent<NetworkObject>();

        Debug.Log($"[BlastVfxEffect] isNetActive={isNetActive} networkPrefab={networkPrefab != null} prefab={prefab.name}");
        if (isNetActive && networkPrefab != null)
        {
            Vector3 src = payload.Source;
            Vector3 tgt = payload.Target;
            float   dur = duration;
            float   r   = radius;
            float   s   = scale;

            hi.Runner.Spawn(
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
                    ctrl.NetworkedRadius   = r;
                    ctrl.NetworkedScale    = Vector3.one * s;
                    ctrl.IsTracking        = false;
                });
        }
        else
        {
            var vfx = Instantiate(prefab);
            vfx.transform.localScale = Vector3.one * scale;
            vfx.Play(new VfxData(payload.Source, payload.Target, duration, radius));
        }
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
