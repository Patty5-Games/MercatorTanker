using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using Mirage;
namespace MercatorTanker {
public partial class Plugin {
    static readonly ConditionalWeakTable<Aircraft,Reservoir> tanksByJet=new ConditionalWeakTable<Aircraft,Reservoir>();
    public struct FlashV1 { public float x,y,z,kg; }
    static void InstallTank(Harmony h){
        void Post(Type type,string method,string hook){
            h.Patch(AccessTools.Method(type,method),postfix:new HarmonyMethod(typeof(Plugin),hook));
        }
        h.Patch(AccessTools.Method(typeof(Hardpoint),"RemoveMount"),prefix:new HarmonyMethod(typeof(Plugin),nameof(Unmount)));
        Post(typeof(WeaponManager),"GetCurrentMass",nameof(Payload));
        Post(typeof(Aircraft),"UnitDisabled",nameof(Down));
        h.Patch(AccessTools.Method(typeof(AeroPart),"OnCollisionEnter"),prefix:new HarmonyMethod(typeof(Plugin),nameof(Land)));
        Post(typeof(NetworkClient),"RegisterMessageHandlers",nameof(Watch));
        Post(typeof(WeaponIndicator),"Refresh",nameof(LegacyTank));
        Post(AccessTools.TypeByName("NuclearOption.PhysicalHUD.PhysicalWeaponIndicator"),"RefreshAmmoOrCharge",nameof(HelmetTank));
    }
    static void Unmount(Hardpoint __instance){
        foreach(var h in hoses)if(h && h.mountPoint==__instance){
            __instance.ModifyMass(-(float)h.tank.Left);
            Release(h);
            h.mountPoint=null;
            h.enabled=false;
        }
    }
    static void Payload(WeaponManager __instance,ref float __result){
        foreach(var h in hoses)if(h && h.mountPoint!=null && h.jet && h.jet.weaponManager==__instance)
            __result+=(float)h.tank.Left;
    }
    static string Readout(WeaponStation s){
        if(s==null || !reel || s.WeaponInfo!=reel)return null;
        foreach(var w in s.Weapons)if(w is Hose h && h && h.tank!=null)
            return Math.Floor(h.tank.Left).ToString("0")+" kg";
        return null;
    }
    static void HelmetTank(WeaponStation __0,TMPro.TextMeshPro ___weaponAmmoText){
        var value=Readout(__0);
        if(value!=null && ___weaponAmmoText)___weaponAmmoText.text=value;
    }
    static void LegacyTank(Aircraft ___aircraft,UnityEngine.UI.Text ___weaponAmmo){
        if(!___aircraft || !___aircraft.weaponManager || !___weaponAmmo)return;
        var value=Readout(___aircraft.weaponManager.currentWeaponStation);
        if(value!=null)___weaponAmmo.text=value;
    }
    static void Watch(NetworkClient __instance){
        __instance.MessageHandler.RegisterHandler<LinkV1>((sender,v)=>RemoteLink(v),true);
        __instance.MessageHandler.RegisterHandler<GrantV1>((sender,v)=>AcceptGrant(v),true);
        __instance.MessageHandler.RegisterHandler<TankV2>((sender,v)=>AcceptTank(v),true);
        __instance.MessageHandler.RegisterHandler<FlashV1>((sender,v)=>{
            if(v.kg>0 && v.kg<=Reservoir.MaxKg)ShowFlash(new GlobalPosition(v.x,v.y,v.z).ToLocalPosition(),v.kg);
        },true);
    }
    static void Down(Aircraft __instance,bool __1){
        var a=__instance;
        if(!a || !FuelRules.CanTransact(a.IsServer,GameplayEnabled) || !tanksByJet.TryGetValue(a,out var tank))return;
        tank.Downed=__1 && a.radarAlt>3f && hoses.Exists(h=>h && h.jet==a && h.mountPoint!=null);
    }
    static void Land(AeroPart __instance,Collision __0){
        var a=__instance.parentUnit as Aircraft;
        if(!a || !FuelRules.CanTransact(a.IsServer,GameplayEnabled) || !tanksByJet.TryGetValue(a,out var tank) || !tank.Downed || tank.Left<=0)return;
        if(__0.body || __0.contactCount<1 || __instance.IsDetached())return;
        var c=__0.GetContact(0);
        if(c.normal.y<.3f || WaterManager.IsUnderWater(c.point) || __0.collider.GetComponentInParent<Unit>())return;
        var quantity=tank.Impact(true,__0.relativeVelocity.sqrMagnitude>100f);
        if(quantity<=0)return;
        tank.Downed=false;
        foreach(var h in hoses)if(h && h.jet==a && h.mountPoint!=null)h.mountPoint.ModifyMass(-quantity);
        var pos=c.point.ToGlobalPosition();
        Note($"C-75 land impact, {quantity:F0} kg transfer fuel burned");
        a.Server.SendToAll(new FlashV1{x=pos.x,y=pos.y,z=pos.z,kg=quantity},true,true,Channel.Reliable);
        ShowFlash(c.point,quantity);
    }
    // Resolve an in-game conventional impact visual only. No projectile or damage simulation.
    static GameObject flash;
    static void ShowFlash(Vector3 point,float kg){
        float f=Mathf.Sqrt(kg/Reservoir.MaxKg);
        Plume(point,f);
        if(!flash){
            var warhead=AccessTools.Field(typeof(Missile),"warhead");
            var terrain=AccessTools.Field(warhead.FieldType,"terrainEffect");
            var info=AccessTools.Field(typeof(Missile),"info");
            float best=0;
            foreach(var def in Encyclopedia.i.missiles){
                if(!def || !def.unitPrefab)continue;
                var m=def.unitPrefab.GetComponentInChildren<Missile>(true);
                if(!m)continue;
                var wi=info.GetValue(m) as WeaponInfo;
                if(!wi || wi.nuclear || wi.strategic || wi.blastDamage<=best)continue;
                var head=warhead.GetValue(m);
                var fx=head==null?null:terrain.GetValue(head) as GameObject;
                if(!fx)continue;
                flash=fx;
                best=wi.blastDamage;
            }
        }
        if(flash){
            var fx=Instantiate(flash,point,Quaternion.identity,Datum.origin);
            fx.transform.localScale*=1f+f*.7f;
            Destroy(fx,45);
        }
    }
    static void Plume(Vector3 point,float f){
        var shader=Shader.Find("Sprites/Default")??Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if(!shader)return;
        var go=new GameObject("Mercator fuel fireball");
        go.transform.SetParent(Datum.origin,false);
        go.transform.position=point+Vector3.up*2;
        var ps=go.AddComponent<ParticleSystem>();
        ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=ps.main;
        main.loop=false;main.simulationSpace=ParticleSystemSimulationSpace.Local;
        main.startSpeed=0;main.maxParticles=200;
        var emission=ps.emission;emission.enabled=false;
        var shape=ps.shape;shape.enabled=false;
        var mat=new Material(shader);
        var tex=new Texture2D(64,64,TextureFormat.RGBA32,false);
        for(int y=0;y<64;y++)for(int x=0;x<64;x++){
            float r=new Vector2(x-31.5f,y-31.5f).magnitude/31.5f;
            tex.SetPixel(x,y,new Color(1,1,1,Mathf.SmoothStep(0,1,1-r)));
        }
        tex.Apply();mat.mainTexture=tex;ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=mat;
        var grad=new Gradient();
        grad.SetKeys(new[]{new GradientColorKey(new Color(1,1,.78f),0),new GradientColorKey(new Color(1,.43f,.04f),.08f),
            new GradientColorKey(new Color(.8f,.12f,.01f),.19f),new GradientColorKey(new Color(.11f,.09f,.08f),.32f),
            new GradientColorKey(new Color(.25f,.24f,.23f),1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.85f,.42f),new GradientAlphaKey(0,1)});
        var color=ps.colorOverLifetime;color.enabled=true;color.color=grad;
        var size=ps.sizeOverLifetime;size.enabled=true;
        size.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.15f),new Keyframe(.12f,.85f),new Keyframe(1,1.4f)));
        ps.Play();
        var rng=new System.Random(750);
        float scale=.45f+.55f*f;
        for(int i=0;i<135;i++){
            float angle=(float)rng.NextDouble()*6.283185f;
            var radial=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*(float)rng.NextDouble()*scale;
            var e=new ParticleSystem.EmitParams();
            e.position=radial*9;
            e.velocity=radial*7+Vector3.up*(4+scale*(float)rng.NextDouble()*15);
            e.startSize=scale*(24+26*(float)rng.NextDouble());
            e.startLifetime=3+6*(float)rng.NextDouble();ps.Emit(e,1);
        }
        Destroy(go,11);Destroy(mat,11);Destroy(tex,11);
    }
}
}


