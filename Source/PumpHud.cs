using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
namespace MercatorTanker {
internal static class PumpHud {
    static Sprite badge;
    static bool logged;
    static readonly Dictionary<HUDUnitMarker,Sprite> saved=new Dictionary<HUDUnitMarker,Sprite>();
    static HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(PumpHud),name);
    internal static void Install(Harmony h){
        foreach(var method in new[]{"UpdatePosition","UpdateMaximized","SetNearestAlly","UpdateHidden","SelectMarker","DeselectMarker"})
            h.Patch(AccessTools.Method(typeof(HUDUnitMarker),method),postfix:Hook(nameof(Legacy)));
        h.Patch(AccessTools.Method(typeof(HUDUnitMarker),"RemoveIcon"),prefix:Hook(nameof(Remove)));
        var atlas=AccessTools.TypeByName("NuclearOption.PhysicalHUD.PhysicalHUDMarkerAtlas");
        var manager=AccessTools.TypeByName("NuclearOption.PhysicalHUD.PhysicalHUDMarkerManager");
        h.Patch(AccessTools.Method(atlas,"GetAllSprites"),postfix:Hook(nameof(AddSprite)));
        h.Patch(AccessTools.Method(manager,"SetupMarkerForUnit"),transpiler:Hook(nameof(InsertBadge)));
    }
    static void Remove(HUDUnitMarker __instance){saved.Remove(__instance);}
    static void Legacy(HUDUnitMarker __instance){
        var m=__instance;
        if(!m.image || !m.unit)return;
        var s=m.image.sprite;
        if(badge && s==badge && saved.TryGetValue(m,out var prev))s=prev;
        if(Plugin.Equipped(m.unit) && DynamicMap.GetFactionMode(m.unit.NetworkHQ,false)==FactionMode.Friendly){
            Build();
            var icon=Choose(s,m.unit,FactionMode.Friendly);
            if(icon!=s)saved[m]=s;
            s=icon;
        }
        if(m.image.sprite!=s)m.image.sprite=s;
    }
    static void AddSprite(List<Sprite> __result){
        Build();
        if(badge && !__result.Contains(badge))__result.Add(badge);
    }
    static IEnumerable<CodeInstruction> InsertBadge(IEnumerable<CodeInstruction> instructions){
        var getIndex=AccessTools.Method(AccessTools.TypeByName("NuclearOption.PhysicalHUD.PhysicalHUDMarkerAtlas"),"GetSliceIndex");
        foreach(var op in instructions){
            if(op.Calls(getIndex)){
                yield return new CodeInstruction(OpCodes.Ldarg_2);
                yield return new CodeInstruction(OpCodes.Ldarg_S,(byte)7);
                yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(PumpHud),nameof(Choose)));
            }
            yield return op;
        }
    }
    static Sprite Choose(Sprite s,Unit unit,FactionMode mode){
        if(mode!=FactionMode.Friendly || !badge || !s || !Plugin.Equipped(unit))return s;
        var assets=GameAssets.i;
        if(s==assets.targetUnitSpriteJammed || s==assets.targetUnitSpriteOld || s==assets.minimizedFriendlySprite)return s;
        if(!logged){Plugin.Note("Friendly tanker pump replacing "+s.name);logged=true;}
        return badge;
    }
    static void Build(){
        if(badge)return;
        const int n=128;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,false);
        var data=new Color32[n*n];
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            int hit=0;
            for(int v=0;v<4;v++)for(int u=0;u<4;u++)
                if(PumpMark.Ink(x+(u+.5f)/4,y+(v+.5f)/4))hit++;
            data[y*n+x]=new Color32(255,255,255,(byte)((hit*255+8)/16));
        }
        tex.SetPixels32(data);
        tex.wrapMode=TextureWrapMode.Clamp;
        tex.hideFlags=HideFlags.HideAndDontSave;
        tex.Apply();
        badge=Sprite.Create(tex,new Rect(0,0,n,n),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
        badge.name="C75_Tanker_Pump";
        badge.hideFlags=HideFlags.HideAndDontSave;
    }
}
public static class PumpMark {
    public static bool Ink(float x,float y){
        float edge=y+1.76f*Math.Abs(x-64);
        bool triangle=y>=10 && edge<=120 && (y<=17 || edge>=106);
        y+=3;
        x-=2;
        bool cabinet=x>=43 && x<=70 && y>=30 && y<=72;
        bool window=x>=49 && x<=64 && y>=52 && y<=65;
        bool foot=x>=39 && x<=74 && y>=26 && y<=32;
        bool pipe=(x>=69&&x<=80&&y>=39&&y<=45) ||
            (x>=75&&x<=80&&y>=35&&y<=44) ||
            (x>=75&&x<=90&&y>=34&&y<=39) ||
            (x>=84&&x<=90&&y>=36&&y<=53) ||
            (x>=76&&x<=89&&Math.Abs(x+y-138)<=4);
        return triangle || (cabinet&&!window) || foot || pipe;
    }
}
}

