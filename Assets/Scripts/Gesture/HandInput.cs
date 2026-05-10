using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

/// <summary>
/// 手部输入的核心组件（NetworkBehaviour）。
/// 职责：感知 XR 手部输入 → 录制 Trail → 识别手势 → 广播 C# 事件。
///
/// 不直接调用任何法术逻辑，所有路由交由 SpellCaster 处理。
///
/// 网络策略：
///   - Trail 可视化（LineRenderer）通过 RPC 同步给所有客户端
///   - LoadedGesture / CurrentPose 为 [Networked] 属性，所有客户端可见
///   - C# 事件仅在 InputAuthority 客户端触发，SpellCaster 只在本地执行
/// </summary>
public class HandInput : NetworkBehaviour
{
    // ── Inspector ─────────────────────────────────────────────────

    [Header("手部配置")]
    [SerializeField] HandSide handSide;

    [Header("参考节点")]
    [SerializeField] Transform headTransform;

    [Header("手部关节（拖入对应 Transform）")]
    [SerializeField] Transform jointIndexTip;
    [SerializeField] Transform jointIndexProximal;
    [SerializeField] Transform jointPalm;

    [Header("语音输入（可选）")]
    [SerializeField] STTClient sttClient;

    [Header("Trail 可视化")]
    [SerializeField] float lineWidth       = 0.005f;
    [SerializeField] Color lineColor       = Color.cyan;
    [SerializeField] float trailClearDelay = 1f;        // 识别结果显示后多少秒清除轨迹线

    [Header("粒子特效（可选）")]
    [SerializeField] GameObject particlePrefab;

    // ── Fusion Networked State ────────────────────────────────────

    /// <summary>当前已识别并储存的 Trail 类型，同步给所有客户端</summary>
    [Networked] public GestureRecognition.Gesture LoadedGesture { get; set; }
        = GestureRecognition.Gesture.unknown;

    /// <summary>当前手势姿势，同步给所有客户端</summary>
    [Networked] public HandPose CurrentPose { get; set; } = HandPose.None;

    // ── C# 事件（仅在 InputAuthority 触发，MagicManager 订阅）────

    public event Action<TrailResult> OnTrailRecognized;
    public event Action<HandPose>    OnPoseEnter;
    public event Action<HandPose>    OnPoseExit;

    // ── 魔法阵同步事件（所有客户端触发，用于视觉显示）────────────
    // MagicManager 订阅这两个事件来驱动 MagicCircleDisplay，
    // 保证本地和远端客户端都能看到法阵显示/隐藏。

    public event Action<TrailResult> OnMagicCircleShow;
    public event Action              OnMagicCircleHide;

    // ── 内部字段 ──────────────────────────────────────────────────

    readonly GestureRecognition                gestureRecognition = new GestureRecognition();
    readonly List<GestureRecognition.Point_2D> trajectory        = new List<GestureRecognition.Point_2D>();
    readonly List<Vector3>                     trajectoryWorld   = new List<Vector3>();

    Transform    gestureReferenceTransform;
    LineRenderer lineRenderer;
    bool         isDrawing;
    Coroutine    _clearTrailCoroutine;

    ChangeDetector _changeDetector;

    // ── 属性 ──────────────────────────────────────────────────────

    public HandSide HandSide => handSide;

    // ── Fusion Lifecycle ──────────────────────────────────────────

    public override void Spawned()
    {
        _changeDetector = GetChangeDetector(ChangeDetector.Source.SimulationState);
    }

    /// <summary>
    /// Render 在每帧渲染时调用（包含远端客户端）。
    /// 用 ChangeDetector 检测 Networked 属性变化，可在此驱动远端视觉反馈。
    /// </summary>
    public override void Render()
    {
        if (_changeDetector == null) return;
        foreach (var change in _changeDetector.DetectChanges(this))
        {
            switch (change)
            {
                case nameof(LoadedGesture):
                    Debug.Log($"[HandInput:{handSide}][远端] LoadedGesture → {LoadedGesture}");
                    break;
                case nameof(CurrentPose):
                    Debug.Log($"[HandInput:{handSide}][远端] CurrentPose → {CurrentPose}");
                    break;
            }
        }
    }

    // ── Unity Lifecycle ───────────────────────────────────────────

