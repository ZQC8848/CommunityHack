using System.Collections;
using UnityEngine;

/// <summary>
/// 挂到所有候选物体上。游戏开始时及每隔 1 秒，找出距离 Main Camera
/// 最近的那个并设为 active，其余 SetActive(false)。
/// </summary>
public class NearestActive : MonoBehaviour
{
    [Tooltip("检测间隔（秒）")]
    [SerializeField] float interval = 1f;

    static NearestActive[] _all;
    static bool            _initialized;

    void Start()
    {
        // 含非激活对象一起收集，确保后续轮询能重新激活被关闭的物体
        _all         = FindObjectsByType<NearestActive>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _initialized = true;

        Evaluate();
        StartCoroutine(RepeatEvaluate());
    }

    void OnDestroy()
    {
        _initialized = false;
    }

    IEnumerator RepeatEvaluate()
    {
        WaitForSeconds wait = new WaitForSeconds(interval);
        while (true)
        {
            yield return wait;
            Evaluate();
        }
    }

    static void Evaluate()
    {
        if (!_initialized || _all == null) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        NearestActive nearest = null;
        float         minDist = float.MaxValue;

        foreach (NearestActive obj in _all)
        {
            if (obj == null) continue;
            float dist = Vector3.Distance(obj.transform.position, cam.transform.position);
            if (dist < minDist)
            {
                minDist = dist;
                nearest = obj;
            }
        }

        foreach (NearestActive obj in _all)
        {
            if (obj != null)
                obj.gameObject.SetActive(obj == nearest);
        }
    }
}
