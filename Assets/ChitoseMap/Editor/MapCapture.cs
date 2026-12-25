using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChitoseMap.Editor
{
    public static class MapCapture
    {
        [InitializeOnLoadMethod]
        static void RegisterCleanup()
        {
            EditorApplication.playModeStateChanged-=Cleanup;
            EditorApplication.playModeStateChanged+=Cleanup;
        }
        static void Cleanup(PlayModeStateChange state)
        {
            if(state!=PlayModeStateChange.EnteredEditMode)return;
            foreach(var probe in UnityEngine.Object.FindObjectsByType<MapCaptureProbe>(FindObjectsSortMode.None))UnityEngine.Object.DestroyImmediate(probe);
        }
        public static void Run()
        {
            try
            {
                EditorSceneManager.OpenScene("Assets/ChitoseMap/Scenes/ChitoseMap.unity");
                ConfigureGameView();
                UnityEngine.Object.FindFirstObjectByType<MapView>().gameObject.AddComponent<MapCaptureProbe>();
                EditorApplication.EnterPlaymode();
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(2);}
        }
        public static void ConfigureGameView()
        {
                var assembly=typeof(EditorWindow).Assembly;var gvType=assembly.GetType("UnityEditor.GameView");
                var gv=EditorWindow.GetWindow(gvType);gv.Show();gv.Focus();
                var sizesType=assembly.GetType("UnityEditor.GameViewSizes");
                var singleton=typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
                var sizes=singleton.GetProperty("instance",BindingFlags.Public|BindingFlags.Static|BindingFlags.FlattenHierarchy).GetValue(null);
                var group=sizesType.GetMethod("GetGroup").Invoke(sizes,new[]{Enum.Parse(assembly.GetType("UnityEditor.GameViewSizeGroupType"),"Standalone")});
                var size=Activator.CreateInstance(assembly.GetType("UnityEditor.GameViewSize"),new object[]{Enum.Parse(assembly.GetType("UnityEditor.GameViewSizeType"),"FixedResolution"),1600,1000,"Map Evidence"});
                group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});
                int count=(int)group.GetType().GetMethod("GetTotalCount").Invoke(group,null);
                gvType.GetProperty("selectedSizeIndex",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).SetValue(gv,count-1);
        }
    }
}
