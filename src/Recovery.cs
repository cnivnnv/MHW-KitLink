using System.Security.Cryptography;
using System.Text;
using static KitLink.Book;

namespace KitLink;

// Shared read-only verification and backup origin metadata.
internal static class Recovery
{
    internal static string? RequestedId(string[] args){
        if(args.Length==0)return null;
        if(args is ["--select",var id] && id.Length==64 && id.All(char.IsAsciiHexDigit))
            return id.ToUpperInvariant();
        throw new InvalidDataException("只接受本地备份编号。请直接打开恢复工具并选择备份。");
    }
    // Never queue a stale action behind another operation on the same files.
    internal static T Exclusive<T>(Func<T> work){
        using var mutex=new Mutex(false,@"Local\KitLink-Recovery");
        bool taken;
        try{taken=mutex.WaitOne(0);}catch(AbandonedMutexException){taken=true;}
        Require(taken,"另一个窗口正在处理存档，请稍后刷新。");
        try{return work();}finally{mutex.ReleaseMutex();}
    }
    internal static string Signature(string file){
        var info=new FileInfo(file);
        Require(info.Exists && info.Length==Save.Size && !info.Attributes.HasFlag(FileAttributes.ReparsePoint),"请检查存档大小、路径和访问权限。");
        using var stream=File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
    static string Identity(string path)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())));
    internal static void Bind(History db,string digest,string verifiedSteamPath){
        var r=new Record(true,digest,default,"","",-1,"");
        if(!File.Exists(db.FileOf(r)+".origin"))
            Require(Signature(verifiedSteamPath)==digest && Signature(db.FileOf(r))==digest,"备份与本地存档版本不同。");
        BindOrigin(db,r,verifiedSteamPath);
    }
    internal static void BindRole(History db,Record record,Snapshot source){
        Require(record.Single && record.Slot==source.Slot,"备份角色不符。");
        source.CheckFile();
        db.Check(record);
        BindOrigin(db,record,source.Path);
    }
    static void BindOrigin(History db,Record r,string verifiedSteamPath){
        string meta=db.FileOf(r)+".origin";
        if(File.Exists(meta)){Bound(db,r,verifiedSteamPath);return;}
        string stage=meta+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var stream=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                stream.Write(Encoding.ASCII.GetBytes(Identity(verifiedSteamPath)));
                stream.Flush(true);
            }
            File.Move(stage,meta);
        }finally{if(File.Exists(stage))File.Delete(stage);}
        Bound(db,r,verifiedSteamPath);
    }
    // Hold read-only handles on the backup and its origin until the operation completes.
    // Keep the live save free for the game and Steam.
    internal static IDisposable HoldBackup(History db,Record selected,string path){
        string backup=db.FileOf(selected);
        var data=File.OpenRead(backup);
        FileStream? origin=null;
        try{
            origin=File.OpenRead(backup+".origin");
            Bound(db,selected,path);
            db.Check(selected);
            return new BackupHandles(data,origin);
        }catch{origin?.Dispose();data.Dispose();throw;}
    }
    sealed class BackupHandles(FileStream data,FileStream origin):IDisposable{
        public void Dispose(){try{origin.Dispose();}finally{data.Dispose();}}
    }
    internal static void Bound(History db,Record selected,string path){
        Require(selected.Backup && Path.GetFileName(path).Equals("SAVEDATA1000",StringComparison.OrdinalIgnoreCase),"请选择 KitLink 本机备份。");
        var meta=new FileInfo(db.FileOf(selected)+".origin");
        Require(meta.Exists && meta.Length==64 && !meta.Attributes.HasFlag(FileAttributes.ReparsePoint) &&
            File.ReadAllText(meta.FullName)==Identity(path),"备份来源与当前 Steam 存档路径不符，或旧备份未绑定账号。请手动核对。");
    }
}
