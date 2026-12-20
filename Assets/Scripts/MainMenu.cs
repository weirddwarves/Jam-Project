using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Ana menü: sol/sağ ile bölüm seç (başlık değişir, arka plan kayarak değişir), Play o bölümü açar, Çıkış oyunu kapatır.
// Kurulum: arka planı gösteren tek Image'ı "background"a sürükle (panelin kendisi olabilir). Gerisini script halleder.
// Sahneler "1".."5" adıyla File > Build Settings'te olmalı.
public class MainMenu : MonoBehaviour
{
    [System.Serializable]
    public class Level
    {
        public string title = "Level 1";   // üstte yazacak isim
        public Sprite background;          // panelin arka planı
    }

    [Header("Bölümler (5 tane)")]
    public Level[] levels = new Level[5];

    [Header("UI")]
    public TMP_Text titleText;
    public TMP_Text leaderboardText;   // seçili bölümün sıralaması
    public Image background;       // arka plan Image'ı (panel)
    public Button leftButton, rightButton, playButton, quitButton;

    [Header("Geçiş")]
    public float slideTime = 0.35f;

    int index;
    Image current, next;
    Coroutine slide;

    void Start()
    {
        leftButton.onClick.AddListener(() => Select(index - 1));
        rightButton.onClick.AddListener(() => Select(index + 1));
        playButton.onClick.AddListener(Play);
        quitButton.onClick.AddListener(Quit);

        // Kayma sırasında eski ve yeni resim aynı anda görünür: panelin içine, butonların arkasına iki katman açılır
        if (!background.GetComponent<RectMask2D>()) background.gameObject.AddComponent<RectMask2D>(); // panel dışına taşmasın
        next = MakeLayer();
        current = MakeLayer();
        current.sprite = levels[0].background;
        next.gameObject.SetActive(false);
        Refresh();
    }

    Image MakeLayer()
    {
        var rt = new GameObject("BG Layer", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        rt.SetParent(background.transform, false);
        rt.SetAsFirstSibling(); // butonlar ve yazı üstte kalsın
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero; // paneli tam kapla
        var img = rt.GetComponent<Image>();
        img.raycastTarget = false; // butonlara tıklamayı engellemesin
        return img;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.LeftArrow)) Select(index - 1);
        if (Input.GetKeyDown(KeyCode.RightArrow)) Select(index + 1);
    }

    void Select(int i)
    {
        i = Mathf.Clamp(i, 0, levels.Length - 1); // 1. bölümden sola, son bölümden sağa gidilmez
        if (i == index) return;
        int dir = i > index ? 1 : -1;
        index = i;

        if (slide != null) { StopCoroutine(slide); FinishSlide(); } // hızlı basışta yarım kalanı anında bitir
        slide = StartCoroutine(Slide(levels[index].background, dir));
        Refresh();
    }

    // Sağ: eski resim sola çıkar, yeni sağdan gelir. Sol: tersi.
    IEnumerator Slide(Sprite sprite, int dir)
    {
        float w = background.rectTransform.rect.width;
        next.sprite = sprite;
        next.gameObject.SetActive(true);

        for (float t = 0; t < slideTime; t += Time.unscaledDeltaTime)
        {
            float x = Mathf.SmoothStep(0, 1, t / slideTime) * w * dir;
            current.rectTransform.anchoredPosition = new Vector2(-x, 0);
            next.rectTransform.anchoredPosition = new Vector2(w * dir - x, 0);
            yield return null;
        }
        FinishSlide();
    }

    void FinishSlide()
    {
        next.rectTransform.anchoredPosition = Vector2.zero;
        current.rectTransform.anchoredPosition = Vector2.zero;
        current.gameObject.SetActive(false);
        (current, next) = (next, current);
        slide = null;
    }

    void Refresh()
    {
        titleText.text = levels[index].title;
        if (leaderboardText) leaderboardText.text = Leaderboard.Text((index + 1).ToString()); // sahne adları "1".."5"
        leftButton.interactable = index > 0;
        rightButton.interactable = index < levels.Length - 1;
    }

    void Play()
    {
        string scene = (index + 1).ToString(); // sahne adları "1", "2", ...
        if (Application.CanStreamedLevelBeLoaded(scene)) SceneManager.LoadScene(scene);
        else Debug.LogError($"MainMenu: \"{scene}\" adlı sahne yok. Sahnenin adı tam olarak {scene} olmalı ve File > Build Settings'e eklenmeli.", this);
    }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false; // editörde Application.Quit çalışmaz
#else
        Application.Quit();
#endif
    }
}