using SentinelCore.UI;
using System.Text.Json;

namespace ClassySentinel;

public sealed partial class Plugin
{
    private PlanningPort? planning;
    private ulong activeCharacter;
    private long nextObservation;
    internal GearBook? Book {get;private set;}
    internal bool PrivateDisplay {get;private set;}=true;
    internal string LoadoutNotice="";
    private Action? pendingLoadout;
    internal readonly List<(Guid Id,string Name)> Profiles=[];
    internal void QueueLoadout(Action action)=>pendingLoadout??=action;
    internal void PersistLoadout()=>MarkConfigurationDirty();

    private void RegisterLoadouts()
    {
        Configuration.Books??=[];
        Configuration.SelectorStart=Math.Clamp(Configuration.SelectorStart,0,11);
        planning=new PlanningPort(PluginInterface,"ClassySentinel",()=>[],
            snapshot:()=>PanelOptions.Export(Configuration),
            restore:(json,apply)=>{
                if(!Framework.IsInFrameworkUpdateThread || Controller.IsActive ||
                    !PanelOptions.Restore(Configuration,json,apply))return false;
                if (apply)
                {
                    panel.CancelTimer();
                    launcherPlacement.Reset();
                    SaveConfiguration();
                }
                return true;
            });
    }

    private void TickLoadouts()
    {
        var actor=PlayerState.IsLoaded?PlayerState.ContentId:0;
        if(activeCharacter!=actor)
        {
            SetManualPanelOpen(false);
            activeCharacter=actor;
            Book=null;Profiles.Clear();pendingLoadout=null;LoadoutNotice="";nextObservation=0;
            if(actor!=0)
            {
                var key=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BitConverter.GetBytes(actor)));
                if(!Configuration.Books.TryGetValue(key,out var saved) || saved==null)
                    Configuration.Books[key]=saved=new();
                Book=saved;
                Book.Normalize();
            }
        }
        if(actor==0||actor!=Gearsets.ScannedCharacter)return;
        if(Environment.TickCount64>=nextObservation)
        {
            nextObservation=Environment.TickCount64+1000;
            PrivateDisplay=PlanningPort.Private(PluginInterface);
            if(Gearsets.GetCurrentGearset() is {} gear && gear.ClassJobId==PlayerState.ClassJob.RowId &&
                Book?.Observe(gear)==true)MarkConfigurationDirty();
        }
        if(pendingLoadout is {} action)
        {
            pendingLoadout=null;
            try{action();}
            catch{LoadoutNotice="Companion unavailable. Check the plugin and try again.";}
        }
    }
    internal void RefreshProfiles()
    {
        Profiles.Clear();
        var raw=PluginInterface.GetIpcSubscriber<string>("SentinelProfiles.Hub.v1.Snapshot").InvokeFunc();
        if(raw.Length>131072)throw new FormatException();
        using var doc=JsonDocument.Parse(raw);
        if(doc.RootElement.GetProperty("Schema").GetInt32()!=1)throw new FormatException();
        foreach(var row in doc.RootElement.GetProperty("Profiles").EnumerateArray())
        {
            if(Guid.TryParse(row.GetProperty("Id").GetString(),out var id) && row.GetProperty("Name").GetString() is {Length:>0 and <=64} name)
                Profiles.Add((id,name));
        }
        LoadoutNotice=Profiles.Count==0?"No profiles available.":"Select a profile to associate.";
    }

    internal void CaptureHud(GearsetInfo gear)
    {
        var text=PluginInterface.GetIpcSubscriber<string>("Sentinel.SentinelHUD.LayoutCapture.v1").InvokeFunc();
        if(text is not {Length:>16 and <=32768} || Book==null)throw new FormatException();
        using var doc=JsonDocument.Parse(text);
        if(doc.RootElement.GetProperty("Schema").GetInt32()!=1)throw new FormatException();
        Book.Ensure(gear).Hud=text;
        SaveConfiguration();
        LoadoutNotice="Current HUD saved to this gear set.";
    }

    internal void OpenProfile(Guid id)=>LoadoutNotice=
        PluginInterface.GetIpcSubscriber<string,bool>("SentinelProfiles.Hub.v1.Open").InvokeFunc(id.ToString("D"))
            ?"Profile opened for review.":"Profile missing or busy.";
    internal void RestoreHud(string data)=>LoadoutNotice=
        PluginInterface.GetIpcSubscriber<string,bool>("Sentinel.SentinelHUD.LayoutRestore.v1").InvokeFunc(data)
            ?"HUD layout restored.":"HUD rejected the layout. Check the editor lock.";
}
