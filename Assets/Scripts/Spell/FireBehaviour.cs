using UnityEngine;

/// <summary>
/// 激活条件：Wind 元素（hline/vline 系列轨迹）+ 手势 GunPoint（食指指向）
///
/// OnExecute()    → 球体吸附在食指指尖，显示沿食指方向的瞄准线
/// Update()       → 持续更新球位置与瞄准线；检测指尖向上速度，超阈值时发射
/// OnDeactivate() → 若未发射则销毁球体，隐藏瞄准线
/// </summary>
public class FireBehaviour : SpellBehaviour
{
    // ── 激活条件 ──────────────────────────────────────────────────
    public override MagicElement RequiredElement => MagicElement.Wind;
    public override HandPose TriggerPose => HandPose.GunPoint;

    // ── Inspector 参数 ────────────────────────────────────────────
    [Header("Projectile")]
    [SerializeField] GameObject projectilePrefab;

    [Header("Launch")]
    [Tooltip("指尖向上速度（m/s）超过此值时触发发射")]
    [SerializeField] float launchVelocityThreshold = 2.0f;
    [Tooltip("发射速度倍率")]
    [SerializeField] float launchSpeedMultiplier   = 10.0f;
    [Tooltip("速度平滑采样帧数")]
    [SerializeField] int   velocitySampleFrames    = 5;

    [Header("Aim Line")]
    [SerializeField] float aimLineLength = 3.0f;
    [SerializeField] float aimLineWidth  = 0.003f;
    [SerializeField] Color aimLineColor  = Color.yellow;

    // ── 内部状态 ──────────────────────────────────────────────────
    GameObject   m_Projectile;
    LineRenderer m_AimLine;
    Vector3[]    m_VelocitySamples;
    int          m_SampleIndex;
    Vector3      m_PrevTipPos;
    bool         m_PrevPosValid;

    // ── SpellBehaviour 实现 ───────────────────────────────────────

    protected override void OnExecute()
    {
        m_VelocitySamples = new Vector3[velocitySampleFrames];
        m_SampleIndex     = 0;
        m_PrevPosValid    = false;

        EnsureAimLine();
        m_AimLine.enabled = true;
        SpawnProjectile();
    }

    public override void OnDeactivate()
    {
        if (m_AimLine != null)
            m_AimLine.enabled = false;
        DestroyProjectile();
    }

    // ── Update ────────────────────────────────────────────────────

    void Update()
    {
        if (m_Projectile == null || handInput == null) return;

        var tip      = handInput.GetJointPosition(HandJoint.IndexTip);
        var proximal = handInput.GetJointPosition(HandJoint.IndexProximal);
        if (tip == null || proximal == null) return;

        Vector3 fingerDir = (tip.position - proximal.position).normalized;

        m_AimLine.SetPosition(0, tip.position);
        m_AimLine.SetPosition(1, tip.position + fingerDir * aimLineLength);

        if (m_PrevPosValid)
        {
            Vector3 frameVel = (tip.position - m_PrevTipPos) / Time.deltaTime;
            m_VelocitySamples[m_SampleIndex % velocitySampleFrames] = frameVel;
            m_SampleIndex++;

            if (GetSmoothedVelocity().y >= launchVelocityThreshold)
            {
                Launch(fingerDir);
                return;
            }
        }

        m_PrevTipPos   = tip.position;
        m_PrevPosValid = true;
    }

    // ── 内部方法 ──────────────────────────────────────────────────

    void SpawnProjectile()
    {
        var tip = handInput.GetJointPosition(HandJoint.IndexTip);
        if (tip == null || projectilePrefab == null) return;

        // 使用 Runner.Spawn 保证网络同步（若在联网模式下）
        if (handInput.Runner != null && handInput.Runner.IsRunning)
        {
            m_Projectile = handInput.Runner.Spawn(
                projectilePrefab,
                tip.position,
                Quaternion.identity,
                handInput.Object.InputAuthority
            ).gameObject;
        }
        else
        {
            m_Projectile = Instantiate(projectilePrefab, tip.position, Quaternion.identity, tip);
        }

        var rb = m_Projectile.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;
    }

    void Launch(Vector3 direction)
    {
        if (m_AimLine != null) m_AimLine.enabled = false;
        m_Projectile.transform.SetParent(null);
        var rb = m_Projectile.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic    = false;
            rb.linearVelocity = direction * launchSpeedMultiplier;
        }
        m_Projectile = null;
    }

    void DestroyProjectile()
    {
        if (m_Projectile == null) return;
        Destroy(m_Projectile);
        m_Projectile = null;
    }

    Vector3 GetSmoothedVelocity()
    {
        int count = Mathf.Min(m_SampleIndex, velocitySampleFrames);
        if (count == 0) return Vector3.zero;
        Vector3 sum = Vector3.zero;
        for (int i = 0; i < count; i++) sum += m_VelocitySamples[i];
        return sum / count;
    }

    void EnsureAimLine()
    {
        if (m_AimLine != null) return;
        var go = new GameObject("AimLine");
        go.transform.SetParent(transform);
        m_AimLine = go.AddComponent<LineRenderer>();
        m_AimLine.positionCount = 2;
        m_AimLine.startWidth    = aimLineWidth;
        m_AimLine.endWidth      = aimLineWidth * 0.2f;
        m_AimLine.material      = new Material(Shader.Find("Sprites/Default"));
        m_AimLine.startColor    = aimLineColor;
        m_AimLine.endColor      = new Color(aimLineColor.r, aimLineColor.g, aimLineColor.b, 0f);
        m_AimLine.useWorldSpace = true;
    }
}
