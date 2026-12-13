using System.Security.Cryptography;
using KitLink;
using static KitLink.Book;
using static KitLink.Layout;
using static Frame;

static class Extreme
{
    static void GateTests(){
        var gate=new Guard();
        for(int i=-1;i<600;i++){
            gate.Observe(i,-1,true,0);gate.Observe(i,-1,true,2000);
            bool ok=i is 301 or 302 or 303 or 305 or 306;
            Require(gate.Ready==ok,"hub allowlist");
            if(!ok)Reject(()=>gate.Check(i,-1,true),"mission map");
            gate.Transition(false);
        }
        static void Home(Guard gate){
            gate.Transition(false);gate.Observe(301,-1,true,20);
            Require(!gate.Ready,"loading");
            gate.Observe(301,-1,true,1221);gate.Check(301,-1,true);
        }
        Home(gate);
        Reject(()=>gate.Check(301,45,true),"accepted quest");
        Reject(()=>gate.Check(301,null,true),"missing quest state");
        Reject(()=>gate.Check(301,-1,false),"loading");
        Reject(()=>gate.Check(302,-1,true),"loading another hub");
        gate.Transition(true);
        gate.Observe(301,-1,true,5000);gate.Observe(301,-1,true,11000);
        Reject(()=>gate.Check(301,-1,true),"departed");
        Home(gate);
        Require(gate.Observe(109,-1,true,1222),"expedition should invalidate");
        Home(gate);Require(gate.Observe(301,0,true,1223),"unexpected quest ID");
    }
    public static void Test(){
        GateTests();
        var h=Scenarios.Fresh();
        h.GearBox[2].Jewels[0]=10;h.Add(10);
        h.Current=h.FromCurrent([..h.Current.Indices]);
        var b=Build.Export(h,h.Current);
        b.Tuning[13]=1;b.Tuning[17]=2;b.Tuning[31]=39;
        var plan=Match.Resolve(h,b);
        Require(plan.Issues.Any(i=>i.Detail.Contains("攻击")) && plan.Issues.Any(i=>i.Detail.Contains("回复")) &&
            plan.Issues.Any(i=>i.Detail.Contains("觉醒")),"weapon detail");
        var keys=Enumerable.Repeat(Key.Empty,10).ToArray();
        keys[2]=h.GearBox[30].Key;
        var gems=Blank(27);gems[6]=10;
        var pic=Build.Picture(keys,gems,0);
        string code=pic.Encode();
        var keep=Match.Resolve(h,Build.Decode(code));
        Require(keep.Available==1 && keep.Selected.Jewels[3]==10 && keep.Selected.Jewels[6]==-1 && keep.Selected.Indices.SequenceEqual(h.Current.Indices),"omitted slots/stock reservation");
        Require(keep.Missing.Contains(new Key(20,10)) && Guide.Lines(keep).Any(),"guidance");
        Require(Guide.Describe(new(0,527)).Contains("雪花沉睡")&&Guide.Describe(new(9,241)).Contains("黑龙刀"),"route");
        Reject(()=>Build.Decode("MHWI1-"+code[6..]),"prefix substitution");
        Reject(()=>Build.Picture(Enumerable.Repeat(Key.Empty,10).ToArray(),Blank(27),0),"nothing selected");
        gems[3]=10;
        Reject(()=>Build.Picture(keys,gems,0),"jewel on omitted gear");
        var first=Create(h);var original=first.ToArray();
        Reject(()=>NativeSet.Commit(first.AsSpan(0,first.Length-1),h,plan),"short region");
        Reject(()=>NativeSet.Commit(first,h,plan with{Destination=224}),"past final slot");
        Reject(()=>NativeSet.Commit(first,h,plan with{Destination=-1}),"negative slot");
        Reject(()=>NativeSet.Commit(first,h,plan with{Available=222}),"tampered plan");
        Reject(()=>NativeSet.Commit(first,h,plan,()=>false),"cancel after validation");
        var gate=new Guard();
        gate.Observe(305,-1,true,1);gate.Observe(305,-1,true,1500);
        int calls=0;
        Reject(()=>NativeSet.Commit(first,h,plan,()=>{
            if(++calls==2)gate.Transition(true);
            return gate.Ready;
        }),"late abort");
        Require(calls==2 && first.SequenceEqual(original),"rollback after quest");
        calls=0;
        Reject(()=>NativeSet.Commit(first,h,plan,()=>{
            if(++calls==2)first[NativeSet.First+0x130]^=0x10;
            return true;
        }),"corrupted readback");
        Require(calls==2 && first[NativeSet.First+0x130] == (0xff ^ 0x10),"unexpected overwrite on mismatch");
        original.CopyTo(first,0);
        calls=0;
        Reject(()=>NativeSet.Commit(first,h,plan,()=>{
            if(++calls==2){
                first[NativeSet.First+12]=(byte)'Z';
                BitConverter.TryWriteBytes(first.AsSpan(NativeSet.First+268),77);
            }
            return true;
        }),"same slot concurrently replaced");
        Require(first[NativeSet.First+12]=='Z' && BitConverter.ToInt32(first,NativeSet.First+268)==77,"rollback overwrote another preset");
        original.CopyTo(first,0);
        foreach(int pos in new[]{NativeSet.Box+2499*152+24,NativeSet.Box+2*152+8,NativeSet.Box+4*152+0x68,
                NativeSet.First+592,NativeSet.First+624,NativeSet.First+648,
                NativeSet.First+223*688+8,NativeSet.First+12,NativeSet.First+268,NativeSet.First+223*688+268}){
            first[pos]^=1;var before=first.ToArray();
            Reject(()=>NativeSet.Commit(first,h,plan),"mutation "+pos);
            Require(first.SequenceEqual(before),"guard wrote bytes");first[pos]^=1;
        }
        Array.Fill(h.Empty,false);h.Empty[223]=true;
        var last=Match.Resolve(h,b);NativeSet.Commit(first,h,last);Require(Frame.Read(first,h,last.Destination).Same(last.Selected),"last layout");
        Require(last.Destination==223 && first.AsSpan(0,NativeSet.First+223*688).SequenceEqual(original.AsSpan(0,NativeSet.First+223*688)),"last slot");
        var rng=new Random(25);
        string regular=b.Encode();
        for(int i=0;i<10000;i++){
            var chars=(i%2==0?code:regular).ToCharArray();
            int p=rng.Next(6,chars.Length);
            char next="ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_"[rng.Next(64)];
            chars[p]=chars[p]==next?'!':next;
            Reject(()=>Build.Decode(new(chars)),"mutated share");
        }
        string dir=Path.Combine(Path.GetTempPath(),"KitLink-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string file=Path.Combine(dir,"fake.bin");
        string digest=Convert.ToHexString(SHA256.HashData(new byte[Save.Size]));
        string backup=Path.Combine(dir,digest+".bak");
        try{
            using(var f=File.Create(file))f.SetLength(Save.Size);
            var snap=new Snapshot(file,0,digest,h);
            snap.Backup(dir);
            var history=new History(dir);
            Parallel.For(0,6,_=>snap.Backup(history.Backups));
            Require(Directory.GetFiles(history.Backups).Length==1,"concurrent backup dedup");
            history.NameBackup(digest,"打黑龙前");history.NameBackup(digest,"不应覆盖名字");
            var one=history.List(true,out var skipped).Single();
            Require(skipped==0 && one.Title=="打黑龙前","backup dedupe");
            var named=history.Rename(one,"太刀归档");
            Require(history.FileOf(named)==history.FileOf(one) && history.Check(named).Title=="太刀归档","stable backup path");
            var saved=history.Add(plan,0,"测试 1");
            var renamed=history.Rename(saved,"测试 2");
            for(int i=0;i<500;i++)history.Add(plan,0,"");
            Require(history.List(false,out _).Single().Title=="测试 2","duplicate history");
            Require(history.Check(renamed).Title=="测试 2" && Match.Resolve(h,Build.Decode(renamed.Code)).Selected.Same(plan.Selected),"history match");
            Reject(()=>history.Rename(renamed,"  "),"empty name");
            Reject(()=>history.Remove(named with{Id="../fake.bin"},File.Delete),"history path escape");
            Reject(()=>history.Remove(one,File.Delete),"stale record");
            var junk=Path.Combine(history.Imports,"broken.kit");File.WriteAllText(junk,"");
            Require(history.List(false,out skipped).Single()==renamed && skipped==1,"corrupt history ignored");
            File.Delete(junk);
            history.Remove(renamed,File.Delete);
            history.Remove(named,File.Delete);
            Require(File.Exists(file) && history.List(true,out _).Count==0 && history.List(false,out _).Count==0,"independent removal");
            Directory.Delete(history.Backups);Directory.Delete(history.Imports);
            Console.WriteLine("named backups, original path, dedup, independent removal, rename, history recall and path guards PASS");
            File.WriteAllText(backup,"corrupt");
            Reject(()=>snap.Backup(dir),"corrupt backup");
            using(var f=File.OpenWrite(file))f.WriteByte(7);
            Reject(()=>snap.CheckFile(),"stale save");
        }finally{
            foreach(string path in new[]{file,backup})if(File.Exists(path))File.Delete(path);
            if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
        }
        Console.WriteLine("stress PASS: 10000 damaged codes, 601 map IDs, transition, stale file, backup, image preview, empty-row drift, slot 224, rollback and concurrent changes preserved");
    }
}
