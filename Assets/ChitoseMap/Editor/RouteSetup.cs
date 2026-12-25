using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChitoseMap.Editor
{
    public static class RouteSetup
    {
        public static void Attach(MapView view)
        {
            var editors=UnityEngine.Object.FindObjectsByType<RouteEditorUI>(FindObjectsSortMode.None);
            if(editors.Length>1)throw new Exception("Duplicate route editor");
            var editor=editors.Length==1?editors[0]:new GameObject("Bus Route Editor").AddComponent<RouteEditorUI>();
            editor.view=view;view.routeEditor=editor;
        }
        [MenuItem("Chitose Map/路線エディターを設定")]
        public static void Install()
        {
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.OpenScene("Assets/ChitoseMap/Scenes/ChitoseMap.unity");
            Attach(UnityEngine.Object.FindFirstObjectByType<MapView>());EditorSceneManager.SaveScene(scene);Debug.Log("CHITOSE_ROUTE_INSTALLED");
        }
        public static void InstallAndVerify()
        {
            try{Install();RouteTests.Run();MapBuilder.Verify();}
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        public static void PlayVerify(){PreparePlay(false);}
        public static void Capture(){PreparePlay(true);}
        static void PreparePlay(bool capture)
        {
            try
            {
                SessionState.SetString("ChitoseDemo.TestStorage",Path.GetFullPath("Tests/Route-"+Guid.NewGuid().ToString("N")));EditorSceneManager.OpenScene("Assets/ChitoseMap/Scenes/ChitoseMap.unity");
                if(capture)MapCapture.ConfigureGameView();
                var editor=UnityEngine.Object.FindFirstObjectByType<RouteEditorUI>();
                editor.testSavePath=Path.GetFullPath("Tests/RoutePersistence/capture-"+Guid.NewGuid().ToString("N")+".json");
                editor.gameObject.AddComponent<RoutePlayProbe>().capture=capture;EditorApplication.EnterPlaymode();
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
