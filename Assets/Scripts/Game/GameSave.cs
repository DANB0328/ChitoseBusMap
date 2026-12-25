using System;
using System.IO;
using UnityEngine;

namespace ChitoseGame
{
    /// <summary>ゲームの保存と読み込み。バス1台のデモのセーブとは別のファイルを使う。</summary>
    public static class GameSave
    {
        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "chitose-city-v1.json");

        public static void Save(string path, GameState state)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(state, true));
            // 途中で落ちても前のセーブが残るように、書き終えてから置き換える。
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
        }

        public static bool TryLoad(string path, CityDefinition city, out CityGame game, out string error)
        {
            game = null;
            if (!File.Exists(path)) { error = "セーブデータがありません"; return false; }
            GameState state;
            try { state = JsonUtility.FromJson<GameState>(File.ReadAllText(path)); }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException) { error = "セーブデータを読めません：" + e.Message; return false; }
            return CityGame.TryResume(city, state, out game, out error);
        }
    }
}
