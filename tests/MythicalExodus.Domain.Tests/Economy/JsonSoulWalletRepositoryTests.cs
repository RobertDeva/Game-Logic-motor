using System.Text.Json;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Infrastructure.Persistence;
namespace MythicalExodus.Domain.Tests.Economy;
public sealed class JsonSoulWalletRepositoryTests
{
    [Fact] public void Wallets_RoundTripAndLoadDeterministically()
    {
        var path=CreatePath();
        try {
            var repo=new JsonCombatTemporalStateStore(path);
            var id2=new EntityId(Guid.Parse("00000000-0000-0000-0000-000000000002"));
            var id1=new EntityId(Guid.Parse("00000000-0000-0000-0000-000000000001"));
            var second=SoulWallet.Create(id2,200); var first=SoulWallet.Create(id1,100);
            repo.SaveWallet(second); repo.SaveWallet(first);
            Assert.Equal(first,repo.LoadWallet(id1)); Assert.Equal(second,repo.LoadWallet(id2));
            Assert.Equal(new[]{id1,id2},repo.LoadAllWallets().Select(w=>w.PlayerId).ToArray());
            var restored=new JsonCombatTemporalStateStore(path);
            Assert.Equal(100L,restored.LoadWallet(id1)!.Balance); Assert.Equal(200L,restored.LoadWallet(id2)!.Balance);
        } finally { DeletePath(path); }
    }
    [Fact] public void DeleteWallet_RemovesWalletRecord()
    {
        var path=CreatePath();
        try { var repo=new JsonCombatTemporalStateStore(path); var id=EntityId.New(); repo.SaveWallet(SoulWallet.Create(id,500));
            Assert.True(repo.DeleteWallet(id)); Assert.Null(repo.LoadWallet(id)); Assert.False(repo.DeleteWallet(id));
        } finally { DeletePath(path); }
    }
    [Fact] public void SchemaSix_MigratesToEightWithEmptyWalletAndEnergyCollections()
    {
        var path=CreatePath();
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path,JsonSerializer.Serialize(new {SchemaVersion=6,CurrentTick=12L,TicksPerSecond=60m,Combatants=Array.Empty<object>(),CommittedImpactIds=Array.Empty<Guid>(),PendingImpactOutbox=Array.Empty<object>(),PlayerCharacters=Array.Empty<object>()}));
            var repo=new JsonCombatTemporalStateStore(path); Assert.Empty(repo.LoadAllWallets());
            repo.SaveWallet(SoulWallet.Create(EntityId.New(),42));
            using var doc=JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal(8,doc.RootElement.GetProperty("SchemaVersion").GetInt32());
            Assert.Equal(0,doc.RootElement.GetProperty("PlayerEnergyStates").GetArrayLength());
            Assert.Equal(1,doc.RootElement.GetProperty("SoulWallets").GetArrayLength());
        } finally { DeletePath(path); }
    }
    private static string CreatePath()=>Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"),"save.json");
    private static void DeletePath(string path){var dir=Path.GetDirectoryName(path)!;if(Directory.Exists(dir))Directory.Delete(dir,true);}
}
