using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// 标定工具：在 Inspector 右键组件 → "Capture Snapshot" 截当前帧手部骨骼旋转。
/// 挂在 Right Hand Tracking 节点上，标定完成后禁用即可。
/// </summary>
public class HandPoseRecorder : MonoBehaviour
{
    [SerializeField] HandPoseSnapshot targetSnapshot;

    [ContextMenu("Capture Snapshot")]
    public void Capture()
    {
        if (targetSnapshot == null)
        {
            Debug.LogWarning("[HandPoseRecorder] targetSnapshot 未赋值");
            return;
        }

        var bones = GetComponentsInChildren<Transform>(true);
        var poses = new HandPoseSnapshot.BonePose[bones.Length];

        for (int i = 0; i < bones.Length; i++)
        {
            poses[i] = new HandPoseSnapshot.BonePose
            {
                boneName      = bones[i].name,
                localRotation = bones[i].localRotation,
            };
        }

        targetSnapshot.bones = poses;

#if UNITY_EDITOR
        EditorUtility.SetDirty(targetSnapshot);
        AssetDatabase.SaveAssets();
        Debug.Log($"[HandPoseRecorder] 快照已保存：{poses.Length} 根骨骼 → {targetSnapshot.name}");
#endif
    }
}
