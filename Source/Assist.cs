using System;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using Mirage;
namespace MercatorTanker {
public sealed class Envelope {
    public static bool Inside(float radial,float axial,float alignment,float speedGap,bool holding){
        return radial<=(holding?10:6) && Math.Abs(axial)<=(holding?12:8)
            && alignment>=(holding?.91f:.96f) && Math.Abs(speedGap)<=(holding?13:8);
    }
    public const float Settle=.6f, Grace=.65f;
    public float Start,Good;
    public void Begin(float now){Start=Good=now;}
    public bool Stable(float now)=>now-Start>=Settle;
    public bool Lost(float now)=>now-Good>Grace;
}
public partial class Plugin {
    public struct LinkV1 {public uint donor,receiver;}
    sealed class NoseOffset {public Vector3 local;}
    static readonly ConditionalWeakTable<Aircraft,NoseOffset> offsets=new ConditionalWeakTable<Aircraft,NoseOffset>();
    static NoseOffset Measure(Aircraft a){
        var t=a.transform;
        float span=Mathf.Max(5,a.definition.length);
        float best=0;
        Vector3 point=Vector3.forward*(span*.48f);
        // Sample only the fuselage near its centerline. Ignore rotors, wing stores and trigger volumes.
        foreach(var c in a.GetComponentsInChildren<Collider>()){
            if(!c || !c.enabled || c.isTrigger || c.GetComponentInParent<Weapon>())continue;
            for(int j=-4;j<=4;j++){
                var origin=t.TransformPoint(new Vector3(0,j*span*.022f,span));
                if(!c.Raycast(new Ray(origin,-t.forward),out var hit,span))continue;
                var p=t.InverseTransformPoint(hit.point);
                if(p.z>best && p.z>=span*.25f && p.z<=span*.73f){point=p;best=p.z;}
            }
        }
        Note($"Invisible nose point on {a.unitName}: {point} ({(best>0?"collider":"length estimate")})");
        return new NoseOffset{local=point};
    }
    static Vector3 Nose(Aircraft a)=>a.transform.TransformPoint(offsets.GetValue(a,Measure).local);
    static bool Eligible(Hose h,Aircraft a){
        return h.deployed && h.extension>=1 && h.mountPoint!=null && Air(h.jet) && Air(a)
            && a!=h.jet && a.definition && Human(a) && a.NetworkHQ && a.NetworkHQ==h.jet.NetworkHQ;
    }
    static bool Fits(Hose h,Aircraft a,bool hold){
        if(!Eligible(h,a) || (a.transform.position-h.end).sqrMagnitude>14400)return false;
        Vector3 error=h.jet.transform.InverseTransformDirection(Nose(a)-h.end);
        return Envelope.Inside(Mathf.Sqrt(error.x*error.x+error.y*error.y),error.z,
            Vector3.Dot(a.transform.forward,h.jet.transform.forward),a.speed-h.jet.speed,hold);
    }
    static void RemoteLink(LinkV1 msg){
        foreach(var h in hoses)if(h && h.jet && h.jet.NetId==msg.donor && !h.jet.IsServer){
            h.contact=null;
            if(msg.receiver==0)continue;
            foreach(var p in UnitRegistry.playerLookup.Values)
                if(p && p.Aircraft && p.Aircraft.NetId==msg.receiver){h.contact=p.Aircraft;break;}
        }
    }
    static void SendLink(Hose h){
        h.jet.Server.SendToAll(new LinkV1{donor=h.jet.NetId,receiver=h.contact?h.contact.NetId:0},true,true,Channel.Reliable);
        h.nextLink=Time.time+1;
    }
    static void Release(Hose h){
        h.contact=null;
        if(h.linked && h.jet && h.jet.IsServer)SendLink(h);
        h.linked=false;
    }
    bool Track(Hose h,Aircraft me){
        float now=Time.time;
        if(h.linked && (!h.contact || !Eligible(h,h.contact)))Release(h);
        if(!h.linked){
            var target=UnitRegistry.playerLookup.Values.Where(p=>p).Select(p=>p.Aircraft)
                .Where(a=>Fits(h,a,false) && Available(a) && !hoses.Exists(other=>other && other!=h && other.linked && other.contact==a))
                .OrderBy(a=>(Nose(a)-h.end).sqrMagnitude).FirstOrDefault();
            if(!target){h.transferState=TransferState.Waiting;return false;}
            h.contact=target;
            h.linked=true;
            h.gate.Begin(now);
            SendLink(h);
        }
        var a=h.contact;
        bool viewer=a==me || h.jet==me;
        if(!Fits(h,a,true) || !Available(a)){
            if(h.gate.Lost(now) || (a.transform.position-h.end).sqrMagnitude>14400){
                Release(h);
                h.transferState=TransferState.Waiting;
                if(viewer)status="Disconnected";
            }else{
                h.transferState=TransferState.Paused;
                if(viewer)status="Flow paused  |  Hold formation";
            }
            return false;
        }
        h.gate.Good=now;
        if(now>=h.nextLink)SendLink(h);
        if(!h.gate.Stable(now)){
            h.transferState=TransferState.Aligning;
            if(viewer)status="Basket aligning";
            return false;
        }
        return true;
    }
}
}
