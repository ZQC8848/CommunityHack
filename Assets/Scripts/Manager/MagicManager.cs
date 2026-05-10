using System.Collections;
using UnityEngine;

/// <summary>
/// 全局法术管理器，同时订阅左右两只手的 HandInput 事件，
/// 根据 Element + Pose 匹配 SpellBehaviour 并路由激活。
///
/// 交互规则：
///   - 画出法阵后持续显示 10 秒，10 秒内可重复触发不同手势激活对应法术
///   - 同一手势有 2 秒冷却，冷却内重复手势不会触发
///   - 10 秒到期后法阵播放 Close 动画关闭，元素状态清空
///
/// Inspector 配置：
///   leftHandInput   → 左手 HandInput 组件
///   rightHandInput  → 右手 HandInput 组件
///   magicCircle     → MagicCircleDisplay 组件
///   spellContainer  → 挂有各 SpellBehaviour 的 GameObject（通常是自身）
/// </summary>
public class MagicManager : MonoBehaviour
{
    [Header("手部输入")]
    [SerializeField] HandInput leftHandInput;
    [SerializeField] HandInput rightHandInput;

    [Header("魔法阵显示")]
    [SerializeField] MagicCircleDisplay magicCircle;

    [Header("法术容器（挂有 SpellBehaviour 子类的节点）")]
    [SerializeField] Transform spellContainer;

    [Header("元素音效")]
    [SerializeField] AudioClip fireClip;
    [SerializeField] AudioClip windClip;
    [SerializeField] AudioClip waterClip;
    [SerializeField] AudioClip earthClip;

    AudioSource _audioSource;

    // ── 常量 ──────────────────────────────────────────────────────
    const float CIRCLE_DURATION = 10f; // 法阵持续显示秒数

    // ── 每只手独立的运行时状态 ────────────────────────────────────

    struct HandState
    {
        public MagicElement loadedElement;
        public HandPose     currentPose;
        public TrailResult  trailResult;

        public void Reset()
        {
            loadedElement = MagicElement.Unknown;
            currentPose   = HandPose.None;
        }
    }

    HandState _left;
    HandState _right;

    SpellBehaviour[] _spells;

    /// <summary>当前激活的持续型法术（Beam / Shield），Pose 退出时调用 OnDeactivate</summary>
    SpellBehaviour _activeSpell;

    /// <summary>左右手法阵 10s 计时协程</summary>
    Coroutine _leftCircleTimer;
    Coroutine _rightCircleTimer;

    // ── 生命周期 ──────────────────────────────────────────────────

    void Awake()
    {
        _left.Reset();
        _right.Reset();

        Transform container = spellContainer != null ? spellContainer : transform;
        _spells = container.GetComponentsInChildren<SpellBehaviour>();

        if (_spells == null || _spells.Length == 0)
            Debug.LogWarning("[MagicManager] 未找到任何 SpellBehaviour 组件，请检查 spellContainer 配置。");

        _audioSource = gameObject.AddComponent<AudioSource>();
        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 0f;
    }

    void OnEnable()
    {
        Subscribe(leftHandInput,  OnLeftTrailRecognized,  OnLeftPoseEnter,  OnLeftPoseExit);
        Subscribe(rightHandInput, OnRightTrailRecognized, OnRightPoseEnter, OnRightPoseExit);
        SubscribeCircle(leftHandInput);
        SubscribeCircle(rightHandInput);
    }

    void OnDisable()
    {
        Unsubscribe(leftHandInput,  OnLeftTrailRecognized,  OnLeftPoseEnter,  OnLeftPoseExit);
        Unsubscribe(rightHandInput, OnRightTrailRecognized, OnRightPoseEnter, OnRightPoseExit);
        UnsubscribeCircle(leftHandInput);
        UnsubscribeCircle(rightHandInput);
    }

    // ── 魔法阵显示事件（所有客户端）─────────────────────────────

    void OnMagicCircleShowHandler(TrailResult trail) => magicCircle?.Show(trail);
    void OnMagicCircleHideHandler()                  => magicCircle?.Hide();

    // ── Trail 事件（仅 InputAuthority）───────────────────────────

