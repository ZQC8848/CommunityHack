using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 幽灵手序列播放器：Inspector 里配置多个 HandPoseSnapshot，
/// 通过 Show/Hide/Next/ShowAt 控制显示。
/// </summary>
public class GhostHandPosePlayer : MonoBehaviour
{
    [SerializeField] HandPoseSnapshot[] snapshots;
    [SerializeField] Animator animator;

    int _currentIndex = -1;
    Dictionary<string, Transform> _boneMap;

    void Awake()
    {
        BuildBoneMap();
        gameObject.SetActive(false);
    }

    // ── 公开接口 ──────────────────────────────────────────────────────

    public void Show()   => gameObject.SetActive(true);
    public void Hide()   => gameObject.SetActive(false);

    public void Next()
    {
        int next = _currentIndex + 1;
        if (next >= snapshots.Length)
        {
            Debug.Log("[GhostHandPosePlayer] 已是最后一个姿态");
            return;
        }
        ShowAt(next);
    }

    public void ShowAt(int index)
    {
        if (index < 0 || index >= snapshots.Length)
        {
            Debug.LogWarning($"[GhostHandPosePlayer] index {index} 超出范围");
            return;
        }

        _currentIndex = index;
        ApplyPose(snapshots[index]);
        gameObject.SetActive(true);
        animator?.SetTrigger(snapshots[index].name);

        Debug.Log($"[GhostHandPosePlayer] 显示姿态 [{index}]: {snapshots[index].name}");
    }

    // ── 内部 ──────────────────────────────────────────────────────────

    void BuildBoneMap()
    {
        _boneMap = new Dictionary<string, Transform>();
        foreach (var t in GetComponentsInChildren<Transform>(true))
            _boneMap[t.name] = t;
    }

    void ApplyPose(HandPoseSnapshot snapshot)
    {
        if (snapshot == null) return;
        foreach (var bp in snapshot.bones)
            if (_boneMap.TryGetValue(bp.boneName, out var bone))
                bone.localRotation = bp.localRotation;
    }
}
