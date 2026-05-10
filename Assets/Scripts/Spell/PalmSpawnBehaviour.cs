using UnityEngine;

/// <summary>
/// 激活条件：Fire 元素（circle/spiral 系列轨迹）+ 手势 PalmOpen（张开手掌）
///
/// OnExecute()    → 掌心生成投射物并跟随手部
/// Update()       → 持续检测手部平滑速度，超过阈值时自动投掷
/// OnDeactivate() → 若未投出则销毁投射物
/// </summary>
public class PalmSpawnBehaviour : SpellBehaviour
{
    // ── 激活条件 ──────────────────────────────────────────────────
    public override MagicElement RequiredElement => MagicElement.Fire;
    public override HandPose TriggerPose => HandPose.PalmOpen;

    // ── Inspector 参数 ────────────────────────────────────────────
    [Header("Projectile")]
    [SerializeField] GameObject projectilePrefab;
    [SerializeField] float palmOffset = -0.05f;

    [Header("Throw")]
    [Tooltip("手部速度（m/s）超过此值时自动投掷")]
    [SerializeField] float throwVelocityThreshold = 1.5f;
    [Tooltip("投掷速度倍率")]
    [SerializeField] float throwForceMultiplier = 1f;
    [Tooltip("速度平滑采样帧数")]
    [SerializeField] int velocitySampleFrames = 5;

    // ── 内部状态 ──────────────────────────────────────────────────
    GameObject spawnedProjectile;
    Vector3[]  velocitySamples;
    int        sampleIndex;
    Vector3    prevPalmPosition;
    bool       prevPositionValid;

    // ── SpellBehaviour 实现 ───────────────────────────────────────

    protected override void OnExecute()
    {
        velocitySamples   = new Vector3[velocitySampleFrames];
        sampleIndex       = 0;
        prevPositionValid = false;
        SpawnProjectile();
    }

    public override void OnDeactivate()
    {
        DestroyProjectile();
    }

    // ── Update ────────────────────────────────────────────────────

    void Update()
    {
        if (spawnedProjectile == null || handInput == null) return;

        var palm = handInput.GetJointPosition(HandJoint.Palm);
        if (palm == null) return;

        if (prevPositionValid)
        {
            velocitySamples[sampleIndex % velocitySampleFrames] =
                (palm.position - prevPalmPosition) / Time.deltaTime;
            sampleIndex++;

            if (GetSmoothedVelocity().magnitude >= throwVelocityThreshold)
            {
                ThrowProjectile(GetSmoothedVelocity());
                return;
            }
        }

        prevPalmPosition  = palm.position;
        prevPositionValid = true;
    }

    // ── 内部方法 ──────────────────────────────────────────────────

    void SpawnProjectile()
    {
        if (projectilePrefab == null)
        {
            Debug.LogError("[PalmSpawnBehaviour] projectilePrefab 未赋值！");
            return;
        }

        var palm = handInput.GetJointPosition(HandJoint.Palm);
        if (palm == null) return;

        Vector3    spawnPos = palm.position + palm.up * palmOffset;

        // 使用 Runner.Spawn 保证网络同步（若在联网模式下）
        if (handInput.Runner != null && handInput.Runner.IsRunning)
        {
            spawnedProjectile = handInput.Runner.Spawn(
                projectilePrefab,
                spawnPos,
                Quaternion.identity,
                handInput.Object.InputAuthority
            ).gameObject;
        }
        else
        {
            spawnedProjectile = Instantiate(projectilePrefab, spawnPos, Quaternion.identity, palm);
        }

        var rb = spawnedProjectile.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;
    }

    void ThrowProjectile(Vector3 velocity)
    {
        spawnedProjectile.transform.SetParent(null);
        var rb = spawnedProjectile.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic    = false;
            rb.linearVelocity = velocity * throwForceMultiplier;
        }
        spawnedProjectile = null;
    }

    void DestroyProjectile()
    {
        if (spawnedProjectile == null) return;
        Destroy(spawnedProjectile);
        spawnedProjectile = null;
    }

    Vector3 GetSmoothedVelocity()
    {
        int count = Mathf.Min(sampleIndex, velocitySampleFrames);
        if (count == 0) return Vector3.zero;
        Vector3 sum = Vector3.zero;
        for (int i = 0; i < count; i++) sum += velocitySamples[i];
        return sum / count;
    }
}
