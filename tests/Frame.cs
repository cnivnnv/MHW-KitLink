using KitLink;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using static KitLink.Book;

// Independent, managed fixture based on SharpPluginLoader 3.1.0's Equipment / EquipSet declarations.
static class Frame
{
    public static byte[] Create(Hunter h){
        var bytes=new byte[0x10CBE8+224*0x2B0];
        void I(int offset,int value)=> BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset,4),value);
        void Many(int offset,int[] a,int count){for(int i=0;i<count;i++)I(offset+4*i,a[i]);}
        Many(0xa8,h.Current.Indices,9);
        foreach(var g in h.Tools.Values){
            int pos=0xe92e8+0x98*g.Index;
            I(pos+0x18,3);I(pos+0x24,g.Key.Id);I(pos+0x28,g.Level);Many(pos+0x30,g.Jewels,3);
        }
        for(int i=0;i<2500;i++)I(0x41068+0x98*i+0x18,-1);
        foreach(var g in h.GearBox.Values){
            int pos=0x41068+0x98*g.Index;
            I(pos+8,g.Index);
            I(pos+0x18,g.Key.Family switch{<=4=>0,5=>2,22=>4,_=>1});
            I(pos+0x20,g.Key.Weapon?g.Key.Family-6:g.Key.Family);
            I(pos+0x24,g.Key.Id); I(pos+0x28,g.Level);
            Many(pos+0x30,g.Jewels,3);Many(pos+0x3C,g.Parts,5);
            g.Tuning.AsSpan(0,12).CopyTo(bytes.AsSpan(pos+0x50));
            g.Tuning.AsSpan(12,7).CopyTo(bytes.AsSpan(pos+0x68));
            g.Tuning.AsSpan(19,12).CopyTo(bytes.AsSpan(pos+0x7a));
            g.Tuning.AsSpan(31,10).CopyTo(bytes.AsSpan(pos+0x8a));
        }
        for(int i=0;i<224;i++){
            var p=0x10CBE8+i*688;
            I(p+8,h.PresetIds[i]);
            bytes.AsSpan(p+624,24).Fill(0xff);
            bytes.AsSpan(p+268,41*4).Fill(0xff);
            if(h.Sets[i] is not {} set)continue;
            bytes[p+12]=65;
            Many(p+268,set.Indices,9);Many(p+304,set.Jewels,27);Many(p+412,set.Parts,5);
        }
        return bytes;
    }
    public static Layout Read(byte[] bytes,Hunter h,int index){
        int p=0x10CBE8+index*688;
        int[] ReadBlock(int offset,int count)=>Enumerable.Range(0,count).Select(i=>BitConverter.ToInt32(bytes,p+offset+i*4)).ToArray();
        var ids=ReadBlock(268,9);var mods=ReadBlock(412,5);
        Require(Encoding.ASCII.GetString(bytes,p+12,11)==$"KitLink-{index+1:D3}","name");
        Require(ReadBlock(624,5).All(z=>z==-1),"gear-only registration copied layered armor");
        return new([..ids,h.GearBox[ids[0]].Key.Glaive ? mods[0]:-1],ReadBlock(304,27),mods);
    }
    public static void CheckLedger(Hunter h,Layout selected){
        h.ValidateLayout(selected);
        foreach(var g in selected.Jewels.Where(x=>x>=0).GroupBy(x=>x))
            Require(g.Count()<=h.Stock.GetValueOrDefault(g.Key),"jewel overdraft");
    }
    public static void Reject(Action action,string label){
        try{action();}catch(InvalidDataException){return;}
        throw new Exception("unexpected success: "+label);
    }
}
