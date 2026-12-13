using System.Buffers.Binary;
using System.Security.Cryptography;
using static KitLink.Book;

namespace KitLink;

internal sealed record Snapshot(string Path,int Slot,string Digest,Hunter Hunter)
{
    public static Snapshot Load(string file,int slot,bool preview=false) {
        Require(new FileInfo(file).Length==Save.Size, "仅支持 Steam 冰原版 SAVEDATA1000。");
        byte[] bytes=File.ReadAllBytes(file);
        var digest=Convert.ToHexString(SHA256.HashData(bytes));
        return new(file,slot,digest,Save.Open(bytes,slot,preview));
    }
    public void CheckFile() {
        using var f=File.OpenRead(Path);
        Require(f.Length==Save.Size && Convert.ToHexString(SHA256.HashData(f))==Digest,"游戏已保存，请重新读取并预览。");
    }
    public void Backup(string directory) {
        Directory.CreateDirectory(directory);
        string file=System.IO.Path.Combine(directory,Digest+".bak");
        if(!File.Exists(file)){
            byte[] data=File.ReadAllBytes(Path);
            Require(Convert.ToHexString(SHA256.HashData(data))==Digest,"存档有变动，请重新读取。");
            string staged=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var output=new FileStream(staged,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    output.Write(data);
                    output.Flush(true);
                }
                Require(Recovery.Signature(staged)==Digest,"备份暂存文件校验未通过。");
                try{File.Move(staged,file);}
                catch(IOException)when(File.Exists(file)){/* Another request published the same digest. Verify below. */}
            }finally{if(File.Exists(staged))File.Delete(staged);}
        }
        Require(Recovery.Signature(file)==Digest, "备份校验未通过。");
    }
}
// The file is opened read-only. Parsing uses a private buffer which is wiped on return.
internal static class Save
{
    public const int Size=11284704;
    internal const int Box=0x11A630, Tools=0x1B21C5, Sets=0x1B6955, Current=0xE6615, Layered=0x1A4D34;
    internal const int SlotStart=0x3010D8,SlotSpan=0x209AC0,SlotLength=0x2098C0;
    internal static MHWCrypto.Blowfish Cipher()=>new("xieZjoe#P2134-3zmaghgpqoe0z8$3azeq");
    internal static byte[] Checksum(byte[] bytes){
        var sha=SHA1.HashData(bytes.AsSpan(64));
        for(int i=0;i<20;i+=4)sha.AsSpan(i,4).Reverse();
        return sha;
    }
    internal static void Unlock(byte[] bytes){
        Require(bytes.Length==Size,"存档大小不正确。");
        Cipher().Decrypt(bytes);
        Require(Checksum(bytes).AsSpan().SequenceEqual(bytes.AsSpan(12,20)) &&
            BitConverter.ToInt64(bytes,88)==0x3010C8 && BitConverter.ToUInt32(bytes,0x3010C8)==0xAD35B985u,
            "存档校验失败。请等待保存结束后再试。");
    }
    public static Hunter Open(byte[] bytes,int slot,bool preview=false) {
        try{
            Require(bytes.Length==Size && (uint)slot<3,"存档大小或角色位置不正确。");
            Unlock(bytes);
            int start=SlotStart+slot*SlotSpan;
            MHBuilder.SaveData.IceborneCrypto.DecryptRegion(bytes,start,SlotLength);
            return Parse(bytes.AsSpan(start,SlotLength),preview);
        } finally { CryptographicOperations.ZeroMemory(bytes); }
    }
    static int I(ReadOnlySpan<byte> a,int p) => BinaryPrimitives.ReadInt32LittleEndian(a.Slice(p,4));
    static int[] Ints(ReadOnlySpan<byte> a,int p,int n) {
        var x=new int[n]; for(int i=0;i<n;i++) x[i]=I(a,p+4*i); return x;
    }
    static Gear ReadGear(ReadOnlySpan<byte> g, int index,int category){
        int kind=I(g,8),id=I(g,12);
        int family=category switch {0 when kind is >=0 and <=4 =>kind, 1 when kind is >=0 and <=13=>kind+6,
            2=>5, 3=>21, 4=>22, _=>-1};
        Require(family>=0 && id is >=0 and <65535,"装备类别或型号异常。");
        byte[] tuning=[..g.Slice(56,12),..g.Slice(80,7),..g.Slice(98,12),..g.Slice(114,10)];
        return new(index,new(family,id),I(g,16),Ints(g,24,3),Ints(g,36,5),tuning);
    }
    internal static Hunter Parse(ReadOnlySpan<byte> a,bool preview=false){
        Require(I(a,92)>0 && I(a,68)>0,"这个角色位没有可读取的游戏进度。");
        var h=new Hunter{ Rank=I(a,68), MasterRank=I(a,72), Layered=Ints(a,Layered,5) };
        Require(h.Layered.All(x=>x is >=-1 and <4096),"外观数据异常。");
        // The active palette stores a flags word followed by six RGBA values.
        // A preset has two flag words BEFORE those colors. Do not interpret unsupported modes.
        const int dyes=0x1A55B8;
        h.ArmorDyes=[I(a,dyes),0,..Ints(a,dyes+4,6)];
        h.OverlayDyes=[I(a,dyes+32),0,..Ints(a,dyes+36,6)];
        h.StandardDyes=I(a,dyes-4)==0 && I(a,dyes+28)==0 && I(a,dyes+60)==0 &&
            (uint)h.ArmorDyes[0]<=63 && (uint)h.OverlayDyes[0]<=63;
        for(int i=0;i<500;i++) {
            int p=Box-4000+i*8, item=I(a,p), n=I(a,p+4);
            if(item==0 || n==0) continue;
            if(n is >0 and <=9999 && FromItem.TryGetValue(item,out var id)) h.Add(id,n);
            else {
                h.UnrecognizedStock++;
#if DIAGNOSTIC
                Console.WriteLine($"unmapped item {item} count={n}");
#endif
            }
        }
        for(int i=0;i<2500;i++){
            int p=Box+126*i,c=I(a,p+4); if(c==-1) continue;
            var g=ReadGear(a.Slice(p,126),i,c);
            h.GearBox.Add(i,g);
            if(c is 0 or 1) foreach(int j in g.Jewels) h.Add(j);
        }
        for(int i=0;i<128;i++){
            if((a[Tools-16+i/8] & (1<<(i%8)))==0) continue;
            int p=Tools+126*i;
            Require(I(a,p+4)==3 && I(a,p+12)==i,"特殊装备数据异常。");
            var g=ReadGear(a.Slice(p,126),i,3);
            h.Tools.Add(i,g);
            foreach(int j in g.Jewels) h.Add(j);
        }
        h.Current=h.FromCurrent(Ints(a,Current,10));
        // A reorder can move a preset together with its ID. Validate a permutation,
        // never use IDs as addresses, and quarantine every copy of a duplicate ID.
        const int stride=676;
        int count=h.Sets.Length;
        Require(a.Length>=Sets+stride*count,"装备组合数据不完整。");
        Span<byte> uses=stackalloc byte[Hunter.PresetCount];
        uses.Clear();
        for(int i=0;i<count;i++){
            int id=h.PresetIds[i]=I(a,Sets+stride*i);
            if((uint)id<(uint)count)uses[id]++;
        }
        for(int i=0;i<count;i++){
            int id=h.PresetIds[i];
            if((uint)id<(uint)count && uses[id]==1)continue;
            Require(preview,$"装备组合第 {i+1:D3} 栏编号重复或越界，已停止操作。");
            int p=Sets+stride*i;
            bool blank=a.Slice(p+4,256).IndexOfAnyExcept((byte)0)<0 &&
                a.Slice(p+260,164).IndexOfAnyExcept((byte)255)<0 &&
                I(a,p+584)==0 && I(a,p+588)==0 && a.Slice(p+616,20).IndexOfAnyExcept((byte)255)<0 &&
                I(a,p+640)==0 && I(a,p+644)==0;
            h.NotePresetMismatch(i,blank);
        }
        for(int i=0;i<count;i++){
            if(h.ExcludedPresets[i])continue;
            int p=Sets+stride*i;
            int[] ids=Ints(a,p+260,9), deco=Ints(a,p+296,27), parts=Ints(a,p+404,5);
            h.HasLayered[i]=a.Slice(p+616,20).IndexOfAnyExcept((byte)255)>=0 || I(a,p+640)!=0 || I(a,p+644)!=0;
            if(ids[0]==-1){
                h.Empty[i]=!h.PresetsReadOnly && a[p+4]==0 && !h.HasLayered[i] && I(a,p+584)==0 && I(a,p+588)==0 && ids.All(x=>x==-1) && deco.All(x=>x==-1) && parts.All(x=>x==-1);
                continue;
            }
            int bug=h.Find(0,ids[0])?.Key.Glaive==true ? parts[0] : -1;
            h.Sets[i]=new Layout([..ids,bug],deco,parts);
        }
        return h;
    }
}
