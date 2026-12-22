using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace ClassySentinel;

public sealed partial class GearsetService
{
    // Observe the game's own warnings. Empty optional slots, e.g. a two-handed
    // weapon's offhand, are not evidence of missing equipment.
    public unsafe string Readiness(GearsetInfo gear)
    {
        var module=RaptureGearsetModule.Instance();
        if(!playerState.IsLoaded || ScannedCharacter!=playerState.ContentId || module==null ||
            gear.GearsetId<0 || gear.GearsetId>=module->Entries.Length || !module->IsValidGearset(gear.GearsetId))
            return "Gear set unavailable";
        ref var entry=ref module->Entries[gear.GearsetId];
        if(entry.ClassJob!=gear.ClassJobId || entry.NameString!=gear.GearsetName)return "Slot changed · refresh";
        int missing=0;
        foreach(var item in entry.Items)
            if((item.Flags&RaptureGearsetModule.GearsetItemFlag.ItemMissing)!=0)missing++;
        var result=(entry.Flags & RaptureGearsetModule.GearsetFlag.MainHandMissing)!=0||entry.Items[0].ItemId==0?
            "Missing main hand":missing!=0?$"Missing items · {missing}":"No native missing-item warning";
        if(module->CurrentGearsetIndex!=gear.GearsetId)return result+" · inspect condition after equipping";
        var inventory=InventoryManager.Instance();
        var bag=inventory==null?null:inventory->GetInventoryContainer(InventoryType.EquippedItems);
        int condition=int.MaxValue;
        if(bag!=null && bag->IsLoaded && bag->Size is >0 and <=32)
            for(int i=0;i<Math.Min(bag->Size,13);i++)
            {
                if(i==5)continue;
                var item=bag->GetInventorySlot(i);
                if(item==null || item->ItemId==0)continue;
                condition=Math.Min(condition,item->Condition/300);
            }
        return result+(condition==int.MaxValue?" · condition unknown":
            $" · equipped minimum {condition}%"+(condition<25?" · repair soon":""));
    }
}
