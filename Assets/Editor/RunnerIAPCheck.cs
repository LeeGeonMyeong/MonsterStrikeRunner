#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Networking;

[InitializeOnLoad]
public static class RunnerIAPCheck
{
    static double deadline;
    static bool started;
    static RunnerIAPCheck(){if(SessionState.GetBool("RunnerIAPCheck",false))EditorApplication.update+=Tick;}
    public static void Start()
    {
        SessionState.SetBool("RunnerIAPCheck",true);EditorSceneManager.OpenScene("Assets/Scenes/Login.unity");
        EditorApplication.update-=Tick;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
    }
    static void Tick()
    {
        if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
        if(deadline==0)deadline=EditorApplication.timeSinceStartup+120;
        if(EditorApplication.timeSinceStartup>deadline){Finish(false);return;}
        if(started)return;started=true;
        UnityEngine.Object.DestroyImmediate(RunnerFirebase.Instance.gameObject);
        var host=new GameObject("IAPCheck");UnityEngine.Object.DontDestroyOnLoad(host);
        host.AddComponent<RunnerIAPCheckHost>().StartCoroutine(Run());
    }
    static void Require(bool condition,string text)
    {if(!condition){Debug.LogError("IAP_CHECK_FAIL: "+text);Finish(false);throw new Exception(text);}Debug.Log("IAP_CHECK: "+text);}
    static void Finish(bool ok){SessionState.SetBool("RunnerIAPCheck",false);if(ok)Debug.Log("RUNNER_IAP_PASS");EditorApplication.Exit(ok?0:1);}
    [Serializable] class Auth {public string localId,idToken;}
    static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static PurchaseResult result;
    static string firstTransaction;
    static IEnumerator Buy(string id,TestMode mode,bool approve)
    {
        bool done=false;DummyIAP.Instance.testMode=mode;
        DummyIAP.Buy(id,value=>{result=value;done=true;});
        if(!done)
        {
            yield return null;
            if(approve)
            {
                DummyIAP.Instance.StartCoroutine((IEnumerator)typeof(DummyIAP).GetMethod("Process",Private).Invoke(DummyIAP.Instance,null));
                while(typeof(DummyIAP).GetField("screen",Private).GetValue(DummyIAP.Instance).ToString()!="Result")yield return null;
            }
            else
            {
                var value=(PurchaseResult)typeof(DummyIAP).GetField("result",Private).GetValue(DummyIAP.Instance);value.state=PurchaseState.Cancelled;value.message="취소";
            }
            typeof(DummyIAP).GetMethod("Close",Private).Invoke(DummyIAP.Instance,null);
        }
        while(!done)yield return null;
    }
    static IEnumerator Run()
    {
        // Dedicated test guest; never use the player's wallet or purchase history.
        using(var request=new UnityWebRequest("https://identitytoolkit.googleapis.com/v1/accounts:signUp?key=AIzaSyAuksMT1De3hrF85FUdJkAMKlLz198qPWo","POST"))
        {
            request.uploadHandler=new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes("{\"returnSecureToken\":true}"));request.downloadHandler=new DownloadHandlerBuffer();request.SetRequestHeader("Content-Type","application/json");request.timeout=15;
            yield return request.SendWebRequest();Require(request.result==UnityWebRequest.Result.Success,"Dedicated guest authentication");
            var auth=JsonUtility.FromJson<Auth>(request.downloadHandler.text);
            var module=new GameObject("DummyIAP").AddComponent<DummyIAP>();module.dbUrl="https://networkprog2026-db914-default-rtdb.firebaseio.com";
            module.processSeconds=.05f;module.pendingSeconds=.5f;
            bool ready=false;DummyIAP.Init(auth.localId,auth.idToken,()=>ready=true);
            while(!ready)yield return null;
            Require(DummyIAP.Coins==0,"New guest wallet starts at zero");
            yield return Buy("coin_100",TestMode.Normal,true);
            firstTransaction=result.transactionId;
            Require(result.state==PurchaseState.Success&&DummyIAP.Coins==100,"Successful purchase grants 100 coins");
            yield return Buy("coin_100",TestMode.Normal,false);
            Require(result.state==PurchaseState.Cancelled&&DummyIAP.Coins==100,"Cancel grants no coins");
            yield return Buy("coin_100",TestMode.AlwaysFail,true);
            Require(result.state==PurchaseState.Failed&&DummyIAP.Coins==100,"Failure grants no coins");
            yield return Buy("coin_100",TestMode.Pending,true);
            Require(result.state==PurchaseState.Pending&&DummyIAP.Coins==100,"Pending grants nothing immediately");
            while(DummyIAP.Coins!=200)yield return null;
            Require(DummyIAP.Coins==200,"Deferred approval grants coins");
            bool spent=false,done=false;DummyIAP.Spend(30,ok=>{spent=ok;done=true;});while(!done)yield return null;
            Require(spent&&DummyIAP.Coins==170,"Spend deducts 30 on server");
            done=false;DummyIAP.Spend(999,ok=>{spent=ok;done=true;});while(!done)yield return null;
            Require(!spent&&DummyIAP.Coins==170,"Insufficient balance stays unchanged");
            yield return Buy("no_ads",TestMode.Normal,true);
            Require(result.state==PurchaseState.Success&&DummyIAP.IsOwned("no_ads"),"No-ads entitlement granted");
            yield return Buy("no_ads",TestMode.Normal,true);
            Require(result.state==PurchaseState.AlreadyOwned,"Already owned avoids checkout");
            ready=false;DummyIAP.ResetSession();DummyIAP.Init(auth.localId,auth.idToken,()=>ready=true);while(!ready)yield return null;
            Require(DummyIAP.Coins==170&&DummyIAP.IsOwned("no_ads"),"Wallet and entitlement restore from server");
            // Replay an already processed transaction: wallet must not grant twice.
            var flagType=typeof(DummyIAP).GetNestedType("Flag",BindingFlags.NonPublic);
            var flag=Activator.CreateInstance(flagType);
            yield return (IEnumerator)typeof(DummyIAP).GetMethod("Fulfill",Private).Invoke(DummyIAP.Instance,new object[]{DummyIAP.GetProduct("coin_100"),firstTransaction,flag});
            Require(!(bool)flagType.GetField("ok").GetValue(flag)&&DummyIAP.Coins==170,"Duplicate transaction is rejected without granting twice");
            UnityEngine.SceneManagement.SceneManager.LoadScene("SampleScene");
            yield return null;
            var game=GameManager.Instance;
            game.GetComponent<ObstacleSpawner>().enabled=false;game.GetComponent<RunnerItemSpawner>().enabled=false;
            game.StartGame();game.RecordKill(100);game.EndGame(false);
            game.SpendCoinsForDouble();
            while(DummyIAP.Busy)yield return null;
            Require(game.CurrentScore==200&&DummyIAP.Coins==140,"Game coin reward doubles score and spends exactly 30");
            game.SpendCoinsForDouble();
            Require(game.CurrentScore==200&&DummyIAP.Coins==140,"Second coin reward is blocked");
            var ads=DummyAds.Instance;ads.networks=new[]{new DummyNetwork{name="Test",fillRate=1,eCPM=10}};ads.askSeconds=0;ads.LoadInterstitial();ads.LoadRewarded();
            while(!ads.IsInterstitialReady()||!ads.IsRewardedReady())yield return null;
            typeof(GameManager).GetField("completedRuns",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,2);
            int impressions=DummyAds.Impressions;
            typeof(GameManager).GetMethod("Restart",Private).Invoke(game,null);
            yield return null;
            Require(GameManager.Instance!=game&&DummyAds.Impressions==impressions,"Owned no-ads skips eligible interstitial");
            Require(DummyIAP.IsOwned("no_ads"),"No-ads remains owned across game scenes");
        }
        Finish(true);
    }
}
public sealed class RunnerIAPCheckHost:MonoBehaviour{}
#endif
