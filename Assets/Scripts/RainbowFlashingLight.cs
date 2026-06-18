using UnityEngine;

[RequireComponent(typeof(Light))]
public class RainbowFlashingLight : MonoBehaviour
{
    [SerializeField] private float colorSpeed = 1f;
    [SerializeField] private float flashSpeed = 6f;

    [SerializeField] private float minIntensity = 25f;
    [SerializeField] private float maxIntensity = 100f;

    private Light lightSource;

    void Awake()
    {
        lightSource = GetComponent<Light>();
    }

    void Update()
    {
        // Rainbow color cycle
        float hue = Mathf.Repeat(Time.time * colorSpeed, 1f);
        lightSource.color = Color.HSVToRGB(hue, 1f, 1f);

        // Smooth flashing intensity
        float flash = (Mathf.Sin(Time.time * flashSpeed) + 1f) / 2f;
        lightSource.intensity = Mathf.Lerp(minIntensity, maxIntensity, flash);
    }
}