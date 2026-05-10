using System;
using UnityEngine;

[CreateAssetMenu(menuName = "HandGesture/Hand Pose Snapshot", fileName = "NewHandPoseSnapshot")]
public class HandPoseSnapshot : ScriptableObject
{
    [Serializable]
    public struct BonePose
    {
        public string     boneName;
        public Quaternion localRotation;
    }

    public BonePose[] bones;
}
