#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using UnityEngine;
using UnityEditor;

namespace ChitoseMap
{
    public class MapCaptureProbe : MonoBehaviour
    {
        IEnumerator Start()
        {
            var v=GetComponent<MapView>();Directory.CreateDirectory("Screenshots");
            for(int i=0;i<4;i++)
            {
                v.SetPreset(i);
                for(int f=0;f<15;f++)yield return null;
                yield return new WaitForEndOfFrame();
                string path="Screenshots/"+new[]{"01-full-map","02-city","03-airport-rapidus","04-kiusu"}[i]+".png";
                ScreenCapture.CaptureScreenshot(Path.GetFullPath(path));
                for(int f=0;f<15;f++)yield return null;
            }
            var start=v.mapCamera.transform.position;v.PanPixels(new Vector2(120,60));
            if(v.mapCamera.transform.position==start){Debug.LogError("Runtime pan failed");EditorApplication.Exit(3);yield break;}
            v.ZoomAt(new Vector2(Screen.width*.5f,Screen.height*.5f),.5f);
            File.WriteAllText("Tests/runtime-verification.txt","PASS: Unity play mode, 4 camera presets rendered, runtime camera pan and zoom invoked. Resolution "+Screen.width+"x"+Screen.height+". Mouse hardware input not manually tested.\n"+Application.unityVersion);
            Debug.Log("CHITOSE_MAP_CAPTURE_OK");
            if(Application.isBatchMode)EditorApplication.Exit(0);else EditorApplication.isPlaying=false;
        }
    }
}
#endif
