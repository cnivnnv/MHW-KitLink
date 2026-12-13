using System.Buffers.Binary;
using System.Text;
using static KitLink.Book;
namespace KitLink;

// SharpPluginLoader 3.1.0 cUserData layout. The game owns every byte including vtables.
// Only the blank loadout's name, equipment references, gems, mods and local armor dye can change.
internal static class NativeSet
{
    public const int First=0x10CBE8, Stride=0x2B0, End=First+224*Stride, Box=0x41068, GearStride=0x98;
    const int Name=0xC,Items=0x10C,Gems=0x130,Mods=0x19C,ArmorDye=592;
    static int Read(ReadOnlySpan<byte> r,int p)=>BinaryPrimitives.ReadInt32LittleEndian(r.Slice(p,4));
    static void Put(Span<byte> r,int p,int v)=>BinaryPrimitives.WriteInt32LittleEndian(r.Slice(p,4),v);
    static bool Equal(ReadOnlySpan<byte> row,int p,ReadOnlySpan<int> values){
        for(int i=0;i<values.Length;i++) if(Read(row,p+4*i)!=values[i])return false;
        return true;
    }
    static bool SameSet(ReadOnlySpan<byte> row,Layout set) =>
        Equal(row,Items,set.Indices.AsSpan(0,9)) && Equal(row,Gems,set.Jewels) && Equal(row,Mods,set.Parts);
    static bool Empty(ReadOnlySpan<byte> row) => row[Name]==0 &&
        Read(row,ArmorDye)==0 && Read(row,ArmorDye+4)==0 &&
        !row.Slice(624,20).ContainsAnyExcept((byte)0xff) && Read(row,648)==0 && Read(row,652)==0 &&
        !row.Slice(Items,Mods+20-Items).ContainsAnyExcept((byte)0xff);
    public static void Validate(ReadOnlySpan<byte> user,Hunter h,Plan plan) {
        Require(!h.PresetsReadOnly,"无法核对装备组合编号，已停止登记。");
        Require(user.Length>=End && (uint)plan.Destination<224 && h.Empty[plan.Destination],"没有可用的空白装备组合。");
        Require(plan.Available>0,"没有可用的目标装备，已取消写入。");
        var again=Match.Resolve(h,plan.Target);
        Require(again.Existing<0 && plan.Existing<0,"本地已有相同组合，无需重复登记。");
        Require(again.Available==plan.Available && again.Destination==plan.Destination && again.Selected.Same(plan.Selected),"目标组合已经变化。");
        // The catalog and the share code never supply an equipment-box address.
        for(int index=0;index<2500;index++){
            var row=user.Slice(Box+GearStride*index,GearStride);
            if(!h.GearBox.TryGetValue(index,out var g)){
                if(Read(row,0x18)!=-1)throw new InvalidDataException($"装备箱第 {index+1} 格状态有变，已停止登记。");
                continue;
            }
            int cat=g.Key.Family switch{5=>2,22=>4,<=4=>0,_=>1};
            bool ok=g.Index==index && Read(row,8)==index && Read(row,0x18)==cat && Read(row,0x24)==g.Key.Id;
            if(cat is 0 or 1) ok &= Read(row,0x20)==(cat==0?g.Key.Family:g.Key.Family-6) &&
                 Read(row,0x28)==g.Level && Equal(row,0x30,g.Jewels);
            if(g.Key.Weapon) ok &= row.Slice(0x50,12).SequenceEqual(g.Tuning.AsSpan(0,12)) &&
                row.Slice(0x68,7).SequenceEqual(g.Tuning.AsSpan(12,7)) &&
                row.Slice(0x7a,12).SequenceEqual(g.Tuning.AsSpan(19,12)) &&
                row.Slice(0x8a,10).SequenceEqual(g.Tuning.AsSpan(31,10));
            if(g.Key.Gun || g.Key.Glaive || cat==4) ok &= Equal(row,0x3C,g.Parts);
            if(!ok)throw new InvalidDataException($"装备箱与存档不一致（格 {g.Index+1}），请先保存并重新读取。");
        }
        Span<byte> uses=stackalloc byte[Hunter.PresetCount];
        uses.Clear();
        foreach(int id in h.PresetIds)if((uint)id<Hunter.PresetCount)uses[id]++;
        for(int i=0;i<Hunter.PresetCount;i++){
            var row=user.Slice(First+Stride*i,Stride);
            int id=Read(row,8);
            Require(id==h.PresetIds[i],"游戏与存档的组合栏编号或顺序不一致。请保存后重新读取。");
            if((uint)id>=Hunter.PresetCount || uses[id]!=1){
                Require(h.ExcludedPresets[i] && !h.Empty[i] && h.Sets[i]==null && plan.Destination!=i && Empty(row),
                    "无法确认编号异常的组合栏为空，已停止登记。");
                continue;
            }
            if(h.Sets[i] is {} saved) Require(SameSet(row,saved),$"第 {i+1} 套组合有变更，请先保存并重新读取。");
            if(h.Empty[i] && !Empty(row)) throw new InvalidDataException($"第 {i+1} 栏已被占用，请先保存并重新读取。");
        }
    }
    public static void Commit(Span<byte> user,Hunter h,Plan plan,Func<bool>? stillValid=null){
        Validate(user,h,plan);
        var target=user.Slice(First+plan.Destination*Stride,Stride);
        var original=target.ToArray();
        Require(Empty(original),"原空栏已被占用，无法登记。");
        var next=original.ToArray();
        next.AsSpan(Name,256).Clear();
        Encoding.ASCII.GetBytes(plan.Name,next.AsSpan(Name,15));
        var s=plan.Selected;
        for(int i=0;i<9;i++) Put(next,Items+4*i,s.Indices[i]);
        for(int i=0;i<27;i++) Put(next,Gems+4*i,s.Jewels[i]);
        for(int i=0;i<5;i++) {
            Put(next,Mods+4*i,s.Parts[i]);
        }
        Require(h.StandardDyes && h.ArmorDyes.Length==8 && (uint)h.ArmorDyes[0]<=63 && h.ArmorDyes[1]==0,
            "常规染色以外的配色请在游戏中手动登记。");
        for(int i=0;i<8;i++)Put(next,ArmorDye+4*i,h.ArmorDyes[i]);
        Require(stillValid?.Invoke()!=false && target.SequenceEqual(original) && SameSet(next,s),"角色、任务或目标栏内容发生变化。");
        // Make the weapon (the game's occupied marker) visible last.
        next.AsSpan(Name,256).CopyTo(target.Slice(Name));
        next.AsSpan(Items+4,Mods+20-Items-4).CopyTo(target.Slice(Items+4));
        next.AsSpan(ArmorDye,32).CopyTo(target.Slice(ArmorDye));
        Put(target,Items,s.Indices[0]);
        // An exception from the ownership check means the old buffer may no longer be safe to touch.
        bool valid=stillValid?.Invoke()!=false;
        Require(target.SequenceEqual(next),"登记后该栏被其他操作改动，未覆盖后续内容。请先核对，勿重复登记。");
        if(!valid){
            original.AsSpan(Name,Mods+20-Name).CopyTo(target.Slice(Name));
            original.AsSpan(ArmorDye,32).CopyTo(target.Slice(ArmorDye));
            throw new InvalidDataException("角色状态变化，已撤销这次登记。");
        }
    }
}
