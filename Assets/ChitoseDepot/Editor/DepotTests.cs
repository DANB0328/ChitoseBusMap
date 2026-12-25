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
    public static class DepotTests
    {
        [MenuItem("Chitose Depot/営業所と既存路線の自動検証")]
        public static void Run()
        {
            var checks=new List<string>();void Require(bool condition,string label){if(!condition)throw new Exception("Depot test: "+label);checks.Add(label);}
            var scene=EditorSceneManager.GetActiveScene();Require(scene.name=="Depot","Depot scene is saved");
            var depot=UnityEngine.Object.FindFirstObjectByType<DepotScene>();Require(depot&&depot.player&&depot.computer&&depot.depotCamera&&depot.font,"Scene references and Japanese font");
            foreach(var root in scene.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<Transform>(true))Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)==0,"No missing script: "+t.name);
            Require(UnityEngine.Object.FindObjectsByType<ParkingSlot>(FindObjectsSortMode.None).Length==3,"Three parking slots");
            var buses=UnityEngine.Object.FindObjectsByType<BusIdentity>(FindObjectsSortMode.None);Require(buses.Length==1&&buses.Select(b=>b.busId).Distinct().Count()==1,"One initial bus with unique identity");
            Require(depot.definition.parcels.Count==2&&depot.definition.parcels.Count(p=>p.initiallyUnlocked)==1,"Separate locked expansion parcel");
            Require(depot.player.GetComponent<Rigidbody2D>().gravityScale==0&&depot.player.GetComponent<Collider2D>()&&depot.player.GetComponent<CrewmateMotor>(),"Reused 2D motor and collider configuration");
            Require(depot.depotCamera.orthographic&&depot.depotCamera.GetComponent<CameraFollow2D>()&&depot.depotCamera.GetComponent<DepotCameraTarget>().target==depot.player.transform,"Reused follow camera and serialized target");
            Require(UnityEngine.Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None).Length>25,"Wall, furniture and vehicle colliders");
            Require(EditorBuildSettings.scenes.Any(s=>s.path.EndsWith("/Depot.unity")&&s.enabled)&&EditorBuildSettings.scenes.Any(s=>s.path.EndsWith("/ChitoseMap.unity")&&s.enabled),"Both scenes registered without deleting city");
            var company=CompanyData.CreateInitial();Require(company.depots.Count==1&&company.buses.Count==1&&company.buses.All(b=>b.depotId==company.depots[0].depotId),"Shared company depot and bus ownership");
            Require(company.buses.All(b=>depot.definition.parking.Any(p=>p.slotId==b.parkingSlotId)),"Bus parking assignments refer to actual slots");
            var driver=new DriverRecord{driverId="test",depotId="chitose-main"};Require(driver.TryAppend(new DriverInterval{activity=DriverActivity.Driving,startMinute=0,endMinute=30}),"Chronological driving ledger");
            Require(!driver.TryAppend(new DriverInterval{activity=DriverActivity.Driving,startMinute=20,endMinute=50}),"Overlapping work rejected");
            Require(driver.TryAppend(new DriverInterval{activity=DriverActivity.Break,startMinute=30,endMinute=40})&&driver.WorkingMinutes==30&&driver.Minutes(DriverActivity.RestPeriod)==0,"Driving, break and rest recorded independently");
            Require(!new UnconfiguredDriverWorkRules().CanAssign(driver,new DriverInterval{activity=DriverActivity.Driving,startMinute=40,endMinute=70},out _),"No unlimited driving when work-rule evaluator is absent");
            Directory.CreateDirectory("Tests");File.WriteAllText("Tests/depot-editor-verification.txt","PASS "+checks.Count+" assertions (includes one missing-script check per object)\n"+string.Join("\n",checks)+"\nUnity "+Application.unityVersion);
            ChitoseMap.Editor.RouteTests.Run();
            EditorSceneManager.OpenScene("Assets/ChitoseMap/Scenes/ChitoseMap.unity");ChitoseMap.Editor.MapBuilder.Verify();
            EditorSceneManager.OpenScene(DepotBuilder.ScenePath);Debug.Log("CHITOSE_DEPOT_EDITOR_TESTS_OK");
        }
        public static void PlayVerify(){Play(false);}
        public static void Capture(){Play(true);}
        static void Play(bool capture)
        {
            try
            {
                SessionState.SetString("ChitoseDemo.TestStorage",Path.GetFullPath("Tests/Depot-"+Guid.NewGuid().ToString("N")));EditorSceneManager.OpenScene(DepotBuilder.ScenePath);if(capture)ChitoseMap.Editor.MapCapture.ConfigureGameView();
                var probe=new GameObject("Depot integration test").AddComponent<DepotPlayProbe>();probe.capture=capture;EditorApplication.EnterPlaymode();
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
