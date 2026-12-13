using KitLink;
using Microsoft.Win32.SafeHandles;
using System.Globalization;
using static KitLink.Book;
using static System.Buffers.Binary.BinaryPrimitives;

internal readonly record struct Status(bool Ready,int Slot,int Mr,uint Epoch,uint Serial)
{
    internal bool Matches(Status other)=>Ready && other.Ready && Epoch!=0 && other.Epoch==Epoch && other.Mr==Mr && other.Slot==Slot;
}

internal sealed class Bridge : IDisposable
{
    const uint Magic=0x344c4b53;
    readonly FileStream read,write;
    static SafeFileHandle Pipe(string arg){
        Require(arg.Length==16,"通信参数异常。请从游戏里按快捷键打开。");
        var n=ulong.Parse(arg,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture);
        Require(n>0 && n<long.MaxValue,"通信句柄无效。");
        return new SafeFileHandle((nint)n,true);
    }
    public Bridge(string input,string output){
        read=new FileStream(Pipe(input),FileAccess.Read,1);
        write=new FileStream(Pipe(output),FileAccess.Write,1);
    }
    public void Dispose(){read.Dispose();write.Dispose();}
    internal Status Ask(uint op,uint epoch=0,uint serial=0,int[]? fields=null){
        Span<byte> q=stackalloc byte[272];q.Clear();
        WriteUInt32LittleEndian(q,Magic);WriteUInt32LittleEndian(q[4..],op);
        WriteUInt32LittleEndian(q[8..],epoch);WriteUInt32LittleEndian(q[12..],serial);
        if(op==3){
            Require(fields?.Length==64,"组合数据不完整。");
            for(int i=0;i<64;i++)WriteInt32LittleEndian(q[(16+4*i)..],fields![i]);
        }
        write.Write(q);write.Flush();
        Span<byte> a=stackalloc byte[24];read.ReadExactly(a);
        Require(ReadUInt32LittleEndian(a)==Magic,"插件和面板版本不符。");
        var state=new Status(ReadInt32LittleEndian(a[4..])==1,ReadInt32LittleEndian(a[8..]),
            ReadInt32LittleEndian(a[12..]),ReadUInt32LittleEndian(a[16..]),ReadUInt32LittleEndian(a[20..]));
        Require(!state.Ready || (state.Slot is >=0 and <3 && state.Mr is >=0 and <10000 && state.Epoch!=0),"游戏角色状态无效。");
        return state;
    }
    const int WornSize=10*NativeSet.GearStride;
    internal static Hunter DecodeWorn(ReadOnlySpan<byte> data){
        Require(data.Length==WornSize,"穿戴数据不完整。");
        var h=new Hunter();
        int[] ids=Layout.Blank(10);
        for(int pos=0;pos<10;pos++){
            var row=data.Slice(pos*NativeSet.GearStride,NativeSet.GearStride);
            int ix=ReadInt32LittleEndian(row[8..]);
            if(ix==-1)continue;
            int kind=ReadInt32LittleEndian(row[32..]),id=ReadInt32LittleEndian(row[36..]);
            int category=ReadInt32LittleEndian(row[24..]),level=ReadInt32LittleEndian(row[40..]);
            bool tool=pos is 7 or 8;
            Require(ix>=0 && ix<(tool?128:2500) && (!tool || ix==id) && id is >=0 and <65535 &&
                category==(pos switch{0=>1,6=>2,7 or 8=>3,9=>4,_=>0}) &&
                (pos!=0 || kind is >=0 and <14) && (pos is <1 or >5 || kind==pos-1),"穿戴部位与游戏数据不符。");
            var key=new Key(pos switch{0=>kind+6,7 or 8=>21,9=>22,_=>pos-1},id);
            var gems=Layout.Blank(3);
            if(pos!=6 && pos!=9)for(int j=0;j<3;j++)gems[j]=ReadInt32LittleEndian(row[(48+j*4)..]);
            var parts=Layout.Blank(5);
            if(key.Gun || key.Glaive || pos==9)for(int j=0;j<(key.Gun?5:1);j++)parts[j]=ReadInt32LittleEndian(row[(60+j*4)..]);
            byte[] tune=[..row.Slice(80,12),..row.Slice(104,7),..row.Slice(122,12),..row.Slice(138,10)];
            Require((tool?h.Tools:h.GearBox).TryAdd(ix,new Gear(ix,key,level,gems,parts,tune)),"装备索引重复。");
            ids[pos]=ix;
        }
        Require(h.Find(0,ids[0]) is {} weapon && (weapon.Key.Glaive?weapon.Parts[0]==ids[9] && ids[9]>=0:ids[9]==-1),"武器与猎虫的关联有变化。");
        h.Current=h.FromCurrent(ids);
        Build.Export(h,h.Current).Check();
        return h;
    }
    internal Hunter Wearing(Status expected){
        var reply=Ask(4,expected.Epoch);
        Require(reply.Ready,"暂时无法核对当前穿戴。请在据点关闭换装菜单后重试。");
        var data=new byte[WornSize];read.ReadExactly(data);
        Require(reply.Matches(expected),"角色已切换，请重新读取。");
        return DecodeWorn(data);
    }
    internal static bool SameWear(Hunter actual,Hunter saved){
        if(!actual.Current.Same(saved.Current))return false;
        for(int i=0;i<10;i++){
            int ix=actual.Current.Indices[i];
            if(ix<0)continue;
            var x=actual.Find(i,ix);var y=saved.Find(i,ix);
            if(x==null || y==null || x.Key!=y.Key || x.Level!=y.Level)return false;
            if(i==0 && !x.Tuning.AsSpan().SequenceEqual(y.Tuning))return false;
            if(i==9 && x.Parts[0]!=y.Parts[0])return false;
        }
        return true;
    }
    internal uint Verify(Status expected,Hunter h,Plan plan){
        var message=Ask(2,expected.Epoch);
        Require(message.Ready,"游戏状态已改变或组合结构无法核对。回到据点，保存并重新读取。");
        var worn=new byte[WornSize];read.ReadExactly(worn);
        var scratch=new byte[NativeSet.End];
        read.ReadExactly(scratch.AsSpan(NativeSet.Box,2500*NativeSet.GearStride));
        read.ReadExactly(scratch.AsSpan(NativeSet.First));
        const int toolStride=24;
        Span<byte> tools=stackalloc byte[128*toolStride];
        read.ReadExactly(tools);
        Require(message.Matches(expected) && h.MasterRank==message.Mr && message.Serial!=0,"角色信息有变化。");
        var actual=DecodeWorn(worn);
        Require(SameWear(actual,h),
            "当前穿戴与存档不同。请回游戏保存，再点「重新读取」核对分享码。");
        foreach(var (id,tool) in h.Tools){
            Require((uint)id<128 && id==tool.Key.Id,"特殊装备位置异常。");
            var row=tools.Slice(id*toolStride,toolStride);
            Require(ReadInt32LittleEndian(row)==3 && ReadInt32LittleEndian(row[4..])==id &&
                ReadInt32LittleEndian(row[8..])==tool.Level &&
                ReadInt32LittleEndian(row[12..])==tool.Jewels[0] &&
                ReadInt32LittleEndian(row[16..])==tool.Jewels[1] &&
                ReadInt32LittleEndian(row[20..])==tool.Jewels[2],
                "特殊装备或装饰品与存档不同。请先保存游戏，再重新读取。");
        }
        NativeSet.Validate(scratch,h,plan);
        return message.Serial;
    }
    internal static int[] Fields(Hunter h,Plan p,bool includeLayers=false){
        Require(h.StandardDyes && h.ArmorDyes.Length==8 && h.OverlayDyes.Length==8 &&
            (uint)h.ArmorDyes[0]<=63 && (uint)h.OverlayDyes[0]<=63 && h.ArmorDyes[1]==0 && h.OverlayDyes[1]==0,
            "无法核实特殊染色，请改用游戏内登记。");
        Require(h.Layered.Length==5 && h.Layered.All(i=>i is >=-1 and <4096),"外观部位异常。");
        return [p.Destination,..p.Selected.Indices.Take(9),..p.Selected.Jewels,..p.Selected.Parts,
            ..(includeLayers?h.Layered:Layout.Blank(5)),..h.ArmorDyes,..(includeLayers?h.OverlayDyes:new int[8]),includeLayers?1:0];
    }
    internal string Register(Status expected,Snapshot snap,Plan plan,string name,bool includeLayers=false){
        Require(!snap.Hunter.PresetsReadOnly,"装备组合栏编号不符，只能预览，已取消登记。");
        return Recovery.Exclusive(()=>{
#if STRACKER_TEST
            bool CorrectFile()=>TestPanel.SaveCopy.Equals(snap.Path,StringComparison.OrdinalIgnoreCase);
#else
            bool CorrectFile()=>Paths.SavePath().Equals(snap.Path,StringComparison.OrdinalIgnoreCase);
#endif
            Require(expected.Ready && snap.Slot==expected.Slot && snap.Hunter.MasterRank==expected.Mr && CorrectFile() &&
                expected.Matches(Ask(1)),"角色或据点状态已变化，请重新读取。");
            var fresh=Snapshot.Load(snap.Path,snap.Slot,preview:true);
            Require(!fresh.Hunter.PresetsReadOnly,"存在无法确认的组合，已停止登记。");
            Require(fresh.Digest==snap.Digest,"存档已更改。请先重新读取并预览。");
            var p=Match.Resolve(fresh.Hunter,Build.Decode(plan.Target.Encode()));
            Require(p.Available>0 && p.Existing<0 && p.Destination>=0 && p.Destination==plan.Destination &&
                p.Selected.Same(plan.Selected),"匹配结果有变化，请重新核对。");
#if STRACKER_TEST
            var db=new History(TestPanel.Isolated);
#else
            var db=new History(History.Folder);
#endif
            var fields=Fields(fresh.Hunter,p,includeLayers);
            var backup=db.Capture(fresh,name==""?$"角色 {snap.Slot+1} · {p.Name} 前":name,()=>CorrectFile() && expected.Matches(Ask(1)));
            using var held=Recovery.HoldBackup(db,backup,fresh.Path);
            uint serial=Verify(expected,fresh.Hunter,p);
            Require(CorrectFile(),"Steam 账号已改变。");
            fresh.CheckFile();
            Status answer;
            try{answer=Ask(3,expected.Epoch,serial,fields);}
            catch(Exception){throw new IOException($"登记结果未知。请先核对装备组合第 {p.Destination+1:D3} 栏。若有异常，请勿保存或重复登记。");}
            Require(answer.Matches(expected),$"游戏未确认登记。请先检查第 {p.Destination+1:D3} 栏。若有异常，请勿保存或重复登记。");
            string tip=$"已登记 {p.Name}。请在道具箱 → 装备组合确认穿戴，再保存游戏。\r\n"+
                (includeLayers?"已带上本地保存的外观和染色。游戏询问是否应用外观时可选「是」。":"没有登记外观。若游戏询问是否应用外观，请选「否」保留当前外观。");
            try{db.Add(p,snap.Slot,name);}catch(Exception){tip+=" 导入历史记录失败。";}
            return tip;
        });
    }
}
