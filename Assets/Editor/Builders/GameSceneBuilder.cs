using System.IO;
using System.Linq;
using ChitoseGame.UI;
using ChitoseMap;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChitoseGame.Editor
{
    /// <summary>タイトルとゲームのシーンを作る。すでにあるシーンは上書きしない。</summary>
    public static class GameSceneBuilder
    {
        const string Title = "Assets/Scenes/Title.unity", Game = "Assets/Scenes/Game.unity", Map = "Assets/Scenes/ChitoseMap.unity", Panel = "Assets/UI/GamePanel.asset";

        [MenuItem("Chitose Game/タイトルとゲームのシーンを作成")]
        public static void Create()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (!File.Exists(Title))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color32(0x14, 0x21, 0x3D, 255);
                Screen<TitleScreen>("Title Screen", "Assets/UI/Title.uxml").city = City;
                EditorSceneManager.SaveScene(scene, Title);
            }
            if (!File.Exists(Game))
            {
                // 地図シーンを写して、前のデモの操作画面だけを外す。
                AssetDatabase.CopyAsset(Map, Game);
                var scene = EditorSceneManager.OpenScene(Game);
                foreach (var editor in Object.FindObjectsByType<RouteEditorUI>(FindObjectsSortMode.None)) Object.DestroyImmediate(editor.gameObject);
                var view = Object.FindFirstObjectByType<MapView>();
                view.routeEditor = null;
                view.enabled = false; // 淡い色の古い画面を出さない。地図の移動は MapPanel が行う。
                var screen = Screen<GameScreen>("Game Screen", "Assets/UI/Game.uxml");
                screen.city = City;
                screen.mapView = view;
                screen.icons = AssetDatabase.LoadAssetAtPath<TownIcons>("Assets/Data/TownIcons.asset");
                EditorSceneManager.SaveScene(scene);
            }
            var first = new[] { Title, Game };
            EditorBuildSettings.scenes = first.Select(p => new EditorBuildSettingsScene(p, true)).Concat(EditorBuildSettings.scenes.Where(s => !first.Contains(s.path))).ToArray();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(Title);
        }

        // シーンを切り替えるとアセットの参照が外れることがあるので、使う直前に読む。
        static CityDefinition City => AssetDatabase.LoadAssetAtPath<CityDefinition>(CityDataBuilder.AssetPath);

        static T Screen<T>(string name, string uxml) where T : Component
        {
            var go = new GameObject(name);
            var document = go.AddComponent<UIDocument>();
            document.panelSettings = PanelSettingsAsset();
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(uxml);
            return go.AddComponent<T>();
        }

        static PanelSettings PanelSettingsAsset()
        {
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(Panel);
            if (panel) return panel;
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/UI/GameTheme.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1600, 900);
            panel.screenMatchMode = PanelScreenMatchMode.Expand;
            AssetDatabase.CreateAsset(panel, Panel);
            return panel;
        }
    }
}
