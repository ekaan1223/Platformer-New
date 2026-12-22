using UnityEngine;    // gives us access to Unity classes (MonoBehaviour, Debug, etc.)
using UnityEngine.UI; // gives us Image

// HEALTH BAR UI
// Shows the player's health as a bar on the screen. It is on the PF_UI_HealthBar prefab, inside PF_Player.
// It only listens to the player's Damageable: the Damageable knows nothing about this script.
//
// CHANGING THE PICTURES: open PF_UI_HealthBar and drag a new sprite into the "Source Image" of
// HealthBarFrame, HealthBarFill or HealthBarBack. Or replace the image file in Assets/UI/Hud, keeping its name.

public class HealthBarUI : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    [Tooltip("The player's Damageable (its health is shown).")]
    [SerializeField] private Damageable playerHealth;
    [Tooltip("The red part of the bar. Its Image Type must be Filled.")]
    [SerializeField] private Image fillImage;

    // Start runs once, after every Awake (so the health is already full by now).
    private void Start()
    {
        if (playerHealth == null || fillImage == null)
        {
            Debug.LogWarning(name + ": Player Health or Fill Image is not assigned, so the health bar can't work.", this);
            return;
        }

        ShowHealth(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        playerHealth.HealthChanged += ShowHealth; // "when the health changes, call ShowHealth"
    }

    // OnDestroy runs when the level unloads: stop listening.
    private void OnDestroy()
    {
        if (playerHealth != null) playerHealth.HealthChanged -= ShowHealth;
    }

    // Fills the bar: 1 = full, 0 = empty.
    private void ShowHealth(float current, float max)
    {
        fillImage.fillAmount = Mathf.Clamp01(current / max);
    }
}