    void OnLeftTrailRecognized(TrailResult trail)
    {
        _left.loadedElement = trail.element;
        _left.trailResult   = trail;
        Debug.Log($"[MagicManager] 左手 Trail → {trail.element}");

        leftHandInput?.SyncShowMagicCircle(trail);

        NotifyElement(trail.element);

        if (_leftCircleTimer != null) StopCoroutine(_leftCircleTimer);
        _leftCircleTimer = StartCoroutine(CircleExpireTimer(isLeft: true));
    }

    void OnRightTrailRecognized(TrailResult trail)
    {
        _right.loadedElement = trail.element;
        _right.trailResult   = trail;
        Debug.Log($"[MagicManager] 右手 Trail → {trail.element}");

        rightHandInput?.SyncShowMagicCircle(trail);

        NotifyElement(trail.element);

        if (_rightCircleTimer != null) StopCoroutine(_rightCircleTimer);
        _rightCircleTimer = StartCoroutine(CircleExpireTimer(isLeft: false));
    }

    void NotifyElement(MagicElement element)
    {
        if (element == MagicElement.Unknown) return;
        NPCCharacter.RaiseDialogueAdvance(element.ToString());
    }

    void NotifyPose(HandPose pose)
    {
        if (pose == HandPose.None) return;
        NPCCharacter.RaiseDialogueAdvance(pose.ToString());
    }

    /// <summary>10 秒后自动关闭法阵，清空元素状态</summary>
    IEnumerator CircleExpireTimer(bool isLeft)
    {
        yield return new WaitForSeconds(CIRCLE_DURATION);

        if (isLeft)
        {
            _left.loadedElement = MagicElement.Unknown;
            leftHandInput?.SyncHideMagicCircle();
            _leftCircleTimer = null;
        }
        else
        {
            _right.loadedElement = MagicElement.Unknown;
            rightHandInput?.SyncHideMagicCircle();
            _rightCircleTimer = null;
        }
    }

    // ── Pose 事件（仅 InputAuthority）────────────────────────────

    void OnLeftPoseEnter(HandPose pose)
    {
        _left.currentPose = pose;
        if (!RequiresBothHands(pose) || _right.currentPose == pose)
            NotifyPose(pose);
        TryActivateSpell();
    }

    void OnLeftPoseExit(HandPose pose)
    {
        _left.currentPose = HandPose.None;
        HandlePoseExit(pose);
    }

    void OnRightPoseEnter(HandPose pose)
    {
        _right.currentPose = pose;
        if (!RequiresBothHands(pose) || _left.currentPose == pose)
            NotifyPose(pose);
        TryActivateSpell();
    }

    static bool RequiresBothHands(HandPose pose) =>
        pose == HandPose.ThumbsUp || pose == HandPose.Fist;

    void OnRightPoseExit(HandPose pose)
    {
        _right.currentPose = HandPose.None;
        HandlePoseExit(pose);
    }

    // ── 法术路由 ──────────────────────────────────────────────────

    void TryActivateSpell()
    {
        if (_spells == null) return;

        foreach (var spell in _spells)
        {
            if (spell == null) continue;

            if (spell.IsTwoHanded)
            {
                if (TryActivateTwoHand(spell)) return;
            }
            else
            {
                if (TryActivateSingleHand(spell, ref _left,  leftHandInput))  return;
                if (TryActivateSingleHand(spell, ref _right, rightHandInput)) return;
            }
        }
    }

    bool TryActivateSingleHand(SpellBehaviour spell, ref HandState state, HandInput hand)
    {
        if (state.loadedElement == MagicElement.Unknown) return false;
        if (spell.TriggerPose   != state.currentPose)   return false;

        bool elementMatch = spell.RequiredElement == MagicElement.Unknown
                         || spell.RequiredElement == state.loadedElement;
        if (!elementMatch) return false;

        bool fired = spell.Execute(hand, state.trailResult);
        if (fired)
        {
            ActivateSpell(spell);
            PlayElementSound(state.loadedElement);
        }
        // 不清空 loadedElement，法阵持续 10s 内可重复触发
        return true;
    }

