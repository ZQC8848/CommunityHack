using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class NPCDummy : MonoBehaviour
{
    [SerializeField] int maxHP = 100;
    [SerializeField] int damagePerHit = 10;
    [SerializeField] Image fillImage;
    [SerializeField] Transform healthBarRoot;
    [SerializeField] Transform pivot;
    [SerializeField] float fallSpeed = 180f;

    int _hp;
    bool _dead;

    void Start()
    {
        _hp = maxHP;
        Debug.Log($"[NPCDummy] Start on [{gameObject.name}] maxHP={maxHP} fillImage={fillImage} healthBarRoot={healthBarRoot}");
        UpdateBar();
    }

    void Update()
    {
        FaceCamera();
    }

    void OnTriggerEnter(Collider other)
    {
        Debug.Log($"[NPCDummy] OnTriggerEnter: {other.name} hasSpellTrigger={other.GetComponent<SpellTrigger>() != null}");
        if (other.GetComponent<SpellTrigger>() == null) return;
        TakeDamage(damagePerHit);
    }

    public void TakeDamage(int damage)
    {
        if (_dead || _hp <= 0) return;
        _hp = Mathf.Max(0, _hp - damage);
        Debug.Log($"[NPCDummy] 受到伤害 {damage}，剩余 HP={_hp}");
        UpdateBar();
        if (_hp <= 0) StartCoroutine(FallAndReset());
    }

    IEnumerator FallAndReset()
    {
        _dead = true;
        Transform t = pivot != null ? pivot : transform;

        // 倒下
        float current = t.localEulerAngles.x;
        if (current > 180f) current -= 360f;
        float target = -79.7f;
        while (current > target)
        {
            current -= fallSpeed * Time.deltaTime;
            if (current < target) current = target;
            t.localEulerAngles = new Vector3(current, t.localEulerAngles.y, t.localEulerAngles.z);
            yield return null;
        }

        // 等待7秒
        yield return new WaitForSeconds(7f);

        // 复原旋转
        float origin = 0f;
        while (current < origin)
        {
            current += fallSpeed * Time.deltaTime;
            if (current > origin) current = origin;
            t.localEulerAngles = new Vector3(current, t.localEulerAngles.y, t.localEulerAngles.z);
            yield return null;
        }

        // 复原血量
        _hp = maxHP;
        _dead = false;
        UpdateBar();
    }

    void UpdateBar()
    {
        if (fillImage == null) { Debug.LogWarning($"[NPCDummy] fillImage is NULL on [{gameObject.name}]"); return; }
        float fill = Mathf.Clamp01((float)_hp / maxHP);
        var rt = fillImage.rectTransform;
        rt.anchorMax = new Vector2(fill, 1f);
        rt.offsetMax = Vector2.zero;
        Debug.Log($"[NPCDummy] UpdateBar: HP={_hp}/{maxHP} fill={fill:F2} anchorMax={rt.anchorMax}");
    }

    void FaceCamera()
    {
        if (healthBarRoot == null) return;
        var cam = Camera.main;
        if (cam == null) return;
        healthBarRoot.rotation = Quaternion.LookRotation(
            healthBarRoot.position - cam.transform.position);
    }
}
