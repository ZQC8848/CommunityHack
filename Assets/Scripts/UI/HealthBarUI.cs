using System.Collections;
using Fusion;
using UnityEngine;
using UnityEngine.UI;

public class HealthBarUI : MonoBehaviour
{
    public enum HealthBarType { LocalPlayer, NetworkPlayer, NPC }

    [SerializeField] HealthBarType barType = HealthBarType.NetworkPlayer;
    [SerializeField] Image fillImage;
    [SerializeField] float lerpSpeed = 4f;

    static readonly Color FullColor = Color.green;
    static readonly Color EmptyColor = Color.red;

    MyNetworkPlayer _player;
    float _displayFill = 1f;

    void Awake()
    {
        _player = GetComponentInParent<MyNetworkPlayer>();
        if (_player == null)
            StartCoroutine(FindLocalPlayerRoutine());
    }

    IEnumerator FindLocalPlayerRoutine()
    {
        while (_player == null)
        {
            foreach (var p in FindObjectsByType<MyNetworkPlayer>(FindObjectsSortMode.None))
            {
                if (p.Object != null && p.Object.HasInputAuthority)
                {
                    _player = p;
                    break;
                }
            }
            if (_player == null)
                yield return new WaitForSeconds(1f);
        }
    }

    void Update()
    {
        if (_player == null)        { Debug.LogWarning("[HealthBarUI] _player is null");        return; }
        if (_player.Object == null) { Debug.LogWarning("[HealthBarUI] _player.Object is null"); return; }
        if (barType == HealthBarType.NetworkPlayer && _player.Object.HasInputAuthority)
        {
            gameObject.SetActive(false);
            return;
        }

        UpdateFill();
        if (barType != HealthBarType.LocalPlayer)
        {
            FaceCamera();
        }
        
    }

    void UpdateFill()
    {
        if (fillImage == null) return;

        float targetFill = Mathf.Clamp01((float)_player.HP / MyNetworkPlayer.MAX_HP);
        _displayFill = Mathf.Lerp(_displayFill, targetFill, Time.deltaTime * lerpSpeed);

        var rt = fillImage.rectTransform;
        rt.anchorMax = new Vector2(_displayFill, 1f);
        rt.offsetMax = Vector2.zero;

        fillImage.color = Color.Lerp(EmptyColor, FullColor, _displayFill);
    }

    void FaceCamera()
    {
        var cam = Camera.main;
        if (cam == null) return;
        transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
    }
}
