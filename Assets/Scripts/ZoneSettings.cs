using UnityEngine;

// Zone objesine ekle (karaktere değil). Türü objenin Layer'ı belirler, bu bileşen ek ayarları verir.
// Hiç eklemezsen ya da value'yu 0 bırakırsan Player'daki varsayılan değer kullanılır.
public class ZoneSettings : MonoBehaviour
{
    public enum ZoneKind
    {
        Jump,
        Boost,
        Slow,
        Checkpoint,
        NextLevel
    }

    [Tooltip("Jump: yukarı fırlatma hızı (m/s). Boost: hedef hız (m/s; giriş hızı yüksekse korunur). Slow: hız sınırı (m/s). 0 = varsayılan.")]
    public float value;

    [Header("Boost (Layer: Boost)")]
    [Tooltip("Zone hızının üstünde girenlerin ekstra hızına eklenecek düz katkı (m/s). Genelde 0 kalabilir.")]
    public float boostBonusSpeed = 0f;

    [Header("Checkpoint (Layer: Checkpoint)")]
    [Tooltip("Doğma noktası. Boşsa değdiğin yerde doğarsın.")]
    public Transform spawnPoint;

    [Header("Next Level (Layer: NextLevel)")]
    [Tooltip("Geçilecek sahnenin adı (Build Settings'te ekli olmalı). Boşsa bir sonraki build index yüklenir.")]
    public string nextSceneName;
}