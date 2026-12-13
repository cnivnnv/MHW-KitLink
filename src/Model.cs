using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace KitLink;

// 0..4 armor by body part, 5 charm, 6..19 weapon class, 20 decoration, 21 tool, 22 kinsect.
internal readonly record struct Key(int Family, int Id)
{
    public static readonly Key Empty = new(-1,-1);
    public bool None => Family == -1;
    public bool Weapon => Family is >=6 and <=19;
    public bool Gun => Family is 18 or 19;
    public bool Glaive => Family == 16;
    public bool QuestOnly => Weapon && Book.Rows.TryGetValue(this,out var entry) && entry.Route=="QuestOnly";
    public string Display => Book.Variants.Contains(this) ? $"{Label} R{Book.Rows[this].Rarity} #{Id}" : Label;
    public bool Fits(int slot) => slot switch {
        0 => Weapon, >=1 and <=6 => None || Family == slot-1,
        7 or 8 => None || Family==21, 9 => None || Family==22, _=>false };
    public string Label => None ? "空" : Book.Rows.TryGetValue(this,out var d) ? d.Name :
        (Family==22 ? "猎虫" : "未收录型号") + " #" + Id;
}
internal record Entry(string Name,int[] Sockets,int Rarity,bool Safi,string[] Aliases,string Route);
internal static class Book
{
    public static readonly string[] Positions = ["武器","头部","身体","手臂","腰部","腿部","护石","特殊装备 1","特殊装备 2","猎虫"];
    public static readonly string[] Weapons = ["大剑","片手剑","双剑","太刀","大锤","狩猎笛","长枪","铳枪","斩斧","盾斧","操虫棍","弓","重弩","轻弩"];
    public static readonly Dictionary<Key, Entry> Rows = new();
    public static readonly HashSet<Key> Variants = new();
    public static readonly Dictionary<int,int> FromItem = new();
    public static string Jewel(int id) => id<0 ? "空" : new Key(20,id).Label;
    static Book()
    {
        using var reader = new StreamReader(typeof(Book).Assembly.GetManifestResourceStream("KitLink.Catalog")!, Encoding.UTF8);
        while(reader.ReadLine() is {} line){
            var a=line.Split('\t');
            var key=new Key(int.Parse(a[0]),int.Parse(a[1]));
            Rows.Add(key,new(a[2],a[3].Select(c=>c-'0').ToArray(),int.Parse(a[4]),a[6]=="1",a[7..11],a[11]));
            if(key.Family==20) FromItem.Add(int.Parse(a[5]),key.Id);
        }
        foreach(var group in Rows.Where(x=>x.Key.Weapon).GroupBy(x=>x.Value.Name))
            if(group.Count()>1)foreach(var pair in group)Variants.Add(pair.Key);
    }
    public static void Require(bool ok,string reason) { if(!ok) throw new InvalidDataException(reason); }
}
internal sealed record Gear(int Index,Key Key,int Level,int[] Jewels,int[] Parts,byte[] Tuning)
{
    // Source of truth is the receiver's instance. Tuning data is never written.
    public const int TuningSize = 41; // 3 old augments, 7 MR, 12 custom, 5 awakenings
    public int[] Slots() {
        if(!Book.Rows.TryGetValue(Key,out var entry) || (Key.Family==21 && Level==0)) return [0,0,0];
        int[] a=[..entry.Sockets];
        if(Key.Weapon){
            int extra=Tuning[16]; // Decoration Slot augment
            if(extra==0) for(int i=0;i<12;i+=4)
                if(BinaryPrimitives.ReadInt32LittleEndian(Tuning.AsSpan(i))==4) extra++;
            if(extra is >=1 and <=4 && Array.IndexOf(a,0) is var k && k>=0) a[k]=extra;
            // Native slots witnessed locally can corroborate otherwise undocumented upgraded slots.
            for(int j=0;j<3;j++)
                if(Book.Rows.TryGetValue(new Key(20,Jewels[j]),out var jewel))
                    a[j]=Math.Max(a[j],jewel.Sockets[0]);
        }
        return a;
    }
}
internal sealed record Layout(int[] Indices,int[] Jewels,int[] Parts)
{
    public bool Same(Layout b) => Indices.SequenceEqual(b.Indices) && Jewels.SequenceEqual(b.Jewels) && Parts.SequenceEqual(b.Parts);
    public static int[] Blank(int n)=> Enumerable.Repeat(-1,n).ToArray();
}
internal sealed class Hunter
{
    public readonly Dictionary<int,Gear> GearBox = new(), Tools = new();
    public readonly Dictionary<int,int> Stock = new();
    // Slot IDs travel with reordered presets. All arrays stay indexed by physical position.
    public const int PresetCount=224;
    public readonly int[] PresetIds=Enumerable.Range(0,PresetCount).ToArray();
    public readonly Layout?[] Sets = new Layout?[PresetCount];
    public readonly bool[] Empty = new bool[PresetCount];
    public Layout Current = null!;
    public int[] Layered = Layout.Blank(5);
    public readonly bool[] HasLayered=new bool[PresetCount];
    public int[] ArmorDyes=new int[8], OverlayDyes=new int[8];
    public bool StandardDyes=true;
    public int Rank=0;
    public int MasterRank=0;
    public string RankText=>$"HR {Rank}    MR {(MasterRank<0?"—":MasterRank.ToString())}";
    public int FirstPresetMismatch {get;private set;}=-1;
    public int PresetMismatchCount {get;private set;}
    public bool PresetsReadOnly {get;private set;}
    public readonly bool[] ExcludedPresets=new bool[PresetCount];
    internal void NotePresetMismatch(int index,bool blank){
        ExcludedPresets[index]=true;
        PresetsReadOnly|=!blank;
        if(PresetMismatchCount++==0)FirstPresetMismatch=index;
    }
    public string FreeSets=>PresetsReadOnly
        ? $"组合栏编号重复或越界（首处 {FirstPresetMismatch+1:D3}，共 {PresetMismatchCount} 处） · 只读"
        : PresetMismatchCount>0
        ? $"跳过 {PresetMismatchCount} 个编号异常的空栏（首处 {FirstPresetMismatch+1:D3}） · 可用 {Empty.Count(x=>x)} 栏"
        : $"装备组合剩余 {Empty.Count(x=>x)} / {Empty.Length} 栏";
    public int UnrecognizedStock=0;
    public Gear? Find(int slot, int index) => index < 0 ? null : (slot is 7 or 8 ? Tools : GearBox).GetValueOrDefault(index);
    public void Add(int jewel,int n=1) { if(jewel>=0) Stock[jewel]=checked(Stock.GetValueOrDefault(jewel)+n); }
    public void ValidateLayout(Layout set) {
        for(int i=0;i<10;i++) {
            int ix=set.Indices[i];
            var g=Find(i,ix);
            Book.Require((ix==-1 || g!=null) && (g?.Key??Key.Empty).Fits(i),Book.Positions[i]+"的装备索引无效，已停止。");
        }
        Book.Require(set.Indices[7]<0 || set.Indices[7]!=set.Indices[8],"特殊装备重复。");
        Book.Require(GearBox[set.Indices[0]].Key.Glaive==(set.Indices[9]>=0),"操虫棍的猎虫关联无效。");
    }
    public Layout FromCurrent(int[] refs){
        int[] j=Layout.Blank(27);
        for(int i=0;i<9;i++) Find(i,refs[i])?.Jewels.CopyTo(j,i*3);
        var w=Find(0,refs[0])??throw new InvalidDataException("没有找到当前武器。");
        if(!w.Key.Glaive) refs[9]=-1; // stale association survives switching weapons
        var v = new Layout(refs,j,w.Key.Glaive ? [refs[9],-1,-1,-1,-1] : w.Key.Gun ? [..w.Parts] : Layout.Blank(5));
        ValidateLayout(v); return v;
    }
}
