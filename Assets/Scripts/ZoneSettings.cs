using UnityEngine;

// Zone objesine ekle (karaktere değil). Türü objenin Layer'ı belirler, bu bileşen sadece miktarı verir.
// Hiç eklemezsen ya da value'yu 0 bırakırsan Player'daki varsayılan değer kullanılır.
public class ZoneSettings : MonoBehaviour
{
    [Tooltip("Jump: yukarı fırlatma hızı (m/s). Boost: hedef hız (m/s). Slow: hız sınırı (m/s). 0 = Player'daki varsayılan.")]
    public float value;

    [Tooltip("Sadece Boost: açıksa pad'in ileri (mavi ok) yönüne çeker, kapalıysa gittiğin yöne (duruyorsan baktığın yöne).")]
    public bool usePadDirection = true;

    [Tooltip("Sadece Checkpoint: doğma noktası (oyuncu pivotu buraya konur, yönü bu objenin bakışı). Boşsa değdiğin yerde doğarsın.")]
    public Transform spawnPoint;
}
