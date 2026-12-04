using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerEnergy), typeof(PlayerHealth))]
public class PlayerHealingAbility : MonoBehaviour
{
    [Min(1)] public int healAmountPerTick = 1;
    [Min(0.01f)] public float healTickInterval = 0.2f;
    [Min(0.01f)] public float healDuration = 10f;

    private PlayerEnergy energy;
    private PlayerHealth health;
    private PlayerBerserkAbility berserk;
    private PlayerControlLock controlLock;
    private PlayerCapabilities capabilities;
    private Coroutine routine;

    public bool IsHealing => routine != null;
    public bool IsAvailable => capabilities != null &&
        capabilities.Has(PlayerCapability.Energy | PlayerCapability.Healing);

    private void Awake()
    {
        energy = GetComponent<PlayerEnergy>();
        health = GetComponent<PlayerHealth>();
        berserk = GetComponent<PlayerBerserkAbility>();
        controlLock = GetComponent<PlayerControlLock>();
    }

    private void OnEnable()
    {
        health.Died += CancelHealing;
        BindCapabilities();
    }

    private void Start() => BindCapabilities();

    private void BindCapabilities()
    {
        PlayerCapabilities source = GameStateManager.Instance != null
            ? GameStateManager.Instance.Capabilities : null;
        if (capabilities != source)
        {
            if (capabilities != null)
                capabilities.Changed -= OnCapabilitiesChanged;
            capabilities = source;
            if (capabilities != null)
                capabilities.Changed += OnCapabilitiesChanged;
        }
        if (!IsAvailable)
            CancelHealing();
    }

    private void OnCapabilitiesChanged(PlayerCapability available)
    {
        if (!IsAvailable)
            CancelHealing();
    }

    private void OnDisable()
    {
        if (health != null)
            health.Died -= CancelHealing;
        if (capabilities != null)
            capabilities.Changed -= OnCapabilitiesChanged;
        capabilities = null;
        CancelHealing();
    }

    public void OnHeal(InputAction.CallbackContext context)
    {
        if (context.started)
            TryStartHealing();
    }

    public bool TryStartHealing()
    {
        if (!isActiveAndEnabled || !IsAvailable || IsHealing || health.IsDead ||
            (controlLock != null && controlLock.IsInputLocked) ||
            (berserk != null && berserk.IsActive) ||
            health.CurrentHealth >= health.MaxHealth ||
            healAmountPerTick <= 0 || healTickInterval <= 0f || healDuration <= 0f)
            return false;

        if (!energy.TryConsumeCharge())
            return false;

        routine = StartCoroutine(HealRoutine(healAmountPerTick, healTickInterval, healDuration));
        return true;
    }

    private IEnumerator HealRoutine(int amount, float interval, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration && !health.IsDead && IsAvailable)
        {
            health.Heal(amount);
            yield return new WaitForSeconds(interval);
            elapsed += interval;
        }
        routine = null;
    }

    public void CancelHealing()
    {
        if (routine == null)
            return;
        StopCoroutine(routine);
        routine = null;
    }
}
