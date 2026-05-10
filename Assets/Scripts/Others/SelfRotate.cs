using UnityEngine;

namespace Others
{
    public class SelfRotate : MonoBehaviour
    {
        [Header("Rotation")]
        [SerializeField] Vector3 axis = Vector3.up;
        [SerializeField] float speedDegreesPerSecond = 90f;
        [SerializeField] Space rotationSpace = Space.Self;

        void Update()
        {
            if (axis.sqrMagnitude < 0.0001f || Mathf.Approximately(speedDegreesPerSecond, 0f))
                return;

            transform.Rotate(axis.normalized, speedDegreesPerSecond * Time.deltaTime, rotationSpace);
        }
    }
}
