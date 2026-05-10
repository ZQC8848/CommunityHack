/// <summary>
/// 法术效果组件接口。
///
/// 挂载在与 SpellBehaviour 相同的 GameObject 上，
/// SpellBehaviour 通过 GetComponents&lt;ISpellEffect&gt;() 自动发现并驱动，无需手动注册引用。
///
/// 当前实现：各类 VfxEffect，以及 Blast/Beam/Projectile DamageEffect、ShieldBlockEffect 等战斗效果。
/// 未来扩展：SpellSfxEffect（音效）、其他状态效果等。
/// </summary>
public interface ISpellEffect
{
    /// <summary>法术激活时调用一次（技能触发瞬间）</summary>
    void OnSpellActivate(SpellPayload payload);

    /// <summary>
    /// 法术持续期间每帧调用。
    /// Beam 等持续型法术用于逐帧更新位置；一次性法术的实现体可为空。
    /// </summary>
    void OnSpellUpdate(SpellPayload payload);

    /// <summary>触发手势结束时调用，用于释放持续型资源（如停止 VFX 追踪）</summary>
    void OnSpellDeactivate();
}
