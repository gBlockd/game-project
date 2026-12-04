using UnityEngine;
using UnityEngine.UI;

public class PlayerEnergyMeterUI : MonoBehaviour
{
    public PlayerEnergy playerEnergy;
    public Image fillImage;

    [Header("Colors")]
    public Color chargingColor = Color.white;
    public Color chargeReadyColor = Color.yellow;

    private Image[] meterImages;
    private bool hasAppliedVisibility;
    private bool isMeterVisible;

    private void Awake()
    {
        meterImages = GetComponentsInChildren<Image>(true);
    }

    private void Update()
    {
        bool visible = playerEnergy != null && playerEnergy.IsAvailable;
        if (!hasAppliedVisibility || visible != isMeterVisible)
        {
            foreach (Image image in meterImages)
            {
                if (image != null)
                    image.enabled = visible;
            }
            hasAppliedVisibility = true;
            isMeterVisible = visible;
        }

        if (!visible || fillImage == null)
            return;
        fillImage.fillAmount = playerEnergy.CurrentChargeFill;
        fillImage.color = playerEnergy.HasFullCharge ? chargeReadyColor : chargingColor;
    }
}
