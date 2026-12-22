using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassySentinel;

public sealed class Loadout
{
    public GearsetReference Set {get;set;} = new();
    public bool Favourite {get;set;}
    public string Note {get;set;}="";
    public string Category {get;set;}="";
    public Guid? Profile {get;set;}
    public string? Hud {get;set;}
}

public sealed class GearBook
{
    public List<Loadout> Entries {get;set;}=[];
    public List<GearsetReference> Recent {get;set;}=[];
    public Loadout? Find(GearsetInfo set)=>Entries.FirstOrDefault(x=>x?.Set?.Matches(set)==true);
    public Loadout Ensure(GearsetInfo set)
    {
        if(Find(set) is {} existing)return existing;
        var next=new Loadout{Set=GearsetReference.From(set)};
        Entries.Add(next);
        return next;
    }

    public bool Observe(GearsetInfo set)
    {
        if(Recent.Count>0 && Recent[0]?.Matches(set)==true)return false;
        Recent.RemoveAll(x=>x==null || x.ClassJobId==set.ClassJobId);
        Recent.Insert(0,GearsetReference.From(set));
        if(Recent.Count>12)Recent.RemoveRange(12,Recent.Count-12);
        return true;
    }

    public static int Next(int position,int delta,int count,bool wrap)
    {
        if(count<=0)return 0;
        return wrap?(position+delta+count)%count:Math.Clamp(position+delta,0,count-1);
    }

    public void Normalize()
    {
        Entries??=[];Recent??=[];
        Recent.RemoveAll(x=>!GearsetReference.IsValidSavedReference(x));
        Entries.RemoveAll(x=>x==null || !GearsetReference.IsValidSavedReference(x.Set));
        foreach(var row in Entries){row.Note??="";row.Category??="";}
    }
}

public sealed record PanelOptions(float ButtonSize,float PanelScale,int ButtonsPerRow,bool Headers,bool Wrap,bool Swap,int Start)
{
    private static readonly JsonSerializerOptions Format=new()
    {RespectRequiredConstructorParameters=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
    public static string Export(Configuration c)=>JsonSerializer.Serialize(
        new PanelOptions(c.ButtonSize,c.PanelScale,c.ButtonsPerRow,c.ShowCategoryHeaders,c.WrapSelector,c.SwapConfirm,c.SelectorStart));
    public static bool Restore(Configuration c,string json,bool apply)
    {
        try
        {
            var options=JsonSerializer.Deserialize<PanelOptions>(json,Format);
            if(options is not {ButtonSize:>=28 and <=64,PanelScale:>=.6f and <=1.6f,ButtonsPerRow:>=1 and <=16,
                Start:>=0 and <=11})return false;
            if(apply)
            {
                c.ButtonSize=options.ButtonSize;c.PanelScale=options.PanelScale;c.ButtonsPerRow=options.ButtonsPerRow;
                c.ShowCategoryHeaders=options.Headers;c.WrapSelector=options.Wrap;c.SwapConfirm=options.Swap;
                c.SelectorStart=options.Start;
            }
            return true;
        }catch(JsonException){return false;}
    }
}
