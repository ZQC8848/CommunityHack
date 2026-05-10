using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 挂载到小球上。检测左右手食指指尖靠近距离，渐变缩放小球，
/// 靠近触发阈值时放大到 5X 并触发 UnityEvent。
/// </summary>
public class TouchMeTo : MonoBehaviour
{
    [Header("手指 Transform（拖入食指指尖节点）")]
    [SerializeField] Transform leftFingerTip;
    [SerializeField] Transform rightFingerTip;

    [Header("距离阈值")]
    [Tooltip("开始感应并放大的最远距离")]
    [SerializeField] float approachDistance = 0.25f;
    [Tooltip("触发 5X 缩放和事件的距离")]
    [SerializeField] float triggerDistance = 0.04f;

    [Header("缩放参数")]
    [Tooltip("靠近但未触发时最大放大倍数（相对原始 scale）")]
    [SerializeField] float approachScaleMultiplier = 1.3f;
    [Tooltip("触发后的放大倍数")]
    [SerializeField] float triggeredScaleMultiplier = 5f;
    [Tooltip("缩放插值速度")]
    [SerializeField] float scaleSpeed = 8f;

    [Header("触发事件")]
    public UnityEvent OnTouched;
    public UnityEvent OnReleased;

    // ── 内部状态 ──────────────────────────────────────────────────

    Vector3  _baseScale;
    float    _currentScaleMultiplier = 1f;
    bool     _isTriggered;
    bool     _eventFired;
    Camera   _mainCamera;

    void Start()
    {
        _baseScale   = transform.localScale;
        _mainCamera  = Camera.main;
    }

    void Update()
    {
        FaceCamera();

        float closestDist = GetClosestFingerDistance();
        float targetMultiplier = ComputeTargetMultiplier(closestDist);

        // 渐变当前倍数
        _currentScaleMultiplier = Mathf.Lerp(
            _currentScaleMultiplier,
            targetMultiplier,
            Time.deltaTime * scaleSpeed);

        transform.localScale = _baseScale * _currentScaleMultiplier;

        // 触发/释放事件
        bool shouldTrigger = closestDist <= triggerDistance;
        if (shouldTrigger)
        {
            _isTriggered = true;
            // 等 scale 实际到达最大后才触发 OnTouched（误差 2%）
            if (!_eventFired && _currentScaleMultiplier >= triggeredScaleMultiplier * 0.98f)
            {
                _eventFired = true;
                OnTouched?.Invoke();
            }
        }
        else if (_isTriggered)
        {
            _isTriggered = false;
            _eventFired  = false;
            OnReleased?.Invoke();
        }
    }

    void FaceCamera()
    {
        if (_mainCamera == null) return;

        Vector3 dir = transform.position - _mainCamera.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(dir);
    }

    float GetClosestFingerDistance()
    {
        float dist = float.MaxValue;

        if (leftFingerTip != null)
            dist = Mathf.Min(dist, Vector3.Distance(transform.position, leftFingerTip.position));

        if (rightFingerTip != null)
            dist = Mathf.Min(dist, Vector3.Distance(transform.position, rightFingerTip.position));

        return dist;
    }

    float ComputeTargetMultiplier(float dist)
    {
        if (dist <= triggerDistance)
            return triggeredScaleMultiplier;

        if (dist >= approachDistance)
            return 1f;

        // approachDistance ~ triggerDistance 之间线性插值 1x -> approachScaleMultiplier
        // triggerDistance 边界处过渡到 triggeredScaleMultiplier 由 Lerp 平滑处理
        float t = 1f - Mathf.InverseLerp(triggerDistance, approachDistance, dist);
        return Mathf.Lerp(1f, approachScaleMultiplier, t);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1, 1, 0, 0.2f);
        Gizmos.DrawSphere(transform.position, approachDistance);
        Gizmos.color = new Color(1, 0, 0, 0.3f);
        Gizmos.DrawSphere(transform.position, triggerDistance);
    }
}
