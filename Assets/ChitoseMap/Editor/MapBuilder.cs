using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ChitoseMap.Editor
{
    public static class MapBuilder
    {
        const string ScenePath="Assets/ChitoseMap/Scenes/ChitoseMap.unity",Generated="Assets/ChitoseMap/Generated";
        [MenuItem("Chitose Map/地図を生成・更新")]
        public static void Build()
        {
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(File.Exists(ScenePath))
            {
                string dest="Backups/"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");Directory.CreateDirectory(dest);
                File.Copy(ScenePath,dest+"/ChitoseMap.unity");
                foreach(var f in Directory.GetFiles(Generated,"*",SearchOption.AllDirectories))
                {string target=dest+"/Generated/"+Path.GetRelativePath(Generated,f);Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(f,target);}
            }
            var scene=File.Exists(ScenePath)?EditorSceneManager.OpenScene(ScenePath):EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            foreach(var go in scene.GetRootGameObjects())if(go.name=="Generated Map")UnityEngine.Object.DestroyImmediate(go);
            Directory.CreateDirectory(Generated);AssetDatabase.Refresh();
            var data=JsonUtility.FromJson<MapData>(Resources.Load<TextAsset>("MapGeometry").text);
            var root=new GameObject("Generated Map");var view=root.AddComponent<MapView>();
            view.bounds=new Vector4(data.bounds[0],data.bounds[1],data.bounds[2],data.bounds[3]);
            var cameraObject=new GameObject("Map Camera");cameraObject.transform.SetParent(root.transform);
            var cam=cameraObject.AddComponent<Camera>();cam.orthographic=true;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.93f,.95f,.90f);cam.nearClipPlane=.1f;cam.farClipPlane=300;cam.tag="MainCamera";view.mapCamera=cam;
            for(int i=0;i<data.layers.Length;i++)
            {
                var layer=data.layers[i];var mesh=new Mesh{name=layer.name,indexFormat=IndexFormat.UInt32};
                var verts=new Vector3[layer.vertices.Length/2];for(int j=0;j<verts.Length;j++)verts[j]=new Vector3(layer.vertices[j*2],layer.vertices[j*2+1],0);
                mesh.vertices=verts;mesh.triangles=layer.triangles;mesh.RecalculateBounds();
                string path=Generated+"/"+layer.name+".asset";
                var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(existing){EditorUtility.CopySerialized(mesh,existing);UnityEngine.Object.DestroyImmediate(mesh);mesh=existing;}else AssetDatabase.CreateAsset(mesh,path);
                var mat=new Material(Shader.Find("Chitose/MapFlat")){name=layer.name};ColorUtility.TryParseHtmlString(layer.color,out var color);mat.color=color;
                string matPath=Generated+"/"+layer.name+".mat";var old=AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if(old){EditorUtility.CopySerialized(mat,old);UnityEngine.Object.DestroyImmediate(mat);mat=old;}else AssetDatabase.CreateAsset(mat,matPath);
                var obj=new GameObject(layer.name);obj.transform.SetParent(root.transform);obj.transform.localPosition=new Vector3(0,0,-i*.1f);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;obj.AddComponent<MeshRenderer>().sharedMaterial=mat;
                switch(layer.name)
                {
                    case "building":view.buildings=obj;break;case "buildingLarge":view.largeBuildings=obj;break;
                    case "minor":view.minorRoads=obj;break;case "minorEdge":view.minorEdges=obj;break;
                    case "rail":view.rail=obj;break;case "railDash":view.railDash=obj;break;
                    case "forest":view.forest=obj;break;case "park":view.park=obj;break;case "farmland":view.farmland=obj;break;
                }
            }
            string[] sourceNames={"千歳","南千歳","長都","新千歳空港","Rapidus株式会社 IIM","キウス周堤墓群"};
            view.landmarks=sourceNames.Select(n=>data.landmarks.First(m=>m.name==n)).ToArray();
            foreach(var m in view.landmarks){if(m.name.Contains("IIM"))m.name="Rapidus IIM-1";else if(!m.name.Contains("群"))m.name+="駅";}
            // Separate airport marker uses the actual aerodrome polygon's representative point.
            var airport=data.landmarks.FirstOrDefault(m=>m.name=="新千歳空港"&&m.osm_id.StartsWith("way/"));
            if(airport!=null)view.landmarks=view.landmarks.Concat(new[]{new MapLandmark{name="新千歳空港",lat=airport.lat,lon=airport.lon,osm_id=airport.osm_id}}).ToArray();
            view.japaneseFont=Resources.Load<Font>("NotoSansCJKjp-Regular");
            if(!scene.GetRootGameObjects().Any(g=>g.name=="Hand Authored"))new GameObject("Hand Authored");
            view.SetPreset(0);
            RouteSetup.Attach(view);
            PlayerSettings.companyName="Chitose Map Study";PlayerSettings.productName="ChitoseBusMap";
            PlayerSettings.defaultScreenWidth=1600;PlayerSettings.defaultScreenHeight=1000;PlayerSettings.runInBackground=true;
            EditorSceneManager.SaveScene(scene,ScenePath);EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            AssetDatabase.SaveAssets();
            if(SceneView.lastActiveSceneView){SceneView.lastActiveSceneView.in2DMode=true;SceneView.lastActiveSceneView.LookAt(new Vector3(0,0,0),Quaternion.identity,115,true);}
            Debug.Log("CHITOSE_MAP_BUILD_OK: "+data.layers.Length+" combined meshes; saved editor-visible scene.");
        }
        public static void BuildAndTest(){try{Build();Verify();}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        public static void VerifyRegeneration()
        {
            try
            {
                EditorSceneManager.OpenScene(ScenePath);
                var manual=GameObject.Find("Hand Authored");var sentinel=new GameObject("Regeneration Verification Sentinel");sentinel.transform.SetParent(manual.transform);sentinel.transform.localPosition=new Vector3(5,7,0);
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                Build();
                var preserved=GameObject.Find("Regeneration Verification Sentinel");
                Require(preserved&&preserved.transform.parent.name=="Hand Authored"&&preserved.transform.localPosition==new Vector3(5,7,0),"Manual object preserved by regeneration");
                Require(SceneManager.GetActiveScene().GetRootGameObjects().Count(g=>g.name=="Generated Map")==1,"No duplicate generated root");
                Require(UnityEngine.Object.FindObjectsByType<MapView>(FindObjectsSortMode.None).Length==1,"No duplicate map controller");
                UnityEngine.Object.DestroyImmediate(preserved);EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                File.WriteAllText("Tests/regeneration-verification.txt","PASS: saved manual sentinel survived regeneration with parent and position preserved; one Generated Map and one MapView; sentinel removed after test.\n"+DateTime.Now.ToString("O"));
                Debug.Log("CHITOSE_MAP_REGENERATION_OK");
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        [MenuItem("Chitose Map/地図の自動検証")]
        public static void Verify()
        {
            var v=UnityEngine.Object.FindFirstObjectByType<MapView>();Require(v!=null,"MapView");
            int vertexCount=0;
            foreach(var f in v.GetComponentsInChildren<MeshFilter>(true))
            {
                var m=f.sharedMesh;Require(m!=null&&m.vertexCount>0,"Mesh populated");vertexCount+=m.vertexCount;
                Require(m.triangles.All(i=>i>=0&&i<m.vertexCount),"Triangle indices");
                Require(m.vertices.All(p=>float.IsFinite(p.x)&&float.IsFinite(p.y)&&p.x>=v.bounds.x-.01f&&p.x<=v.bounds.z+.01f&&p.y>=v.bounds.y-.01f&&p.y<=v.bounds.w+.01f),"Mesh clipping and finite coordinates");
            }
            Require(v.GetComponentsInChildren<MeshFilter>(true).Length==19,"19 batches");Require(v.japaneseFont!=null,"Japanese font");
            Require(v.landmarks.Length>=6,"Six required landmarks");
            var factory=v.landmarks.First(m=>m.name.Contains("Rapidus"));var airport=v.landmarks.First(m=>m.name=="新千歳空港駅");
            Require(factory.lon>airport.lon,"Rapidus east of airport terminal");
            var north=MapView.Project(42.836,141.73)-MapView.Project(42.835,141.73);var east=MapView.Project(42.835,141.731)-MapView.Project(42.835,141.73);
            Require(Mathf.Abs(north.magnitude/east.magnitude-1/Mathf.Cos(42.835f*Mathf.Deg2Rad))<.001f,"Aspect ratio projection");
            v.SetPreset(1);Require(v.buildings.activeSelf,"Buildings at city zoom");var start=v.mapCamera.transform.position;v.PanPixels(new Vector2(60,30));Require(v.mapCamera.transform.position!=start,"Pan changes camera");
            v.showBuildings=false;v.ApplyLOD();Require(!v.buildings.activeSelf,"Building layer toggle");v.showBuildings=true;
            v.showRail=false;v.ApplyLOD();Require(!v.rail.activeSelf&&!v.railDash.activeSelf,"Rail layer toggle");v.showRail=true;
            v.showNature=false;v.ApplyLOD();Require(!v.forest.activeSelf&&!v.park.activeSelf&&!v.farmland.activeSelf,"Nature layer toggle");v.showNature=true;
            v.ZoomAt(new Vector2(Screen.width/2,Screen.height/2),.00001f);Require(v.mapCamera.orthographicSize==v.minZoom,"Minimum zoom clamp");
            v.ZoomAt(new Vector2(Screen.width/2,Screen.height/2),100000);Require(v.mapCamera.orthographicSize==v.maxZoom&&!v.buildings.activeSelf,"Maximum zoom and LOD");
            v.SetPreset(0);EditorSceneManager.SaveScene(v.gameObject.scene);
            Directory.CreateDirectory("Tests");File.WriteAllText("Tests/unity-verification.txt","PASS: scene, 19 mesh batches, "+vertexCount+" vertices, valid indices, finite/clipped coordinates, Japanese font, required landmarks, Rapidus east of airport, projection ratio, pan, min/max zoom, building LOD.\nUnity "+Application.unityVersion+" / "+DateTime.Now.ToString("O"));
            Debug.Log("CHITOSE_MAP_VERIFY_OK");
        }
        static void Require(bool condition,string msg){if(!condition)throw new Exception("Map verification failed: "+msg);}
    }
}
