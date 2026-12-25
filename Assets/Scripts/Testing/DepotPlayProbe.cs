#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using ChitoseMap;

namespace ChitoseDepot
{
    public sealed class DepotPlayProbe : MonoBehaviour
    {
        public bool capture;
        readonly List<string> checks=new List<string>();DepotPlayer player;
        void Check(bool condition,string label){if(!condition)throw new Exception("Depot play test: "+label);checks.Add(label);}
        void SetPosition(Vector2 p){var body=player.GetComponent<Rigidbody2D>();player.transform.position=new Vector3(p.x,p.y,-2);body.position=p;body.linearVelocity=Vector2.zero;Physics2D.SyncTransforms();}
        IEnumerator Move(Vector2 direction,float seconds){player.Motor.SetMoveInput(direction);float end=Time.time+seconds;while(Time.time<end)yield return new WaitForFixedUpdate();player.Motor.SetMoveInput(Vector2.zero);yield return new WaitForFixedUpdate();}
        IEnumerator Screenshot(string name)
        {if(!capture)yield break;for(int i=0;i<12;i++)yield return null;yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.GetFullPath("Screenshots/"+name+".png"));for(int i=0;i<12;i++)yield return null;}
        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);Directory.CreateDirectory("Tests");Directory.CreateDirectory("Screenshots");
            yield return null;
            // Use nested IEnumerator runner so failures from individual assertions are caught and reported.
            var enumerators=new Stack<IEnumerator>();enumerators.Push(Scenario());
            while(enumerators.Count>0)
            {
                object current=null;bool next=false;
                try{next=enumerators.Peek().MoveNext();if(next)current=enumerators.Peek().Current;}
                catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);yield break;}
                if(!next){enumerators.Pop();continue;}
                if(current is IEnumerator nested){enumerators.Push(nested);continue;}yield return current;
            }
            File.WriteAllText("Tests/depot-play-verification.txt","PASS "+checks.Count+" checks\n"+string.Join("\n",checks)+"\nUnity "+Application.unityVersion+" / "+DateTime.Now.ToString("O")+"\nReal keyboard/mouse hardware input not simulated.");
            Debug.Log("CHITOSE_DEPOT_PLAY_TESTS_OK "+checks.Count);EditorApplication.Exit(0);
        }
        IEnumerator Scenario()
        {
            var depot=FindFirstObjectByType<DepotScene>();player=depot.player;player.ManualInputEnabled=false;var session=CompanySession.Ensure();
            Check(depot.computer.CanUse(player),"PC interaction available from initial position");
            var obstruction=new GameObject("Interaction obstruction test");obstruction.transform.position=new Vector3(0,8.9f,0);obstruction.AddComponent<BoxCollider2D>().size=new Vector2(.8f,.1f);Physics2D.SyncTransforms();
            Check(!depot.computer.CanUse(player),"PC interaction blocked by intervening collider");Destroy(obstruction);yield return null;Physics2D.SyncTransforms();
            yield return Screenshot("06-depot-interior");
            SetPosition(new Vector2(-3.4f,8.2f));yield return Move(Vector2.left,.65f);Check(player.transform.position.x>-4.1f,"Player cannot cross interior wall");
            SetPosition(new Vector2(0,9.4f));yield return Move(Vector2.up,.55f);Check(player.transform.position.y<10.0f,"Player collides with PC desk");
            SetPosition(new Vector2(5,9.55f));Check(!depot.computer.CanUse(player),"PC cannot be used from another room / outside radius");
            SetPosition(new Vector2(0,8.25f));yield return Move(Vector2.down,2.5f);Check(player.transform.position.y<0,"Walk from dispatch through corridor and entrance to outside without teleport");
            yield return Move(Vector2.left,1.25f);yield return Move(Vector2.down,.40f);
            Check(player.transform.position.y<-3,"Walk into outdoor parking area");
            yield return new WaitForSeconds(.4f);Check(Vector2.Distance(depot.depotCamera.transform.position,player.transform.position)<.25f,"Follow camera tracks outdoor player");
            yield return Screenshot("07-depot-parking");
            SetPosition(new Vector2(-11,-3.7f));yield return Move(Vector2.down,.6f);Check(player.transform.position.y>-4.5f,"Bus body collision blocks player");
            SetPosition(new Vector2(0,-.7f));yield return Move(Vector2.up,1.4f);Check(player.transform.position.y>4,"Walk back through same exterior door");
            SetPosition(new Vector2(0,8.25f));yield return new WaitForSeconds(.3f);
            var position=player.transform.position;var company=session.Data;company.fundsYen=123456;company.buses[0].state=BusOperatingState.Maintenance;
            var disabledRoot=new GameObject("Initially disabled test root");disabledRoot.SetActive(false);
            Check(depot.computer.TryUse(player),"E interaction code requests city scene");Check(!session.OpenCity(),"Duplicate scene-switch request rejected");
            float timeout=Time.realtimeSinceStartup+60;while(session.Busy&&Time.realtimeSinceStartup<timeout)yield return null;
            Check(!session.Busy&&SceneManager.GetActiveScene().name==CompanySession.CityScene,"City scene opened");
            Check(!depot.gameObject.activeSelf&&!player.gameObject.activeInHierarchy,"Depot movement and camera disabled in city");
            var ui=FindFirstObjectByType<RouteEditorUI>();Check(ui&&ui.Service!=null&&!ui.InputLocked,"Existing route editor initialized");
            yield return Screenshot("09-depot-city-link");
            // No writes to user data. Create one unsaved draft and retain its exact reference across round trips.
            ui.NewRoute();ui.Draft.name="Scene round-trip test draft";var draft=ui.Draft;var roadData=ui.Service.Document;ui.view.SetPreset(1);var cameraPosition=ui.view.mapCamera.transform.position;
            var oldZoom=ui.view.mapCamera.orthographicSize;
            Check(session.Data==company&&session.Data.fundsYen==123456&&session.Data.buses[0].state==BusOperatingState.Maintenance,"Shared company state survives depot -> city");
            Check(session.ReturnToDepot(),"Return button action requests depot");while(session.Busy)yield return null;
            Check(SceneManager.GetActiveScene().name==CompanySession.DepotScene&&player.gameObject.activeInHierarchy,"Returned to depot");
            Check(Vector3.Distance(player.transform.position,position)<.03f&&!player.Locked,"Original player position restored and movement unlocked");
            Check(!disabledRoot.activeSelf,"Initially disabled scene roots stay disabled on return");
            Check(session.Data==company&&company.fundsYen==123456,"Company state retained on return");
            Check(depot.computer.TryUse(player),"PC usable again after returning");while(session.Busy)yield return null;
            var restored=FindFirstObjectByType<RouteEditorUI>();Check(restored==ui&&restored.Draft==draft&&restored.Service.Document==roadData,"Same route editor, unsaved draft and document retained");
            Check(restored.view.mapCamera.transform.position==cameraPosition&&restored.view.mapCamera.orthographicSize==oldZoom,"City camera and zoom retained");
            Check(SceneManager.sceneCount==2,"Scene switching does not duplicate maps");
            session.ReturnToDepot();while(session.Busy)yield return null;
            Check(FindObjectsByType<CompanySession>(FindObjectsSortMode.None).Length==1,"Exactly one shared company session");
            var follow=depot.depotCamera.GetComponent<ChitoseDepot.Reused.CameraFollow2D>();follow.enabled=false;depot.depotCamera.orthographicSize=22;depot.depotCamera.transform.position=new Vector3(2,-1,-10);
            yield return Screenshot("08-depot-overview");
        }
    }
}
#endif
