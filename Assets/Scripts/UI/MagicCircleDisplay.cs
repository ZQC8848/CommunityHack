using UnityEngine;

/// <summary>
/// Trail 识别成功后，根据元素类型在世界空间显示对应的魔法阵。
///
/// 显示时机：MagicManager 调用 Show()
/// 隐藏时机：MagicManager 调用 Hide()，播放 "Close" 动画后销毁实例
/// </summary>
public class MagicCircleDisplay : MonoBehaviour
{
    [Header("元素法阵预制体（按元素对应赋值）")]
    [SerializeField] GameObject firePrefab;
    [SerializeField] GameObject windPrefab;
    [SerializeField] GameObject waterPrefab;
    [SerializeField] GameObject earthPrefab;

    [Header("尺寸倍率（调整魔法阵相对于 trail 尺度的大小）")]
    [SerializeField] float scaleMultiplier = 1.5f;

    [Header("最小/最大显示尺寸限制（世界单位）")]
    [SerializeField] float minScale = 0.1f;
    [SerializeField] float maxScale = 2.0f;

    [Header("Close 动画播放完毕后的销毁延迟（秒）")]
    [SerializeField] float closeAnimDuration = 1.0f;

    // ── 运行时 ────────────────────────────────────────────────────
    GameObject   _circle;
    MagicElement _currentElement = MagicElement.Unknown;

    // ── 公开接口 ──────────────────────────────────────────────────

    public void Show(TrailResult trail)
    {
        GameObject prefab = GetPrefabForElement(trail.element);
        if (prefab == null)
        {
            Debug.LogWarning($"[MagicCircleDisplay] 元素 {trail.element} 未配置预制体，跳过显示。");
            return;
        }

        EnsureCircle(prefab, trail.element);

        _circle.transform.position   = trail.worldCenter;
        _circle.transform.rotation   = Quaternion.FromToRotation(Vector3.up,
            trail.worldCenter.normalized != Vector3.zero ? Vector3.up : Vector3.up);

        float scale = Mathf.Clamp(trail.worldScale * scaleMultiplier, minScale, maxScale);
        _circle.transform.localScale = Vector3.one * scale;

        _circle.SetActive(true);

        Debug.Log($"[MagicCircleDisplay] 显示 {trail.element} 法阵  pos={trail.worldCenter}  scale={scale:F2}");
    }

    /// <summary>
    /// 播放 "Close" 动画后销毁魔法阵实例。
    /// 若法阵 Prefab 上无 Animator，则直接销毁。
    /// </summary>
    public void Hide()
    {
        if (_circle == null) return;

        var anim = _circle.GetComponentInChildren<Animator>();
        if (anim != null)
            anim.SetTrigger("Close");

        Destroy(_circle, closeAnimDuration);
        _circle          = null;
        _currentElement  = MagicElement.Unknown;

        Debug.Log("[MagicCircleDisplay] 关闭魔法阵（Close 动画）");
    }

    // ── 内部 ──────────────────────────────────────────────────────

    void EnsureCircle(GameObject prefab, MagicElement element)
    {
        if (_circle != null && element != _currentElement)
        {
            // 元素切换：直接销毁旧实例（不播放关闭动画，立即替换）
            Destroy(_circle);
            _circle = null;
        }

        if (_circle == null)
        {
            _circle = Instantiate(prefab, transform);
            _circle.SetActive(false);
            _currentElement = element;
        }
    }

    GameObject GetPrefabForElement(MagicElement element)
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
