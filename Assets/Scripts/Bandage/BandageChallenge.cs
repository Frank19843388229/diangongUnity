using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>螺旋反折关卡：布面按玩家手势逐段铺设。与桌面 Verlet 沙盒分开，退出不改其姿态。</summary>
internal sealed class BandageChallenge : IBandageLevel
{
    public enum Phase { Anchor, Wind, Reverse, Seal, Complete }
    public Phase Stage { get; private set; }
    public bool Capturing { get { return held; } }
    public void ClearHint(){ hintUntil=0f; }
    public int Folds { get; private set; }
    public float Turns { get; private set; }
    public int Mistakes { get; private set; }
    const int Goal = 4, Samples = 96;
    const float FlipSpan = 0.13f, FirstFold = 1.5f, EndTurn = FirstFold + Goal;
    readonly GameObject root, hud;
    readonly Camera cam;
    readonly Vector3 mid, axis, front, cross;
    readonly float radius, len, width, thick, pitch, start, topAngle, tableTop;
    readonly bool tapered;
    readonly List<Object> owned = new List<Object>();
    readonly Mesh ribbon;
    readonly BandageRollModel roll;
    readonly Transform seal;
    readonly Text title, sub, action, counter, target, retry, back, hall, orbitHint;
    readonly RectTransform ringRect, dot, bar;
    readonly Color ink = new Color(0.075f,0.14f,0.19f,0.96f), mint = new Color(0.46f,0.96f,0.79f);
    Vector3[] verts;
    Vector2[] uv;
    int[] indices;
    readonly float[] across = { -0.5f,-0.47f,-0.435f,-0.405f,-0.38f,0f,0.38f,0.405f,0.435f,0.47f,0.5f };
    float angle, foldAmount, hintUntil;
    int command, lastRows = -1;
    bool held, warned, rolling, rollFacing;
    Vector2 down;
    Font font;
    Vector2 ScreenCenter => (Vector2)cam.WorldToScreenPoint(AxisPoint(Turns));
    /// <summary>
    /// 手势圆环半径。跟着手臂在屏幕上的投影半径走（2 倍，和原来固定值在默认机位下一致）——
    /// 视角能自由转了以后，固定像素半径的环一转就跟手臂脱开。
    /// </summary>
    float RingRadius {
        get {
            Vector3 p=AxisPoint(Turns);
            float dist=Vector3.Dot(p-cam.transform.position,cam.transform.forward);
            if(dist>0.02f){
                float pix=Skin(Axial(Turns))*(Screen.height*0.5f)/(dist*Mathf.Tan(cam.fieldOfView*0.5f*Mathf.Deg2Rad));
                return Mathf.Clamp(pix*2.0f,22f,240f);
            }
            return Mathf.Clamp(Mathf.Min(Screen.width,Screen.height)*0.135f,24f,135f);
        }
    }
    Vector2 Knob => ScreenCenter + new Vector2(Mathf.Sin(Turns*Mathf.PI*2f),Mathf.Cos(Turns*Mathf.PI*2f))*RingRadius;
    Vector2 Mark => (Vector2)cam.WorldToScreenPoint(ClothPoint(Turns,0f));
    float Hit => Mathf.Max(16f, RingRadius*0.45f);

