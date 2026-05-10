using Fusion;
using UnityEngine;

/// <summary>
/// 独立于 VFX 的 Projectile 伤害触发体。
/// 按 Source → Target 和 travelDuration 沿路径移动，命中玩家才通过 CombatManager 上报伤害。
/// 未命中目标时只会在飞行结束后销毁，不会提前结算伤害。
/// </summary>
[RequireComponent(typeof(SphereCollider))]
[RequireComponent(typeof(Rigidbody))]
public class SpellTrigger : MonoBehaviour
{
    Vector3 _source;
    Vector3 _target;
    Vector3 _previousPosition;

    float _travelDuration;
    float _startTime;
    float _radius;

    int _damage;
    MyNetworkPlayer _casterPlayer;
    bool _hasHit;
    Rigidbody _rb;

    /// <summary>
    /// 生成并初始化一个沿 projectile 轨迹移动的伤害触发体。
    /// </summary>
    /// <param name="source">Projectile 起点。</param>
    /// <param name="target">Projectile 终点。</param>
    /// <param name="travelDuration">Projectile 视觉飞行时间。</param>
    /// <param name="damage">命中伤害值</param>
    /// <param name="casterPlayer">施法者玩家，用于避免打到自己</param>
    /// <param name="colliderRadius">SphereCollider 半径</param>
    public static SpellTrigger CreateProjectile(
        Vector3 source,
        Vector3 target,
        float travelDuration,
        int damage,
        MyNetworkPlayer casterPlayer,
        float colliderRadius = 0.15f)
    {
        var go = new GameObject("ProjectileDamageTrigger");
        go.transform.position = source;

        var rb           = go.AddComponent<Rigidbody>();
        rb.isKinematic   = true;
        rb.useGravity    = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        var col          = go.AddComponent<SphereCollider>();
        col.isTrigger    = true;
        col.radius       = colliderRadius;

        var trigger             = go.AddComponent<SpellTrigger>();
        trigger._source         = source;
        trigger._target         = target;
        trigger._previousPosition = source;
        trigger._travelDuration = Mathf.Max(0.01f, travelDuration);
        trigger._startTime      = Time.time;
        trigger._radius         = colliderRadius;
        trigger._damage         = damage;
        trigger._casterPlayer   = casterPlayer;
        trigger._rb             = rb;

        return trigger;
    }

    // ── Debug 可视化（Scene 视图可见）────────────────────────────────

    void OnDrawGizmos()
    {
        var col = GetComponent<SphereCollider>();
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, col != null ? col.radius : 0.15f);
    }

    void Awake()
    {
        _rb = GetComponent<Rigidbody>();
    }

    // ── 每个物理步按飞行时间推进，并沿本步路径做 Sweep 命中检测 ───────────────

    void FixedUpdate()
    {
        if (_hasHit) return;

        float elapsed = Time.time - _startTime;
        float t = Mathf.Clamp01(elapsed / _travelDuration);
        Vector3 nextPosition = Vector3.Lerp(_source, _target, t);

        CheckSegmentForHit(_previousPosition, nextPosition);
        if (_rb != null)
            _rb.MovePosition(nextPosition);
        else
            transform.position = nextPosition;

        _previousPosition = nextPosition;

        if (!_hasHit && t >= 1f)
        {
            Destroy(gameObject);
        }
    }

    // ── 碰撞检测 ──────────────────────────────────────────────────────

    void CheckSegmentForHit(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        if (delta.sqrMagnitude <= 0.000001f)
        {
            foreach (var col in Physics.OverlapSphere(to, _radius, ~0, QueryTriggerInteraction.Collide))
            {
                if (TryHit(col)) return;
            }
            return;
        }

        var hits = Physics.SphereCastAll(
            from,
            _radius,
            delta.normalized,
            delta.magnitude,
            ~0,
            QueryTriggerInteraction.Collide);

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (var hit in hits)
        {
            if (TryHit(hit.collider)) return;
        }
    }

    void OnTriggerEnter(Collider other)
    {
        TryHit(other);
    }

    bool TryHit(Collider other)
    {
        if (_hasHit) return false;

        if (!CombatTargeting.TryGetDamageTarget(other, _casterPlayer, out var netObj)) return false;

        _hasHit = true;
        CombatManager.ReportHit(netObj, _damage);
        Destroy(gameObject);
        return true;
    }
}
