public enum HandSide
{
    Left,
    Right
}

public enum HandPose
{
    None,
    PalmOpen,
    Fist,
    GunPoint,
    ThumbsUp,   // 拇指伸出握拳 → Beam 双手龟派气功波
}

/// <summary>手部关节枚举，对应场景中 L_/R_ 前缀的节点名</summary>
public enum HandJoint
{
    Wrist,
    Palm,

    ThumbMetacarpal,
    ThumbProximal,
    ThumbDistal,
    ThumbTip,

    IndexMetacarpal,
    IndexProximal,
    IndexIntermediate,
    IndexDistal,
    IndexTip,

    MiddleMetacarpal,
    MiddleProximal,
    MiddleIntermediate,
    MiddleDistal,
    MiddleTip,

    RingMetacarpal,
    RingProximal,
    RingIntermediate,
    RingDistal,
    RingTip,

    LittleMetacarpal,
    LittleProximal,
    LittleIntermediate,
    LittleDistal,
    LittleTip,
}

/// <summary>
/// 全局手部状态。字段私有，通过访问器读写，支持按 HandSide 访问。
/// </summary>
public static class GlobalState
{
    // ── 私有字段 ───────────────────────────────────────
    static HandPose _leftPose  = HandPose.None;
    static string   _leftTag   = null;
    static HandPose _rightPose = HandPose.None;
    static string   _rightTag  = null;

    // ── 访问器 ─────────────────────────────────────────
    public static HandPose LeftPose  { get => _leftPose;  set => _leftPose  = value; }
    public static string   LeftTag   { get => _leftTag;   set => _leftTag   = value; }
    public static HandPose RightPose { get => _rightPose; set => _rightPose = value; }
    public static string   RightTag  { get => _rightTag;  set => _rightTag  = value; }

    // ── 按 HandSide 访问 ────────────────────────────────
    public static HandPose GetPose(HandSide side) => side == HandSide.Left ? _leftPose  : _rightPose;
    public static string   GetTag (HandSide side) => side == HandSide.Left ? _leftTag   : _rightTag;

    public static void SetPose(HandSide side, HandPose pose)
    {
        if (side == HandSide.Left) _leftPose  = pose;
        else                       _rightPose = pose;
    }

    public static void SetTag(HandSide side, string tag)
    {
        if (side == HandSide.Left) _leftTag  = tag;
        else                       _rightTag = tag;
    }
}
