#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Unreal'daki "Play From Here" gibi: Scene görünümünün kamerası neredeyse oyun orada başlar.
// Kullanım: Tools > Play From Scene Camera (Ctrl/Cmd+Alt+P). Bu dosya Assets/Editor altında olmalı.
[InitializeOnLoad]
static class PlayFromSceneCamera
{
    const string Key = "PlayFromSceneCamera";

    static PlayFromSceneCamera() { EditorApplication.playModeStateChanged += OnState; }

    [MenuItem("Tools/Play From Scene Camera %&p")]
    static void Play()
    {
        SceneView sv = SceneView.lastActiveSceneView;
        if (!sv) { Debug.LogWarning("Play From Scene Camera: açık bir Scene görünümü yok."); return; }
        if (EditorApplication.isPlaying) return;

        Transform t = sv.camera.transform;
        SessionState.SetBool(Key, true); // SessionState: play moduna girerken domain reload'u atlatır
        SessionState.SetVector3(Key + "Pos", t.position);
        SessionState.SetVector3(Key + "Rot", t.eulerAngles);
        EditorApplication.isPlaying = true;
    }

    static void OnState(PlayModeStateChange s)
    {
        if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
        SessionState.SetBool(Key, false);

#if UNITY_2023_1_OR_NEWER
        var player = Object.FindFirstObjectByType<SpeedrunController>();
#else
        var player = Object.FindObjectOfType<SpeedrunController>();
#endif
        if (!player) { Debug.LogWarning("Play From Scene Camera: sahnede SpeedrunController yok."); return; }

        Vector3 rot = SessionState.GetVector3(Key + "Rot", Vector3.zero);
        player.TeleportToEye(SessionState.GetVector3(Key + "Pos", Vector3.zero), rot.y, Mathf.DeltaAngle(0, rot.x));
    }
}
#endif
