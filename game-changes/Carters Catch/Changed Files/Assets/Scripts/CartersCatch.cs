using System;
using System.IO;
using UnityEngine;

public sealed class CartersCatch : MonoBehaviour
{
    [Serializable] public class ScoreRecord { public string gameId="carters-catch"; public string sessionId; public int score; public int fishCaught; public bool completed; public string timestampUtc; }
    sealed class Fish { public string name,fact; public int points; public Color color; public float x,y,speed; public int index; public Fish(string n,string f,int p,string c){name=n;fact=f;points=p;ColorUtility.TryParseHtmlString(c,out color);} }
    Fish[] species = {
        new Fish("Bluegill","Bluegill are sunfish with a dark flap near each gill.",50,"#E8B957"),
        new Fish("Black crappie","Black crappie have irregular dark speckles on their sides.",75,"#A8BCC4"),
        new Fish("Channel catfish","Catfish use whisker-like barbels to sense their surroundings.",100,"#B59BC9"),
        new Fish("Largemouth bass","A largemouth bass has a mouth that extends behind its eye.",125,"#96B96E"),
        new Fish("Alabama bass","Alabama bass are a prominent black bass in Carters Lake.",150,"#79A68A"),
        new Fish("Walleye","Walleye have eyes adapted to seeing in dim light.",200,"#D9C578"),
        new Fish("Striped bass","Striped bass have long dark stripes along their sides.",250,"#B5D1D8"),
        new Fish("Hybrid striped bass","Georgia DNR stocks hybrid striped bass in Carters Lake.",300,"#D9A4A0") };
    float castAnim, visualClock; int stage, bait, rod, bobber, setupStep, equipmentMenu; bool configuring, tutorial, tutorialCaught, tutorialOpened; Texture2D tackleIcon, titleArt; Texture2D[] rodArt, baitArt; Font uiFont, displayFont; float castClock, castPower, biteLeft, bobX; readonly string[] baitNames={"Earthworms","Minnows","Artificial lure"}; readonly string[] rodNames={"Honey","Berry","Lake","Lilac","Coral","Forest","Sky","Midnight","Peach"}; readonly string[] rodColors={"#D9A54A","#C7749A","#398E91","#A28BD5","#E87570","#52885F","#75B9E3","#384D75","#F4B58D"};
    readonly string[] baitDescriptions={"A classic favorite for bluegill and channel catfish.","Great for crappie, walleye and striped bass.","Try for largemouth, Alabama and hybrid striped bass."};
    readonly string[] bobNames={"Classic","Berry drop","Sunshine","Lagoon","Lavender","Peach stripe"};
    readonly string[] bobColors={"#E86B65","#D678AC","#EBC455","#46B7B0","#A18BD5","#F3A77E"}; readonly float[] waits={1.5f,3.5f,2.5f,3f,2f,5f,4.5f,4f};
    readonly string[] photoNames={"bluegill","black-crappie","channel-catfish","largemouth-bass","alabama-bass","walleye","striped-bass","hybrid-striped-bass"};
    bool[] externalPhotos;
    Fish[] swimming = new Fish[6]; Texture2D white, background, rounded; Texture2D[] bobSprites; Texture2D[] sprites, photos; Fish hooked; float reelTime, reelDuration, reelPhase; Vector2 touchPoint; bool touchPending; string feedback=""; float feedbackTime; readonly int[] weights={23,7,12,12,26,5,6,9}; readonly int[] awards={50,200,100,100,50,300,250,150}; readonly float[] windows={.42f,.23f,.34f,.34f,.42f,.15f,.18f,.28f}; readonly string[] tiers={"Common","Uncommon","Regular","Regular","Common","Rare","Rare","Uncommon"}; GUIStyle heading, body, button, small, practiceHeading; float drawBack, castStartAngle; int mode,score,caught,best; float remaining,factTime,idle; Fish last; string session,scorePath,status=""; bool saved; float sx,sy,scale; const float W=1280,H=720;
    static Color C(string hex){ColorUtility.TryParseHtmlString(hex,out Color c);return c;}
    void Awake(){Application.targetFrameRate=30; QualitySettings.vSyncCount=0; Screen.sleepTimeout=SleepTimeout.NeverSleep; Input.simulateMouseWithTouches=false; white=Texture2D.whiteTexture; background=Resources.Load<Texture2D>("Art/lake"); if(background==null)background=MakeBackground(); tackleIcon=Resources.Load<Texture2D>("Art/tackle"); rounded=MakeRounded(); titleArt=Resources.Load<Texture2D>("Art/title"); rodArt=new Texture2D[rodNames.Length]; for(int i=0;i<rodArt.Length;i++)rodArt[i]=Resources.Load<Texture2D>("Art/rod"+i); baitArt=new Texture2D[baitNames.Length]; for(int i=0;i<baitArt.Length;i++)baitArt[i]=Resources.Load<Texture2D>("Art/bait"+i); bobSprites=new Texture2D[bobNames.Length]; for(int i=0;i<bobSprites.Length;i++)bobSprites[i]=MakeBobber(i); sprites=new Texture2D[species.Length]; photos=new Texture2D[species.Length]; externalPhotos=new bool[species.Length]; for(int i=0;i<species.Length;i++){species[i].points=awards[i]; species[i].index=i; sprites[i]=Resources.Load<Texture2D>("FishSprites/fish"+i); if(sprites[i]==null)sprites[i]=MakeFish(species[i],i); photos[i]=LoadPhoto(i);} best=PlayerPrefs.GetInt("CartersCatchBest",0); scorePath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KSUGameLauncher","live_score.json"); var args=Environment.GetCommandLineArgs(); for(int i=0;i<args.Length-1;i++)if(args[i]=="--score-file")scorePath=args[i+1]; }
    Texture2D LoadPhoto(int index){
        // StreamingAssets is copied as ordinary files into Windows builds.
        // Load only once at startup; replacement files take effect on restart.
        string folder=Path.Combine(Application.streamingAssetsPath,"FishPhotos");
        foreach(string ext in new[]{".jpg",".png",".jpeg"}){
            string path=Path.Combine(folder,photoNames[index]+ext);
            Texture2D tex=null;
            try{
                if(!File.Exists(path))continue;
                if(new FileInfo(path).Length>4*1024*1024)throw new IOException("Photo exceeds 4 MB");
                tex=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(!ImageConversion.LoadImage(tex,File.ReadAllBytes(path),true))throw new IOException("Invalid image");
                if(tex.width>2048||tex.height>2048)throw new IOException("Photo exceeds 2048 pixels per side");
                tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;
                externalPhotos[index]=true;return tex;
            }catch(Exception e){if(tex!=null)Destroy(tex);Debug.LogWarning("Fish image "+photoNames[index]+": "+e.Message);}
        }
        return Resources.Load<Texture2D>("FishPhotos/fish"+index);
    }
    void OnDestroy(){if(photos!=null&&externalPhotos!=null)for(int i=0;i<photos.Length;i++)if(externalPhotos[i]&&photos[i]!=null)Destroy(photos[i]);}
    void StartRound(){tutorial=false;tutorialCaught=false;tutorialOpened=false;configuring=false;equipmentMenu=0;score=0;caught=0;remaining=120;stage=0;castAnim=0;drawBack=0;visualClock=0;castClock=0;factTime=0;last=null;hooked=null;feedback="";feedbackTime=0;session=Guid.NewGuid().ToString("N");saved=false;status="";mode=1;idle=0;for(int i=0;i<swimming.Length;i++)Spawn(i,true);}
    void StartTutorial(){StartRound();tutorial=true;}
    void Spawn(int i,bool initial){int r=UnityEngine.Random.Range(0,100),index=0; while(index<weights.Length-1 && r>=weights[index]){r-=weights[index];index++;} var s=species[index]; swimming[i]=new Fish(s.name,s.fact,s.points,ColorUtility.ToHtmlStringRGB(s.color).Insert(0,"#")){index=index,x=initial?UnityEngine.Random.Range(80f,1080f):-160,y=270+i*65,speed=UnityEngine.Random.Range(60f,90f)+ (s.points/50f-1)*18};}
    void Update(){
        if(Input.GetKeyDown(KeyCode.Escape)){Exit();return;}
        for(int i=0;i<Input.touchCount;i++){Touch t=Input.GetTouch(i); if(t.phase==TouchPhase.Ended && !touchPending){touchPoint=new Vector2(t.position.x,Screen.height-t.position.y);touchPending=true;break;}}
        float dt=Time.unscaledDeltaTime;
        if(mode==1){
            if(equipmentMenu!=0)return;
            if(last!=null){factTime-=dt;if(factTime<=0&&!tutorial)last=null;return;}
            visualClock+=dt;drawBack=Mathf.MoveTowards(drawBack,stage==1?1f:0f,dt*2.5f);if(!tutorial)remaining=Mathf.Max(0,remaining-dt);feedbackTime=Mathf.Max(0,feedbackTime-dt);
            for(int i=0;i<swimming.Length;i++){swimming[i].x+=swimming[i].speed*dt;if(swimming[i].x>W+100)Spawn(i,false);}
            if(stage==1){castClock+=dt;castPower=Mathf.PingPong(castClock*.85f,1);}
            if(stage==4){castAnim+=dt;if(castAnim>=.85f){stage=2;castAnim=.85f;}}
            if(stage==2){biteLeft-=dt;if(biteLeft<=0){stage=3;reelTime=0;reelPhase=0;reelDuration=5;}}
            else if(stage==3){reelTime+=dt;reelPhase=Mathf.PingPong(reelTime*(1.0f+hooked.points/350f),1);if(reelTime>=reelDuration){hooked=null;stage=0;feedback="It swam away! Cast again.";feedbackTime=2;}}
            if(!tutorial&&remaining<=0){hooked=null;Finish();}
        }else if(mode==2){idle+=dt;if(idle>90)Exit();}
    }
    void Cast(){
        if(stage==0){stage=1;castClock=0;castPower=0;return;}
        if(stage!=1)return;
        bool good=castPower>=.55f && castPower<=.85f;
        bobX=400+castPower*470;
        float[] adjusted=new float[species.Length];float total=0;
        for(int i=0;i<species.Length;i++){
            bool favored=(bait==0&&(i==0||i==2))||(bait==1&&(i==1||i==5||i==6))||(bait==2&&(i==3||i==4||i==7));
            adjusted[i]=weights[i]*(favored?1.55f:1f)*(!good&&awards[i]>=150?.65f:1f);total+=adjusted[i];
        }
        float pick=UnityEngine.Random.Range(0f,total);int index=0;while(index<adjusted.Length-1&&pick>=adjusted[index]){pick-=adjusted[index];index++;}
        if(tutorial)index=0;hooked=species[index];biteLeft=waits[index]+UnityEngine.Random.Range(.3f,1.3f)+(good?0:1.5f);castStartAngle=Mathf.Lerp(-48,-118,Mathf.SmoothStep(0,1,drawBack));stage=4;castAnim=0;
        feedback=good?"Nice cast! Watch the bobber.":"Short cast! The fish may take longer.";feedbackTime=3;
    }
    void Reel(){if(stage!=3||hooked==null)return;float half=windows[hooked.index]/2; if(Mathf.Abs(reelPhase-.5f)<=half){if(tutorial){tutorialCaught=true;}else{score+=hooked.points;caught++; LeaderboardBridge.ReportScore(score);} last=hooked;factTime=20;}else{feedback="Almost! Cast again.";feedbackTime=2;}hooked=null;stage=0;}

    void Finish(){mode=2;idle=0;if(score>best){best=score;PlayerPrefs.SetInt("CartersCatchBest",best);PlayerPrefs.Save();}SaveScore(true);}
    void SaveScore(bool complete){if(saved)return;try{var record=new ScoreRecord{sessionId=session,score=score,fishCaught=caught,completed=complete,timestampUtc=DateTime.UtcNow.ToString("o")};string path=Path.GetFullPath(scorePath);Directory.CreateDirectory(Path.GetDirectoryName(path));string temp=path+"."+session+".tmp";File.WriteAllText(temp,JsonUtility.ToJson(record,true));if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);saved=true;status="Score saved";}catch(Exception e){Debug.LogWarning("Score export: "+e.Message);status="Score not saved to launcher";}}
    void Exit(){
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying=false;
#else
        Application.Quit();
#endif
    }
    void BeginSetup(){configuring=true;setupStep=1;mode=0;}
    void InitStyles(){if(heading!=null)return;uiFont=Font.CreateDynamicFontFromOSFont(new[]{"Segoe UI","Arial"},27);displayFont=Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Segoe UI"},52);heading=new GUIStyle(GUI.skin.label){fontSize=52,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};if(displayFont!=null)heading.font=displayFont;heading.normal.textColor=C("#244C46");body=new GUIStyle(heading){fontSize=27,fontStyle=FontStyle.Normal,wordWrap=true};if(uiFont!=null)body.font=uiFont;small=new GUIStyle(body){fontSize=19};foreach(var st in new[]{heading,body,small}){foreach(var state in new[]{st.normal,st.hover,st.active,st.focused,st.onNormal,st.onHover,st.onActive,st.onFocused})state.textColor=C("#244C46");}practiceHeading=new GUIStyle(heading){fontSize=34,wordWrap=true};button=new GUIStyle(GUIStyle.none){fontSize=25,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,wordWrap=true};if(uiFont!=null)button.font=uiFont;foreach(var state in new[]{button.normal,button.hover,button.active,button.focused,button.onNormal,button.onHover,button.onActive,button.onFocused}){state.background=null;state.textColor=C("#FFF8E5");}}

    void Rect(float x,float y,float w,float h,Color c){GUI.color=c;GUI.DrawTexture(new Rect(x,y,w,h),white);GUI.color=Color.white;}
    void Label(float x,float y,float w,float h,string t,GUIStyle style){GUI.Label(new Rect(x,y,w,h),t,style);}
    bool Button(float x,float y,float w,float h,string t){var rect=new Rect(x,y,w,h); TintRound(new Rect(x,y+3,w,h),C("#39583F"));TintRound(rect,C(rect.Contains(Event.current.mousePosition)?"#668D49":"#537A42")); bool hit=GUI.Button(rect,t,button); if(TouchHit(rect))hit=true;return hit;}
    bool TouchHit(Rect rect){if(!touchPending||Event.current.type!=EventType.Repaint)return false;Vector2 p=new Vector2((touchPoint.x-sx)/scale,(touchPoint.y-sy)/scale);if(!rect.Contains(p))return false;touchPending=false;return true;}
    void TintRound(Rect r,Color c){GUI.color=c;GUI.DrawTexture(r,rounded,ScaleMode.StretchToFill);GUI.color=Color.white;}
    void Panel(float x,float y,float w,float h){TintRound(new Rect(x+5,y+7,w,h),new Color(.08f,.22f,.24f,.23f));TintRound(new Rect(x,y,w,h),C("#C5A77B"));TintRound(new Rect(x+3,y+3,w-6,h-6),C("#FFF2D6"));}
    Texture2D MakeRounded(){int n=64;var t=new Texture2D(n,n,TextureFormat.RGBA32,false);var a=new Color32[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++){float dx=Mathf.Max(0,9-Mathf.Min(x,n-1-x)),dy=Mathf.Max(0,9-Mathf.Min(y,n-1-y));a[y*n+x]=new Color(1,1,1,Mathf.Clamp01(9.5f-Mathf.Sqrt(dx*dx+dy*dy)));}t.SetPixels32(a);t.Apply(false,true);return t;}
    Texture2D MakeBobber(int i){int n=96;var t=new Texture2D(n,n,TextureFormat.RGBA32,false);var a=new Color32[n*n];Color tint=C(bobColors[i]);for(int y=0;y<n;y++)for(int x=0;x<n;x++){float dx=x-48,dy=y-44;float rx=i==1||i==4?20:i==2?31:27,ry=i==1||i==4?34:i==2?25:29;float d=dx*dx/(rx*rx)+dy*dy/(ry*ry);Color c=Color.clear;if(d<=1){c=(i==5?((y/12)%2==0?tint:C("#FFF6E2")):y<44?C("#FFF6E2"):tint);if(d>.85f)c=Color.Lerp(c,C("#324F52"),.45f);if((x-39)*(x-39)+(y-56)*(y-56)<23)c=C("#FFFFFF");}if(Mathf.Abs(dx)<3&&y>44+ry&&y<90)c=C("#324F52");a[y*n+x]=c;}t.SetPixels32(a);t.Apply(false,true);return t;}
    void RodPreview(float x,float y,float w,Color c){int i=Array.FindIndex(rodColors,v=>C(v)==c);if(i<0)i=rod;GUI.DrawTexture(new Rect(x,y-8,w,60),rodArt[i],ScaleMode.ScaleToFit);}
    void TitleSign(float x,float y,float w,float h){if(titleArt!=null)GUI.DrawTexture(new Rect(x,y,w,h),titleArt,ScaleMode.ScaleToFit);else Label(x,y,w,h,"Carters Catch",heading);}
    void ChoiceCard(Rect r,bool chosen){TintRound(r,C(chosen?"#466C3E":"#D7C29A"));TintRound(new Rect(r.x+4,r.y+4,r.width-8,r.height-8),C(chosen?"#DCEAB9":"#FFF8E5"));}
    bool CardHit(Rect r){return GUI.Button(r,GUIContent.none,GUIStyle.none)||TouchHit(r);}
    void EquipmentPage(int step,bool inGame){
        Panel(185,82,910,566);
        if(inGame)Label(205,92,870,44,"Tackle box  /  Fishing paused",small);else {for(int k=1;k<=3;k++){float x=300+(k-1)*230;TintRound(new Rect(x,99,220,38),C(k==step?"#DCEAB9":"#F3E2BF"));Label(x,99,220,38,k==1?"1  Rod":k==2?"2  Bait":"3  Bobber",small);}}
        Label(205,137,870,64,step==1?"Choose your rod":step==2?"Choose your bait":"Choose your bobber",heading);
        if(step==1){for(int i=0;i<rodNames.Length;i++){float x=240+(i%3)*270,y=220+(i/3)*104;var r=new Rect(x,y,250,92);ChoiceCard(r,rod==i);RodPreview(x+38,y+3,170,C(rodColors[i]));Label(x+12,y+53,226,34,rodNames[i],body);if(CardHit(r))rod=i;}}
        else if(step==2){for(int i=0;i<3;i++){float x=240+i*270;var r=new Rect(x,220,250,302);ChoiceCard(r,bait==i);DrawBait(x+78,238,i);Label(x+12,390,226,100,baitDescriptions[i],body);if(Button(x+12,335,226,48,baitNames[i])||CardHit(r))bait=i;}}
        else {for(int i=0;i<bobNames.Length;i++){float x=240+(i%3)*270,y=215+(i/3)*151;var r=new Rect(x,y,250,140);ChoiceCard(r,bobber==i);GUI.DrawTexture(new Rect(x+85,y+1,80,80),bobSprites[i],ScaleMode.ScaleToFit);Label(x+12,y+88,226,42,bobNames[i],body);if(CardHit(r))bobber=i;}}
        if(inGame){if(Button(440,565,400,60,"Back to tackle box"))equipmentMenu=4;}
        else {if(Button(230,565,220,60,"Back")){if(setupStep==1)configuring=false;else setupStep--;}if(Button(765,565,285,60,step==3?"Continue":"Next")){if(step==3)setupStep=4;else setupStep++;}}
    }
    void OpenTackle(){
        TintRound(new Rect(255,155,770,180),C("#546B38"));TintRound(new Rect(270,168,740,150),C("#D9A65F"));TintRound(new Rect(283,181,714,124),C("#F8E5BB"));
        Label(310,192,660,55,"Your tackle box",practiceHeading);Label(310,250,660,40,"Fishing paused",body);
        TintRound(new Rect(235,320,810,300),C("#465C35"));TintRound(new Rect(247,325,786,240),C("#C9A46C"));
        for(int i=0;i<3;i++){float x=263+i*253;var r=new Rect(x,340,241,194);ChoiceCard(r,false);if(i==0)RodPreview(x+35,390,171,C(rodColors[rod]));else if(i==1)DrawBait(x+78,365,bait);else GUI.DrawTexture(new Rect(x+80,355,85,85),bobSprites[bobber],ScaleMode.ScaleToFit);Label(x+10,460,221,55,i==0?"Rod":i==1?"Bait":"Bobber",body);if(CardHit(r))equipmentMenu=i+1;}
        if(Button(440,550,400,58,"Resume fishing")){equipmentMenu=0;if(tutorial&&tutorialCaught)tutorialOpened=true;}
    }
    void DrawBait(float x,float y,int i){GUI.DrawTexture(new Rect(x-35,y,158,112),baitArt[i],ScaleMode.ScaleToFit);}
    void Line(Vector2 a,Vector2 b,float width,Color color){if(Event.current.type!=EventType.Repaint)return;Matrix4x4 old=GUI.matrix;Vector2 d=b-a;GUI.matrix=old*Matrix4x4.TRS(new Vector3(a.x,a.y,0),Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg),Vector3.one);Rect(0,-width/2,d.magnitude,width,color);GUI.matrix=old;}
    void Bubble(float x,float y,float w,float h,string message,float tx,float ty){Vector2 edge=new Vector2(Mathf.Clamp(tx,x+18,x+w-18),ty<y?y:y+h);Line(edge,new Vector2(tx,ty),5,C("#F9E9B7"));Panel(x,y,w,h);Label(x+12,y+5,w-24,h-10,message,small);}
    void DrawPierAndRod(){
        Rect(0,320,255,115,C("#654B3D"));Rect(0,308,255,106,C("#C69A68"));
        for(int i=0;i<9;i++){Rect(i*29,310,2,102,C("#99734F"));Rect(i*29+4,315,21,3,C("#E1B989"));}
        for(int i=0;i<3;i++){float px=35+i*92;Rect(px,298,12,145,C("#806047"));TintRound(new Rect(px-4,292,20,12),C("#D8B27B"));}
        Vector2 grip=new Vector2(242,307);float angle=-48;
        if(stage==1)angle=Mathf.Lerp(-48,-118,Mathf.SmoothStep(0,1,drawBack));
        else if(stage==4)angle=castAnim<.32f?Mathf.Lerp(castStartAngle,-25,Mathf.SmoothStep(0,1,castAnim/.32f)):-25;
        else if(stage==2||stage==3)angle=-25+Mathf.Sin(visualClock*3)*2;
        float rad=angle*Mathf.Deg2Rad;Vector2 tip=grip+new Vector2(Mathf.Cos(rad),Mathf.Sin(rad))*150;
        Line(grip,tip,7,C("#314B4C"));Line(grip,tip,4,C(rodColors[rod]));Line(grip,Vector2.Lerp(grip,tip,.25f),11,C("#8B694E"));TintRound(new Rect(grip.x-8,grip.y+5,23,23),C("#52676B"));
        Vector2 end=tip+new Vector2(0,32);
        if(stage==4){float t=Mathf.Clamp01((castAnim-.32f)/.53f);end=Vector2.Lerp(tip+new Vector2(0,32),new Vector2(bobX,248),t);end.y-=Mathf.Sin(t*Mathf.PI)*105;}
        else if(stage==2||stage==3)end=new Vector2(bobX,248+Mathf.Sin(visualClock*(stage==3?18:3))*(stage==3?12:4));
        Vector2 previous=tip;Vector2 attach=end+new Vector2(0,-18);for(int j=1;j<=24;j++){float u=j/24f;Vector2 next=Vector2.Lerp(tip,attach,u)+new Vector2(0,Mathf.Sin(u*Mathf.PI)*((stage==2||stage==3)?14:5));Line(previous,next,2,C("#FFF4D9"));previous=next;}GUI.DrawTexture(new Rect(end.x-22,end.y-22,44,44),bobSprites[bobber],ScaleMode.ScaleToFit);
    }
    void OnGUI(){InitStyles();scale=Mathf.Min(Screen.width/W,Screen.height/H);sx=(Screen.width-W*scale)/2;sy=(Screen.height-H*scale)/2;GUI.matrix=Matrix4x4.TRS(new Vector3(sx,sy,0),Quaternion.identity,new Vector3(scale,scale,1));GUI.BeginGroup(new Rect(0,0,W,H));GUI.DrawTexture(new Rect(0,0,W,H),background);
        if(mode==0&&configuring&&setupStep==4){Panel(250,135,780,450);TitleSign(415,68,450,94);Label(290,170,700,80,"Let's start with a practice round!",practiceHeading);Label(300,260,680,100,"Learn to cast, wait for a bite, reel in a fish and use your tackle box. Take your time — practice is not scored.",body);if(Button(390,385,500,70,"Continue"))StartTutorial();if(Button(390,475,500,60,"Skip for returning players"))StartRound();if(Button(270,530,100,45,"Back"))setupStep=3;}
        else if(mode==0&&configuring){EquipmentPage(setupStep,false);}
        else if(mode==0){Panel(280,95,720,525);TitleSign(300,102,680,125);Label(320,222,640,45,"A little lake adventure",body);for(int i=0;i<4;i++)GUI.DrawTexture(new Rect(380+i*135,275,115,65),sprites[i]);Label(340,350,600,95,"Cast into the lake, discover local fish, and learn something new with every catch.",body);if(Button(425,470,430,70,"Let's get started"))BeginSetup();if(Button(485,555,310,45,"Exit"))Exit();}
        else if(mode==1&&equipmentMenu==4){OpenTackle();}
        else if(mode==1&&equipmentMenu!=0){EquipmentPage(equipmentMenu,true);}
        else if(mode==1){Panel(20,18,290,80);Label(25,22,280,70,tutorial?"Practice round":"Score: "+score,body);Panel(510,18,260,80);Label(515,22,250,70,tutorial?"No timer":"Time: "+Mathf.CeilToInt(remaining)+"s",body);if(Button(1020,25,235,60,"Exit"))Exit();if(!tutorial||feedbackTime>0)Label(290,110,700,60,feedbackTime>0?feedback:(stage==0?"Ready to cast your line?":stage==1?"Aim for the green casting zone!":stage==4?"Casting your line...":stage==2?"Waiting for a bite...":"Fish on!"),body);
            for(int i=0;i<swimming.Length;i++){var f=swimming[i];GUI.DrawTexture(new Rect(f.x,f.y,150,80),sprites[f.index],ScaleMode.ScaleToFit);}
            DrawPierAndRod();
            if(last==null){var tr=new Rect(1138,125,110,110);Panel(1138,125,110,110);GUI.DrawTexture(tr,tackleIcon,ScaleMode.ScaleToFit);if(GUI.Button(tr,GUIContent.none,GUIStyle.none)||TouchHit(tr))equipmentMenu=4;}
            if(tutorial&&last==null){if(Button(20,110,235,48,"Skip practice"))StartRound();}
            if(tutorial&&tutorialCaught&&tutorialOpened&&last==null){Panel(355,490,570,185);Label(375,500,530,75,tutorialOpened?"You're ready! Have fun and good luck!":"Try opening the tackle box on the right.",body);if(tutorialOpened&&Button(420,590,440,65,"Let's go fishing!")){StartRound();} }

            if(last==null&&stage==0&&!(tutorial&&tutorialCaught)){Panel(385,535,510,150);Label(400,545,480,45,"Ready to fish?",body);if(Button(435,600,410,65,"CAST LINE"))Cast();}
            if(last==null&&stage==1){Panel(385,485,510,200);Label(400,490,480,45,"Casting power",body);Rect(430,548,420,30,C("#A5C5C1"));Rect(430+420*.55f,548,420*.30f,30,C("#65A85A"));Rect(430+420*castPower-5,540,10,46,C("#234A43"));if(Button(435,610,410,60,"CAST NOW"))Cast();}
            if(last==null&&stage==2){Panel(385,530,510,135);Label(400,540,480,100,"Watch your bobber...\n"+new string('.',1+(int)((tutorial?Time.unscaledTime:120-remaining)*2)%3),body);}
            if(last==null&&stage==3){Panel(275,295,730,365);Label(295,305,690,60,"Fish on!",heading);Label(300,375,680,48,"Tap REEL when the marker enters green!",body);Rect(365,430,550,36,C("#A5C5C1"));float zone=windows[hooked.index]*550;Rect(640-zone/2,430,zone,36,C("#65A85A"));Rect(365+550*reelPhase-5,420,10,56,C("#234A43"));Label(300,475,680,36,"Time to reel: "+Mathf.CeilToInt(Mathf.Max(0,reelDuration-reelTime))+"s",small);if(Button(440,530,400,75,"REEL!"))Reel();}
            if(tutorial&&last==null){
                if(tutorialCaught&&!tutorialOpened) Bubble(805,165,310,105,"Tap the tackle box to change your equipment. Fishing pauses while it is open.",1138,180);
                else if(!tutorialCaught){if(stage==0)Bubble(405,420,470,98,"First, tap CAST LINE to get your rod ready.",640,535);
                else if(stage==1)Bubble(395,370,490,100,"Watch the moving marker. Tap CAST NOW when it reaches the green zone.",640,485);
                else if(stage==4||stage==2)Bubble(540,340,390,100,"Your line is in the water! Wait for the bobber to dip when a fish bites.",bobX,270);
                else if(stage==3)Bubble(760,190,425,95,"A fish is biting! Tap REEL when the marker is in the green zone. Try again if it escapes.",910,295);}}
            if(last!=null){Panel(235,150,810,510);Label(255,160,770,65,last.name+(tutorial?"  /  Practice catch":"  +"+last.points),body);Label(255,225,770,40,tiers[last.index]+" encounter  |  Released safely",small);Rect(285,275,330,235,C("#E5EBDD"));if(photos[last.index]!=null){GUI.DrawTexture(new Rect(295,285,310,215),photos[last.index],ScaleMode.ScaleToFit);Label(285,510,330,30,"Species reference image",small);}else{GUI.DrawTexture(new Rect(295,285,310,180),sprites[last.index],ScaleMode.ScaleToFit);Label(285,465,330,45,"Illustration - photo not installed",small);}Label(635,275,365,230,last.fact,body);Label(255,550,770,30,tutorial?"Practice catches do not count toward your score":"Round timer paused",small);if(Button(430,585,420,60,tutorial?"Continue tutorial":"Keep fishing"))last=null; if(tutorial)Bubble(660,48,365,88,"Great catch! Read the fact, then tap Continue tutorial.",850,150);}}
        else {Panel(285,85,710,550);Label(300,100,680,80,"Great catch!",heading);Label(320,190,640,55,"Final score: "+score,heading);Label(320,260,640,55,"Fish released: "+caught+"   |   Local best: "+best,body);Label(335,320,610,75,"Carters Lake is Georgia's deepest reservoir. Healthy habitat helps fish thrive!",body);Label(335,405,610,35,status,small);if(!saved&&Button(470,445,340,48,"Retry score save"))SaveScore(true);if(Button(380,510,250,65,"Play again"))BeginSetup();if(Button(645,510,255,65,"Exit"))Exit();}
        if(Event.current.type==EventType.Repaint)touchPending=false;GUI.EndGroup();GUI.matrix=Matrix4x4.identity;}
    Texture2D MakeBackground(){int w=640,h=360;var t=new Texture2D(w,h,TextureFormat.RGBA32,false);var a=new Color32[w*h];for(int y=0;y<h;y++)for(int x=0;x<w;x++){float fy=y/(float)h;Color c;if(fy<.63f){c=Color.Lerp(C("#376D89"),C("#86C9C4"),fy/.63f);if(Mathf.Abs(Mathf.Sin(x*.043f+y*.065f))<.025f&&y%28<2)c=C("#A2D7D1");}else{c=C("#F5E9CC");float ridge=.69f+.10f*Mathf.Abs(Mathf.Sin(x*.013f))+.025f*Mathf.Sin(x*.05f);if(fy<ridge)c=C("#648F83");float far=.74f+.10f*Mathf.Abs(Mathf.Sin(x*.009f+1));if(fy>=ridge&&fy<far)c=C("#A3B9A1");if((x-535)*(x-535)+(y-315)*(y-315)<24*24)c=C("#F9D991");}a[y*w+x]=c;}t.SetPixels32(a);t.Apply(false,true);return t;}
    Texture2D MakeFish(Fish f,int index){int w=132,h=69;var t=new Texture2D(w,h,TextureFormat.RGBA32,false);var pixels=new Color32[w*h];for(int y=0;y<h;y++)for(int x=0;x<w;x++){float dx=(x-76)/44f,dy=(y-34)/23f;bool main=dx*dx+dy*dy<=1;bool tail=x>=6&&x<=46&&Mathf.Abs(y-34)<(46-x)*.63f;bool fin=x>54&&x<91&&y>45&&y<65-Mathf.Abs(x-72)*.6f;Color c=Color.clear;if(main||tail||fin){c=Color.Lerp(f.color,C("#FFF1CD"),Mathf.Clamp01((34-y)/45f)*.6f);if((index==6||index==7)&&main&&y%9<2&&x<101)c=C("#526F78");if((index==1||index==4)&&main&&x<95&&Mathf.Sin(x*1.4f+y*2.1f)>.94f)c=C("#53766C");if(index==3&&main&&Mathf.Abs(y-32)<3&&x<100)c=C("#527B55");if((x-104)*(x-104)+(y-42)*(y-42)<45)c=C("#FFF8E6");if((x-106)*(x-106)+(y-42)*(y-42)<13)c=C("#203D42");if(x>105&&x<116&&Mathf.Abs(y-(28+(x-110)*(x-110)*.1f))<1.2f)c=C("#42615E");}if(index==2&&x>=110&&x<131&&Mathf.Abs(y-(29+(x-110)*.34f))<1)c=C("#5F526F");pixels[y*w+x]=c;}t.SetPixels32(pixels);t.Apply(false,true);return t;}
}
