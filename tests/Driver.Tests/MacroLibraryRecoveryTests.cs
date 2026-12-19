using Driver;
using Xunit;
using System.Text.Json;
using WpfApp.Macros;
namespace WpfApp { internal static class Program { internal static readonly string APP_DIR=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"A75-library-test-"+Guid.NewGuid().ToString("N")); } }
namespace DrunkDeer.Tests
{
    public sealed class MacroLibraryRecoveryTests
    {
        [Fact] public void InvalidEntryDoesNotDisableValidMacrosAndOriginalIsBackedUp()
        {
            string dir=WpfApp.Program.APP_DIR;Directory.CreateDirectory(dir);
            var valid=new A75Macro{Name="Valid",Steps=new(){new(){Key=65},new(){Key=65,Down=false}}};
            string json="["+JsonSerializer.Serialize(valid)+",{\"Id\":\"invalid\",\"Name\":\"Broken\",\"Steps\":null}]";
            File.WriteAllText(Path.Combine(dir,"macros.json"),json);
            try
            {
                Assert.Single(A75MacroStore.All);Assert.NotNull(A75MacroStore.LoadError);
                A75MacroStore.Save(valid with{Name="Edited"});
                string backup=Assert.Single(Directory.GetFiles(dir,"*.invalid-backup-*.json"));Assert.Equal(json,File.ReadAllText(backup));
                Assert.Equal("Edited",Assert.Single(A75MacroStore.All).Name);
                Action<string> fail=_=>throw new InvalidOperationException("restoration failed");
                A75MacroStore.BeforeDelete+=fail;
                try{Assert.Throws<InvalidOperationException>(()=>A75MacroStore.Delete(valid.Id));Assert.Single(A75MacroStore.All);}
                finally{A75MacroStore.BeforeDelete-=fail;}
                A75MacroStore.Delete(valid.Id);Assert.Empty(A75MacroStore.All);
            }
            finally{Directory.Delete(dir,true);}
        }
    }
}
