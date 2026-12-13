using System.Security.Cryptography;
using System.Text;
using static KitLink.Book;
namespace KitLink;

// User-entered names are display text only. Paths derive from a digest or a legacy record ID.
internal sealed record Record(bool Backup,string Id,DateTime Time,string Title,string Code,int Slot,string Target)
{
    public string Date=>Time.ToLocalTime().ToString("yyyy-MM-dd  HH:mm:ss");
    public bool Single=>Backup && Slot>=0;
    public string Role=>Slot<0?"全部角色":"角色 "+(Slot+1);
}
internal sealed class History(string root)
{
    internal static string Folder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MHW-KitLink");
    internal const int RoleHeader=64, RoleSize=RoleHeader+Save.SlotSpan;
    internal static int RoleIndex(ReadOnlySpan<byte> header){
        Require(header.Length>=RoleHeader && header[..4].SequenceEqual("KLR1"u8),"角色备份格式不正确。");
        int slot=System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
        Require((uint)slot<3,"角色备份槽位异常。");
        return slot;
    }
    public string Backups=>Path.Combine(root,"Backups");
    public string Imports=>Path.Combine(root,"Imports");
    static void Id(bool backup,string id){
        Require(id.Length==(backup?64:32) && id.All(char.IsAsciiHexDigit),"记录编号异常。");
    }
    public string FileOf(Record record){
        Id(record.Backup,record.Id);
        return Path.Combine(record.Backup?Backups:Imports,record.Id+(record.Single?".role":record.Backup?".bak":".kit"));
    }
    public static string Title(string name){
        string s=name.Trim();
        Require(s.Length is >0 and <=36 && !s.Any(char.IsControl),"名称请使用 1 到 36 个字符。");
        return s;
    }
    static string[] Read(string path){
        var fi=new FileInfo(path);
        Require(fi.Exists && fi.Length<=2048 && (fi.Attributes&FileAttributes.ReparsePoint)==0,"历史记录文件异常。");
        return File.ReadAllLines(path,Encoding.UTF8);
    }
    static void Store(string path,string[] data,bool replace){
        string dir=Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(dir);
        string tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
        try{
            File.WriteAllLines(tmp,data,Encoding.UTF8);
            if(replace)File.Replace(tmp,path,null);
            else File.Move(tmp,path);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    Record Get(bool backup,string id,bool single=false){
        Id(backup,id);
        string path=Path.Combine(backup?Backups:Imports,id+(single?".role":backup?".bak":".kit"));
        var file=new FileInfo(path);
        Require(file.Exists && (file.Attributes&FileAttributes.ReparsePoint)==0,"记录已不存在或已变更。");
        if(backup){
            Require(file.Length==(single?RoleSize:Save.Size),"备份大小异常。");
            int slot=-1;
            if(single){
                Span<byte> header=stackalloc byte[RoleHeader];
                using var f=File.OpenRead(path);f.ReadExactly(header);slot=RoleIndex(header);
            }
            string label=File.Exists(path+".name")?Title(Read(path+".name").FirstOrDefault()??""):"登记前备份 · "+id[..8];
            return new(true,id,file.LastWriteTimeUtc,label,"",slot,"");
        }
        var a=Read(path);
        Require(a.Length==6 && a[0]=="KL1" && a[2] is "0" or "1" or "2","历史记录损坏。");
        var when=new DateTime(long.Parse(a[1]),DateTimeKind.Utc);
        return new(false,id,when,Title(a[3]),Build.Decode(a[4]).Encode(),int.Parse(a[2]),Title(a[5]));
    }
    public List<Record> List(bool backup,out int skipped,int max=int.MaxValue){
        string dir=backup?Backups:Imports;
        var list=new List<Record>();skipped=0;
        if(!Directory.Exists(dir))return list;
        var files=Directory.EnumerateFiles(dir,backup?"*.bak":"*.kit");
        if(backup)files=files.Concat(Directory.EnumerateFiles(dir,"*.role"));
        foreach(string file in files.OrderByDescending(File.GetLastWriteTimeUtc)){
            try{list.Add(Get(backup,Path.GetFileNameWithoutExtension(file),backup && file.EndsWith(".role",StringComparison.OrdinalIgnoreCase)));}
            catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or FormatException or OverflowException){skipped++;}
            if(list.Count>=max)break;
        }
        return list.OrderByDescending(r=>r.Time).ToList();
    }
    public Record Add(Plan plan,int slot,string name){
        Require((uint)slot<3,"角色位置异常。");
        var weapon=plan.Target.Keys[0];
        var first=plan.Target.Keys.First(k=>!k.None);
        string fallback=(weapon.None?first:weapon).Label;
        string code=plan.Target.Encode();
        string id=Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(slot+"|"+code)))[..32];
        var entry=new Record(false,id,DateTime.UtcNow,Title(string.IsNullOrWhiteSpace(name)?fallback:name),code,slot,plan.Name);
        bool exists=File.Exists(FileOf(entry));
        if(exists){
            var old=Get(false,id);
            Require(old.Slot==slot && old.Code==code,"该历史记录已变化。");
            if(string.IsNullOrWhiteSpace(name))entry=entry with{Title=old.Title};
            if(entry.Title==old.Title && old.Target==entry.Target && entry.Time-old.Time<TimeSpan.FromMinutes(1))return old;
        }
        Write(entry,exists);
        return entry;
    }
    void Write(Record entry,bool replace){
        Store(FileOf(entry),["KL1",entry.Time.Ticks.ToString(),entry.Slot.ToString(),Title(entry.Title),entry.Code,entry.Target],replace);
    }
    public Record Check(Record entry){
        var disk=Get(entry.Backup,entry.Id,entry.Single);
        Require(disk==entry,"记录已变化，请刷新列表后重试。");
        if(disk.Backup){
            using var f=File.OpenRead(FileOf(disk));
            Require(f.Length==(disk.Single?RoleSize:Save.Size) && Convert.ToHexString(SHA256.HashData(f)).Equals(disk.Id,StringComparison.OrdinalIgnoreCase),"备份校验不符，请单独核对该文件。");
        }
        return disk;
    }
    public Record Rename(Record entry,string label)=>Recovery.Exclusive(()=>{
        entry=Check(entry) with{Title=Title(label)};
        if(entry.Backup)Store(FileOf(entry)+".name",[entry.Title],File.Exists(FileOf(entry)+".name"));
        else Write(entry,true);
        return entry;
    });
    public Record Capture(Snapshot snap,string label,Func<bool> current)=>Recovery.Exclusive(()=>{
        Require(current(),"存档或角色状态已变化，请重新操作。");
        snap.CheckFile();
        snap.Backup(Backups);
        Recovery.Bind(this,snap.Digest,snap.Path);
        NameBackup(snap.Digest,label);
        var saved=Get(true,snap.Digest);
        Recovery.Bound(this,saved,snap.Path);
        Require(current(),"备份期间存档或角色已变化，已停止后续操作。");
        return saved;
    });
    internal Record StoreRole(Snapshot snap,byte[] data,string title){
        Require(data.Length==RoleSize && RoleIndex(data)==snap.Slot,"角色和备份不一致。");
        string id=Convert.ToHexString(SHA256.HashData(data));
        var draft=new Record(true,id,default,Title(title),"",snap.Slot,"");
        string file=FileOf(draft);
        snap.CheckFile();
        Directory.CreateDirectory(Backups);
        if(!File.Exists(file)){
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    f.Write(data);f.Flush(true);
                }
                using(var f=File.OpenRead(temp))Require(Convert.ToHexString(SHA256.HashData(f))==id,"角色备份写入校验失败。");
                File.Move(temp,file);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        var entry=Check(Get(true,id,true));
        Require(entry.Slot==snap.Slot,"角色编号不符。");
        Recovery.BindRole(this,entry,snap);
        if(!File.Exists(file+".name"))entry=Rename(entry,draft.Title);
        using var held=Recovery.HoldBackup(this,entry,snap.Path);
        snap.CheckFile();
        return entry;
    }
    public void NameBackup(string digest,string title){
        var backup=Get(true,digest);
        if(!File.Exists(FileOf(backup)+".name"))Rename(backup,title);
    }
    public void Remove(Record entry,Action<string> recycle)=>Recovery.Exclusive(()=>{
        string p=FileOf(Check(entry));
        recycle(p);
        Require(!File.Exists(p),"文件未移除。");
        if(entry.Backup && File.Exists(p+".name"))recycle(p+".name");
        if(entry.Backup && File.Exists(p+".origin"))recycle(p+".origin");
        return true;
    });
}
