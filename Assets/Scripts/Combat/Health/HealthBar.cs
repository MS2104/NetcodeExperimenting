using UnityEngine;
using UnityEngine.UI;

public class HealthBar : MonoBehaviour
{
    [SerializeField] private Image healthFill;
    [SerializeField] private Color fullHealthColor = Color.green;
    [SerializeField] private Color lowHealthColor = Color.red;
    [SerializeField] private float lowHealthThreshold = 0.3f;

    [Header("Animation")]
    [SerializeField] private bool animateFill = true;
    [SerializeField] private float fillSpeed = 5f;

    private float targetFillAmount;

    private void Update()
    {
        if (animateFill && healthFill != null)
        {
            healthFill.fillAmount = Mathf.Lerp(
                healthFill.fillAmount,
                targetFillAmount,
                fillSpeed * Time.deltaTime
            );
        }
    }

    public void SetHealth(float currentHealth, float maxHealth)
    {
        if (healthFill == null) return;

        targetFillAmount = maxHealth > 0 ? currentHealth / maxHealth : 0;

        // Change color based on health
        float healthPercent = targetFillAmount;
        if (healthPercent <= lowHealthThreshold)
        {
            healthFill.color = lowHealthColor;
        }
        else
        {
            healthFill.color = Color.Lerp(lowHealthColor, fullHealthColor, healthPercent);
        }

        if (!animateFill)
        {
            healthFill.fillAmount = targetFillAmount;
        }
    }
}
