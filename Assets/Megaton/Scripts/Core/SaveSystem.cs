using System;
using System.IO;
using UnityEngine;

namespace Megaton
{
    [Serializable]
    public class SaveData
    {
        public bool korean = true;
        public bool seated = false;
        public float sensitivity = 1f;   // 0.6 ~ 1.4 (높을수록 쉽게 인식)
        public float volume = 0.8f;
        public bool highQuality = true;
        public bool tutorialDone = false;
        public int theme = 0;            // ArenaTheme
        public int bestWave = 0;
        public int totalKills = 0;
        public int victories = 0;
    }

    /// <summary>설정과 영구 기록을 JSON으로 저장.</summary>
    public static class SaveSystem
    {
        public static SaveData Data { get; private set; } = new SaveData();
        public static bool DisablePersistence; // 테스트용

        static string PathFile => System.IO.Path.Combine(Application.persistentDataPath, "megaton_save.json");

        public static void Load()
        {
            Data = new SaveData();
            if (DisablePersistence) return;
            try
            {
                if (File.Exists(PathFile))
                {
                    var loaded = JsonUtility.FromJson<SaveData>(File.ReadAllText(PathFile));
                    if (loaded != null) Data = loaded;
                }
                else
                {
                    // 첫 실행: 시스템 언어로 기본값 결정
                    Data.korean = Application.systemLanguage == SystemLanguage.Korean;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Megaton] 저장 파일을 읽지 못해 기본값을 사용합니다: " + e.Message);
                Data = new SaveData();
            }
            Data.sensitivity = Mathf.Clamp(Data.sensitivity, 0.6f, 1.4f);
            Data.volume = Mathf.Clamp01(Data.volume);
            Data.theme = Mathf.Clamp(Data.theme, 0, ArenaBuilder.ThemeCount - 1);
            Loc.Korean = Data.korean;
        }

        public static void Save()
        {
            if (DisablePersistence) return;
            try
            {
                var tmp = PathFile + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(Data, true));
                if (File.Exists(PathFile)) File.Delete(PathFile);
                File.Move(tmp, PathFile);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Megaton] 저장 실패: " + e.Message);
            }
        }
    }
}
