using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChitoseGame.UI
{
    /// <summary>タイトルとゲームのシーンの間で、遊んでいるゲームを渡す。</summary>
    public static class GameSession
    {
        public const string TitleScene = "Title", GameScene = "Game";
        public static CityGame Current { get; private set; }
        /// <summary>テストのときだけ保存先を変える。</summary>
        public static string SavePath { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Current = null; SavePath = null; }

        static string PathInUse => SavePath ?? GameSave.DefaultPath;

        public static void StartNew(CityDefinition city, string stageId) => Current = CityGame.StartNew(city, stageId, Random.Range(1, 1000000));

        public static bool TryLoad(CityDefinition city, out CityGame game, out string error) => GameSave.TryLoad(PathInUse, city, out game, out error);
        public static bool HasSave => System.IO.File.Exists(PathInUse);
        public static void Resume(CityGame game) => Current = game;

        /// <summary>保存できなくても遊び続けられるように、失敗は理由の文字で返す。</summary>
        public static string Save()
        {
            try { GameSave.Save(PathInUse, Current.State); return null; }
            catch (System.Exception e) when (e is System.IO.IOException || e is System.UnauthorizedAccessException) { return "保存できませんでした：" + e.Message; }
        }

        public static void Open(string scene) => SceneManager.LoadScene(scene);
    }
}
