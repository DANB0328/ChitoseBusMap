using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ChitoseDepot.Reused;

namespace ChitoseDepot.Editor
{
    public static class DepotBuilder
    {
        public const string ScenePath="Assets/ChitoseDepot/Scenes/Depot.unity";
        const string Base="Assets/ChitoseDepot/",Generated=Base+"Generated/",Prefabs=Base+"Prefabs/";
        static readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();
        static readonly Dictionary<string,Mesh> meshes=new Dictionary<string,Mesh>();
        static PhysicsMaterial2D physicsMaterial;
        static Color Hex(string value){ColorUtility.TryParseHtmlString(value,out var c);return c;}
        static Material Mat(string color)
        {
            if(materials.TryGetValue(color,out var mat))return mat;string path=Generated+"Color"+color.TrimStart('#')+".mat";mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("Chitose/MapFlat"));AssetDatabase.CreateAsset(mat,path);}mat.color=Hex(color);materials[color]=mat;return mat;
        }
        static Mesh Rounded(float width,float height,float radius)
        {
            string key=$"R{width:0.000}_{height:0.000}_{radius:0.000}";if(meshes.TryGetValue(key,out var known))return known;
            string path=Generated+key+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(mesh){meshes[key]=mesh;return mesh;}
            radius=Mathf.Min(radius,Mathf.Min(width,height)/2);var vertices=new List<Vector3>{Vector3.zero};
            for(int c=0;c<4;c++)
            {
                float cx=(c==0||c==3?1:-1)*(width/2-radius),cy=(c<2?1:-1)*(height/2-radius);
                for(int i=0;i<=6;i++){float angle=(c*90+i*15)*Mathf.Deg2Rad;vertices.Add(new Vector3(cx+Mathf.Cos(angle)*radius,cy+Mathf.Sin(angle)*radius,0));}
            }
            var triangles=new List<int>();for(int i=1;i<vertices.Count;i++){triangles.Add(0);triangles.Add(i);triangles.Add(i==vertices.Count-1?1:i+1);}
            mesh=new Mesh{name=key};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);meshes[key]=mesh;return mesh;
        }
        static GameObject Shape(string name,Transform parent,float x,float y,float w,float h,string color,float z=0,float radius=.15f,bool outline=false)
        {
            var root=new GameObject(name);root.transform.SetParent(parent,false);root.transform.localPosition=new Vector3(x,y,z);
            root.AddComponent<MeshFilter>().sharedMesh=Rounded(w,h,radius);root.AddComponent<MeshRenderer>().sharedMaterial=Mat(color);
            if(outline)
            {
                var border=new GameObject("Soft outline");border.transform.SetParent(root.transform,false);border.transform.localPosition=new Vector3(0,0,.025f);border.AddComponent<MeshFilter>().sharedMesh=Rounded(w+.12f,h+.12f,radius+.06f);border.AddComponent<MeshRenderer>().sharedMaterial=Mat("#657C77");
            }
            return root;
        }
        static BoxCollider2D Solid(GameObject go,float width,float height,Vector2 offset=default)
        {var box=go.AddComponent<BoxCollider2D>();box.size=new Vector2(width,height);box.offset=offset;box.sharedMaterial=physicsMaterial;return box;}
        static void Wall(Transform parent,float x,float y,float w,float h)
        {
            var go=Shape("Wall",parent,x,y,w,h,"#AFCFC3",-.9f,.12f,true);Solid(go,w,h);Shape("Wall highlight",go.transform,0,.03f,Mathf.Max(.05f,w-.08f),Mathf.Max(.05f,h-.08f),"#CEE3D4",-.04f,.06f);
        }
        static GameObject SavePrefab(GameObject root,string name)
        {var prefab=PrefabUtility.SaveAsPrefabAsset(root,Prefabs+name+".prefab");UnityEngine.Object.DestroyImmediate(root);return prefab;}
        static GameObject DeskPrefab()
        {
            var root=new GameObject("Rounded office desk");Shape("Desk top",root.transform,0,0,4.4f,1.45f,"#E8C8A0",-.6f,.35f,true);Solid(root,4.4f,1.45f);
            Shape("Monitor bezel",root.transform,0,.22f,1.35f,.75f,"#627D7E",-.7f,.13f,true);Shape("Mint display",root.transform,0,.25f,1.12f,.48f,"#BFE2D9",-.74f,.07f);Shape("Screen route",root.transform,.05f,.24f,.75f,.06f,"#83B5A5",-.77f,.02f);
            Shape("Keyboard",root.transform,0,-.42f,1.04f,.25f,"#FCF3DD",-.75f,.07f);Shape("Notebook",root.transform,1.40f,.05f,.57f,.75f,"#F8EDCD",-.75f,.06f);Shape("Mug",root.transform,-1.45f,.07f,.30f,.30f,"#F6EFE0",-.78f,.15f,true);
            return SavePrefab(root,"Desk");
        }
        static GameObject SofaPrefab()
        {
            var root=new GameObject("Round lounge sofa");Shape("Sofa",root.transform,0,0,3.5f,1.5f,"#D6B2C4",-.6f,.37f,true);Solid(root,3.5f,1.5f);
            Shape("Back",root.transform,0,.47f,3.3f,.48f,"#E8C5D3",-.67f,.2f);for(int i=0;i<3;i++)Shape("Cushion",root.transform,-1.06f+i*1.06f,-.16f,.94f,.75f,"#F0D5DD",-.7f,.17f);
            return SavePrefab(root,"Sofa");
        }
        static GameObject PlantPrefab()
        {
            var root=new GameObject("Plant");Shape("Pot",root.transform,0,0,.78f,.72f,"#E4BAA0",-.55f,.24f,true);Solid(root,.65f,.65f);
            Shape("Leaf 1",root.transform,-.24f,.25f,.72f,.46f,"#9FC6A5",-.65f,.23f);Shape("Leaf 2",root.transform,.23f,.26f,.67f,.48f,"#AACFA9",-.67f,.24f);Shape("Leaf 3",root.transform,0,.57f,.47f,.71f,"#C5DDB5",-.70f,.23f);
            return SavePrefab(root,"Plant");
        }
        static GameObject BusPrefab(string color,string name)
        {
            var root=new GameObject(name);root.AddComponent<BusIdentity>();Solid(root,2.85f,6.1f);
            Shape("Bus body",root.transform,0,0,2.85f,6.1f,color,-.7f,.53f,true);
            for(int side=-1;side<=1;side+=2)
            {
                for(int axle=-1;axle<=1;axle+=2)Shape("Wheel",root.transform,side*1.46f,axle*1.78f,.26f,.92f,"#657875",-.65f,.10f);
                Shape("Wing mirror",root.transform,side*1.54f,2.14f,.36f,.32f,color,-.67f,.1f,true);
                Shape("Side windows",root.transform,side*1.16f,.35f,.25f,2.75f,"#87A9AC",-.8f,.10f);
            }
            Shape("Front windshield",root.transform,0,2.13f,2.27f,.84f,"#72999D",-.8f,.26f);Shape("Windshield shine",root.transform,-.36f,2.3f,.95f,.12f,"#D7EAE3",-.83f,.05f);
            Shape("Rear glass",root.transform,0,-2.25f,2.20f,.47f,"#8BB2B2",-.8f,.16f);
            Shape("Roof",root.transform,0,-.10f,1.65f,2.65f,"#FCF4DF",-.82f,.30f);Shape("Roof vent",root.transform,0,-.30f,1.05f,.80f,"#D9E0CE",-.85f,.16f);
            Shape("Headlight left",root.transform,-.9f,2.79f,.34f,.16f,"#FFF0BB",-.84f,.07f);Shape("Headlight right",root.transform,.9f,2.79f,.34f,.16f,"#FFF0BB",-.84f,.07f);
            Shape("Company stripe",root.transform,0,1.26f,1.75f,.20f,"#FFF4DE",-.85f,.07f);
            return SavePrefab(root,name);
        }
        static GameObject StaffPrefab()
        {
            var root=new GameObject("Bus company staff");var body=root.AddComponent<Rigidbody2D>();body.gravityScale=0;body.constraints=RigidbodyConstraints2D.FreezeRotation;body.interpolation=RigidbodyInterpolation2D.Interpolate;body.collisionDetectionMode=CollisionDetectionMode2D.Continuous;
            Solid(root,CrewmateMotor.ColliderSize.x,CrewmateMotor.ColliderSize.y,CrewmateMotor.ColliderOffset);root.AddComponent<CrewmateMotor>();root.AddComponent<DepotPlayer>();var visual=root.AddComponent<StaffWalkVisual>();
            Shape("Shadow",root.transform,0,-.58f,.9f,.27f,"#AABCB1",.05f,.13f);
            visual.leftFoot=Shape("Left boot",root.transform,-.19f,-.53f,.27f,.34f,"#627E80",-.02f,.12f,true).transform;visual.rightFoot=Shape("Right boot",root.transform,.19f,-.53f,.27f,.34f,"#627E80",-.02f,.12f,true).transform;
            var torso=Shape("Uniform",root.transform,0,-.12f,.72f,.71f,"#E8CB85",-.09f,.25f,true);visual.body=torso.transform;
            Shape("Arm left",root.transform,-.44f,-.16f,.23f,.43f,"#EED0AA",-.1f,.11f,true);Shape("Arm right",root.transform,.44f,-.16f,.23f,.43f,"#EED0AA",-.1f,.11f,true);
            Shape("Scarf",root.transform,0,.12f,.58f,.17f,"#8FB9AA",-.15f,.06f);Shape("Name badge",root.transform,.18f,-.13f,.14f,.10f,"#FFF8E6",-.16f,.02f);
            Shape("Face",root.transform,0,.44f,.74f,.64f,"#F2D6B1",-.2f,.32f,true);Shape("Hair",root.transform,0,.66f,.78f,.30f,"#8C7968",-.24f,.15f);
            Shape("Cap",root.transform,0,.76f,.80f,.29f,"#7DAE9F",-.28f,.14f,true);Shape("Cap brim",root.transform,.1f,.62f,.75f,.14f,"#A7CEC0",-.31f,.06f);
            for(int side=-1;side<=1;side+=2)Shape("Eye",root.transform,side*.15f,.40f,.075f,.09f,"#586962",-.32f,.04f);
            Shape("Smile",root.transform,0,.26f,.13f,.05f,"#B38477",-.32f,.025f);
            return SavePrefab(root,"Staff");
        }
        static GameObject Place(GameObject prefab,Transform parent,string id,float x,float y)
        {
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);go.name=id;go.transform.localPosition=new Vector3(x,y,-2);var facility=go.GetComponent<DepotFacility>()??go.AddComponent<DepotFacility>();facility.facilityId=id;return go;
        }
        [MenuItem("Chitose Depot/営業所シーンを生成（バックアップ付き）")]
        public static void Build()
        {
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            foreach(var folder in new[]{Generated,Prefabs,Base+"Scenes",Base+"Data"})Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            if(File.Exists(ScenePath)){string backup="Backups/Depot-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");Directory.CreateDirectory(backup);File.Copy(ScenePath,backup+"/Depot.unity");}
            materials.Clear();meshes.Clear();physicsMaterial=AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(Generated+"NoFriction.physicsMaterial2D");if(!physicsMaterial){physicsMaterial=new PhysicsMaterial2D("No friction"){friction=0,bounciness=0};AssetDatabase.CreateAsset(physicsMaterial,Generated+"NoFriction.physicsMaterial2D");}
            var scene=File.Exists(ScenePath)?EditorSceneManager.OpenScene(ScenePath):EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            foreach(var oldRoot in scene.GetRootGameObjects())if(oldRoot.name=="Generated Depot")UnityEngine.Object.DestroyImmediate(oldRoot);
            var root=new GameObject("Generated Depot");var depot=root.AddComponent<DepotScene>();depot.font=Resources.Load<Font>("NotoSansCJKjp-Regular");
            var definition=AssetDatabase.LoadAssetAtPath<DepotDefinition>(Base+"Data/MainDepot.asset");if(!definition){definition=ScriptableObject.CreateInstance<DepotDefinition>();AssetDatabase.CreateAsset(definition,Base+"Data/MainDepot.asset");}
            definition.parcels=new List<DepotParcel>{new DepotParcel{parcelId="main-yard",initiallyUnlocked=true,localBounds=new Rect(-19,-16,36,32)},new DepotParcel{parcelId="east-expansion",localBounds=new Rect(17,-15,8,29),futurePriceYen=0}};definition.labels.Clear();definition.facilities.Clear();definition.parking.Clear();depot.definition=definition;
            void Label(string text,float x,float y){definition.labels.Add(new DepotLabel{text=text,position=new Vector2(x,y)});}
            Shape("Pastel landscape",root.transform,0,0,51,41,"#D9E7D2",2,.8f);
            Shape("Yard",root.transform,-1,-1,36,31,"#E6EBDF",1,.8f,true);Shape("Expansion parcel",root.transform,21,0,7.8f,29,"#CADDC1",.8f,.5f,true);
            Shape("External road",root.transform,0,-18,51,4,"#C1D2CD",.4f,.1f);for(int i=-24;i<=24;i+=4)Shape("Road centre dash",root.transform,i,-18,1.8f,.10f,"#FFF6DC",.2f,.02f);
            Shape("Entrance driveway",root.transform,6,-13.3f,5.2f,6,"#D2DCD2",.6f,.2f);
            var building=new GameObject("Building");building.transform.SetParent(root.transform);
            Shape("Building foundation",building.transform,0,7.5f,26.2f,12.3f,"#A8BDB3",.5f,.7f,true);
            Shape("Reception floor",building.transform,-8.55f,9.2f,8.1f,7.7f,"#F0DCCD",0,.1f);Shape("Dispatch floor",building.transform,-.35f,9.2f,8.0f,7.7f,"#DAE8DD",0,.1f);Shape("Lounge floor",building.transform,8.25f,9.2f,8.4f,7.7f,"#E8DFED",0,.1f);Shape("Hall floor",building.transform,0,3.5f,25.2f,3.1f,"#F6ECCC",0,.2f);
            for(float y=6;y<13;y+=1.2f)for(int r=0;r<3;r++)Shape("Floor seam",building.transform,-8.5f+r*8.3f,y,7.7f,.025f,"#D4D4C4",-.02f,0);
            Wall(building.transform,0,13.25f,25.8f,.35f);Wall(building.transform,-12.75f,7.6f,.35f,11.7f);Wall(building.transform,12.75f,7.6f,.35f,11.7f);
            Wall(building.transform,-7,1.85f,11.5f,.35f);Wall(building.transform,7,1.85f,11.5f,.35f);
            Wall(building.transform,-4.4f,9.25f,.25f,7.8f);Wall(building.transform,3.7f,9.25f,.25f,7.8f);
            foreach(var range in new[]{new Vector2(-12.7f,-9.15f),new Vector2(-6.85f,-4.4f),new Vector2(-4.4f,-1.2f),new Vector2(1.2f,3.7f),new Vector2(3.7f,6.85f),new Vector2(9.15f,12.7f)})Wall(building.transform,(range.x+range.y)/2,5.25f,range.y-range.x,.27f);
            foreach(float x in new[]{-9.0f,-.6f,8.0f}){Shape("Window frame",building.transform,x,13.22f,3.4f,.48f,"#759F9F",-1.0f,.15f,true);Shape("Window glass",building.transform,x,13.22f,3.12f,.28f,"#B5DBDD",-1.04f,.08f);}
            var desk=DeskPrefab();var sofa=SofaPrefab();var plant=PlantPrefab();var busMint=BusPrefab("#9BCBBE","MintBus");var busPeach=BusPrefab("#E8B5B0","PeachBus");var staff=StaffPrefab();
            void Facility(GameObject prefab,string id,float x,float y)
            {Place(prefab,root.transform,id,x,y);definition.facilities.Add(new FacilityPlacement{facilityId=id,prefab=prefab,localPosition=new Vector2(x,y)});}
            Facility(desk,"dispatch-pc-desk",0,11);Facility(desk,"reception-desk",-8.6f,10.7f);Facility(sofa,"lounge-sofa",8.1f,11);Facility(plant,"office-plant",-11.4f,6.2f);Facility(plant,"lounge-plant",11.4f,6.3f);
            Shape("Reception seats",root.transform,-9,7.2f,3.5f,.85f,"#A6C9D0",-.6f,.27f,true);Solid(GameObject.Find("Reception seats"),3.5f,.85f);
            var table=Shape("Lounge table",root.transform,8.2f,8.0f,2.3f,1.2f,"#E8C9A1",-.6f,.4f,true);Solid(table,2.3f,1.2f);Shape("Tea tray",table.transform,0,0,.68f,.55f,"#F9F0D7",-.05f,.22f);
            var fridge=Shape("Fridge",root.transform,11.0f,9.0f,1.0f,1.7f,"#F4EFE0",-.6f,.2f,true);Solid(fridge,1,1.7f);Shape("Handle",fridge.transform,-.30f,0,.08f,.48f,"#A7B8AC",-.05f,.04f);
            var notice=Shape("Dispatch board",root.transform,-2.6f,12.6f,1.3f,.55f,"#C2D2AE",-.6f,.12f,true);for(int i=0;i<3;i++)Shape("Memo",notice.transform,-.35f+i*.35f,0,.23f,.27f,"#FFF1C8",-.05f,.03f);
            var computer=new GameObject("Dispatch PC use point");computer.transform.SetParent(root.transform);computer.transform.position=new Vector3(0,9.55f,0);depot.computer=computer.AddComponent<DepotComputer>();
            var door=new GameObject("Automatic entrance door");door.transform.SetParent(root.transform);door.transform.position=new Vector3(0,1.85f,0);var automatic=door.AddComponent<DepotDoor>();automatic.leftPanel=Shape("Left door",door.transform,-.57f,0,1.05f,.22f,"#83B4B2",-.7f,.09f,true).transform;automatic.rightPanel=Shape("Right door",door.transform,.57f,0,1.05f,.22f,"#83B4B2",-.7f,.09f,true).transform;Shape("Welcome mat",root.transform,0,.8f,2.4f,1.1f,"#BAD0B3",-.1f,.22f);
            for(int i=0;i<3;i++)
            {
                float x=-11+i*6;string id="parking-0"+(i+1);var slot=new GameObject(id);slot.transform.SetParent(root.transform);slot.transform.position=new Vector3(x,-8,0);slot.AddComponent<ParkingSlot>().slotId=id;definition.parking.Add(new ParkingPlacement{slotId=id,localPosition=new Vector2(x,-8)});
                Shape("Parking line L",slot.transform,-2.12f,0,.10f,8.1f,"#FFF8DF",-.1f,.04f);Shape("Parking line R",slot.transform,2.12f,0,.10f,8.1f,"#FFF8DF",-.1f,.04f);Shape("Parking stop",slot.transform,0,4.0f,4.25f,.10f,"#FFF8DF",-.1f,.04f);
                if(i<1){var bus=Place(busMint,root.transform,"Bus "+(i+1),x,-8);var identity=bus.GetComponent<BusIdentity>();identity.busId="bus-00"+(i+1);identity.parkingSlotId=id;}
            }
            var garage=new GameObject("Small workshop");garage.transform.SetParent(root.transform);Shape("Workshop floor",garage.transform,11,-5,7.0f,7.2f,"#D7E0D8",.15f,.5f,true);Wall(garage.transform,11,-1.5f,7,.28f);Wall(garage.transform,7.55f,-5,.28f,7);Wall(garage.transform,14.45f,-5,.28f,7);
            var bench=Shape("Workshop bench",garage.transform,11,-2.4f,4.8f,.95f,"#D7BE98",-.6f,.25f,true);Solid(bench,4.8f,.95f);for(int i=0;i<3;i++)Shape("Tool box",bench.transform,-1.2f+i*1.2f,0,.77f,.46f,i%2==0?"#A7CFC0":"#E6B9AB",-.04f,.10f,true);
            for(int i=0;i<2;i++){var wheel=Shape("Spare tyre",garage.transform,13.1f,-6+i*1.2f,.85f,.85f,"#859B95",-.6f,.42f,true);Shape("Tyre centre",wheel.transform,0,0,.38f,.38f,"#D9DFCD",-.04f,.19f);Solid(wheel,.85f,.85f);}
            Wall(root.transform,-19,0,.25f,32);Wall(root.transform,17,0,.25f,32);Wall(root.transform,-1,16,36,.25f);Wall(root.transform,-7.8f,-16,22.4f,.25f);Wall(root.transform,13,-16,8,.25f);
            // Physical edge beyond the exit road, so a player cannot walk away forever.
            var edge=new GameObject("World lower boundary");edge.transform.SetParent(root.transform);edge.transform.position=new Vector3(0,-20,0);Solid(edge,51,.3f);
            foreach(float x in new[]{-25.3f,25.3f}){var boundary=new GameObject("World side boundary");boundary.transform.SetParent(root.transform);boundary.transform.position=new Vector3(x,0,0);Solid(boundary,.3f,40);}
            var locked=new GameObject("Locked expansion parcel");locked.transform.SetParent(root.transform);locked.transform.position=new Vector3(21,-.5f,0);Solid(locked,7.8f,29);
            for(int i=0;i<6;i++){var shrub=Shape("Yard shrub",root.transform,-17.6f,12-i*4.7f,1.3f,1.0f,"#AECDA6",-.6f,.5f);Solid(shrub,1.1f,.8f);}
            Label("受付・事務所",-8.5f,12.0f);Label("運行管理室",0,12.0f);Label("社員休憩室",8.2f,12.0f);Label("出入口・廊下",0,3.8f);Label("駐車場 01 / 02 / 03",-5,-2.8f);Label("小さな整備場",11,-.4f);Label("将来の拡張エリア",21,2);Label("外の道路へ",6,-15.1f);
            var actor=(GameObject)PrefabUtility.InstantiatePrefab(staff,root.transform);actor.name="Depot Player";actor.transform.position=new Vector3(0,8.25f,-2);depot.player=actor.GetComponent<DepotPlayer>();
            var cameraObject=new GameObject("Depot Camera");cameraObject.transform.SetParent(root.transform);cameraObject.transform.position=new Vector3(0,8.25f,-10);var cam=cameraObject.AddComponent<Camera>();cam.tag="MainCamera";cam.orthographic=true;cam.orthographicSize=9;cam.backgroundColor=Hex("#DFEBD5");cam.clearFlags=CameraClearFlags.SolidColor;cam.farClipPlane=80;depot.depotCamera=cam;cameraObject.AddComponent<CameraFollow2D>().SetTarget(actor.transform);
            cameraObject.AddComponent<DepotCameraTarget>().target=actor.transform;
            if(!scene.GetRootGameObjects().Any(g=>g.name=="Hand Authored Depot"))new GameObject("Hand Authored Depot");EditorUtility.SetDirty(definition);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene,ScenePath);
            var buildScenes=EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath).ToList();buildScenes.Insert(0,new EditorBuildSettingsScene(ScenePath,true));EditorBuildSettings.scenes=buildScenes.ToArray();
            ChitoseDemo.Editor.DemoBuilder.Install();
            Debug.Log("CHITOSE_DEPOT_BUILD_OK: saved scene, original prefabs, 3 parking slots, 1 bus and demo facilities");
        }
        public static void BuildAndVerify(){try{Build();DepotTests.Run();}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
    }
}
