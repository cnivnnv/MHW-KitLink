using System.Security.Cryptography;
using System.Text;
using static KitLink.Book;
using static KitLink.Layout;
namespace KitLink;

// The wire data holds identities and slot assignments. It has no indices, character text, file paths or compressed blobs.
internal sealed record Build(Key[] Keys,int[] Jewels,int[] Mods,int InsectElement,int WeaponRank,byte[] Tuning,int ToolUp)
{
    // A reference built from visible names is never treated as a complete export.
    public bool Reference {get;init;}
    public bool Unspecified(int i)=>Reference && Keys[i].None;
    public static Build Picture(Key[] keys,int[] jewels,int toolUp){
        var b=new Build([..keys],[..jewels],Blank(5),-1,0,new byte[Gear.TuningSize],toolUp){Reference=true};
        b.Check();
        return b;
    }
    public static Build Export(Hunter h,Layout set) {
        h.ValidateLayout(set);
        var g=h.GearBox[set.Indices[0]];
        var keys=new Key[10];
        for(int i=0;i<10;i++) keys[i]=h.Find(i,set.Indices[i])?.Key??Key.Empty;
        int upgrades=0;
        for(int i=7;i<=8;i++) if(h.Find(i,set.Indices[i])?.Level>0) upgrades|=1<<(i-7);
        var b=new Build(keys,[..set.Jewels],g.Key.Gun ? [..set.Parts] : Blank(5),
            h.Find(9,set.Indices[9])?.Parts[0]??-1,RankOf(g),[..g.Tuning],upgrades);
        b.Check();
        return b;
    }
    public static int RankOf(Gear g) => Rows.TryGetValue(g.Key,out var a) && a.Safi ? 0 : g.Level;
    public void Check(){
        Require(Keys.Length==10 && Jewels.Length==27 && Mods.Length==5 && Tuning.Length==Gear.TuningSize,"字段长度错误。");
        if(Reference){
            Require(Keys.Take(9).Any(k=>!k.None),"请至少选一件能确认的装备。");
            Require(Keys[9].None || Keys[0].Glaive,"请先选择操虫棍，再指定猎虫。");
            Require(WeaponRank==0 && InsectElement==-1 && Mods.All(m=>m==-1) &&
                Tuning.All(t=>t==0),"参考码不能指定未核实的武器参数。");
        }
        for(int i=0;i<10;i++){
            var k=Keys[i];
            Require((k.Fits(i) || Reference && i==0 && k.None) && (k.None ? k.Id==-1 : k.Id is >=0 and <65535) &&
                (!Reference || k.None || Rows.ContainsKey(k)), Positions[i]+"型号错误。");
            if(i==9) continue;
            if(i>=7 && k.None) Require((ToolUp & (1<<(i-7)))==0,"空衣装标记异常。");
            for(int j=0;j<3;j++){
                int id=Jewels[3*i+j]; if(id==-1)continue;
                Require(!k.None && i!=6 && Rows.ContainsKey(new Key(20,id)),Positions[i]+"有无效的装饰品或孔位。");
                if(Reference && !k.Weapon)Require(Rows[k].Sockets[j]>=Rows[new Key(20,id)].Sockets[0],
                    $"{Positions[i]}第 {j+1} 孔不适合 {Jewel(id)}，请核对顺序。");
            }
        }
        Require(Keys[7].None || Keys[7]!=Keys[8],"不能重复装备同一件特殊装备。");
        Require(Reference || Keys[0].Glaive==!Keys[9].None && InsectElement is >=-1 and <=5 && (!Keys[9].None || InsectElement==-1),"猎虫信息无效。");
        Require(ToolUp is >=0 and <=3 && WeaponRank is >=0 and <256,"武器或特殊装备等级错误。");
        Require(Keys[0].Gun ? Mods.All(m=>m is >=-1 and <=15) : Mods.All(m=>m==-1),"弩枪零件编号异常。");
    }
    const string Prefix="MHWI1-";
    const string PicturePrefix="MHWI2-";
    public string Encode() {
        Check();
        using var mem=new MemoryStream();
        using var w=new BinaryWriter(mem,Encoding.UTF8,true);
        if(Reference)w.Write((byte)0xF2);
        w.Write((byte)Keys[0].Family);
        foreach(var k in Keys) w.Write((ushort)(k.Id+1));
        w.Write((byte)WeaponRank); w.Write((byte)ToolUp);
        if(Keys[0].Gun) foreach(int m in Mods) w.Write((byte)(m+1));
        if(Keys[0].Glaive) w.Write((byte)(InsectElement+1));
        int mask=0;
        for(int i=0;i<27;i++) if(Jewels[i]>=0) mask|=1<<i;
        w.Write(mask);
        foreach(int j in Jewels) if(j>=0) w.Write((ushort)j);
        // Zero and FF (unused custom augments) are common.
        for(int start=0;start<Tuning.Length;start+=8){
            int flags=0;
            for(int j=start;j<Math.Min(start+8,Tuning.Length);j++)
                if(Tuning[j]!=(j is >=19 and <31 ? 255:0)) flags|=1<<(j-start);
            w.Write((byte)flags);
            for(int j=0;j<8;j++) if((flags&(1<<j))!=0) w.Write(Tuning[start+j]);
        }
        w.Write(SHA256.HashData(mem.ToArray()),0,8);
        return (Reference?PicturePrefix:Prefix)+Convert.ToBase64String(mem.ToArray()).TrimEnd('=').Replace('+','-').Replace('/','_');
    }
    public static Build Decode(string input){
        Require(input.Length<=400,"分享码过长。请只粘贴分享码。");
        string s=input.Trim();
        bool image=s.StartsWith(PicturePrefix,StringComparison.Ordinal);
        Require((image || s.StartsWith(Prefix,StringComparison.Ordinal)) && s.Length is >=60 and <=224,"请粘贴完整的 MHWI1- 或 MHWI2- 分享码。");
        string b=s[Prefix.Length..];
        Require(b.All(c=>char.IsAsciiLetterOrDigit(c) || c is '-' or '_'),"分享码含有无效字符。");
        byte[] data;
        try {data=Convert.FromBase64String(b.Replace('-','+').Replace('_','/').PadRight((b.Length+3)/4*4,'='));}
        catch(FormatException){throw new InvalidDataException("分享码格式错误。");}
        int n=data.Length-8;
        Require(n>=33 && SHA256.HashData(data.AsSpan(0,n)).AsSpan(0,8).SequenceEqual(data.AsSpan(n)),"校验失败，分享码可能被截断或改动。");
        using var r=new BinaryReader(new MemoryStream(data,0,n,false));
        try{
            if(image)Require(r.ReadByte()==0xF2,"参考码格式错误。");
            int weapon=r.ReadByte();
            var keys=new Key[10];
            for(int i=0;i<10;i++){
                int id=r.ReadUInt16()-1;
                keys[i]=id<0?Key.Empty:new Key(i switch{0=>weapon,<=6=>i-1,7 or 8=>21,_=>22},id);
            }
            int level=r.ReadByte(),up=r.ReadByte();
            var mods=Blank(5);
            if(keys[0].Gun) for(int i=0;i<5;i++)mods[i]=r.ReadByte()-1;
            int element=keys[0].Glaive ? r.ReadByte()-1 : -1;
            int mask=r.ReadInt32();
            var jewels=Blank(27);
            for(int i=0;i<27;i++) if((mask&(1<<i))!=0) jewels[i]=r.ReadUInt16();
            var tune=new byte[Gear.TuningSize];
            for(int start=0;start<tune.Length;start+=8){
                int flags=r.ReadByte();
                for(int j=start;j<Math.Min(start+8,tune.Length);j++)
                    tune[j]=(flags&(1<<(j-start)))!=0 ? r.ReadByte() : (byte)(j is >=19 and <31 ? 255 : 0);
            }
            var result=new Build(keys,jewels,mods,element,level,tune,up){Reference=image};
            Require(r.BaseStream.Position==n && result.Encode()==s,"分享码存在多余或无效数据。");
            return result;
        }catch(EndOfStreamException){throw new InvalidDataException("分享码缺少字段。");}
    }
}
