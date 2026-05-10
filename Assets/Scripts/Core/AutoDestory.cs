using UnityEngine;

public class AutoDestory : MonoBehaviour
{
    [SerializeField, Min(0f)] private float destroyAfterSeconds = 2f;

    void Start()
    {
        Destroy(gameObject, destroyAfterSeconds);
    }
}
