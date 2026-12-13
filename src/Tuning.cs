using System.Buffers.Binary;
namespace KitLink;

internal static class Tuning
{
    static readonly string[] Names=["扩充槽","攻击","会心","防御","镶嵌槽","回复","属性／异常"];
    public static string Describe(Build b){
        var details=new List<string>();
        for(int i=0;i<Names.Length;i++)if(b.Tuning[12+i]>0)details.Add(Names[i]+" "+b.Tuning[12+i]);
        var old=Enumerable.Range(0,3).Select(i=>BinaryPrimitives.ReadUInt32LittleEndian(b.Tuning.AsSpan(4*i))).Where(i=>i>0).ToArray();
        if(old.Length>0)details.Add("上位编号 "+string.Join(" / ",old));
        var custom=b.Tuning.Skip(19).Take(12).Where(x=>x!=255).ToArray();
        if(custom.Length>0)details.Add("零件编号 "+string.Join(" / ",custom));
        var awake=Enumerable.Range(0,5).Select(i=>BinaryPrimitives.ReadUInt16LittleEndian(b.Tuning.AsSpan(31+i*2))).Where(x=>x>0).ToArray();
        if(awake.Length>0)details.Add("觉醒编号 "+string.Join(" / ",awake));
        return details.Count>0?"客制    "+string.Join("    ",details):"";
    }
    public static IEnumerable<string> Compare(Gear mine,Build target){
        if(target.Reference)yield break;
        var from=target.Tuning;
        var to=mine.Tuning;
        if(Build.RankOf(mine)!=target.WeaponRank)yield return $"强化阶段 {target.WeaponRank} → {Build.RankOf(mine)}";
        for(int i=0;i<3;i++){
            uint a=BinaryPrimitives.ReadUInt32LittleEndian(from.AsSpan(i*4)),b=BinaryPrimitives.ReadUInt32LittleEndian(to.AsSpan(i*4));
            if(a!=b)yield return $"上位客制 {i+1} 编号 {a} → {b}";
        }
        for(int i=0;i<Names.Length;i++)if(from[12+i]!=to[12+i])
            yield return $"客制·{Names[i]} {from[12+i]} → {to[12+i]}";
        static string Part(byte b)=>b==255?"空":"#"+b;
        for(int i=19;i<31;i++)if(from[i]!=to[i])yield return $"零件强化 {i-18}  {Part(from[i])} → {Part(to[i])}";
        for(int i=0;i<5;i++){
            ushort a=BinaryPrimitives.ReadUInt16LittleEndian(from.AsSpan(31+2*i)),b=BinaryPrimitives.ReadUInt16LittleEndian(to.AsSpan(31+2*i));
            if(a!=b)yield return $"觉醒 {i+1} 编号 {a} → {b}";
        }
    }
}
