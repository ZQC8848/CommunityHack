using UnityEngine;

public class HitBoxGizmo : MonoBehaviour
{
    void OnDrawGizmos()
    {
        var col = GetComponent<CapsuleCollider>();
        if (col == null) return;

        Gizmos.color = new Color(0f, 1f, 0f, 0.8f);

        Vector3 center     = transform.TransformPoint(col.center);
        float   radius     = col.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z);
        float   halfHeight = Mathf.Max(0f, col.height * 0.5f * transform.lossyScale.y - radius);
        Vector3 top        = center + transform.up * halfHeight;
        Vector3 bottom     = center - transform.up * halfHeight;

        Gizmos.DrawWireSphere(top,    radius);
        Gizmos.DrawWireSphere(bottom, radius);
        Gizmos.DrawLine(top    + transform.right   * radius, bottom + transform.right   * radius);
        Gizmos.DrawLine(top    - transform.right   * radius, bottom - transform.right   * radius);
        Gizmos.DrawLine(top    + transform.forward * radius, bottom + transform.forward * radius);
        Gizmos.DrawLine(top    - transform.forward * radius, bottom - transform.forward * radius);
    }
}