    void Start()
    {
        // 创建手势坐标参考系节点，挂在自身下面随 NetworkRig 自动销毁
        gestureReferenceTransform = new GameObject($"GestureRef_{handSide}").transform;
        gestureReferenceTransform.SetParent(transform);

        if (headTransform == null)
            headTransform = Camera.main?.transform;

        // 初始化 LineRenderer
        lineRenderer = gameObject.AddComponent<LineRenderer>();
        lineRenderer.startWidth    = lineWidth;
        lineRenderer.endWidth      = lineWidth;
        lineRenderer.material      = new Material(Shader.Find("Sprites/Default"));
        lineRenderer.startColor    = lineColor;
        lineRenderer.endColor      = lineColor;
        lineRenderer.positionCount = 0;
        lineRenderer.useWorldSpace = true;
    }

    void Update()
    {
        if (!CanProcessLocalInput()) return;
        if (isDrawing) RecordPoint();
    }

    // ── 公开输入方法（由 XR StaticHandGesture 通过 UnityEvent 调用）──

    /// <summary>开始画 Trail（原 OnSealEnter）</summary>
    public void OnDrawTrailBegin()
    {
        if (!CanProcessLocalInput()) return;

        // 新轨迹开始时，取消上一次尚未执行完的延迟清除协程
        if (_clearTrailCoroutine != null)
        {
            StopCoroutine(_clearTrailCoroutine);
            _clearTrailCoroutine = null;
        }

        isDrawing = true;
        Vector3    refPos = headTransform != null ? headTransform.position : transform.position;
        Quaternion refRot = headTransform != null ? headTransform.rotation : transform.rotation;

        if (IsNetworkReady())
            RpcClearDrawing(refPos, refRot);
        else
            ApplyClearDrawing(refPos, refRot);

        sttClient?.StartRecording();
    }

    /// <summary>结束画 Trail，触发识别（原 OnSealExit）</summary>
    public void OnDrawTrailEnd()
    {
        if (!CanProcessLocalInput()) return;

        isDrawing = false;
        sttClient?.StopRecording();

        if (trajectory.Count == 0) return;

        // 1. 手势识别
        var meta = gestureRecognition.recognize_gesture(
            trajectory,
            new List<GestureRecognition.Point_3D>()
        );

        bool recognized = meta.type != GestureRecognition.Gesture.unknown;
        Debug.Log($"[HandInput:{handSide}] 识别结果: {meta.type} (points={trajectory.Count})");

        // 2. 更新 LineRenderer 颜色反馈，并启动 1s 后自动清除轨迹的协程
        lineRenderer.startColor = recognized ? Color.green : Color.red;
        lineRenderer.endColor   = recognized ? Color.green : Color.red;

        if (_clearTrailCoroutine != null) StopCoroutine(_clearTrailCoroutine);
        _clearTrailCoroutine = StartCoroutine(ClearTrailAfterDelay());

        if (!recognized) return;

        // 3. 写入 Networked 属性（自动同步给所有客户端）
        LoadedGesture = meta.type;

        // 4. 计算世界空间中心和尺度，构建 TrailResult
        TrailResult result = BuildTrailResult(meta);

        // 5. 广播本地事件（SpellCaster 订阅并处理）
        OnTrailRecognized?.Invoke(result);

        Debug.Log($"[HandInput:{handSide}] SpellTag={LoadedGesture} " +
                  $"worldCenter={result.worldCenter} worldScale={result.worldScale:F2}");
    }

    /// <summary>张开手掌进入</summary>
    public void OnPalmOpenEnter()
    {
        if (!CanProcessLocalInput()) return;
        CurrentPose = HandPose.PalmOpen;
        OnPoseEnter?.Invoke(HandPose.PalmOpen);
    }

    /// <summary>张开手掌退出</summary>
    public void OnPalmOpenExit()
    {
        if (!CanProcessLocalInput()) return;
        if (CurrentPose == HandPose.PalmOpen)
        {
            CurrentPose = HandPose.None;
            OnPoseExit?.Invoke(HandPose.PalmOpen);
        }
    }

    /// <summary>枪指手势进入</summary>
    public void OnGunPointEnter()
    {
        if (!CanProcessLocalInput()) return;
        CurrentPose = HandPose.GunPoint;
        OnPoseEnter?.Invoke(HandPose.GunPoint);
    }

