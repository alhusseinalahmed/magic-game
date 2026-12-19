using UnityEngine;

public abstract class SpellBase : MonoBehaviour
{
    [Header("Spell Info")]
    public string spellName = "New Spell";
    public Color hudAccentColor = Color.white;
    public float cooldown = 0.25f;

    protected float cooldownTimer;
    public bool IsOnCooldown => cooldownTimer > 0f;
    public float CooldownRemaining => Mathf.Max(0f, cooldownTimer);
    public float CooldownNormalized => cooldown > 0f ? Mathf.Clamp01(cooldownTimer / cooldown) : 0f;

    public void ResetCooldown()
    {
        cooldownTimer = 0f;
    }

    protected virtual void Update()
    {
        if (cooldownTimer > 0f)
            cooldownTimer -= Time.unscaledDeltaTime;
    }

    public virtual void OnEquip() { }
    public virtual void OnUnequip() { }

    public virtual void OnSpellPressed() { }
    public virtual void OnSpellHeld() { }
    public virtual void OnSpellReleased() { }
    public virtual void OnSpellCancelled() { }
}