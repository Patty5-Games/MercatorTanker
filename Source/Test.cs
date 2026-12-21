using System;
using System.Reflection;
using MercatorTanker;
using Mirage.Serialization;
class Test {
 static T Round<T>(T data){
    var w=new NetworkWriter(64);
    ((Action<NetworkWriter,T>)typeof(Writer<T>).GetProperty("Write").GetValue(null))(w,data);
    using(var reader=new NetworkReader()){
        reader.Reset(w.ToArray());
        return ((Func<NetworkReader,T>)typeof(Reader<T>).GetProperty("Read").GetValue(null))(reader);
    }
 }
 static void Main(){
    for(int flags=0;flags<4;flags++){
        if(FuelRules.CanTransact((flags&1)!=0,(flags&2)!=0)!=(flags==3))
            throw new Exception("Host authority/consent");
    }
    Console.WriteLine("All four authority and host consent checks passed");
    if(!FuelRules.HostGameplayDefault)throw new Exception("Fresh host configuration must be enabled");
    for(int flags=0;flags<16;flags++){
        bool server=(flags&1)!=0,enabled=(flags&2)!=0,local=(flags&4)!=0,owned=(flags&8)!=0;
        bool expected=server && enabled && (local||owned);
        if(FuelRules.CanProcessDonor(server,enabled,local,owned)!=expected)
            throw new Exception("Guest/host donor authority flags "+flags);
    }
    foreach(float invalid in new[]{0f,-1f,float.NaN,float.PositiveInfinity,1000000f})
        if(FuelRules.ValidRoom(invalid))throw new Exception("Invalid capacity report");
    if(!FuelRules.ValidRoom(5))throw new Exception("Valid capacity report");
    Console.WriteLine("16 donor authority cases (including guest donors), default and capacity checks passed");
    if(!Envelope.Inside(6,-8,.96f,8,false) || !Envelope.Inside(10,12,.91f,-13,true))throw new Exception("Inclusive bounds");
    if(Envelope.Inside(6.1f,0,1,0,false)||Envelope.Inside(0,8.1f,1,0,false)||Envelope.Inside(0,0,.95f,0,false)||Envelope.Inside(0,0,1,8.1f,false))throw new Exception("Capture bounds");
    if(Envelope.Inside(10.1f,0,1,0,true)||Envelope.Inside(0,-12.1f,1,0,true)||Envelope.Inside(0,0,.90f,0,true)||Envelope.Inside(0,0,1,-13.1f,true))throw new Exception("Hold bounds");
    var gate=new Envelope();gate.Begin(0);
    if(gate.Stable(.59f)||!gate.Stable(.6f)||gate.Lost(.6f)||!gate.Lost(.7f))throw new Exception("Timing");
    for(int i=0;i<1000;i++){
        float x=i*.01f;
        if(!Envelope.Inside(x,-x,.95f,9,true) || Envelope.Inside(x,-x,.95f,9,false))throw new Exception("Drift");
    }
    Console.WriteLine("Capture, 1000 drift cases, hold, settling and grace checks passed");
    var tank=new Reservoir();
    var other=new Reservoir();
    if(tank.Left!=20000 || tank.Take(-1)!=0 || tank.Take(float.NaN)!=0)throw new Exception("Initialization");
    double total=0;
    for(int i=0;i<4000;i++)total+=tank.Take(tank.Offer);
    if(total!=20000 || tank.Offer!=0 || tank.Take(1)!=0 || other.Left!=20000)throw new Exception("Tank isolation");
    tank.Downed=true;
    if(tank.Impact(true,true)!=0)throw new Exception("Empty tank");
    if(other.Impact(true,true)!=0)throw new Exception("Healthy aircraft");
    other.Take(19998.75f);
    if(other.Offer!=1.25f)throw new Exception("Partial tick");
    other.Downed=true;
    if(other.Impact(false,true)!=0 || other.Impact(true,false)!=0 || other.Impact(true,true)!=1.25f || other.Impact(true,true)!=0)throw new Exception("Crash");
    Console.WriteLine("Independent tanks, full depletion, partial tick, land, water, speed and one-shot crash checks passed");
    var hostTank=new Reservoir();
    var guestTank=new Reservoir();
    var receiverTank=new Reservoir();
    double guestMassDebit=0,hostFuelDelivered=0;
    for(int i=0;i<4000;i++){
        hostFuelDelivered+=hostTank.Take(hostTank.Offer);
        if(i%5==4 || hostTank.Left==0){
            float snapshot=(float)hostTank.Left;
            guestMassDebit+=guestTank.SyncTo(snapshot);
            if(guestTank.SyncTo(snapshot)!=0 || guestTank.SyncTo(snapshot+1)!=0)
                throw new Exception("Repeated/stale host snapshot");
        }
    }
    if(hostFuelDelivered!=20000 || guestMassDebit!=20000 || guestTank.Left!=0 || receiverTank.Left!=20000)
        throw new Exception("Guest mirror fuel/mass accounting");
    if(guestTank.SyncTo(float.NaN)!=0 || guestTank.SyncTo(-1)!=0 ||
        guestTank.SyncTo(float.PositiveInfinity)!=0 || guestTank.SyncTo(20001)!=0 ||
        guestTank.SyncTo(20000)!=0)throw new Exception("Invalid or replenishing snapshot");
    Console.WriteLine("Host-authoritative guest reservoir mirror, duplicate/stale snapshots and mass deltas passed");
    for(int mask=0;mask<8;mask++){
        if(FuelRules.CanReceive((mask&1)!=0,(mask&2)!=0,(mask&4)!=0)!=(mask==3))throw new Exception("Pilot eligibility");
    }
    Console.WriteLine("8 human receiver eligibility checks passed");
    if(FuelRules.Length!=40 || FuelRules.Speed!=5)throw new Exception("Wrong reel settings");
    foreach(int fps in new[]{30,50,60,120,144}){
        float ext=0;
        for(int i=1;i<=fps*8;i++){
            ext=FuelRules.Reel(ext,true,FuelRules.Speed,FuelRules.Length,1f/fps);
            if(Math.Abs(ext*40-i*5f/fps)>.002f)throw new Exception("Extension speed");
        }
        if(ext!=1)throw new Exception("Full extension at "+fps);
        for(int i=1;i<=fps*8;i++){
            ext=FuelRules.Reel(ext,false,FuelRules.Speed,FuelRules.Length,1f/fps);
            if(Math.Abs(ext*40-(40-i*5f/fps))>.002f)throw new Exception("Reel-in speed");
        }
        if(ext!=0)throw new Exception("Retraction at "+fps);
    }
    if(FuelRules.Reel(FuelRules.Reel(0,true,5,40,3),false,5,40,1)!=.25f)throw new Exception("Reversal");
    Console.WriteLine("40 m at 5 m/s, 8 seconds each way and reversal passed");
    if(!FuelRules.Pump(55,42)||FuelRules.Pump(55,58)||!FuelRules.Pump(87,45))throw new Exception("Selector pump");
    if(!PumpMark.Ink(54,40)||PumpMark.Ink(54,60)||!PumpMark.Ink(89,42)||PumpMark.Ink(64,5))throw new Exception("Badge");
    Console.WriteLine("Pump body, window, nozzle and underline checks passed");
    typeof(Plugin).GetMethod("Codecs",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,null);
    var link=Round(new Plugin.LinkV1{donor=111,receiver=222});
    if(link.donor!=111 || link.receiver!=222)throw new Exception("Link");
    var f=Round(new Plugin.FlashV1{x=22,y=33,z=-7,kg=12000});
    if(f.x!=22 || f.y!=33 || f.z!=-7 || f.kg!=12000)throw new Exception("Flash");
    var r=Round(new Plugin.RoomV1{id=123,space=11.5f});
    var g=Round(new Plugin.GrantV1{id=124,kg=3.75f});
    if(r.id!=123||r.space!=11.5f||g.id!=124||g.kg!=3.75f)throw new Exception("Packet");
    var s=Round(new Plugin.TankV2{donor=444,remaining=19995,state=(uint)Plugin.TransferState.Flowing});
    if(s.donor!=444||s.remaining!=19995||s.state!=(uint)Plugin.TransferState.Flowing)throw new Exception("Host tank snapshot");
    Console.WriteLine("All five Mirage payload round trips passed");
 }
}








