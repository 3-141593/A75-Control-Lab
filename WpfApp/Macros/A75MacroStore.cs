using Driver;
using System.IO;
using System.Text.Json;
namespace WpfApp.Macros;

internal static class A75MacroStore
{
    private static readonly string PathName=Path.Combine(Program.APP_DIR,"macros.json");
    private static List<A75Macro>? items;
    internal static event Action? Changed;
    internal static event Action<string>? BeforeDelete;
    private static bool loadBlocked, backupBeforeWrite;
    internal static string? LoadError { get; private set; }
    internal static IReadOnlyList<A75Macro> All
    {
        get
        {
            if(items is not null)return items;
            try
            {
                items=new();
                if(File.Exists(PathName))
                {
                    using var document=JsonDocument.Parse(File.ReadAllText(PathName));
                    if(document.RootElement.ValueKind!=JsonValueKind.Array)throw new InvalidDataException("The macro library must be a JSON array.");
                    var seen=new HashSet<string>();int skipped=0;
                    foreach(var element in document.RootElement.EnumerateArray())
                    {
                        try
                        {
                            var macro=element.Deserialize<A75Macro>()??throw new InvalidDataException("Empty macro.");
                            if(string.IsNullOrWhiteSpace(macro.Id)||seen.Contains(macro.Id))throw new InvalidDataException("Invalid or duplicate macro ID.");
                            macro.Validate();seen.Add(macro.Id);items.Add(macro);
                        }
                        catch(Exception ex){skipped++;Driver.DebugLogger.Log("Skipped invalid macro: "+ex.Message);}
                    }
                    if(skipped>0){backupBeforeWrite=true;LoadError=$"Skipped {skipped} invalid macro(s). Valid macros are available. The original library will be backed up before saving.";}
                }
            }
            catch(Exception ex){items=new();loadBlocked=true;LoadError="The macro library could not be parsed. The original file has been kept. "+ex.Message;}
            return items;
        }
    }
    internal static A75Macro? Find(string id)=>All.FirstOrDefault(m=>m.Id==id);
    internal static void Save(A75Macro macro)
    {
        macro.Validate();
        var next=All.Select(m=>m.Copy()).ToList();next.RemoveAll(m=>m.Id==macro.Id);next.Add(macro.Copy());Commit(next);
    }
    internal static void Delete(string id)
    {
        _=All;
        if(loadBlocked)throw new InvalidOperationException(LoadError);
        BeforeDelete?.Invoke(id);
        Commit(All.Where(m=>m.Id!=id).Select(m=>m.Copy()).ToList());
    }
    internal static void Hide(string id,bool hidden)
    {
        var copy=Find(id)?.Copy()??throw new InvalidOperationException("Macro no longer exists.");copy.Hidden=hidden;Save(copy);
    }
    private static void Commit(List<A75Macro> next)
    {
        if(loadBlocked)throw new InvalidOperationException(LoadError+" Repair or move macros.json before saving new macros.");
        Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
        string temp=PathName+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllText(temp,JsonSerializer.Serialize(next,new JsonSerializerOptions{WriteIndented=true}));
            if(backupBeforeWrite&&File.Exists(PathName))
                File.Copy(PathName,PathName+".invalid-backup-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")+".json");
            File.Move(temp,PathName,true);items=next;backupBeforeWrite=false;LoadError=null;
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
        Changed?.Invoke();
    }
}
