using System.Security.Cryptography;
using System.Buffers.Binary;
using static KitLink.Book;
namespace KitLink;

// A .role contains a small format descriptor and one original, encrypted slot including its salt.
// No re-encoding of hunter fields. All global and other character data come from the current save.
internal sealed record RoleInfo(int Slot,ulong Account,ulong Created,int Rank,int MasterRank,uint Seconds){
    public string Summary=>$"角色 {Slot+1}    HR {Rank}    MR {MasterRank}    游玩 {Seconds/3600} 小时 {Seconds/60%60} 分";
}
internal static class RoleRecovery {
    static int Offset(int slot){
        Require((uint)slot<3,"请明确选择角色 1、2 或 3。");
        return Save.SlotStart+slot*Save.SlotSpan;
    }
    static byte[] Checked(byte[] encrypted){
        var copy=encrypted.ToArray();
        try{
            Save.Unlock(copy);
            Require(BitConverter.ToInt32(copy,0)==1 && BitConverter.ToInt64(copy,32)==Save.Size-64 &&
                BitConverter.ToInt64(copy,64)==0x60 && BitConverter.ToInt64(copy,72)==0x300070 &&
                BitConverter.ToInt64(copy,80)==0x301080 && BitConverter.ToInt64(copy,0x3010D0)==0x7c2000,
                "存档版本或区块布局不匹配，无法单独恢复角色。");
            return copy;
        }catch{CryptographicOperations.ZeroMemory(copy);throw;}
    }
    static RoleInfo Describe(byte[] data,int at,int slot,ulong account){
        MHBuilder.SaveData.IceborneCrypto.DecryptRegion(data,at,Save.SlotLength);
        var row=data.AsSpan(at,Save.SlotLength);
        ulong owner=BinaryPrimitives.ReadUInt64LittleEndian(row[0x2B2..]),created=BinaryPrimitives.ReadUInt64LittleEndian(row[0x2BA..]);
        Require(owner==account && owner>>32==0x1100001 && (uint)owner!=0 && created!=0,
            "无法核实角色所属账号或创建记录，已停止。");
        Require(row[4..68].IndexOfAnyExcept((byte)0)>=0,"空白角色不能单独恢复。");
        var hunter=Save.Parse(row);
        hunter.ValidateLayout(hunter.Current);
        return new(slot,owner,created,hunter.Rank,hunter.MasterRank,BinaryPrimitives.ReadUInt32LittleEndian(row[92..]));
    }
    static byte[] Descriptor(byte[] file,int slot){
        var head=new byte[History.RoleHeader];
        "KLR1"u8.CopyTo(head);
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(4),slot);
        file.AsSpan(0,12).CopyTo(head.AsSpan(8));
        SHA256.HashData(file.AsSpan(40,8),head.AsSpan(20,32));
        file.AsSpan(0x3010C8,12).CopyTo(head.AsSpan(52));
        return head;
    }
    internal static Record Capture(History db,Snapshot snap,string title){
        int off=Offset(snap.Slot);
        Require(Path.GetFileName(snap.Path).Equals("SAVEDATA1000",StringComparison.OrdinalIgnoreCase),"请先自动读取 Steam 当前存档。");
        snap.CheckFile();
        var bytes=File.ReadAllBytes(snap.Path);
        Require(Convert.ToHexString(SHA256.HashData(bytes))==snap.Digest,"存档已更新，请重新读取。");
        var plain=Checked(bytes);
        try{
            Describe(plain,off,snap.Slot,BitConverter.ToUInt64(plain,40));
            var role=new byte[History.RoleSize];
            Descriptor(plain,snap.Slot).CopyTo(role,0);
            bytes.AsSpan(off,Save.SlotSpan).CopyTo(role.AsSpan(History.RoleHeader));
            return db.StoreRole(snap,role,title);
        }finally{CryptographicOperations.ZeroMemory(plain);}
    }
    internal static (RoleInfo Live,RoleInfo Prior,byte[] Merged) Prepare(History db,Record record,string target,string expected,int slot){
        int off=Offset(slot);
        Require(!record.Single || record.Slot==slot,"只能将角色恢复至原来的栏位。");
        using var held=Recovery.HoldBackup(db,record,target);
        Require(Recovery.Signature(target)==expected,"当前存档已变化。");
        var live=File.ReadAllBytes(target);
        Require(Convert.ToHexString(SHA256.HashData(live))==expected,"读取时存档发生变化。");
        var src=File.ReadAllBytes(db.FileOf(record));
        Require(Convert.ToHexString(SHA256.HashData(src))==record.Id,"备份校验失败。");
        var outer=Checked(live);
        try{
            ulong account=BitConverter.ToUInt64(outer,40);
            var desc=Descriptor(outer,slot);
            if(record.Single){
                Require(src.Length==History.RoleSize && History.RoleIndex(src)==slot && desc.AsSpan().SequenceEqual(src.AsSpan(0,History.RoleHeader)),
                    "单角色备份与当前账号或游戏版本不符。");
            }else{
                var old=Checked(src);
                try{Require(desc.SequenceEqual(Descriptor(old,slot)),"整档备份与当前账号或游戏版本不符。");}
                finally{CryptographicOperations.ZeroMemory(old);}
            }
            var original=outer.AsSpan(off,Save.SlotSpan).ToArray();
            var restored=src.AsSpan(record.Single?History.RoleHeader:off,Save.SlotSpan).ToArray();
            Save.Cipher().Decrypt(restored);
            try{
                var previous=restored.ToArray();
                try{
                    RoleInfo active=Describe(original,0,slot,account);
                    RoleInfo prior=Describe(previous,0,slot,account);
                    Require(active.Created==prior.Created && original.AsSpan(4,64).SequenceEqual(previous.AsSpan(4,64)),
                        "同一栏的角色名称或创建记录不同。已阻止覆盖。");
                    Require(!original.AsSpan(0,Save.SlotLength).SequenceEqual(previous.AsSpan(0,Save.SlotLength)),"角色数据已经相同。");
                    restored.CopyTo(outer,off);
                    Save.Checksum(outer).CopyTo(outer,12);
                    var header=outer.AsSpan(0,32).ToArray();
                    Save.Cipher().EncryptSaveChecksum(header);
                    var merged=live.ToArray();
                    header.AsSpan(8,24).CopyTo(merged.AsSpan(8));
                    src.AsSpan(record.Single?History.RoleHeader:off,Save.SlotSpan).CopyTo(merged.AsSpan(off));
                    int end=off+Save.SlotSpan;
                    Require(merged.AsSpan(0,8).SequenceEqual(live.AsSpan(0,8)) && merged.AsSpan(32,off-32).SequenceEqual(live.AsSpan(32,off-32)) &&
                        merged.AsSpan(end).SequenceEqual(live.AsSpan(end)),"其他角色或共享数据发生变化。");
                    var verify=Checked(merged);
                    try{
                        Require(verify.AsSpan().SequenceEqual(outer) && Describe(verify,off,slot,account)==prior,"合并结果校验失败。");
                    }finally{CryptographicOperations.ZeroMemory(verify);}
                    return (active,prior,merged);
                }finally{CryptographicOperations.ZeroMemory(previous);}
            }finally{CryptographicOperations.ZeroMemory(original);CryptographicOperations.ZeroMemory(restored);}
        }finally{CryptographicOperations.ZeroMemory(outer);}
    }
}
