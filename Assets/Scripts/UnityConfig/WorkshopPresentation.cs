using System;
using System.Collections.Generic;
using UnityEngine;

// Scene 1 presentation only. The original DragConfig, checks and transition own game state.
[DefaultExecutionOrder(-240)]
[RequireComponent(typeof(Camera))]
public sealed class WorkshopPresentation : MonoBehaviour {
    [Serializable] private class Part {public string name;public int left,top,right,bottom;}
    [Serializable] private class Rig {public Part[] parts;}
    static readonly Color Night=new Color32(22,32,39,245), Tile=new Color32(40,53,63,255), Edge=new Color32(104,124,135,255), TextColor=new Color32(245,245,238,255), Muted=new Color32(185,205,216,255), Amber=new Color32(255,191,75,255), Good=new Color32(121,226,178,255);
    static readonly Color[] states={Muted,Amber,Good};
    static readonly string[] itemNames={"安全帽","绝缘手套","绝缘鞋","脚扣","登杆脚扣","安全带","安全带","围杆带","安全绳"};
    static readonly string[] joints={"LegFar_Sprite","LegNear_Sprite","Torso_Sprite","ArmFar_Sprite","Head_Sprite","ArmNear_Sprite"};
    readonly List<Sprite> sprites=new List<Sprite>(); readonly List<Slot> slots=new List<Slot>();
    sealed class Slot {public Transform root; public DragConfig drag; public TapCollectItem tap;public GloveAirtightnessTest glove; public SpriteRenderer bg; public TextMesh tag, title; public int index;public int copies;}
    Camera cam;TaskbarCatalog catalog;WorkerGearGate gate;DoorPortalTransfer transfer;WrapStrapImpactTest impact;
    Sprite rounded,bar;Font font;TextMesh stage,title,caption,progress;SpriteRenderer progressFill;Transform header; SpriteRenderer plate; bool ready;
    public bool Ready=>ready;
    private Sprite Asset(string name){var t=Resources.Load<Texture2D>("WorkshopVisual/"+name);if(!t)throw new InvalidOperationException("Workshop asset missing: "+name);var s=Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);sprites.Add(s);return s;}
    void Awake(){
        cam=GetComponent<Camera>();catalog=FindFirstObjectByType<TaskbarCatalog>();if(!catalog||!catalog.worker||!catalog.content)return;
        gate=catalog.worker.GetComponent<WorkerGearGate>();transfer=catalog.worker.GetComponent<DoorPortalTransfer>();impact=catalog.worker.GetComponent<WrapStrapImpactTest>();
        font=Resources.Load<Font>("Scene4ChineseFont");if(!font)font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        rounded=CreatePanel();bar=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,Texture2D.whiteTexture.width,Texture2D.whiteTexture.height),Vector2.one*.5f,Texture2D.whiteTexture.width,0,SpriteMeshType.FullRect);sprites.Add(bar);
        SetupRoom();SetupRig();SetupTray();SetupHeader(); catalog.workshopPresentation=true;ready=true;
    }
    void HideLegacyObjective(){
        catalog.workshopPresentation=true;
        var legacy=transform.Find("TaskObjective");if(legacy&&legacy.gameObject.activeSelf)legacy.gameObject.SetActive(false);
        var panel=transform.Find("TaskObjectivePanel");if(panel&&panel.gameObject.activeSelf)panel.gameObject.SetActive(false);
    }
    void SetupRoom(){
        var room=GameObject.Find("bg_clean_0");room.GetComponent<BackgroundFitter>().enabled=false;
        var sr=room.GetComponent<SpriteRenderer>();sr.sprite=Asset("room");sr.sortingOrder=-10;sr.color=Color.white;Place(sr,Vector3.zero,19.2f,10.8f);room.transform.position=new Vector3(0,0,20);
        var frame=GameObject.Find("frame_0");frame.GetComponent<SpriteRenderer>().enabled=false;
        var opening=GameObject.Find("Doorway");if(opening&&opening.TryGetComponent<SpriteRenderer>(out var openingSprite))openingSprite.enabled=false;
        var door=GameObject.Find("door_0");door.transform.SetParent(room.transform.parent,true);door.transform.rotation=Quaternion.identity;
        var leaf=door.GetComponent<SpriteRenderer>();leaf.sprite=Asset("door");leaf.sortingOrder=-8;leaf.color=Color.white;leaf.flipX=false;leaf.flipY=false;Place(leaf,new Vector3(-7.69375f,-.125f,16),2.0875f,5.05f);
        const float labelX=-7.69375f;RectSprite("Exit plate",room.transform.parent,new Vector3(labelX,2.88f,15),1.87f,.39f,rounded,Night,-7);
        Write("室外电杆区",room.transform.parent,new Vector3(labelX,2.88f,14),.17f,TextColor,-6,TextAnchor.MiddleCenter);
    }
    void SetupRig(){
        var rig=JsonUtility.FromJson<Rig>(Resources.Load<TextAsset>("WorkshopVisual/rig").text);var worker=catalog.worker.transform;
        foreach(var child in worker.GetComponentsInChildren<Transform>(true)){
            int i=Array.IndexOf(joints,child.name);if(i<0)continue;var p=rig.parts[i];var sr=child.GetComponent<SpriteRenderer>();sr.sprite=Asset(p.name);sr.flipX=false;sr.flipY=false;sr.color=Color.white;sr.sortingOrder=0;
            child.rotation=Quaternion.identity;var c=ArtPoint(worker,(p.left+p.right)*.5f,(p.top+p.bottom)*.5f);c.z=worker.position.z-0.015f*i;
            Place(sr,c,(p.right-p.left)*.0065f,(p.bottom-p.top)*.0065f);
            // Put the rig pivot on the illustrated joint, preserving child world geometry.
            float[] px={334,369,360,302,377,397};float[] py={476,475,474,276,200,267};
            var joint=child.parent;var offset=ArtPoint(worker,px[i],py[i]);offset.z=joint.position.z;MovePivot(joint,offset);
        }
        var rootSr=worker.GetComponent<SpriteRenderer>();rootSr.color=new Color(1,1,1,0); // original bounds remain available to gameplay
        var hit=worker.GetComponent<BoxCollider2D>();if(hit){var lo=worker.InverseTransformPoint(ArtPoint(worker,248,1040));var hi=worker.InverseTransformPoint(ArtPoint(worker,454,53));hit.size=new Vector2(hi.x-lo.x,hi.y-lo.y);hit.offset=(lo+hi)*.5f;}
        var head=Anchor(worker,"HeadPoint",351,109);
        var chin=Anchor(worker,"EarPoint",322,180);
        Anchor(worker,"HandPoint",338,565);Anchor(worker,"HandPointFar",280,562);Anchor(worker,"FootPoint",350,1008);Anchor(worker,"FootPointFar",305,977);
        foreach(var d in catalog.content.GetComponentsInChildren<DragConfig>(true)){
            if(d.name=="电工安全帽_0"&&head){
                var bounds=d.GetComponent<SpriteRenderer>().sprite.bounds;
                d.equipPoint=head;d.equipOffset=Vector2.zero;d.equipAngleZ=0f;
                d.equipScale=new Vector3(1.02f/bounds.size.x,.53f/bounds.size.y,1f);
                if(chin)d.earPoint=chin;
                d.strapThickness=.021f;
            }
            if(d.GetComponent<GloveAirtightnessTest>()){
                var bounds=d.GetComponent<SpriteRenderer>().sprite.bounds;
                d.equipScale=new Vector3(.34f/bounds.size.x,-.59f/bounds.size.y,1f);
                foreach(var worn in d.equipClones)if(worn)worn.equipOffset=Vector2.zero;
            }
        }
    }
    static Vector3 ArtPoint(Transform worker,float x,float y)=>worker.position+new Vector3((x-353)*.0065f, (690-y)*.0065f,0);
    static Transform Anchor(Transform root,string name,float x,float y){foreach(var t in root.GetComponentsInChildren<Transform>(true)){if(t.name!=name)continue;var p=ArtPoint(root,x,y);p.z=t.position.z;t.position=p;return t;}return null;}
    static void MovePivot(Transform t,Vector3 dest){var children=new Transform[t.childCount];var positions=new Vector3[children.Length];for(int i=0;i<children.Length;i++){children[i]=t.GetChild(i);positions[i]=children[i].position;}t.position=dest;for(int i=0;i<children.Length;i++)children[i].position=positions[i];}
    void SetupTray(){
        float half=cam.orthographicSize*cam.aspect;
        var rt=catalog.transform;rt.localScale=Vector3.one;rt.localPosition=new Vector3(0,-3.91f,16f);
        var panel=catalog.GetComponent<SpriteRenderer>();panel.enabled=false;
        var mask=catalog.content.parent.GetComponent<SpriteMask>();float width=half*2-.7f;
        var mt=mask.transform;mt.localPosition=new Vector3(0,0,0);mt.localScale=new Vector3(width/mask.sprite.bounds.size.x,1.55f/mask.sprite.bounds.size.y,1);
        catalog.content.SetParent(mt,false);catalog.content.localPosition=Vector3.zero;catalog.content.localScale=new Vector3(1/mt.localScale.x,1/mt.localScale.y,1);
        float spacing=width/5f;catalog.firstSlotLocal=new Vector3(-2*spacing,0f,0);catalog.slotSpacing=spacing;
        plate=RectSprite("装备托盘",rt,new Vector3(0,0,1f),width,1.61f,rounded,Night,30);
        var slotsOrder=new List<Transform>();for(int i=0;i<catalog.items.Length;i++)slotsOrder.Add(catalog.content.Find("Square"+(i+1)));
        for(int i=0;i<slotsOrder.Count;i++){
            var slot=slotsOrder[i];if(!slot)continue;slot.localScale=Vector3.one;
            var sr=slot.GetComponent<SpriteRenderer>();sr.color=Color.clear;
            var model=slot.Find(catalog.items[i].itemName);
            if(!model){foreach(Transform ch in slot)if(ch.gameObject.activeSelf&&(ch.GetComponent<DragConfig>()||ch.GetComponent<TapCollectItem>())){model=ch;break;}}
            if(!model)continue;
            var spec=new Slot{root=slot,drag=model.GetComponent<DragConfig>(),tap=model.GetComponent<TapCollectItem>(),glove=model.GetComponent<GloveAirtightnessTest>(),index=i};
            spec.copies=spec.drag&&spec.drag.equipClones!=null?spec.drag.equipClones.Length:0;
            spec.bg=RectSprite("卡片",slot,new Vector3(0,0,.08f),spacing-.12f,1.34f,rounded,Tile,31);
            spec.title=Write(itemNames[Mathf.Min(i,itemNames.Length-1)],slot,new Vector3(-spacing*.5f+.17f,-.37f,-.14f),.23f,TextColor,42,TextAnchor.MiddleLeft);
            spec.tag=Write("",slot,new Vector3(spacing*.5f-.17f,-.37f,-.14f),.18f,Muted,42,TextAnchor.MiddleRight);
            var icon=model.GetComponent<SpriteRenderer>();if(icon){var old=model.localScale;model.localRotation=Quaternion.identity;float safeWidth=Mathf.Min(1.26f,spacing-.18f);float m=Mathf.Min(safeWidth/icon.sprite.bounds.size.x,.72f/icon.sprite.bounds.size.y);model.localScale=new Vector3(Mathf.Sign(old.x)*m,Mathf.Sign(old.y)*m,1);model.localPosition=new Vector3(0,.17f,-.24f);icon.sortingOrder=40;icon.maskInteraction=SpriteMaskInteraction.None;if(spec.drag){spec.drag.homePosition=model.localPosition;spec.drag.hasHome=true;}}
            slots.Add(spec);
        }
    }
    void SetupHeader(){
        header=new GameObject("任务提示").transform;header.SetParent(transform,false);header.localPosition=new Vector3(-cam.orthographicSize*cam.aspect+.42f,4.65f,4f);
        RectSprite("提示背景",header,new Vector3(2.68f,-.75f,.01f),5.36f,1.50f,rounded,Night,56);
        RectSprite("左标",header,new Vector3(.13f,-.71f,-.01f),.038f,1.15f,bar,Amber,57);
        stage=Write("",header,new Vector3(.28f,-.26f,-.03f),.19f,Amber,58,TextAnchor.MiddleLeft);
        title=Write("",header,new Vector3(.28f,-.68f,-.03f),.34f,TextColor,58,TextAnchor.MiddleLeft);
        caption=Write("",header,new Vector3(.28f,-1.16f,-.03f),.16f,Muted,58,TextAnchor.MiddleLeft);
        progress=Write("",header,new Vector3(5.1f,-.26f,-.03f),.18f,TextColor,58,TextAnchor.MiddleRight);
        RectSprite("进度轨道",header,new Vector3(3.83f,-1.38f,-.01f),2.48f,.035f,bar,Edge,57);
        progressFill=RectSprite("进度填充",header,new Vector3(2.59f,-1.38f,-.04f),.01f,.035f,bar,Amber,58);
    }
    void LateUpdate(){if(!ready)return;
        HideLegacyObjective();
        catalog.GetComponent<SpriteRenderer>().enabled=false;
        bool inspecting=TapCollectItem.AnyRunning||GloveAirtightnessTest.AnyInspecting;
        bool outdoor=transfer&&transfer.IsOutdoor;bool complete=gate&&gate.IsGearComplete;
        float pct=gate?Mathf.Clamp01((float)gate.PreparedCount/Mathf.Max(1,gate.RequiredGear)):0;
        bool trayVisible=outdoor||!complete||DragConfig.IsWornItemDragged;
        plate.enabled=trayVisible;
        Slot picked=null;
        if(outdoor&&impact&&!impact.IsPrerequisiteMet())
            picked=slots.Find(s=>s.root.gameObject.activeInHierarchy&&s.index==6&&!IsReady(s));
        if(picked==null)picked=slots.Find(s=>s.root.gameObject.activeInHierarchy&&!IsReady(s));
        foreach(var s in slots){
            var baseSprite=s.root.GetComponent<SpriteRenderer>();baseSprite.color=Color.clear;
            bool done=IsReady(s);
            bool active=s.root.gameObject.activeInHierarchy&&trayVisible;
            bool focus=s==picked;
            s.bg.enabled=active;s.bg.color=focus?new Color32(99,76,35,255):Tile;
            s.title.GetComponent<MeshRenderer>().enabled=active;s.tag.GetComponent<MeshRenderer>().enabled=active;
            string status=done?"已备齐":s.glove&&!s.glove.Inspected?"待检查":s.tap?(outdoor?"待检查":"待领取"):"待穿戴";
            if(s.tag.text!=status)s.tag.text=status;
            s.tag.color=states[done?2:focus?1:0];
        }
        if(!outdoor){
            stage.text="登杆实训  /  01 · 室内准备";
            progress.text="已备齐  "+(gate?gate.PreparedCount:0)+" / "+(gate?gate.RequiredGear:0);
            if(complete){title.text="装备齐了，前往作业区";caption.text="工人会打开钢门，前往室外电杆。";}
            else if(picked!=null){string n=itemNames[Mathf.Min(picked.index,itemNames.Length-1)];bool check=picked.glove&&!picked.glove.Inspected;
                title.text=(check?"检查":picked.tap?"领取":"穿戴")+n;
                caption.text=check?"点手套放大，再按住做气密性检查。":picked.tap?"点开装备，再点一次确认领取。":"从托盘拖动装备到工人身上。";
            }
        }else{
            stage.text="登杆实训  /  02 · 室外作业";progress.text="电杆作业区";
            if(impact&&!impact.IsPrerequisiteMet()){title.text="先穿戴安全带";caption.text="将安全带拖到工人腰部。";}
            else if(impact&&impact.CanClimb){title.text="装备已就绪";caption.text="点击右上角「爬杆」开始。";}
            else{title.text="继续检查登杆装备";caption.text="穿戴脚扣；点开围杆带和安全绳检查。";}
        }
        progressFill.enabled=!outdoor&&pct>0;progressFill.transform.localPosition=new Vector3(2.59f+pct*1.24f,-1.38f,-.04f);progressFill.transform.localScale=new Vector3(2.48f*pct,.035f,1);
        header.gameObject.SetActive(!inspecting);
    }
    static bool IsReady(Slot slot)=>slot.tap!=null?slot.tap.IsCollected:slot.drag==null||slot.drag.IsEquipped||!slot.drag.gameObject.activeSelf;
    private Sprite CreatePanel(){const int n=96;var p=new Texture2D(n,n,TextureFormat.RGBA32,false);p.name="Workshop rounded UI slice";p.wrapMode=TextureWrapMode.Clamp;var colors=new Color32[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++){float dx=Mathf.Max(0f,11f-Mathf.Min(x,n-1-x)),dy=Mathf.Max(0f,11f-Mathf.Min(y,n-1-y));float d=Mathf.Sqrt(dx*dx+dy*dy);byte a=(byte)Mathf.RoundToInt(Mathf.Clamp01(11.5f-d)*255);colors[y*n+x]=new Color32(255,255,255,a);}p.SetPixels32(colors);p.Apply(false,true);var s=Sprite.Create(p,new Rect(0,0,n,n),Vector2.one*.5f,100f,0,SpriteMeshType.FullRect,new Vector4(12,12,12,12));sprites.Add(s);return s;}
    SpriteRenderer RectSprite(string n,Transform parent,Vector3 lp,float w,float h,Sprite s,Color c,int order){var go=new GameObject(n);go.transform.SetParent(parent,false);go.transform.localPosition=lp;var r=go.AddComponent<SpriteRenderer>();r.sprite=s;r.color=c;r.sortingOrder=order;if(s==rounded){r.drawMode=SpriteDrawMode.Sliced;r.size=new Vector2(w,h);}else r.transform.localScale=new Vector3(w,h,1);return r;}
    TextMesh Write(string s,Transform parent,Vector3 p,float h,Color color,int order,TextAnchor anchor){var g=new GameObject("标注");g.transform.SetParent(parent,false);g.transform.localPosition=p;var t=g.AddComponent<TextMesh>();t.font=font;t.fontSize=48;t.characterSize=h*10f/48f;t.color=color;t.anchor=anchor;t.alignment=anchor==TextAnchor.MiddleRight?TextAlignment.Right:anchor==TextAnchor.MiddleCenter?TextAlignment.Center:TextAlignment.Left;t.text=s;var r=g.GetComponent<MeshRenderer>();r.sharedMaterial=font.material;r.sortingOrder=order;return t;}
    static void Place(SpriteRenderer sr,Vector3 centre,float w,float h){var t=sr.transform;var p=t.parent?t.parent.lossyScale:Vector3.one;var b=sr.sprite.bounds.size;t.localScale=new Vector3(w/(b.x*Mathf.Abs(p.x)),h/(b.y*Mathf.Abs(p.y)),1);t.position=centre;}
    void OnDestroy(){foreach(var sprite in sprites) if(sprite) Destroy(sprite);}
}
