using Driver;
using System.IO;
using System.Text.Json;
namespace WpfApp.Macros;

internal static class A75MacroStore
{
    private static readonly string PathName=Path.Combine(Program.APP_DIR,"macros.json");
    private static List<A75Macro>? items;
    internal static event Action? Changed;
    internal static string? LoadError { get; private set; }
    internal static IReadOnlyList<A75Macro> All
    {
        get
        {
            if(items is not null)return items;
            try
            {
                items=File.Exists(PathName)?JsonSerializer.Deserialize<List<A75Macro>>(File.ReadAllText(PathName))??new():new();
                if(items.Any(m=>m is null || string.IsNullOrWhiteSpace(m.Id)) || items.Select(m=>m.Id).Distinct().Count()!=items.Count)
                    throw new InvalidDataException("Duplicate or invalid macro IDs.");
                foreach(var m in items)m.Validate();
            }
            catch(Exception ex){items=new();LoadError="The macro library could not be loaded. The original file has been kept. "+ex.Message;}
            return items;
        }
    }
    internal static A75Macro? Find(string id)=>All.FirstOrDefault(m=>m.Id==id);
    internal static void Save(A75Macro macro)
    {
        macro.Validate();
        var next=All.Select(m=>m.Copy()).ToList();next.RemoveAll(m=>m.Id==macro.Id);next.Add(macro.Copy());Commit(next);
    }
    internal static void Delete(string id)=>Commit(All.Where(m=>m.Id!=id).Select(m=>m.Copy()).ToList());
    internal static void Hide(string id,bool hidden)
    {
        var copy=Find(id)?.Copy()??throw new InvalidOperationException("Macro no longer exists.");copy.Hidden=hidden;Save(copy);
    }
    private static void Commit(List<A75Macro> next)
    {
        if(LoadError is not null)throw new InvalidOperationException(LoadError+" Repair or move macros.json before saving new macros.");
        Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
        string temp=PathName+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllText(temp,JsonSerializer.Serialize(next,new JsonSerializerOptions{WriteIndented=true}));
            File.Move(temp,PathName,true);items=next;
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
        Changed?.Invoke();
    }
}
