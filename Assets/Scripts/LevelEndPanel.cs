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
    public TMP_Text leaderboardText;   // bu bölümün sıralaması
    public Button retryButton, nextButton, menuButton;
    public string mainMenuScene = "MainMenu"; // ana menü sahnesinin adı

    float time;
    System.Action loadNext;
    bool saved;

    void Awake()
    {
        panel.SetActive(false);
        retryButton.onClick.AddListener(() => Leave(() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex)));
        nextButton.onClick.AddListener(() => Leave(loadNext));
        menuButton.onClick.AddListener(() => Leave(() => SceneManager.LoadScene(mainMenuScene)));
        nameInput.characterLimit = Leaderboard.MaxName;
        nameInput.onSubmit.AddListener(_ => Save()); // Enter
    }

    // İsmi kaydet, kutuyu kapat, listeyi yenile: oyuncu kendi sırasını hemen görür. Bir kez kaydeder.
    void Save()
    {
        if (saved || nameInput.text.Trim().Length == 0) return;
        saved = true;
        Leaderboard.Add(SceneManager.GetActiveScene().name, nameInput.text, time);
        nameInput.interactable = false;
        if (leaderboardText) leaderboardText.text = Leaderboard.Text(SceneManager.GetActiveScene().name);
    }

    public void Show(float runTime, System.Action next)
    {
        time = runTime;
        loadNext = next;
        timeText.text = $"{(int)(runTime / 60)}:{runTime % 60:00.00}";
        nextButton.gameObject.SetActive(next != null); // son bölümde "Sonraki Bölüm" gizlenir
        if (leaderboardText) leaderboardText.text = Leaderboard.Text(SceneManager.GetActiveScene().name);
        panel.SetActive(true);
        Cursor.lockState = CursorLockMode.None; // fareyle butonlara tıklanabilsin
        Cursor.visible = true;
        nameInput.Select();
    }

    // Enter'a basmadan butona basıldıysa da yazılan isim kaydedilir
    void Leave(System.Action load)
    {
        Save();
        load?.Invoke();
    }
}