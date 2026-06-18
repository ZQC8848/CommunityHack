using UnityEngine;

/// <summary>
/// Attach to any GameObject to loop a corkscrew motion:
/// spin + rise/fall + small orbit, then return to the starting pose each cycle.
/// </summary>
public class CorckScrewSpin : MonoBehaviour
{
    [Header("Timing")]
    [Min(0.01f)] public float cycleDuration = 3f;
    [Range(0f, 1f)] public float phaseOffset = 0f;

    [Header("Corkscrew Shape")]
    [Min(1)] public int rotationTurns = 3;
    public float verticalTravel = 0.75f;
    public float spiralRadius = 0.6f;
    public Vector3 spinAxis = Vector3.up;

    Vector3 _initialPosition;
    Quaternion _initialRotation;
    Vector3 _axis;
    Vector3 _orbitRight;
    Vector3 _orbitForward;

    void Awake()
    {
        CaptureInitialPose();
        CacheAxes();
    }

    void CaptureInitialPose()
    {
        _initialPosition = transform.position;
        _initialRotation = transform.rotation;
    }

    void CacheAxes()
    {
        _axis = spinAxis.sqrMagnitude > 0.0001f ? spinAxis.normalized : Vector3.up;

        _orbitRight = Vector3.Cross(_axis, Vector3.up);
        if (_orbitRight.sqrMagnitude < 0.0001f)
            _orbitRight = Vector3.Cross(_axis, Vector3.forward);
        _orbitRight.Normalize();

        _orbitForward = Vector3.Cross(_orbitRight, _axis).normalized;
    }

    void Update()
    {
        if (cycleDuration <= 0f)
            return;

        float t = (Time.time / cycleDuration + phaseOffset) % 1f;
        float radians = t * rotationTurns * Mathf.PI * 2f;
        float verticalOffset = Mathf.Sin(t * Mathf.PI * 2f) * verticalTravel;

        Vector3 offset =
            _axis * verticalOffset
            + _orbitRight * (Mathf.Cos(radians) * spiralRadius)
            + _orbitForward * (Mathf.Sin(radians) * spiralRadius);

        transform.SetPositionAndRotation(
            _initialPosition + offset,
            _initialRotation * Quaternion.AngleAxis(t * rotationTurns * 360f, _axis));
    }

    void OnValidate()
    {
        CacheAxes();
    }
}
