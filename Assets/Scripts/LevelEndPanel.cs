using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Bölüm sonu paneli: süreyi gösterir, isim alır; Tekrar Oyna / Sonraki Bölüm / Ana Menü.
// Kurulum: Canvas'ın kendisine ekle (panelin içine DEĞİL: kapalı objede script çalışmaz), alanları Inspector'dan ata, sonra Player'daki SpeedrunController'ın "End Panel" alanına bu objeyi sürükle.
// Panel oyun başında kapalı başlar; ana menü sahnesi Build Settings'te olmalı.
public class LevelEndPanel : MonoBehaviour
{
    public GameObject panel;           // açılıp kapanan panel
    public TMP_Text timeText;          // "1:23.45" gibi süre
    public TMP_InputField nameInput;
    public Button retryButton, nextButton, menuButton;
    public string mainMenuScene = "MainMenu"; // ana menü sahnesinin adı

    float time;
    System.Action loadNext;

    void Awake()
    {
        panel.SetActive(false);
        retryButton.onClick.AddListener(() => Leave(() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex)));
        nextButton.onClick.AddListener(() => Leave(loadNext));
        menuButton.onClick.AddListener(() => Leave(() => SceneManager.LoadScene(mainMenuScene)));
    }

    public void Show(float runTime, System.Action next)
    {
        time = runTime;
        loadNext = next;
        timeText.text = $"{(int)(runTime / 60)}:{runTime % 60:00.00}";
        nextButton.gameObject.SetActive(next != null); // son bölümde "Sonraki Bölüm" gizlenir
        panel.SetActive(true);
        Cursor.lockState = CursorLockMode.None; // fareyle butonlara tıklanabilsin
        Cursor.visible = true;
        nameInput.Select();
    }

    // Hangi butona basılırsa basılsın isim yazılmışsa süreyi kaydet, sonra sahneyi değiştir
    void Leave(System.Action load)
    {
        string playerName = nameInput.text.Trim();
        if (playerName.Length > 0)
        {
            // shortcut: sadece kaydediyor, liste ekranı yok; skor tablosu istenirse "Times_<sahne>" anahtarından okunur
            string key = "Times_" + SceneManager.GetActiveScene().name;
            PlayerPrefs.SetString(key, PlayerPrefs.GetString(key) + $"{playerName}|{time:0.00}\n");
            PlayerPrefs.Save();
        }
        load?.Invoke();
    }
}