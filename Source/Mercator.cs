using System;
using System.Linq;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using Mirage;
using Mirage.Serialization;
using NuclearOption.SavedMission;
using Object=UnityEngine.Object;

namespace MercatorTanker {
public static class FuelRules {
    public const float Length=40f, Speed=5f;
    public const bool HostGameplayDefault=true;
    // Only the game host authorizes and accounts for transfers.
    public static bool CanTransact(bool isServer,bool hostEnabled)=>isServer && hostEnabled;
    public static bool CanProcessDonor(bool isServer,bool hostEnabled,bool localSim,bool ownedHuman)
        =>CanTransact(isServer,hostEnabled) && (localSim || ownedHuman);
    public static bool ValidRoom(float space)=>space>0 && space<1000000;
    public static bool Pump(float x,float y){
        bool body=x>=43 && x<=70 && y>=30 && y<=72;
        bool window=x>=49 && x<=64 && y>=52 && y<=65;
        return (body&&!window) || (x>=39&&x<=74&&y>=26&&y<=32) ||
            (x>=69&&x<=80&&y>=39&&y<=45) || (x>=75&&x<=80&&y>=35&&y<=44) ||
            (x>=75&&x<=90&&y>=34&&y<=39) || (x>=84&&x<=90&&y>=36&&y<=53) ||
            (x>=76&&x<=89&&Math.Abs(x+y-138)<=4);
    }
    public static bool CanReceive(bool playerPresent,bool flyingThisJet,bool dismounted)=>playerPresent && flyingThisJet && !dismounted;
    public static float Reel(float position,bool extend,float speed,float length,float dt){
        float step=speed*dt/length;
        float next=position+(extend?step:-step);
        return extend?(next>=.99998f?1f:next):(next<=.00002f?0f:next);
    }
}
public sealed class Reservoir {
    public const float MaxKg=20000f;
    public double Left {get;private set;}=MaxKg;
    public float Offer=>Math.Min(5f,(float)Left);
    public bool Downed;
    public float Take(float amount){
        if(!(amount>0) || float.IsInfinity(amount))return 0;
        float paid=Math.Min((float)Left,amount);
        Left=paid>=(float)Left?0:Left-paid;
        return paid;
    }
    // An absolute host snapshot is idempotent and must never replenish a reservoir.
    public float SyncTo(float remaining){
        if(!(remaining>=0 && remaining<=MaxKg) || remaining>=Left)return 0;
        float paid=(float)(Left-remaining);
        Left=remaining;
        return paid;
    }
    public float Impact(bool land,bool fast){
        if(!Downed || !land || !fast || Left<=0)return 0;
        return Take(MaxKg);
    }
}
[BepInPlugin("patty5.mercator.tanker","Mercator Tanker","0.5.2")]
public partial class Plugin : BaseUnityPlugin {
    const string Key="Patty5_C75_Drogue_v1";
    static Plugin instance;
    internal static void Note(string msg){instance.Logger.LogInfo(msg);}
    static WeaponMount pod;
    static WeaponInfo reel;
    const float length=FuelRules.Length,rate=FuelRules.Speed;
    static readonly List<Hose> hoses=new List<Hose>();
    BepInEx.Configuration.ConfigEntry<float> height,aft;
    BepInEx.Configuration.ConfigEntry<bool> hostGameplay;
    static bool GameplayEnabled=>instance!=null && instance.hostGameplay!=null && instance.hostGameplay.Value;
    void Awake(){
        height=Config.Bind("Outlet","HeightAdjustment",0f,"Meters above default outlet");
        aft=Config.Bind("Outlet","AftAdjustment",0f,"Meters behind default outlet");
        instance=this;
        hostGameplay=Config.Bind("Host","EnableTankerGameplay",FuelRules.HostGameplayDefault,"Host or single-player only. Enabled by default; set false to disable fuel transfers and tanker crash effects. Clients cannot authorize these effects.");
        Logger.LogInfo("Host tanker gameplay configured: "+hostGameplay.Value);
        var h=new Harmony("patty5.mercator.tanker");
        h.Patch(AccessTools.Method(typeof(Encyclopedia),"AfterLoad",Type.EmptyTypes),
            postfix:new HarmonyMethod(typeof(Plugin),nameof(Register)));
        h.Patch(AccessTools.Method(typeof(Hardpoint),"SpawnMount"),
            postfix:new HarmonyMethod(typeof(Plugin),nameof(Spawn)));
        h.Patch(AccessTools.Method(typeof(Aircraft),"ApplySlingLoadAttachment"),
            postfix:new HarmonyMethod(typeof(Plugin),nameof(ApplyReel)));
        // The validated guest command calls this RPC on the server. Apply the mod's
        // reel state there even when the server does not execute its own client RPC.
        h.Patch(AccessTools.Method(typeof(Aircraft),"RpcSlingLoadAttachment"),
            prefix:new HarmonyMethod(typeof(Plugin),nameof(ServerReel)));
        Wire();
        InstallTank(h);
        try { PumpHud.Install(h); } catch(Exception e){ Logger.LogError(e); }
    }
    internal static bool Equipped(Unit a){
        if(!(a is Aircraft) || !a || a.disabled)return false;
        foreach(var h in hoses)if(h && h.jet==a && h.IsAttached())return true;
        var mounts=((Aircraft)a).loadout?.mounts;
        if(mounts!=null)foreach(var m in mounts)if(m.WeaponMount && m.WeaponMount.jsonKey==Key)return true;
        return false;
    }
    static void Register(Encyclopedia __instance){
        try{
            var book=__instance;
            foreach(var d in book.aircraft){
                if(!d || !d.unitPrefab) continue;
                string label=(d.unitName+" "+d.name+" "+d.jsonKey+" "+d.code).ToLowerInvariant().Replace("-","").Replace(" ","");
                if(d.jsonKey!="CargoJet1"&&!label.Contains("mercator")&&!label.Contains("c75")) continue;
                var manager=d.unitPrefab.GetComponentInChildren<WeaponManager>(true);
                if(!manager) continue;
                foreach(var slot in manager.hardpointSets){
                    var options=slot.weaponOptions;
                    if(options==null) continue;
                    var dome=options.FirstOrDefault(x=>x && x.prefab && x.jsonKey!=Key &&
                        (x.jsonKey=="Radome1" || x.radar || (x.mountName+" "+x.name+" "+x.jsonKey).ToLowerInvariant().Contains("radome")));
                    if(!dome) continue;
                    if(!pod){
                        pod=Instantiate(dome);
                        pod.name=pod.jsonKey=Key;
                        pod.mountName="Aerial Refueling Pod";
                        pod.description="Trailing hose and drogue. Separate 20,000 kg transfer tank for friendly human pilots.";
                        pod.radar=false;
                        var sling=book.weaponMounts.FirstOrDefault(x=>x && x.slingloadHook && x.prefab && x.info);
                        reel=sling?Instantiate(sling.info):ScriptableObject.CreateInstance<WeaponInfo>();
                        reel.name="MercatorHose";
                        reel.weaponName="Refueling Hose";
                        reel.shortName="FUEL HOSE";
                        reel.weaponIcon=PumpSprite();
                        reel.description="Fire to extend or retract the hose.";
                        reel.sling=false;
                        reel.fireInterval=0;
                        reel.hideInDisplay=false;
                        pod.info=reel;
                        pod.ammo=1;
                        pod.mass+=Reservoir.MaxKg;
                        pod.GearSafety=pod.GroundSafety=false;
                        instance.Logger.LogInfo($"Hose reel {length} m at {rate} m/s, hook template {sling}");
                    }
                    if(!book.IndexLookup.Contains(pod))book.IndexLookup.Add(pod);
                    ((INetworkDefinition)pod).LookupIndex=book.IndexLookup.IndexOf(pod);
                    Encyclopedia.WeaponLookup[Key]=pod;
                    if(!options.Contains(pod))options.Insert(options.IndexOf(dome)+1,pod);
                    instance.Logger.LogInfo($"Registered {pod.mountName} beside {dome.mountName} on {d.unitName} in {slot.name}");
                    return;
                }
            }
            instance.Logger.LogWarning("Mercator radome slot unavailable");
        }catch(Exception ex){instance.Logger.LogError(ex);}
    }
    static void Spawn(Hardpoint __instance,Aircraft __0,Loadout.Mount __1,GameObject __result){
        if(!pod || !__result || __1.WeaponMount!=pod) return;
        foreach(var r in __result.GetComponentsInChildren<Radar>(true))r.enabled=false;
        var hose=__result.AddComponent<Hose>();
        hose.jet=__0;
        hose.mountPoint=__instance;
        hose.tank=tanksByJet.GetOrCreateValue(__0);
        __instance.ModifyMass((float)hose.tank.Left);
        hoses.Add(hose);
        hose.info=reel;
        hose.ammo=1;
        __0.weaponManager.RegisterWeapon(hose,pod,__instance);
    }
    static void ApplyReel(Aircraft __instance,Unit __0,SlingloadHook.DeployState __1){
        if(__0)return;
        foreach(var h in hoses)if(h && h.jet==__instance){
            h.deployed=__1==SlingloadHook.DeployState.Deployed;
            if(!h.deployed)Release(h);
        }
    }
    static void ServerReel(Aircraft __instance,Unit __0,SlingloadHook.DeployState __1){
        if(__instance.IsServer)ApplyReel(__instance,__0,__1);
    }
    public class Hose:Weapon {
        public Aircraft jet,contact;
        public Reservoir tank;
        public Hardpoint mountPoint;
        public TransferState transferState=TransferState.WaitingForHost;
        public float lastSnapshot=-10,nextSnapshot;
        float sentBalance=-1;
        TransferState sentState=TransferState.WaitingForHost;
        public void Debit(float amount){
            float paid=tank.Take(amount);
            ApplyMassDebit(paid);
        }
        public void SyncBalance(float remaining){
            ApplyMassDebit(tank.SyncTo(remaining));
        }
        void ApplyMassDebit(float paid){
            if(paid<=0)return;
            if(mountPoint!=null)mountPoint.ModifyMass(-paid);
            var station=jet.weaponManager.currentWeaponStation;
            if(station!=null && station.WeaponInfo==reel && GameManager.IsLocalAircraft(jet))station.Updated();
        }
        public void PublishState(){
            if(!jet || !jet.IsServer || jet.NetId==0)return;
            float balance=(float)tank.Left;
            if(Time.time<nextSnapshot && balance==sentBalance && transferState==sentState)return;
            jet.Server.SendToAll(new TankV2{donor=jet.NetId,remaining=balance,state=(uint)transferState},true,true,Channel.Reliable);
            sentBalance=balance;
            sentState=transferState;
            nextSnapshot=Time.time+1f;
        }
        public float extension;
        public bool deployed;
        public int loggedState=-1;
        public Vector3 end=>jet.transform.TransformPoint(freeTip);
        Vector3 freeTip,assist;
        public bool linked;
        public float nextLink;
        public readonly Envelope gate=new Envelope();
        float lastPress=-10,repeatAt;
        Vector3 outlet,trail;
        LineRenderer line,ring;
        Material rubber;
        public override void Fire(Unit owner,Unit target,Vector3 velocity,WeaponStation station,GlobalPosition position){
            if(!jet || !jet.LocalSim || !GameManager.IsLocalAircraft(jet) || Time.timeScale<=0)return;
            float gap=Time.time-lastPress;
            lastPress=Time.time;
            if(gap<.25f)return;
            station.UpdateLastFired(0);
            Command(!deployed);
        }
        void Command(bool value){
            deployed=value;
            if(!value)Release(this);
            jet.SetSlingLoadAttachment(null,value?SlingloadHook.DeployState.Deployed:SlingloadHook.DeployState.Retracting);
            repeatAt=Time.time+5;
        }
        LineRenderer MakeLine(string label,float width,int count){
            var o=new GameObject(label);
            o.transform.SetParent(jet.transform,false);
            var l=o.AddComponent<LineRenderer>();
            l.sharedMaterial=rubber;
            l.startWidth=l.endWidth=width;
            l.positionCount=count;
            l.useWorldSpace=false;
            l.enabled=false;
            l.numCornerVertices=3;
            return l;
        }
        void Start(){
            if(!jet)return;
            var ramp=jet.GetComponentInChildren<CargoRamp>(true);
            var latch=ramp?AccessTools.Field(typeof(CargoRamp),"fuselageLatch").GetValue(ramp) as Transform:null;
            var t=jet.transform;
            outlet=new Vector3(0,1.65f,-jet.definition.length*.38f);
            if(latch){
                var p=t.InverseTransformPoint(latch.position);
                if(p.z< -2)outlet=new Vector3(0,p.y+.48f,p.z-.22f);
                instance.Logger.LogInfo($"C-75 fixed latch {p}, hose outlet {outlet}");
            }else instance.Logger.LogWarning($"C-75 fallback hose outlet {outlet}");
            outlet+=new Vector3(0,instance.height.Value,instance.aft.Value*-1);
            trail=-t.forward;
            var shader=Shader.Find("Sprites/Default")??Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Standard");
            if(!shader)return;
            rubber=new Material(shader){color=new Color(.14f,.15f,.16f)};
            line=MakeLine("Fuel hose",.105f,33);
            ring=MakeLine("Drogue",.055f,65);
        }
        void OnDisable(){if(line)line.enabled=false;if(ring)ring.enabled=false;}
        void OnDestroy(){
            hoses.Remove(this);
            if(line)Destroy(line.gameObject);
            if(ring)Destroy(ring.gameObject);
            if(rubber)Destroy(rubber);
        }
        void LateUpdate(){
            if(!jet || !IsAttached() || jet.disabled){OnDisable();return;}
            var t=jet.transform;
            if(jet.LocalSim){
                if(jet.Player==null && !GameManager.IsLocalAircraft(jet) && deployed!=Air(jet))Command(Air(jet));
                else if(deployed && Time.time>repeatAt)Command(true);
            }
            extension=FuelRules.Reel(extension,deployed,rate,length,Time.deltaTime);
            if(line)line.enabled=ring.enabled=extension>.015f;
            if(extension<=.015f){trail=-t.forward;return;}
            trail=Vector3.Slerp(trail,-t.forward,1-Mathf.Exp(-Time.deltaTime*3)).normalized;
            var back=Vector3.RotateTowards(Vector3.back,t.InverseTransformDirection(trail),.25f,0);
            var gravity=t.InverseTransformDirection(Vector3.down);
            float drop=Mathf.Lerp(1.48f,.19f,Mathf.Clamp01(jet.speed/95f));
            var dir=Vector3.RotateTowards(back,gravity,drop,0).normalized;
            float paid=length*extension;
            var tip=outlet+dir*paid;
            freeTip=tip;
            Vector3 correction=Vector3.zero;
            if(contact && deployed && extension>=1 && contact.definition && !contact.disabled){
                var offset=t.InverseTransformPoint(Nose(contact))-freeTip;
                if(offset.sqrMagnitude<18*18)correction=offset;
            }
            assist=Vector3.Lerp(assist,correction,1-Mathf.Exp(-10*Time.deltaTime));
            tip+=assist*extension;
            dir=(tip-outlet).normalized;
            if(!line)return;
            for(int i=0;i<=32;i++){
                float s=i/32f;
                line.SetPosition(i,Vector3.Lerp(outlet,tip,s)+gravity*(.105f*paid*s*(1-s)));
            }
            var right=Vector3.Cross(dir,Vector3.up).normalized;
            var up=Vector3.Cross(right,dir);
            float open=Mathf.Clamp01(paid/1.6f);
            for(int i=0;i<=64;i++){
                float a=(i<=32?i:(i-32)*2)*Mathf.PI/16;
                var rim=tip+open*.69f*(right*Mathf.Cos(a)+up*Mathf.Sin(a));
                ring.SetPosition(i,i<=32||i%2==0?rim:tip-dir*open*.92f);
            }
        }
    }
    static bool Air(Aircraft a)=>a && !a.disabled && a.radarAlt>40 && a.speed>55;
    static bool Human(Aircraft a){
        if(!a)return false;
        var p=a.Player;
        return FuelRules.CanReceive(p!=null,p && p.Aircraft==a,p && p.PilotDismounted!=null);
    }
    static float Capacity(Aircraft a)=>a.GetFuelTanks().Where(x=>x).Sum(x=>x.GetCapacity());
    static float Fill(Aircraft a,float amount){
        if(!Human(a))return 0;
        float added=0;
        var tanks=a.GetFuelTanks();
        float space=tanks.Where(x=>x).Sum(x=>Mathf.Max(0,x.GetCapacity()-x.GetLevel()));
        if(space<=0)return 0;
        float fraction=Mathf.Clamp01(amount/space);
        foreach(var tank in tanks){
            if(!tank)continue;
            float old=tank.GetLevel(),cap=tank.GetCapacity();
            if(cap>old&&tank.Refuel(Mathf.Lerp(old,cap,fraction)/cap))added+=tank.GetLevel()-old;
        }
        return added;
    }
    // Only human receivers can request fuel. The host accounts for all donors,
    // including guest aircraft whose flight and hose deployment are owner-simulated.
    public struct RoomV1 {public uint id;public float space;}
    public struct GrantV1 {public uint id;public float kg;}
    public enum TransferState : uint {WaitingForHost,Disabled,Retracted,Extending,Waiting,Aligning,Paused,Flowing,Empty}
    public struct TankV2 {public uint donor;public float remaining;public uint state;}
    IMessageReceiver server;
    readonly Dictionary<uint,(INetworkPlayer owner,float space,float time)> reports=new Dictionary<uint,(INetworkPlayer,float,float)>();
    string status;
    float nextScan,lastCredit=-10;
    static void Wire(){
        Codecs();
        MessagePacker.RegisterMessage<LinkV1>();
        MessagePacker.RegisterMessage<FlashV1>();
        MessagePacker.RegisterMessage<RoomV1>();
        MessagePacker.RegisterMessage<GrantV1>();
        MessagePacker.RegisterMessage<TankV2>();
    }
    static void Codecs(){
        Writer<LinkV1>.Write=(w,v)=>{w.WriteUInt32(v.donor);w.WriteUInt32(v.receiver);};
        Reader<LinkV1>.Read=r=>new LinkV1{donor=r.ReadUInt32(),receiver=r.ReadUInt32()};
        Writer<FlashV1>.Write=(w,v)=>{w.WriteSingle(v.x);w.WriteSingle(v.y);w.WriteSingle(v.z);w.WriteSingle(v.kg);};
        Reader<FlashV1>.Read=r=>new FlashV1{x=r.ReadSingle(),y=r.ReadSingle(),z=r.ReadSingle(),kg=r.ReadSingle()};
        Writer<RoomV1>.Write=(w,v)=>{w.WriteUInt32(v.id);w.WriteSingle(v.space);};
        Reader<RoomV1>.Read=r=>new RoomV1{id=r.ReadUInt32(),space=r.ReadSingle()};
        Writer<GrantV1>.Write=(w,v)=>{w.WriteUInt32(v.id);w.WriteSingle(v.kg);};
        Reader<GrantV1>.Read=r=>new GrantV1{id=r.ReadUInt32(),kg=r.ReadSingle()};
        Writer<TankV2>.Write=(w,v)=>{w.WriteUInt32(v.donor);w.WriteSingle(v.remaining);w.WriteUInt32(v.state);};
        Reader<TankV2>.Read=r=>new TankV2{donor=r.ReadUInt32(),remaining=r.ReadSingle(),state=r.ReadUInt32()};
    }
    static bool OwnedHuman(Aircraft a)=>Human(a) && a.Owner!=null;
    static void AcceptRoom(INetworkPlayer sender,RoomV1 v){
        if(instance==null || !GameplayEnabled || sender==null || !FuelRules.ValidRoom(v.space))return;
        foreach(var p in UnitRegistry.playerLookup.Values){
            if(!p || !p.Aircraft)continue;
            var a=p.Aircraft;
            if(a.NetId!=v.id || a.Owner!=sender || a.LocalSim || !Human(a))continue;
            instance.reports[v.id]=(sender,v.space,Time.time);
            return;
        }
    }
    static void AcceptGrant(GrantV1 v){
        if(instance!=null && v.kg>0 && v.kg<=5 && GameManager.GetLocalAircraft(out var a) &&
            a && a.IsClientOnly && a.LocalSim && a.NetId==v.id && Air(a) && Fill(a,v.kg)>0)
            instance.lastCredit=Time.time;
    }
    static void AcceptTank(TankV2 v){
        if(!(v.remaining>=0 && v.remaining<=Reservoir.MaxKg) || v.state>(uint)TransferState.Empty)return;
        foreach(var h in hoses){
            if(!h || !h.jet || h.jet.IsServer || h.jet.NetId!=v.donor || !h.IsAttached())continue;
            h.SyncBalance(v.remaining);
            h.transferState=(TransferState)v.state;
            h.lastSnapshot=Time.time;
        }
    }
    static string DonorStatus(Hose h){
        var s=h.jet.IsServer || Time.time-h.lastSnapshot<2.5f?h.transferState:TransferState.WaitingForHost;
        switch(s){
            case TransferState.Disabled:return "Host tanker gameplay disabled";
            case TransferState.WaitingForHost:return h.deployed?"Waiting for host":null;
            case TransferState.Extending:return "Extending hose";
            case TransferState.Waiting:return "Ready  |  Awaiting receiver";
            case TransferState.Aligning:return "Basket aligning";
            case TransferState.Paused:return "Flow paused  |  Hold formation";
            case TransferState.Flowing:return "Transferring fuel"+(h.contact?"  |  "+h.contact.unitName:"");
            case TransferState.Empty:return "Transfer tank empty";
            default:return null;
        }
    }
    void ProcessDonor(Hose h,Aircraft me){
        var donor=h.jet;
        if(!FuelRules.CanProcessDonor(donor.IsServer,GameplayEnabled,donor.LocalSim,OwnedHuman(donor))){
            Release(h);
            h.transferState=GameplayEnabled?TransferState.WaitingForHost:TransferState.Disabled;
            return;
        }
        if(donor.disabled || !h.deployed){Release(h);h.transferState=TransferState.Retracted;return;}
        if(h.extension<1){Release(h);h.transferState=TransferState.Extending;return;}
        float budget=h.tank.Offer;
        if(!(budget>0)){Release(h);h.transferState=TransferState.Empty;return;}
        if(!Track(h,me))return;
        var target=h.contact;
        if(target.LocalSim){
            float added=Fill(target,budget);
            if(added>0)h.Debit(Mathf.Min(added,budget));
            else {Release(h);h.transferState=TransferState.Waiting;return;}
        }else{
            // Track checks the report's owner and age immediately before this grant.
            float grant=Mathf.Min(budget,reports[target.NetId].space);
            reports.Remove(target.NetId);
            h.Debit(grant);
            target.Owner.Send(new GrantV1{id=target.NetId,kg=grant},Channel.Reliable);
        }
        h.transferState=TransferState.Flowing;
        if(target==me)status="Receiving fuel";
    }
    void Update(){
        if(Time.timeScale<=0 || Time.time<nextScan)return;
        nextScan=Time.time+.2f;
        status=null;
        GameManager.GetLocalAircraft(out var me);
        if(me && !me.LocalSim)me=null;
        Aircraft authority=me;
        if(!authority)foreach(var item in hoses)if(item && item.jet && item.jet.IsServer){authority=item.jet;break;}
        if(!authority)return;
        if(authority.IsServer && server!=authority.Server.MessageHandler){
            server=authority.Server.MessageHandler;
            reports.Clear();
            server.RegisterHandler<RoomV1>((sender,v)=>AcceptRoom(sender,v),true);
        }
        if(authority.IsServer && !GameplayEnabled)reports.Clear();
        bool roomSent=false;
        foreach(var h in hoses){
            if(!h || !h.isActiveAndEnabled || !h.jet || !h.IsAttached())continue;
            if(h.jet.disabled || !h.deployed || h.extension<1){if(h.linked)Release(h);if(h.jet.disabled)continue;}
            if(h.jet==me && me.LocalSim){
                int state=h.deployed?(h.extension>=1?2:1):0;
                if(h.loggedState!=state){
                    Note($"C-75 transfer tank {h.tank.Left:F1} kg / 20000 kg | hose {length*h.extension:F1} m");
                    h.loggedState=state;
                }
            }
            if(authority.IsServer && h.jet.IsServer){
                ProcessDonor(h,me);
                h.PublishState();
                if(h.jet==me && status==null)status=DonorStatus(h);
            }else if(h.jet==me){
                if(status==null)status=DonorStatus(h);
            }else if(me && me.IsClientOnly && Fits(h,me,true)){
                float room=Capacity(me)-me.GetFuelQuantity();
                if(room>.05f && !roomSent){me.Client.Send(new RoomV1{id=me.NetId,space=room},Channel.Reliable);roomSent=true;}
                status=Time.time-h.lastSnapshot<2.5f && h.transferState==TransferState.Disabled?"Host tanker gameplay disabled":
                    room<=.05f?"Tanks full":Time.time-lastCredit<.7f?"Receiving fuel":h.contact==me?"Basket aligning":Fits(h,me,false)?"In position":"Close on basket";
            }
        }
    }
    bool Available(Aircraft a){
        if(a.LocalSim)return Capacity(a)-a.GetFuelQuantity()>.05f;
        return a.Owner!=null && reports.TryGetValue(a.NetId,out var report) && report.owner==a.Owner && Time.time-report.time<.6f;
    }
    static Sprite PumpSprite(){
        const int n=128;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,true);
        var pixels=new Color32[n*n];
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            float u=35+x*.5f,v=14+y*.5f;
            bool ink=FuelRules.Pump(u,v);
            pixels[y*n+x]=new Color32(255,255,255,(byte)(ink?255:0));
        }
        tex.SetPixels32(pixels);
        tex.wrapMode=TextureWrapMode.Clamp;
        tex.hideFlags=HideFlags.HideAndDontSave;
        tex.Apply();
        var icon=Sprite.Create(tex,new Rect(0,0,n,n),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
        icon.hideFlags=HideFlags.HideAndDontSave;
        icon.name="C75_FuelHose";
        return icon;
    }
    void OnGUI(){
        if(status!=null && Time.timeScale>0 && GameManager.GetLocalAircraft(out var me) && me)
            GUI.Box(new Rect(Screen.width*.5f-165,Screen.height*.81f,330,26),"C-75   |   "+status);
    }
}
}


