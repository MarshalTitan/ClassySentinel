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

// Hub accepts only flat, non-sensitive preference fields. The local display
// positions, live timer, loadouts and character details never leave the client.
public sealed record PanelOptions(float ButtonSize, float PanelScale, int ButtonsPerRow, bool Headers,
    bool Wrap, bool Swap, int Start, bool? ShowButton = null, bool? LockButton = null,
    int? LauncherSize = null, int? MouseDelay = null, int? ControllerDelay = null,
    int? SwapBackgroundOpacity = null, bool? SwapBorder = null, bool? SwapShadow = null,
    bool? SwapHoverOnly = null, bool? SwapTintEnabled = null, int? SwapTintRgb = null,
    int? SwapRounding = null, int? SwapSpacing = null)
{
    private static readonly JsonSerializerOptions Format = new()
    {
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static string Export(Configuration c) => JsonSerializer.Serialize(
        new PanelOptions(c.ButtonSize, c.PanelScale, c.ButtonsPerRow, c.ShowCategoryHeaders,
            c.WrapSelector, c.SwapConfirm, c.SelectorStart, c.ShowLauncherButton, c.LauncherLocked,
            c.LauncherSize, c.MouseDelaySteps, c.ControllerDelaySteps, c.SwapBackgroundOpacity,
            c.SwapBorder, c.SwapShadow, c.SwapHoverOnly, c.SwapTintEnabled, c.SwapTintRgb,
            c.SwapRounding, c.SwapSpacing));

    public static bool Restore(Configuration c, string json, bool apply)
    {
        try
        {
            var options = JsonSerializer.Deserialize<PanelOptions>(json, Format);
            if (options is not
                {
                    ButtonSize: >= LauncherOptions.MinTileSize and <= LauncherOptions.MaxTileSize,
                    PanelScale: >= LauncherOptions.MinPanelScale and <= LauncherOptions.MaxPanelScale,
                    ButtonsPerRow: >= 1 and <= 16, Start: >= 0 and <= 11,
                    LauncherSize: null or (>= LauncherOptions.MinButtonSize and <= LauncherOptions.MaxButtonSize),
                    MouseDelay: null or (>= 0 and <= LauncherOptions.MaxDelaySteps),
                    ControllerDelay: null or (>= 0 and <= LauncherOptions.MaxDelaySteps),
                    SwapBackgroundOpacity: null or (>= -1 and <= 100),
                    SwapTintRgb: null or (>= 0 and <= 0xffffff),
                    SwapRounding: null or (>= -1 and <= 32),
                    SwapSpacing: null or (>= -1 and <= 24)
                })
                return false;

            if (apply)
            {
                c.ButtonSize = options.ButtonSize;
                c.PanelScale = options.PanelScale;
                c.ButtonsPerRow = options.ButtonsPerRow;
                c.ShowCategoryHeaders = options.Headers;
                c.WrapSelector = options.Wrap;
                c.SwapConfirm = options.Swap;
                c.SelectorStart = options.Start;
                c.ShowLauncherButton = options.ShowButton ?? c.ShowLauncherButton;
                c.LauncherLocked = options.LockButton ?? c.LauncherLocked;
                c.LauncherSize = options.LauncherSize ?? c.LauncherSize;
                c.MouseDelaySteps = options.MouseDelay ?? c.MouseDelaySteps;
                c.ControllerDelaySteps = options.ControllerDelay ?? c.ControllerDelaySteps;
                c.SwapBackgroundOpacity = options.SwapBackgroundOpacity ?? c.SwapBackgroundOpacity;
                c.SwapBorder = options.SwapBorder ?? c.SwapBorder;
                c.SwapShadow = options.SwapShadow ?? c.SwapShadow;
                c.SwapHoverOnly = options.SwapHoverOnly ?? c.SwapHoverOnly;
                c.SwapTintEnabled = options.SwapTintEnabled ?? c.SwapTintEnabled;
                c.SwapTintRgb = options.SwapTintRgb ?? c.SwapTintRgb;
                c.SwapRounding = options.SwapRounding ?? c.SwapRounding;
                c.SwapSpacing = options.SwapSpacing ?? c.SwapSpacing;
            }
            return true;
        }
        catch (JsonException) { return false; }
    }
}
