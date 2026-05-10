using System;
using UnityEngine;

/// <summary>
/// 法术触发时产出的数据包。
/// 由 SpellBehaviour 在 OnExecute 中构建，传递给同 GameObject 上的所有 ISpellEffect 组件。
/// 只携带触发层计算好的数据；VFX / SFX 等效果层的配置参数各自保存在对应 Effect 组件上。
/// </summary>
public struct SpellPayload
{
    /// <summary>法术元素（Fire / Wind / Water / Earth）</summary>
    public MagicElement Element;

    /// <summary>技能起点（世界坐标）</summary>
    public Vector3 Source;

    /// <summary>技能终点（世界坐标）</summary>
    public Vector3 Target;

    /// <summary>
    /// 持续时间（秒）。
    /// Projectile：由 distance / projectileSpeed 计算并填入。
    /// Blast / Beam：留 0，效果层使用自身配置的 duration 字段。
    /// </summary>
    public float Duration;

    /// <summary>施法手 HandInput，携带网络引用（Runner / InputAuthority / Object）</summary>
    public HandInput HandInput;

    /// <summary>
    /// Beam 专用：每帧返回最新 (Source, Target) 的委托，供 BeamVfxEffect 在 OnSpellUpdate 之外独立查询。
    /// 非 Beam 法术保持 null。
    /// </summary>
    public Func<(Vector3 src, Vector3 tgt)> LivePositionProvider;
}