    bool TryActivateTwoHand(SpellBehaviour spell)
    {
        bool leftHasElement  = _left.loadedElement  != MagicElement.Unknown
                               && (spell.RequiredElement == MagicElement.Unknown
                                   || spell.RequiredElement == _left.loadedElement);
        bool rightHasElement = _right.loadedElement != MagicElement.Unknown
                               && (spell.RequiredElement == MagicElement.Unknown
                                   || spell.RequiredElement == _right.loadedElement);

        if (!leftHasElement && !rightHasElement) return false;
        if (spell.LeftTriggerPose  != _left.currentPose)  return false;
        if (spell.RightTriggerPose != _right.currentPose) return false;

        MagicElement element = leftHasElement ? _left.loadedElement : _right.loadedElement;
        TrailResult  trail   = leftHasElement ? _left.trailResult   : _right.trailResult;

        bool fired = spell.Execute(leftHandInput, rightHandInput, trail);
        if (fired)
        {
            ActivateSpell(spell);
            PlayElementSound(element);
        }
        // 不清空 loadedElement
        return true;
    }

    void PlayElementSound(MagicElement element)
    {
        AudioClip clip;
        switch (element)
        {
            case MagicElement.Fire:  clip = fireClip;  break;
            case MagicElement.Wind:  clip = windClip;  break;
            case MagicElement.Water: clip = waterClip; break;
            case MagicElement.Earth: clip = earthClip; break;
            default: return;
        }

        if (clip == null)
        {
            Debug.LogWarning($"[MagicManager] PlayElementSound: {element} 的 AudioClip 未赋值，请在 Inspector 中拖入音效。");
            return;
        }

        if (_audioSource == null)
        {
            Debug.LogError("[MagicManager] PlayElementSound: AudioSource 为 null，请检查 Awake 是否正常执行。");
            return;
        }

        Debug.Log($"[MagicManager] PlayElementSound: 播放 {element} 音效，clip={clip.name} length={clip.length:F2}s volume={_audioSource.volume}");
        _audioSource.PlayOneShot(clip);
    }

    void ActivateSpell(SpellBehaviour spell)
    {
        // 持续型法术切换时先终止旧法术
        if (_activeSpell != null && _activeSpell != spell)
            _activeSpell.OnDeactivate();

        _activeSpell = spell;

        Debug.Log($"[MagicManager] 法术激活: {spell.GetType().Name}");
    }

    void HandlePoseExit(HandPose pose)
    {
        if (_activeSpell == null) return;

        if (!_activeSpell.IsTwoHanded && _activeSpell.TriggerPose == pose)
        {
            _activeSpell.OnDeactivate();
            _activeSpell = null;
            return;
        }

        if (_activeSpell.IsTwoHanded &&
            (_activeSpell.LeftTriggerPose == pose || _activeSpell.RightTriggerPose == pose))
        {
            _activeSpell.OnDeactivate();
            _activeSpell = null;
        }
    }

    // ── 事件订阅工具 ──────────────────────────────────────────────

    void Subscribe(HandInput hand,
        System.Action<TrailResult> onTrail,
        System.Action<HandPose>    onEnter,
        System.Action<HandPose>    onExit)
    {
        if (hand == null) return;
        hand.OnTrailRecognized += onTrail;
        hand.OnPoseEnter       += onEnter;
        hand.OnPoseExit        += onExit;
    }

    void Unsubscribe(HandInput hand,
        System.Action<TrailResult> onTrail,
        System.Action<HandPose>    onEnter,
        System.Action<HandPose>    onExit)
    {
        if (hand == null) return;
        hand.OnTrailRecognized -= onTrail;
        hand.OnPoseEnter       -= onEnter;
        hand.OnPoseExit        -= onExit;
    }

    void SubscribeCircle(HandInput hand)
    {
        if (hand == null) return;
        hand.OnMagicCircleShow += OnMagicCircleShowHandler;
        hand.OnMagicCircleHide += OnMagicCircleHideHandler;
    }

    void UnsubscribeCircle(HandInput hand)
    {
        if (hand == null) return;
        hand.OnMagicCircleShow -= OnMagicCircleShowHandler;
        hand.OnMagicCircleHide -= OnMagicCircleHideHandler;
    }
}
