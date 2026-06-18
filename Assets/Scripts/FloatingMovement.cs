using UnityEngine;

public class FloatingMovement : MonoBehaviour
{
    [SerializeField] private float speed = 2f;

    [SerializeField] private float minY = -0.085f;
    [SerializeField] private float maxY = 0f;

    void Update()
    {
        // Converts sine wave from -1..1 into 0..1
        float t = (Mathf.Sin(Time.time * speed) + 1f) / 2f;

        // Smoothly move between minY and maxY
        float newY = Mathf.Lerp(minY, maxY, t);

        Vector3 pos = transform.localPosition;
        pos.y = newY;
        transform.localPosition = pos;
    }
}