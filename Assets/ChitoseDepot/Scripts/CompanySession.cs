using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChitoseDepot
{
    // Separate scenes and scales. Keep inactive scene roots cached so route drafts/camera/position survive a round trip.
    public sealed class CompanySession : MonoBehaviour
    {
        public const string DepotScene="Depot",CityScene="ChitoseMap";
        public static CompanySession Instance {get;private set;}
        public CompanyData Data {get;private set;}
        public IDriverWorkRuleEvaluator DriverRules {get;private set;}=new UnconfiguredDriverWorkRules();
        public bool Busy {get;private set;}
        public bool InDepot=>SceneManager.GetActiveScene().name==DepotScene;
        public bool QuickMap {get;private set;}
        public string Message {get;private set;}
        Font font;GUIStyle button,label;Texture2D background;
        readonly Dictionary<int,Dictionary<GameObject,bool>> rootStates=new Dictionary<int,Dictionary<GameObject,bool>>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetStatic(){Instance=null;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Boot()
        {
            var name=SceneManager.GetActiveScene().name;
            if(name==DepotScene||name==CityScene)Ensure();
        }
        public static CompanySession Ensure()
        {
            if(!Instance)new GameObject("Company Session").AddComponent<CompanySession>();return Instance;
        }
        void Awake()
        {
            if(Instance&&Instance!=this){Destroy(gameObject);return;}Instance=this;DontDestroyOnLoad(gameObject);Data=CompanyData.CreateInitial();gameObject.AddComponent<ChitoseDemo.DemoRuntime>();gameObject.AddComponent<ChitoseDemo.DemoCityHud>();gameObject.AddComponent<ChitoseShifts.ShiftManagementUI>();
        }
        public void ReplaceCompany(CompanyData data){Data=data;}
        public bool OpenCity(){return OpenCity(false);}
        public bool OpenCity(bool quick){if(Busy)return false;QuickMap=quick;var tools=FindFirstObjectByType<ChitoseDemo.DepotTools>();if(tools)tools.Close();return SwitchTo(CityScene);}
        public bool ReturnToDepot(){return SwitchTo(DepotScene);}
        bool SwitchTo(string target)
        {
            if(Busy||target==SceneManager.GetActiveScene().name)return false;
            if(!Application.CanStreamedLevelBeLoaded(target)){Message="シーンがBuild Settingsに登録されていません："+target;return false;}
            Busy=true;Message=null;StartCoroutine(SwitchRoutine(target));return true;
        }
        IEnumerator SwitchRoutine(string target)
        {
            var player=FindFirstObjectByType<DepotPlayer>();if(player)player.SetLocked(true);
            var source=SceneManager.GetActiveScene();var destination=SceneManager.GetSceneByName(target);
            if(!destination.IsValid()||!destination.isLoaded)
            {
                var load=SceneManager.LoadSceneAsync(target,LoadSceneMode.Additive);
                if(load==null){Busy=false;if(player)player.SetLocked(false);Message="シーンを読み込めませんでした";yield break;}
                while(!load.isDone)yield return null;destination=SceneManager.GetSceneByName(target);
            }
            // Switch at one frame boundary. No timeScale changes and no destruction of route editor state.
            if(!destination.IsValid()||!destination.isLoaded){Busy=false;if(player)player.SetLocked(false);Message="シーンの読み込みに失敗しました";yield break;}
            var states=new Dictionary<GameObject,bool>();foreach(var root in source.GetRootGameObjects()){states[root]=root.activeSelf;root.SetActive(false);}rootStates[source.handle]=states;
            SceneManager.SetActiveScene(destination);
            if(rootStates.TryGetValue(destination.handle,out var previous))foreach(var entry in previous)if(entry.Key)entry.Key.SetActive(entry.Value);
            var editor=FindFirstObjectByType<ChitoseMap.RouteEditorUI>();if(editor)editor.ReadOnly=QuickMap;
            var restored=FindFirstObjectByType<DepotPlayer>();if(restored)restored.SetLocked(false);Busy=false;
        }
        void Update()
        {
            if(Busy||ChitoseShifts.ShiftManagementUI.Visible)return;
            if(InDepot&&Input.GetKeyDown(KeyCode.M))OpenCity(true);
            else if(!InDepot&&QuickMap&&(Input.GetKeyDown(KeyCode.M)||Input.GetKeyDown(KeyCode.Escape)))ReturnToDepot();
        }
        void OnGUI()
        {
            if(!font)font=Resources.Load<Font>("NotoSansCJKjp-Regular");
            if(button==null)
            {
                background=Texture2D.whiteTexture;button=new GUIStyle{font=font,fontSize=15,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};button.normal.background=background;button.normal.textColor=new Color(.24f,.37f,.33f);button.hover.background=background;button.hover.textColor=button.normal.textColor;
                label=new GUIStyle{font=font,fontSize=15,wordWrap=true};label.normal.textColor=new Color(.23f,.34f,.31f);
            }
            GUI.depth=-20;float scale=Mathf.Min(Screen.width/1600f,Screen.height/900f);GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));float width=Screen.width/scale;
            if(!InDepot)
            {
                var old=GUI.backgroundColor;GUI.backgroundColor=new Color(.82f,.91f,.84f);GUI.enabled=!Busy&&!ChitoseShifts.ShiftManagementUI.Visible;
                if(GUI.Button(new Rect(width-368,27,275,43),QuickMap?"← 簡易マップを閉じる (M / Esc)":"← 営業所へ戻る",button))ReturnToDepot();GUI.enabled=true;GUI.backgroundColor=old;
            }
            if(Busy)GUI.Label(new Rect(width/2-170,130,400,45),"マップを切り替えています…",label);
            if(!string.IsNullOrEmpty(Message))GUI.Label(new Rect(width/2-260,180,520,80),Message,label);
        }
        void OnDestroy(){if(Instance==this)Instance=null;}
    }
}
