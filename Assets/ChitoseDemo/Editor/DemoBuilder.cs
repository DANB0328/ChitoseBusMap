using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using ChitoseDepot;

namespace ChitoseDemo.Editor
{
    public static class DemoBuilder
    {
        const string Base="Assets/ChitoseDemo/";
        static GameObject Part(Transform parent,string name,float x,float y,float w,float h,string hex,float z)
        {
            var obj=new GameObject(name);obj.transform.SetParent(parent,false);obj.transform.localPosition=new Vector3(x,y,z);
            string key="R"+w.ToString("0.00")+"_"+h.ToString("0.00");string path=Base+"Generated/"+key+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh)
            {
                var v=new List<Vector3>{Vector3.zero};float radius=Mathf.Min(.20f,Mathf.Min(w,h)/2);
                for(int c=0;c<4;c++)for(int i=0;i<=6;i++){float a=(c*90+i*15)*Mathf.Deg2Rad;v.Add(new Vector3((c==0||c==3?1:-1)*(w/2-radius)+Mathf.Cos(a)*radius,(c<2?1:-1)*(h/2-radius)+Mathf.Sin(a)*radius));}
                var t=new List<int>();for(int i=1;i<v.Count;i++)t.AddRange(new[]{0,i,i==v.Count-1?1:i+1});mesh=new Mesh{name=key};mesh.SetVertices(v);mesh.SetTriangles(t,0);mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);
            }
            string matPath=Base+"Generated/C"+hex.TrimStart('#')+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);if(!mat){mat=new Material(Shader.Find("Chitose/MapFlat"));ColorUtility.TryParseHtmlString(hex,out var color);mat.color=color;AssetDatabase.CreateAsset(mat,matPath);}
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;obj.AddComponent<MeshRenderer>().sharedMaterial=mat;return obj;
        }
        static GameObject Parking()
        {
            var root=new GameObject("Additional Parking");root.AddComponent<ParkingSlot>();
            Part(root.transform,"Left line",-2.12f,0,.10f,8.1f,"#FFF8DF",0);Part(root.transform,"Right line",2.12f,0,.10f,8.1f,"#FFF8DF",0);Part(root.transform,"Front line",0,4.0f,4.25f,.10f,"#FFF8DF",0);
            var result=PrefabUtility.SaveAsPrefabAsset(root,Base+"Prefabs/Parking.prefab");UnityEngine.Object.DestroyImmediate(root);return result;
        }
        static GameObject Fuel()
        {
            var root=new GameObject("Pastel Fuel Pump");root.AddComponent<BoxCollider2D>().size=new Vector2(1.5f,2.0f);
            Part(root.transform,"Base",0,-.65f,1.55f,.55f,"#738D82",-.6f);Part(root.transform,"Pump body",0,.10f,1.3f,1.7f,"#E5C783",-.7f);Part(root.transform,"White face",0,.28f,1.05f,1.0f,"#FFF4DE",-.75f);Part(root.transform,"Display",0,.46f,.78f,.36f,"#80A99A",-.8f);Part(root.transform,"Display shine",0,.46f,.48f,.07f,"#D9EDC8",-.83f);Part(root.transform,"Nozzle",.84f,.04f,.26f,.75f,"#708B83",-.8f);Part(root.transform,"Hose",.67f,-.5f,.13f,.9f,"#829C90",-.78f);
            var result=PrefabUtility.SaveAsPrefabAsset(root,Base+"Prefabs/FuelPump.prefab");UnityEngine.Object.DestroyImmediate(root);return result;
        }
        [MenuItem("Chitose Demo/デモ用の追加設備を設定")]
        public static void Install()
        {
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            foreach(string folder in new[]{Base+"Generated",Base+"Resources",Base+"Prefabs"})Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            var scene=EditorSceneManager.OpenScene("Assets/ChitoseDepot/Scenes/Depot.unity");var depot=UnityEngine.Object.FindFirstObjectByType<DepotScene>();
            foreach(var bus in UnityEngine.Object.FindObjectsByType<BusIdentity>(FindObjectsSortMode.None))
            {
                if(bus.busId!="bus-001"){UnityEngine.Object.DestroyImmediate(bus.gameObject);continue;}if(!bus.GetComponent<YardBusView>())bus.gameObject.AddComponent<YardBusView>();
            }
            var workshop=GameObject.Find("Small workshop");if(workshop)workshop.transform.localPosition=new Vector3(2,0,0);
            foreach(var t in depot.GetComponentsInChildren<Transform>().ToArray())if(t.name=="Yard shrub"&&t.position.y<0)UnityEngine.Object.DestroyImmediate(t.gameObject);
            var assets=AssetDatabase.LoadAssetAtPath<DemoAssets>(Base+"Resources/DemoAssets.asset");if(!assets){assets=ScriptableObject.CreateInstance<DemoAssets>();AssetDatabase.CreateAsset(assets,Base+"Resources/DemoAssets.asset");}
            assets.busPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ChitoseDepot/Prefabs/MintBus.prefab");assets.parkingPrefab=Parking();assets.fuelPrefab=Fuel();EditorUtility.SetDirty(assets);
            var tools=depot.GetComponent<DepotTools>()??depot.gameObject.AddComponent<DepotTools>();tools.depot=depot;
            var old=GameObject.Find("Demo Fuel Pump");if(old)UnityEngine.Object.DestroyImmediate(old);var fuel=(GameObject)PrefabUtility.InstantiatePrefab(assets.fuelPrefab,depot.transform);fuel.name="Demo Fuel Pump";fuel.transform.localPosition=new Vector3(10,-11.3f,-.8f);
            var use=new GameObject("Fuel use point");use.transform.SetParent(fuel.transform,false);use.transform.localPosition=new Vector3(-1.1f,.4f,0);tools.fuelPoint=use.transform;
            foreach(var label in depot.definition.labels)if(label.text=="小さな整備場")label.position=new Vector2(13,-.4f);
            if(!depot.definition.labels.Any(l=>l.text=="給油設備"))depot.definition.labels.Add(new DepotLabel{text="給油設備",position=new Vector2(11,-13.4f)});
            EditorUtility.SetDirty(depot.definition);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
            PlayerSettings.defaultScreenWidth=1440;PlayerSettings.defaultScreenHeight=900;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;PlayerSettings.resizableWindow=true;PlayerSettings.runInBackground=true;PlayerSettings.bundleVersion="0.1";
            Debug.Log("CHITOSE_DEMO_INSTALL_OK");
        }
        public static void InstallAndTest(){try{Install();DemoTests.Run();}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        public static void BuildWindows()
        {
            try
            {
                var path=Path.GetFullPath("Builds/ChitoseBusCompanyDemo-Windows/ChitoseBusCompanyDemo.exe");Directory.CreateDirectory(Path.GetDirectoryName(path));
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),locationPathName=path,target=BuildTarget.StandaloneWindows64,options=BuildOptions.CompressWithLz4HC});
                Directory.CreateDirectory("Tests");File.WriteAllText("Tests/demo-windows-build.txt",report.summary.result+" / "+report.summary.totalSize+" bytes / Unity "+Application.unityVersion);
                if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Windows build failed");Debug.Log("CHITOSE_DEMO_WINDOWS_BUILD_OK");
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
