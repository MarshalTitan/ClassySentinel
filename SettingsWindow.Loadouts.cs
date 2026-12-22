using Dalamud.Bindings.ImGui;
using SentinelCore.UI;

namespace ClassySentinel;

public sealed partial class SettingsWindow
{
    private static readonly string[] StartChoices=["Current gear set","First visible favourite","Previous job",
        ..Enum.GetValues<JobCategory>().Select(c=>c.DisplayName())];
    private static readonly string[] ShowChoices=["All","Favourites","Recently used",..StartChoices.Skip(3)];
    private int filter;
    private string savedCategory="";
    private GearsetReference? selection;
    private GearBook? editing;
    private void DrawLoadouts(ref bool changed,bool modern)
    {
        DrawSection("Gear set manager",modern);
        if(plugin.Book is not {} book || plugin.Gearsets.ScannedCharacter==0)
        { ImGui.TextDisabled("Sign in to manage gear sets.");return; }
        if(editing!=book)
        {
            editing=book;filter=0;savedCategory="";selection=null;
        }
        var c=plugin.Configuration;
        var start=c.SelectorStart;
        if(ImGui.Combo("R3 starting position",ref start,StartChoices,StartChoices.Length))
        {c.SelectorStart=start;changed=true;}
        var swap=c.SwapConfirm;
        if(DrawBoolean("swapConfirm","Circle equips, Cross cancels",ref swap,modern))
        {c.SwapConfirm=swap;changed=true;}
        var wrap=c.WrapSelector;
        if(DrawBoolean("wrapSelector","Wrap D-pad at row and column edges",ref wrap,modern))
        {c.WrapSelector=wrap;changed=true;}
        ImGui.TextWrapped("Only visible entries participate in the R3 selector. Favourites, categories, notes and recent jobs belong to this character.");
        if(ImGui.Combo("Quick selection",ref filter,ShowChoices,ShowChoices.Length))selection=null;
        if(plugin.PrivateDisplay)savedCategory="";
        else if(ImGui.BeginCombo("Category",savedCategory.Length==0?"All categories":savedCategory))
        {
            if(ImGui.Selectable("All categories"))savedCategory="";
            foreach(var label in book.Entries.Select(x=>x.Category).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct().Order())
                if(ImGui.Selectable(label))savedCategory=label;
            ImGui.EndCombo();
        }
        IEnumerable<GearsetInfo> rows=filter switch{
            1=>plugin.Gearsets.Gearsets.Where(g=>book.Find(g)?.Favourite==true),
            2=>book.Recent.Select(plugin.Gearsets.FindExact).OfType<GearsetInfo>(),
            >=3=>plugin.Gearsets.Gearsets.Where(g=>(int)g.Category==filter-3),
            _=>plugin.Gearsets.Gearsets
        };
        if(savedCategory!="")rows=rows.Where(g=>book.Find(g)?.Category==savedCategory);
        var visible=rows.ToArray();
        var gear=GearsetReferenceLookup.FindExact(visible,selection)??visible.FirstOrDefault();
        string Caption(GearsetInfo g)=>$"#{g.GearsetId+1} · {g.JobAbbreviation} · i{g.ItemLevel}"+
            (plugin.PrivateDisplay?"":" · "+g.GearsetName)+(book.Find(g)?.Favourite==true?" · Favourite":"");
        if(gear!=null)
        {
            if(ImGui.BeginCombo("Gear set",Caption(gear)))
            {
                foreach(var choice in visible)
                    if(ImGui.Selectable(Caption(choice),choice==gear))selection=GearsetReference.From(choice);
                ImGui.EndCombo();
            }
            DrawManagement(gear,book);
        }
        else ImGui.TextWrapped("No exact matches. Check this category or your saved gear sets.");
        if(ImGui.Button("Report Issue"))plugin.QueueLoadout(()=>plugin.LoadoutNotice=
            PlanningPort.Report(Plugin.PluginInterface,"ClassySentinel")?"Review the local report in Rewind.":"Rewind unavailable.");
        if(plugin.LoadoutNotice.Length>0)ImGui.TextWrapped(plugin.LoadoutNotice);
        ImGui.Separator();
    }
    private void DrawManagement(GearsetInfo gear,GearBook book)
    {
        ImGui.PushID(gear.GearsetId);
        try
        {
            var data=book.Find(gear);
            ImGui.TextWrapped(plugin.Gearsets.Readiness(gear));
            if(ImGui.Button("Equip selected set"))plugin.Gearsets.Equip(gear);
            var favourite=data?.Favourite??false;
            if(ImGui.Checkbox("Favourite",ref favourite))
            {book.Ensure(gear).Favourite=favourite;plugin.PersistLoadout();}
            if(!plugin.PrivateDisplay)
            {
                var custom=data?.Category??"";
                var note=data?.Note??"";
                if(ImGui.InputTextWithHint("##tag","Saved category",ref custom,40))
                {book.Ensure(gear).Category=custom;plugin.PersistLoadout();}
                if(ImGui.InputTextWithHint("##note","Personal note",ref note,180))
                {book.Ensure(gear).Note=note;plugin.PersistLoadout();}
            }
            if(!ImGui.CollapsingHeader("Associated profile and HUD"))return;
            ImGui.TextWrapped("Equipping is independent. Open the associated profile for review or apply the saved HUD explicitly.");
            if(ImGui.Button("Read Profiles"))plugin.QueueLoadout(plugin.RefreshProfiles);
            if(plugin.Profiles.Count>0 && ImGui.BeginCombo("Association","Select profile"))
            {
                int index=0;
                foreach(var row in plugin.Profiles)
                {
                    index++;
                    if(ImGui.Selectable(plugin.PrivateDisplay?"Profile "+index:row.Name,row.Id==data?.Profile))
                    {book.Ensure(gear).Profile=row.Id;plugin.PersistLoadout();}
                }
                ImGui.EndCombo();
            }
            if(data?.Profile is {} id)
            {
                if(!plugin.PrivateDisplay)ImGui.TextUnformatted(plugin.Profiles.FirstOrDefault(x=>x.Id==id).Name??"Read Profiles to resolve the saved association.");
                if(ImGui.Button("Open associated profile"))plugin.QueueLoadout(()=>plugin.OpenProfile(id));
                if(ImGui.Button("Forget profile")){data.Profile=null;plugin.PersistLoadout();}
            }
            if(ImGui.Button("Associate current HUD"))plugin.QueueLoadout(()=>plugin.CaptureHud(gear));
            if(data?.Hud is {} hud)
            {
                if(ImGui.Button("Restore associated HUD"))plugin.QueueLoadout(()=>plugin.RestoreHud(hud));
                if(ImGui.Button("Forget HUD")){data.Hud=null;plugin.PersistLoadout();}
            }
        }
        finally{ImGui.PopID();}
    }
}