    /// <summary>枪指手势退出</summary>
    public void OnGunPointExit()
    {
        if (!CanProcessLocalInput()) return;
        if (CurrentPose == HandPose.GunPoint)
        {
            CurrentPose = HandPose.None;
            OnPoseExit?.Invoke(HandPose.GunPoint);
        }
    }

    /// <summary>握拳进入</summary>
    public void OnFistEnter()
    {
        if (!CanProcessLocalInput()) return;
        CurrentPose = HandPose.Fist;
        OnPoseEnter?.Invoke(HandPose.Fist);
    }

    /// <summary>握拳退出</summary>
    public void OnFistExit()
    {
        if (!CanProcessLocalInput()) return;
        if (CurrentPose == HandPose.Fist)
        {
            CurrentPose = HandPose.None;
            OnPoseExit?.Invoke(HandPose.Fist);
        }
    }

    /// <summary>拇指伸出握拳进入</summary>
    public void OnThumbsUpEnter()
    {
        if (!CanProcessLocalInput()) return;
        CurrentPose = HandPose.ThumbsUp;
        OnPoseEnter?.Invoke(HandPose.ThumbsUp);
    }

    /// <summary>拇指伸出握拳退出</summary>
    public void OnThumbsUpExit()
    {
        if (!CanProcessLocalInput()) return;
        if (CurrentPose == HandPose.ThumbsUp)
        {
            CurrentPose = HandPose.None;
            OnPoseExit?.Invoke(HandPose.ThumbsUp);
        }
    }

    // ── 关节访问 ──────────────────────────────────────────────────

    public Transform GetJointPosition(HandJoint joint)
    {
        switch (joint)
        {
            case HandJoint.IndexTip:      return jointIndexTip;
            case HandJoint.IndexProximal: return jointIndexProximal;
            case HandJoint.Palm:          return jointPalm;
            default:
                Debug.LogWarning($"[HandInput:{handSide}] 未配置关节: {joint}");
                return null;
        }
    }

    // ── Trail 录制（RPC 确保所有客户端 LineRenderer 同步）─────────

    void RecordPoint()
    {
        var indexTip = GetJointPosition(HandJoint.IndexTip);
        if (indexTip == null) return;

        Vector3 worldPos = indexTip.position;
        const float scale = 2f;
        Vector3 localPos = gestureReferenceTransform.InverseTransformPoint(worldPos) * scale;
        float sampleTime = Time.time;

        if (IsNetworkReady())
            RpcRecordPoint(worldPos, localPos, sampleTime);
        else
            ApplyRecordedPoint(worldPos, localPos, sampleTime);
    }

    [Rpc(sources: RpcSources.InputAuthority, targets: RpcTargets.All)]
    void RpcRecordPoint(Vector3 worldPos, Vector3 localPos, float sampleTime)
        => ApplyRecordedPoint(worldPos, localPos, sampleTime);

    [Rpc(sources: RpcSources.InputAuthority, targets: RpcTargets.All)]
    void RpcClearDrawing(Vector3 refPos, Quaternion refRot)
        => ApplyClearDrawing(refPos, refRot);

    void ApplyClearDrawing(Vector3 refPos, Quaternion refRot)
    {
        trajectory.Clear();
        trajectoryWorld.Clear();
        lineRenderer.positionCount = 0;
        lineRenderer.startColor    = lineColor;
        lineRenderer.endColor      = lineColor;
        gestureReferenceTransform.position = refPos;
        gestureReferenceTransform.rotation = refRot;
    }

    void ApplyRecordedPoint(Vector3 worldPos, Vector3 localPos, float sampleTime)
    {
        trajectory.Add(new GestureRecognition.Point_2D(sampleTime, localPos.x, localPos.y, localPos.z));
        trajectoryWorld.Add(worldPos);
        lineRenderer.positionCount = trajectory.Count;
        lineRenderer.SetPosition(trajectory.Count - 1, worldPos);
        SpawnStartParticle(worldPos);
    }

    void SpawnStartParticle(Vector3 worldPos)
    {
        if (particlePrefab == null) return;
        var tip = GetJointPosition(HandJoint.IndexTip);
        Quaternion rot = tip != null ? tip.rotation : Quaternion.identity;
        Instantiate(particlePrefab, worldPos, rot);
    }

