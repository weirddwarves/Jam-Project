using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

// Yerel skor tablosu: her bölümün süreleri PlayerPrefs'te "Times_<sahne adı>" anahtarında "isim|süre" satırları olarak durur.
// Ana menü ve bitiş ekranı ikisi de buradan okur, böylece aynı listeyi gösterirler.
public static class Leaderboard
{
    public const int MaxName = 12;

    public static void Add(string scene, string playerName, float time)
    {
        playerName = playerName.Replace("|", "").Replace("\n", "").Trim(); // ayraç karakterleri listeyi bozmasın
        if (playerName.Length == 0) return;
        if (playerName.Length > MaxName) playerName = playerName.Substring(0, MaxName);
        string key = "Times_" + scene;
        PlayerPrefs.SetString(key, PlayerPrefs.GetString(key) + $"{playerName}|{time.ToString("0.00", CultureInfo.InvariantCulture)}\n");
        PlayerPrefs.Save();
    }

    // "1. Ali      0:12.34" satırları, en hızlı üstte
    public static string Text(string scene, int count = 5)
    {
        var entries = new List<(string name, float time)>();
        foreach (string line in PlayerPrefs.GetString("Times_" + scene).Split('\n'))
        {
            string[] p = line.Split('|');
            // Replace: eski kayıtlar Türkçe ayarla "12,34" diye yazılmıştı, onlar da okunsun
            if (p.Length == 2 && float.TryParse(p[1].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float t))
                entries.Add((p[0], t));
        }
        if (entries.Count == 0) return "Henüz kayıt yok";

        entries.Sort((a, b) => a.time.CompareTo(b.time));
        var sb = new StringBuilder();
        for (int i = 0; i < entries.Count && i < count; i++)
        {
            float t = entries[i].time;
            // <pos=9em>: süreler 12 karakterlik ismin hemen sağında aynı hizada dizilir (boşluk fazla/azsa bu sayıyı değiştir)
            sb.AppendLine($"{i + 1}. {entries[i].name}<pos=9em>{(int)(t / 60)}:{(t % 60).ToString("00.00", CultureInfo.InvariantCulture)}");
        }
        return sb.ToString();
    }
}