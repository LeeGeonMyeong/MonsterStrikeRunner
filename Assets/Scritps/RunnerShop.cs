using UnityEngine;
using UnityEngine.UI;

public sealed class RunnerShop : MonoBehaviour
{
    GameObject panel;
    Text coins,status;
    Button coinButton,noAdsButton;
    bool initialized;
    void Start()
    {
        if(DummyIAP.Instance==null)
        {
            var module=new GameObject("DummyIAP").AddComponent<DummyIAP>();
            module.dbUrl="https://networkprog2026-db914-default-rtdb.firebaseio.com";
            module.products[0].title="숲 코인 100개";
            module.products[1].title="전면 광고 제거";
        }
        RunnerFirebase.Button(transform,"테스트 상점",-335,()=>panel.SetActive(true));
        panel=new GameObject("ShopPanel",typeof(Image));panel.transform.SetParent(transform,false);
        var rect=panel.GetComponent<RectTransform>();rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
        panel.GetComponent<Image>().color=new Color(.02f,.05f,.09f);
        RunnerFirebase.Label(panel.transform,"테스트 상점 · 실제 청구 없음",320,25);
        coins=RunnerFirebase.Label(panel.transform,"코인 불러오는 중",235,24);
        status=RunnerFirebase.Label(panel.transform,"서버 연결 중...",145,19);
        coinButton=RunnerFirebase.Button(panel.transform,"코인 상품",45,()=>Buy("coin_100"));
        noAdsButton=RunnerFirebase.Button(panel.transform,"광고 제거",-45,()=>Buy("no_ads"));
        RunnerFirebase.Button(panel.transform,"테스트: Normal / Fail / Pending",-145,()=>{
            if(DummyIAP.Instance!=null&&!DummyIAP.Busy){DummyIAP.Instance.testMode=(TestMode)(((int)DummyIAP.Instance.testMode+1)%3);status.text="테스트 모드: "+DummyIAP.Instance.testMode;}
        }).GetComponentInChildren<Text>().fontSize=18;
        RunnerFirebase.Button(panel.transform,"다시 연결",-235,Initialize);
        RunnerFirebase.Button(panel.transform,"메뉴",-325,()=>{if(!DummyIAP.Busy)panel.SetActive(false);});
        DummyIAP.OnChanged+=Refresh;
        panel.SetActive(false);Initialize();
    }
    void Initialize()
    {
        initialized=false;Refresh();status.text="초기화 중. 실패하면 규칙 확인 후 다시 연결";
        RunnerFirebase.Instance.PrepareShop((uid,token)=>DummyIAP.Init(uid,token,()=>{if(this==null)return;initialized=true;status.text="상점 준비 완료";Refresh();}));
    }
    void OnDestroy(){DummyIAP.OnChanged-=Refresh;}
    void Update(){if(coinButton!=null){coinButton.interactable=initialized&&!DummyIAP.Busy;noAdsButton.interactable=initialized&&!DummyIAP.Busy;}}
    void Refresh()
    {
        if(this==null||coins==null)return;
        coins.text="코인 "+DummyIAP.Coins;
        var coin=DummyIAP.GetProduct("coin_100");var noAds=DummyIAP.GetProduct("no_ads");
        if(coin!=null)coinButton.GetComponentInChildren<Text>().text=coin.title+"\n"+coin.price;
        if(noAds!=null)noAdsButton.GetComponentInChildren<Text>().text=DummyIAP.IsOwned("no_ads")?"광고 제거 · 구매 완료":noAds.title+"\n"+noAds.price;
    }
    void Buy(string id)
    {
        DummyIAP.Buy(id,result=>{if(this==null)return;status.text=result.state==PurchaseState.Success?"구매 완료":result.state==PurchaseState.Pending?"결제 대기 중. 완료 후 자동 반영":"구매 안 됨: "+result.message;Refresh();});
    }
}