    public BandageChallenge(Transform parent, Camera camera, Vector3 center, Vector3 direction, float length, float r,
        float w, float thickness, Font textFont, bool drawArm)
    {
        cam=camera; mid=center; axis=direction; len=length; radius=r; tapered=drawArm; font=textFont;
        front=Vector3.ProjectOnPlane(cam.transform.position-mid,axis).normalized;
        if(front.sqrMagnitude<0.1f) front=Vector3.Cross(axis,Vector3.up).normalized;
        if(front.sqrMagnitude<0.1f) front=Vector3.forward;
        cross=Vector3.Cross(axis,front).normalized;
        // 布条起始那一圈的收口落在手臂正上方，布卷才有个能搁住的地方。
        Vector3 upDir=Vector3.ProjectOnPlane(Vector3.up,axis); if(upDir.sqrMagnitude<1e-4f)upDir=front; upDir.Normalize();
        topAngle=Mathf.Atan2(Vector3.Dot(upDir,cross),Vector3.Dot(upDir,front));
        width=Mathf.Min(w,len*0.33f); thick=Mathf.Clamp(thickness,0.001f,width*0.06f);
        pitch=Mathf.Min(width*0.5f,(len-width*1.4f)/(Goal+0.8f)); start=-len*0.5f+width*0.65f;
        // 宿主把手臂中轴摆在「桌面 + 臂半径 + 6mm」的高度，反推回桌面高度，布卷落桌要用
        tableTop=mid.y-radius-0.006f;
        root=new GameObject("关卡 · 螺旋反折"); root.transform.SetParent(parent,true);
        Material Mat(Color c,string name) {
            bool srp=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline!=null;
            Shader s=Shader.Find(srp?"Universal Render Pipeline/Lit":"Standard") ?? Shader.Find("Standard");
            var m=new Material(s){name=name}; m.color=c;
            if(m.HasProperty("_Cull")) m.SetFloat("_Cull",0); if(m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness",0.14f);
            owned.Add(m);return m;
        }
        var cloth=Mat(new Color(0.99f,0.97f,0.91f),"棉布 · 红蓝织边"); cloth.mainTexture=BandageHud.Cloth;
        if(drawArm) BuildArm(Mat(new Color(0.84f,0.63f,0.50f),"训练模型 · 肤色"),
            Mat(new Color(0.93f,0.81f,0.75f),"指甲"), Mat(new Color(0.71f,0.49f,0.39f),"指节痕"));
        ribbon=new Mesh(){name="随手势铺设的反折带"}; ribbon.MarkDynamic(); owned.Add(ribbon);
        var strip=new GameObject("绷带 · 连续织边");strip.transform.SetParent(root.transform,false);
        strip.AddComponent<MeshFilter>().sharedMesh=ribbon;strip.AddComponent<MeshRenderer>().sharedMaterial=cloth;
        int cols=across.Length, rows=200;
        verts=new Vector3[rows*cols];uv=new Vector2[verts.Length];indices=new int[(rows-1)*(cols-1)*6];
        int k=0;for(int i=0;i<rows-1;i++)for(int j=0;j<cols-1;j++){int a=i*cols+j;indices[k++]=a;indices[k++]=a+cols;indices[k++]=a+1;indices[k++]=a+1;indices[k++]=a+cols;indices[k++]=a+cols+1;}
        roll=new BandageRollModel(root.transform,"手持布卷",new Color(0.99f,0.975f,0.94f)); seal=Shape(PrimitiveType.Cube,"固定胶带",Mat(new Color(0.89f,0.78f,0.55f),"固定贴"));
        hud=BandageHud.Canvas("包扎挑战界面",75);
        title=BandageHud.Label(BandageHud.Box(hud.transform,"标题",ink),font,"包扎挑战  /  螺旋反折",TextAnchor.MiddleLeft);
        sub=BandageHud.Label(BandageHud.Box(hud.transform,"进度",ink),font,"",TextAnchor.MiddleLeft);
        back=BandageHud.Label(BandageHud.Box(hud.transform,"选关",ink),font,"选关",TextAnchor.MiddleCenter);
        hall=BandageHud.Label(BandageHud.Box(hud.transform,"退出选关",ink),font,"退出选关",TextAnchor.MiddleCenter);
        retry=BandageHud.Label(BandageHud.Box(hud.transform,"重开",ink),font,"重新挑战",TextAnchor.MiddleCenter);
        action=BandageHud.Label(BandageHud.Box(hud.transform,"操作提示",ink),font,"",TextAnchor.MiddleCenter);
        counter=BandageHud.Label(BandageHud.Box(hud.transform,"折数",ink),font,"",TextAnchor.MiddleRight);
        orbitHint=BandageHud.Label(BandageHud.Box(hud.transform,"视角提示",new Color(0.08f,0.24f,0.25f,0.70f)),font,MobileAdapt.OrbitHint,TextAnchor.MiddleCenter);
        target=BandageHud.Label(BandageHud.Box(hud.transform,"定位标记",new Color(0.08f,0.24f,0.25f,0.88f)),font,"◎",TextAnchor.MiddleCenter);
        ringRect=BandageHud.Box(hud.transform,"顺时针手势轨道",new Color(0.25f,0.88f,0.77f,0.64f));
        ringRect.GetComponent<Image>().sprite=BandageHud.Ring;
        dot=BandageHud.Box(hud.transform,"抓取点",new Color(1f,0.70f,0.27f));bar=BandageHud.Box(hud.transform,"进度线",mint);
        Reset();
    }

    Transform Shape(PrimitiveType type,string name,Material mat) {
        var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(root.transform,false);
        var col=go.GetComponent<Collider>();col.enabled=false;Object.Destroy(col);go.GetComponent<Renderer>().sharedMaterial=mat;return go.transform;
    }
    /// <summary>前臂半径：肘端粗、腕端细，腕口再收一道细腰——没有这个细腰，手就像直接从胳膊上长出来的。</summary>
    float Skin(float ax) {
        if(!tapered) return radius;
        float t=Mathf.InverseLerp(-len*0.5f,len*0.5f,ax);
        // 腕端必须明显细于肘端：原来 0.62×radius=0.0419m，比手掌半厚还粗，
        // 前臂末端圆头从掌背上表面探出来，看着像手腕上粘了个球。
        // 收到 0.35×radius=0.0236m，手背才盖得住；绷带沿同一 Skin() 计算，会跟着一起收细。
        float r=Mathf.Lerp(0.35f,1f,t);
        r*=Mathf.Lerp(0.90f,1f,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,0.26f,t)));
        return radius*r;
    }
    /// <summary>
    /// 前臂中轴线上的点。前臂是腕细肘宽的锥形管，轴心一直放在同一高度的话，
    /// 粗的肘端贴桌、细的腕端就悬空 5 cm——手掌搭在桌面上，腕口和手臂之间露出
    /// 一道缝，看着像手被砍断了。按 Skin() 把整根管子往下沉，让下缘始终贴着桌面
    /// （真人前臂搁在桌上也是这样斜着的），腕口才和手掌接得上。
    /// </summary>
    Vector3 Line(float a){
        if(!tapered) return mid+axis*a;
        return mid+axis*a-Vector3.up*((radius+0.006f)-Skin(a));
    }
    void BuildArm(Material skin, Material nail, Material crease) {
        // 皮肤要有高光才看得出体积：Mat() 默认 0.14 太平，整只手会渲染成一块纯色。
        if(skin.HasProperty("_Smoothness")) skin.SetFloat("_Smoothness",0.34f);
        // 前臂：肘端粗、腕端细的锥形管。两端各用四段圆弧收成圆头——只用两段收出来是个斜切的
        // 多边形断口，在画面里比手还扎眼。
        const int n=48, body=11, cap=4, rows=body+cap*2;
        var v=new Vector3[rows*n];var ix=new int[(rows-1)*n*6];int k=0;
        for(int i=0;i<rows;i++){
            float a,rr;
            if(i<cap){                                   // 肘端圆头
                float ang=(cap-i)/(float)cap*Mathf.PI*0.5f;
                float R=Skin(-len*0.5f);
                // 圆头朝掌根里收，不往手外侧伸——伸出去就是那颗露在外面的球。
                rr=R*Mathf.Cos(ang);a=-len*0.5f-R*0.40f*Mathf.Sin(ang);
            }else if(i>=body+cap){                       // 腕端圆头（被手掌挡住，收得圆一点即可）
                float ang=(i-(body+cap)+1)/(float)cap*Mathf.PI*0.5f;
                float R=Skin(len*0.5f);
                rr=R*Mathf.Cos(ang);a=len*0.5f+R*Mathf.Sin(ang);
            }else{
                float s=(i-cap)/(float)(body-1);
                a=(s-0.5f)*len;rr=Skin(a);
            }
            for(int j=0;j<n;j++){float t=j*2*Mathf.PI/n;v[i*n+j]=Line(a)+rr*(front*Mathf.Cos(t)+cross*Mathf.Sin(t));
                if(i==rows-1)continue; int p=i*n+j,q=i*n+(j+1)%n; ix[k++]=p;ix[k++]=q;ix[k++]=p+n;ix[k++]=q;ix[k++]=q+n;ix[k++]=p+n;}
        }
        var m=new Mesh(){name="腕细肘宽的训练前臂",vertices=v,triangles=ix};m.RecalculateNormals();owned.Add(m);
        var go=new GameObject("前臂");go.transform.SetParent(root.transform,false);go.AddComponent<MeshFilter>().sharedMesh=m;go.AddComponent<MeshRenderer>().sharedMaterial=skin;
        // 手：整只手交给 BandageHandArt.Hand 拼（手掌放样 + 四指 + 指甲 + 指节痕 + 两节拇指）。
        // 手在腕上转开一点（真人搭在桌上也是这个姿势）：镜头几乎是顺着前臂看的，
        // 手要是不转，四根手指会全叠在一起，糊成一团。
        Vector3 dorsal=Vector3.up;
        Vector3 fingerDir=(Quaternion.AngleAxis(18f,dorsal)*-axis).normalized;
        // 腕半宽跟 Skin() 的腕端半径对齐（0.60r），再往里收 3%，掌根才不会从腕上鼓出来
        // 手宽固定成第二关的尺寸（掌全宽≈0.093m）：b=0.09、wristHalf=0.045。
        // 不能再跟着前臂半径走，否则前臂一收细手也跟着缩。
        float wristRadius=Skin(-len*0.5f);
        float wristHalf=wristRadius*0.97f;
        // 手掌平放在桌面上：掌底和手臂下缘齐平。腕心 = 桌面 + 掌半厚（= 0.50×腕宽，
        // 和 BandageHandArt 里的 tRoot 同一系数——腕口加厚到和前臂腕端一样高，
        // 前臂的圆头才压不进？反过来：掌背要盖得住前臂腕端，腕口厚度就必须跟前臂半径齐平，
        // 否则从侧面看，前臂那截圆柱像从手掌背上支出来，手就像接不上。
        float palmHalf=wristHalf*2f*0.500f;
        // 腕口按 Skin() 沉到桌面后，掌根再往臂里塞 1.4 cm：掌根那个平口被前臂端头盖住，
        // 否则腕口那道硬切边就露在外面，看着像手是断的、单独摆在手臂前面。
        Vector3 wrist=Line(-len*0.5f)+axis*0.014f-dorsal*(wristRadius-palmHalf);
        BandageHandArt.Hand(root.transform,skin,nail,crease,
            wrist,fingerDir,dorsal,wristHalf,cam.transform.position,owned);
    }
    float Axial(float t){float spiral=Mathf.Clamp(t-1f,0f,Goal+0.5f);return start+pitch*(spiral+0.23f*Mathf.Sin(2*Mathf.PI*spiral));}
    Vector3 AxisPoint(float t)=>Line(Axial(t));
    /// <summary>布面点：沿螺旋展开面算，折线处镜像布面（保证红蓝织边翻面）。</summary>
    Vector3 ClothPoint(float t,float q) {
        int nearest=Mathf.Clamp(Mathf.RoundToInt(t-FirstFold-FlipSpan*0.5f),0,Goal-1);
        float at=FirstFold+nearest+FlipSpan*0.5f,d=t-at;
        float before=(nearest%2==0)?1f:-1f,sideSign=d<=0?before:-before;
        float envelope=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0.23f,0.47f,Mathf.Abs(d)));
        float distance=width*2.5f*d+before*q;
        float z=Mathf.Lerp(Axial(t)+q*sideSign,Axial(at)+0.34f*width-Mathf.Abs(distance),envelope);
        float theta=(t-1f)*2f*Mathf.PI+topAngle-before*q/radius*0.42f*envelope;
        Vector3 rad=front*Mathf.Cos(theta)+cross*Mathf.Sin(theta);
        float crease=1f-Mathf.Clamp01(Mathf.Abs(distance)/(thick*2.5f));
        float rr=Skin(z)+thick*(0.8f+0.65f*t+envelope*(crease*0.65f+Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-thick,thick,distance))*0.95f));
        return Line(z)+rad*rr;
    }
    void BuildIndices(int rows){
        int cols=across.Length,need=(rows-1)*(cols-1)*6;
        if(indices==null||indices.Length<need)indices=new int[need];
        int k=0;for(int i=0;i<rows-1;i++)for(int j=0;j<cols-1;j++){int a=i*cols+j;indices[k++]=a;indices[k++]=a+cols;indices[k++]=a+1;indices[k++]=a+1;indices[k++]=a+cols;indices[k++]=a+cols+1;}
    }
    void DrawCloth(){
        float shown=Mathf.Max(0.026f,Turns);int cols=across.Length,rows=Mathf.CeilToInt(shown*Samples)+1,need=rows*cols;
        if(verts==null||verts.Length<need){verts=new Vector3[need];uv=new Vector2[need];}
        for(int i=0;i<rows;i++){
            float t=Mathf.Min(i/(float)Samples,shown);
            for(int j=0;j<cols;j++){int a=i*cols+j;verts[a]=ClothPoint(t,across[j]*width);uv[a]=new Vector2(across[j]+0.5f,t*2f*Mathf.PI*radius/width);}
        }
        ribbon.SetVertices(verts,0,need);ribbon.SetUVs(0,uv,0,need);
        if(lastRows!=rows){BuildIndices(rows);lastRows=rows;}
        ribbon.SetIndices(indices,0,(rows-1)*(cols-1)*6,MeshTopology.Triangles,0);
        ribbon.RecalculateNormals();ribbon.RecalculateBounds();
        Vector3 p=ClothPoint(shown,0f);
        Vector3 normal=Vector3.ProjectOnPlane(p-AxisPoint(shown),axis);
        if(normal.sqrMagnitude<1e-8f)normal=front;normal.Normalize();
        float rr=width*Mathf.Lerp(0.38f,0.20f,Mathf.InverseLerp(1f,EndTurn,shown));
        // 布卷就压在布条还露在外面的那一端上，卷轴顺着前臂，靠自身接触支撑，不悬空也不歪着立起来。
        Vector3 rest=p+normal*(rr+thick*0.4f);
        // 布卷半径比腕面离桌面的高度还大，绕到手臂下缘时直接跟过去会扎进桌面：
        // 这一段让它落到桌面上、贴着手臂近侧，看起来是布卷搁在桌上被牵着走。
        float floorY=tableTop+rr;
        if(rest.y<floorY){
            // 沿桌面方向往手臂近侧让开（front 带俯角，直接用它会让水平偏移缩水，布卷就套在手臂上）
            Vector3 side=Vector3.ProjectOnPlane(front,Vector3.up);
            if(side.sqrMagnitude<1e-6f) side=Vector3.ProjectOnPlane(cross,Vector3.up);
            side.Normalize();
            Vector3 beside=AxisPoint(shown)+side*(Skin(Axial(shown))+rr*0.92f);
            beside.y=floorY;
            rest=Vector3.Lerp(rest,beside,Mathf.Clamp01((floorY-rest.y)/(rr*1.2f)));
            rest.y=floorY;
        }
        roll.Pose(rest,axis,rr,width*0.98f);
        rollFacing=Vector3.Dot(normal,cam.transform.position-p)>0.02f;
        roll.Visible(Stage!=Phase.Seal&&Stage!=Phase.Complete);
        seal.gameObject.SetActive(Stage==Phase.Complete);
        if(Stage==Phase.Complete){seal.position=p+normal*thick;seal.rotation=Quaternion.LookRotation(axis,normal);seal.localScale=new Vector3(width*0.32f,thick,width*0.80f);}
    }
    void Reset(){
        Stage=Phase.Anchor;Turns=1.0f;Folds=0;Mistakes=0;foldAmount=0;lastRows=-1;hintUntil=0;CancelPointer();
        ribbon.Clear();DrawCloth();Layout();
    }
    public void CancelPointer(){held=false;rolling=false;warned=false;command=0;}
    void Warn(string msg){if(!warned){Mistakes++;warned=true;}action.text=msg;hintUntil=Time.unscaledTime+1.15f;}
    /// <summary>只提示、不计失误。「这一下没抓到东西」不算操作错误——尤其现在拖空白处是转视角。</summary>
    void Hint(string msg){action.text=msg;hintUntil=Time.unscaledTime+1.15f;}
    void Next(Phase p){Stage=p;held=false;rolling=false;hintUntil=0;}
    public bool Input(BandagePointer.State s){
        Layout(); if(s.canceled){CancelPointer();return false;}
        bool hitRetry=BandageHud.Inside(retry,s.position),hitBack=BandageHud.Inside(back,s.position),hitHall=BandageHud.Inside(hall,s.position);
        if(s.pressed){command=hitRetry?2:hitBack?3:hitHall?4:0;held=false;rolling=false;warned=false;down=s.position;
            if(command==0){bool onRoll=rollFacing && roll.Covers(s.position,cam,6f);
                if(Stage==Phase.Wind){bool onKnob=Vector2.Distance(s.position,Knob)<=Hit;rolling=onRoll;held=onKnob||onRoll;angle=Heading(s.position);
                    if(!held)Hint("抓住金色抓取点或布卷，顺时针沿圆环拖动");}
                else if(Stage!=Phase.Complete){held=Vector2.Distance(s.position,Mark)<=Hit*1.25f || onRoll;if(!held)Hint("请从布面上的标记开始");}}}
        if(command!=0){if(s.released){int c=command;CancelPointer();if(c==2 && hitRetry)Reset();if(c==3 && hitBack)return true;if(c==4 && hitHall)LevelExit.ToLevelSelect();}return false;}
        if(held && (s.held || s.released)){
            if(Stage==Phase.Wind){Vector2 d=s.position-ScreenCenter;float a=Heading(s.position),delta=Mathf.DeltaAngle(angle,a);angle=a;
                bool free=rolling;
                bool stray=free?Mathf.Abs(delta)>90f:(Mathf.Abs(d.magnitude-RingRadius)>Hit || Mathf.Abs(delta)>75f);
                if(stray){held=false;rolling=false;Warn(free?"拖得太快，跟着布卷慢慢绕":"偏离圆环了，从金点接着绕");}
                else if(delta < -1.8f){held=false;rolling=false;Warn("方向反了，从金点顺时针继续");}
                else if(delta>0f){float limit=Folds<Goal?FirstFold+Folds:EndTurn;Turns=Mathf.Min(limit,Turns+delta/360f);
                    if(Turns>=limit-0.002f){Turns=limit;foldAmount=0;Next(Folds<Goal?Phase.Reverse:Phase.Seal);}DrawCloth();}}
            else if(Stage==Phase.Reverse){var drag=s.position-down;float needed=RingRadius*0.95f;
                if(drag.y>Hit || Mathf.Abs(drag.x)>needed){Warn("保持折点，向下翻，不要横拉");held=false;}
                else {float f=Mathf.Clamp01(-drag.y/needed);if(f>foldAmount){foldAmount=f;Turns=FirstFold+Folds+f*FlipSpan;DrawCloth();}
                    if(f>=1f){Folds++;Next(Phase.Wind);}}}
            else if(s.released && Vector2.Distance(s.position,down)<=Hit && Vector2.Distance(s.position,Mark)<Hit*1.25f){
                if(Stage==Phase.Anchor)Next(Phase.Wind);else if(Stage==Phase.Seal){Next(Phase.Complete);DrawCloth();}}}
        if(s.released){if(held && Stage==Phase.Reverse && foldAmount>0){Turns=FirstFold+Folds;foldAmount=0;lastRows=-1;ribbon.Clear();DrawCloth();Warn("这一折还没压好，重新向下拉到底");}held=false;rolling=false;}
        Layout();return false;
    }
    float Heading(Vector2 p){Vector2 d=p-ScreenCenter;return Mathf.Atan2(d.x,d.y)*Mathf.Rad2Deg;}
    static readonly string[] Instructions={"点按腕侧标记，压住带头","抓住金点，沿圆环顺时针拖动 · 松手可续绕","按住折点，向下拖过一圈半径，翻转红蓝布边","点按带尾标记，贴上固定带","包扎完成 · 可以重新挑战"};
    static readonly string[] Stages={"01  起头","02  绕行","03  反折","04  固定","05  完成"};
    int lastFold=-1,lastPhase=-1,lastMistakes=-1;
    void Layout(){float w=Screen.width,h=Screen.height,u=Mathf.Min(w/860f,h/460f);float pad=12*u,bh=35*u;
        // 排版直接避开安全区（刘海 / 圆角 / 手势条），只靠事后把 HUD 推进去会撞上同一排的邻居
        float left=pad+MobileAdapt.InsetLeft,right=w-pad-MobileAdapt.InsetRight;
        float bottom=pad+MobileAdapt.InsetBottom,top=h-pad-MobileAdapt.InsetTop,row=top-bh/2;
        BandageHud.Fit(title,left+107*u,row,214*u,bh,18*u);
        BandageHud.Fit(hall,right-48*u,row,96*u,bh,14*u);
        BandageHud.Fit(back,right-144*u,row,84*u,bh,14*u);
        BandageHud.Fit(retry,right-240*u,row,92*u,bh,14*u);
        float titleRight=left+214*u,retryLeft=right-286*u;
        BandageHud.Fit(orbitHint,(titleRight+retryLeft)*0.5f,row,Mathf.Max(70f,Mathf.Min(250*u,retryLeft-titleRight-10*u)),bh,13*u);
        BandageHud.Fit(action,(left+right)*0.5f,bottom+bh/2,right-left,bh,16*u);BandageHud.Fit(sub,left+59*u,bottom+bh+18*u,118*u,28*u,14*u);BandageHud.Fit(counter,right-116*u,bottom+bh+18*u,232*u,28*u,14*u);
        if(lastFold!=Folds || lastPhase!=(int)Stage || lastMistakes!=Mistakes){sub.text=Stages[(int)Stage];counter.text=Stage==Phase.Complete?"通关  ·  "+Mathf.Max(0,100-5*Mistakes)+" 分":"反折  "+Folds+" / "+Goal+"     失误  "+Mistakes;lastFold=Folds;lastPhase=(int)Stage;lastMistakes=Mistakes;}
        if(Time.unscaledTime>=hintUntil)action.text=Instructions[(int)Stage];float progress=Mathf.InverseLerp(0.5f,EndTurn,Turns);BandageHud.Place(bar,new Vector2(left+(right-left)*progress/2,bottom+bh+1*u),(right-left)*progress,2*u);
        bool wind=Stage==Phase.Wind;ringRect.gameObject.SetActive(wind);dot.gameObject.SetActive(wind);target.transform.parent.gameObject.SetActive(!wind && Stage!=Phase.Complete);
        if(wind){BandageHud.Place(ringRect,ScreenCenter,2*RingRadius,2*RingRadius);BandageHud.Place(dot,Knob,16*u,16*u);}else {Vector2 p=Mark;BandageHud.Fit(target,p.x,p.y,32*u,32*u,21*u);target.text=Stage==Phase.Reverse?"↓":"◎";}
    }
    // 退出播放时宿主先被销毁、关卡对象可能已经没了，这里必须空安全，否则 OnDestroy 里会抛 MissingReference
    public void Dispose(){
        if(root!=null)root.SetActive(false);
        if(hud!=null)hud.SetActive(false);
        if(roll!=null)roll.Dispose();
        if(root!=null)Object.Destroy(root);
        if(hud!=null)Object.Destroy(hud);
        foreach(var o in owned)if(o!=null)Object.Destroy(o);}
}
