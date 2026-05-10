/// <summary>
/// 法术元素枚举。
/// 由 Trail 手势决定，与具体 Pose 组合后决定激活哪个 SpellBehaviour。
/// </summary>
public enum MagicElement
{
    Unknown,
    Fire,   // circle_cw / circle_ccw / spiral_ccw
    Wind,   // hline_lr / hline_rl / vline_ud / vline_du
    Water,  // delta / nabla / zeta
    Earth,  // square_cw
}

/// <summary>
/// Gesture → MagicElement 静态映射工具。
/// 集中管理对应关系，其他类直接调用 MagicElementMapper.FromGesture()。
/// </summary>
public static class MagicElementMapper
{
    public static MagicElement FromGesture(GestureRecognition.Gesture gesture)
    {
        switch (gesture)
        {
            case GestureRecognition.Gesture.circle_cw:
            case GestureRecognition.Gesture.circle_ccw:
            case GestureRecognition.Gesture.spiral_ccw:
                return MagicElement.Fire;

            case GestureRecognition.Gesture.hline_lr:
            case GestureRecognition.Gesture.hline_rl:
            case GestureRecognition.Gesture.vline_ud:
            case GestureRecognition.Gesture.vline_du:
                return MagicElement.Wind;

            case GestureRecognition.Gesture.delta:
            case GestureRecognition.Gesture.nabla:
            case GestureRecognition.Gesture.zeta:
                return MagicElement.Water;

            case GestureRecognition.Gesture.square_cw:
                return MagicElement.Earth;

            default:
                return MagicElement.Unknown;
        }
    }
}
