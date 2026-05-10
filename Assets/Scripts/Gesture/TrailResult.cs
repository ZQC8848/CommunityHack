using UnityEngine;

/// <summary>
/// Trail 识别完成后的完整数据包，作为事件 payload 在 HandInput → MagicManager 之间传递。
/// </summary>
public struct TrailResult
{
    /// <summary>手势识别结果（类型、得分、角度和、速度向量、包围盒）</summary>
    public GestureRecognition.Gesture_Meta gestureMeta;

    /// <summary>Trail 对应的法术元素，由 MagicElementMapper 从 gesture 类型映射得到</summary>
    public MagicElement element;

    /// <summary>Trail 所有点在世界空间的包围盒中心，用于魔法阵定位</summary>
    public Vector3 worldCenter;

    /// <summary>Trail 包围盒的对角线长度，用于魔法阵缩放</summary>
    public float worldScale;

    /// <summary>产生此 Trail 的手（Left / Right）</summary>
    public HandSide handSide;
}
