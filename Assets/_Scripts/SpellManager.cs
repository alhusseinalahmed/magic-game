using UnityEngine;
using UnityEngine.InputSystem;

public class SpellManager : MonoBehaviour
{
    [Header("Spell Loadout (Slots 1 to 9)")]
    public SpellBase[] spellSlots = new SpellBase[9];
    public int startingSlot = 0; // 0 = Key 1 (Cleave)

    [Header("Hotbar HUD")]
    public bool showHotbarHUD = true;

    private int activeSlotIndex = -1;
    public SpellBase ActiveSpell => (activeSlotIndex >= 0 && activeSlotIndex < spellSlots.Length)
        ? spellSlots[activeSlotIndex]
        : null;

    private GUIStyle slotBoxStyle;
    private GUIStyle labelStyle;
    private GUIStyle keyStyle;
    private Texture2D whiteTex;

    private void Start()
    {
        EquipSlot(startingSlot);
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (kb != null)
        {
            HandleNumberKeys(kb);

            if (kb.escapeKey.wasPressedThisFrame && ActiveSpell != null)
                ActiveSpell.OnSpellCancelled();
        }

        if (mouse != null && ActiveSpell != null)
        {
            if (mouse.rightButton.wasPressedThisFrame)
                ActiveSpell.OnSpellPressed();
            else if (mouse.rightButton.isPressed)
                ActiveSpell.OnSpellHeld();
            else if (mouse.rightButton.wasReleasedThisFrame)
                ActiveSpell.OnSpellReleased();
        }
    }

    private void HandleNumberKeys(Keyboard kb)
    {
        if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) EquipSlot(0);
        else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) EquipSlot(1);
        else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) EquipSlot(2);
        else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) EquipSlot(3);
        else if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) EquipSlot(4);
        else if (kb.digit6Key.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame) EquipSlot(5);
        else if (kb.digit7Key.wasPressedThisFrame || kb.numpad7Key.wasPressedThisFrame) EquipSlot(6);
        else if (kb.digit8Key.wasPressedThisFrame || kb.numpad8Key.wasPressedThisFrame) EquipSlot(7);
        else if (kb.digit9Key.wasPressedThisFrame || kb.numpad9Key.wasPressedThisFrame) EquipSlot(8);
    }

    public void EquipSlot(int index)
    {
        if (index < 0 || index >= spellSlots.Length) return;
        if (index == activeSlotIndex) return;

        bool isSwitch = activeSlotIndex >= 0;
        if (ActiveSpell != null)
            ActiveSpell.OnUnequip();

        activeSlotIndex = index;

        if (ActiveSpell != null)
        {
            ActiveSpell.OnEquip();
            if (isSwitch)
                AnimeAudioManager.PlaySpellEquip(index);
        }
    }

    private void OnGUI()
    {
        if (!showHotbarHUD) return;

        if (whiteTex == null)
        {
            whiteTex = new Texture2D(1, 1);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();
        }

        if (slotBoxStyle == null)
        {
            slotBoxStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = 12
            };
            labelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = 11
            };
            keyStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.UpperLeft,
                fontStyle = FontStyle.Bold,
                fontSize = 10
            };
        }

        float slotSize = 58f;
        float spacing = 8f;
        int totalSlots = 9;
        float totalWidth = (slotSize * totalSlots) + (spacing * (totalSlots - 1));
        float startX = (Screen.width - totalWidth) * 0.5f;
        float startY = Screen.height - slotSize - 18f;

        for (int i = 0; i < totalSlots; i++)
        {
            Rect rect = new Rect(startX + i * (slotSize + spacing), startY, slotSize, slotSize);
            SpellBase spell = i < spellSlots.Length ? spellSlots[i] : null;
            bool isSelected = (i == activeSlotIndex);

            // Background
            GUI.color = isSelected
                ? new Color(0.15f, 0.15f, 0.18f, 0.92f)
                : new Color(0.06f, 0.06f, 0.08f, 0.65f);
            GUI.DrawTexture(rect, whiteTex);

            // Border highlight for active spell
            if (isSelected)
            {
                Color accent = spell != null ? spell.hudAccentColor : Color.white;
                GUI.color = accent;
                GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 3f), whiteTex);
                GUI.DrawTexture(new Rect(rect.x, rect.yMax - 3f, rect.width, 3f), whiteTex);
                GUI.DrawTexture(new Rect(rect.x, rect.y, 3f, rect.height), whiteTex);
                GUI.DrawTexture(new Rect(rect.xMax - 3f, rect.y, 3f, rect.height), whiteTex);
            }

            // Cooldown fill overlay
            if (spell != null && spell.IsOnCooldown)
            {
                float cdHeight = rect.height * spell.CooldownNormalized;
                GUI.color = new Color(0f, 0f, 0f, 0.65f);
                GUI.DrawTexture(new Rect(rect.x, rect.yMax - cdHeight, rect.width, cdHeight), whiteTex);
            }

            // Slot number (1-9)
            GUI.color = isSelected ? Color.white : new Color(0.75f, 0.75f, 0.75f, 0.85f);
            GUI.Label(new Rect(rect.x + 5f, rect.y + 3f, 20f, 18f), (i + 1).ToString(), keyStyle);

            // Spell name
            if (spell != null)
            {
                GUI.color = isSelected ? spell.hudAccentColor : new Color(0.85f, 0.85f, 0.85f, 0.9f);
                GUI.Label(new Rect(rect.x + 3f, rect.y + 18f, rect.width - 6f, 34f), spell.spellName, labelStyle);
            }
        }

        GUI.color = Color.white;
    }
}