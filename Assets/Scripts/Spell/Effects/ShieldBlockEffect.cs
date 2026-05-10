using UnityEngine;

/// <summary>
/// Shield combat effect. Enables blocking on the casting player while Shield is active.
/// </summary>
public class ShieldBlockEffect : MonoBehaviour, ISpellEffect
{
    [Header("Block")]
    [SerializeField, Range(0f, 1f)] float blockedDamageMultiplier = 0f;

    MyNetworkPlayer _player;

    public void OnSpellActivate(SpellPayload payload)
    {
        DeactivateInternal();

        _player = CombatTargeting.GetCasterPlayer(payload.HandInput);
        if (_player == null)
        {
            Debug.LogWarning("[ShieldBlockEffect] No MyNetworkPlayer found for caster.");
            return;
        }

        _player.SetBlocking(true, blockedDamageMultiplier);
    }

    public void OnSpellUpdate(SpellPayload payload) { }

    public void OnSpellDeactivate()
    {
        DeactivateInternal();
    }

    void OnDisable()
    {
        DeactivateInternal();
    }

    void DeactivateInternal()
    {
        if (_player != null)
            _player.SetBlocking(false);

        _player = null;
    }
}