    // ── TrailResult 构建 ──────────────────────────────────────────

    TrailResult BuildTrailResult(GestureRecognition.Gesture_Meta meta)
    {
        if (trajectoryWorld.Count == 0)
            return new TrailResult { gestureMeta = meta, handSide = handSide };

        Vector3 min = trajectoryWorld[0];
        Vector3 max = trajectoryWorld[0];
        foreach (var p in trajectoryWorld)
        {
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }

        return new TrailResult
        {
            gestureMeta = meta,
            element     = MagicElementMapper.FromGesture(meta.type),
            worldCenter = (min + max) * 0.5f,
            worldScale  = Vector3.Distance(min, max),
            handSide    = handSide
        };
    }

    // ── 魔法阵网络同步（由 MagicManager 调用）────────────────────

    /// <summary>
    /// 在本地触发 OnMagicCircleShow，并通过 RPC 通知所有远端客户端。
    /// MagicManager 在 Trail 识别后调用此方法，替代直接调用 MagicCircleDisplay.Show()。
    /// </summary>
    public void SyncShowMagicCircle(TrailResult trail)
    {
        // 本地立即触发
        OnMagicCircleShow?.Invoke(trail);

        // 广播给所有 Proxy（远端）客户端
        if (IsNetworkReady())
            RpcShowMagicCircle(
                (int)trail.element,
                trail.worldCenter,
                trail.worldScale,
                (int)trail.handSide);
    }

    /// <summary>
    /// 在本地触发 OnMagicCircleHide，并通过 RPC 通知所有远端客户端。
    /// MagicManager 在法术激活后调用此方法，替代直接调用 MagicCircleDisplay.Hide()。
    /// </summary>
    public void SyncHideMagicCircle()
    {
        OnMagicCircleHide?.Invoke();
        if (IsNetworkReady())
            RpcHideMagicCircle();
    }

    /// <summary>向所有远端客户端广播"显示法阵"指令</summary>
    [Rpc(sources: RpcSources.InputAuthority, targets: RpcTargets.Proxies)]
    void RpcShowMagicCircle(int elementInt, Vector3 center, float scale, int handSideInt)
    {
        var trail = new TrailResult
        {
            element     = (MagicElement)elementInt,
            worldCenter = center,
            worldScale  = scale,
            handSide    = (HandSide)handSideInt,
        };
        OnMagicCircleShow?.Invoke(trail);
    }

    /// <summary>向所有远端客户端广播"隐藏法阵"指令</summary>
    [Rpc(sources: RpcSources.InputAuthority, targets: RpcTargets.Proxies)]
    void RpcHideMagicCircle()
    {
        OnMagicCircleHide?.Invoke();
    }

    // ── 轨迹线延迟清除 ────────────────────────────────────────────

    /// <summary>等待 trailClearDelay 秒后，通知所有客户端清除轨迹线显示</summary>
    System.Collections.IEnumerator ClearTrailAfterDelay()
    {
        yield return new WaitForSeconds(trailClearDelay);
        if (IsNetworkReady())
            RpcClearTrailVisual();
        else
            ApplyClearTrailVisual();
        _clearTrailCoroutine = null;
    }

    [Rpc(sources: RpcSources.InputAuthority, targets: RpcTargets.All)]
    void RpcClearTrailVisual() => ApplyClearTrailVisual();

    /// <summary>仅清除视觉：隐藏轨迹线并恢复默认颜色（不重置轨迹数据）</summary>
    void ApplyClearTrailVisual()
    {
        lineRenderer.positionCount = 0;
        lineRenderer.startColor    = lineColor;
        lineRenderer.endColor      = lineColor;
    }

    // ── 网络工具 ──────────────────────────────────────────────────

    bool IsNetworkReady()
        => Object != null && Object.IsValid && Runner != null && Runner.IsRunning;

    bool CanProcessLocalInput()
    {
        if (!IsNetworkReady())
        {
            // 未联网时：Runner 不在运行则允许本地测试
            if (Runner != null && Runner.IsRunning) return false;
            return true;
        }
        return HasInputAuthority;
    }
}
