using KitLink;
using static KitLink.Book;
internal sealed partial class Desk
{
    bool demo;
    internal void Example(bool showImport){
        demo=true;Text="KitLink    /    Stracker 版    ·    教程演示    /    角色 1";
        LockBrowser();state=reading=new Status(true,0,50,8,0);
        LoadSnapshot(snap!);FinishReading();
        Require(code.Text=="" && !register.Enabled,"own preview must leave input empty and disable registration");
        string own=Build.Export(snap!.Hunter,snap.Hunter.Current).Encode();
        Require(copy.Text=="导出当前穿戴并复制分享码" && PathHelp.Contains("历史记录") && PathHelp.Contains("存档备份"),"labels");
        Require(!Controls.OfType<Button>().Any(b=>b.Text is "预览" or "复制预览中的配装码"),"obsolete actions");
        var x=Build.Export(snap.Hunter,snap.Hunter.Current);
        x.Jewels[5]=-1;
        string foreign=x.Encode();
        Require(own!=foreign && Build.Decode(foreign).Encode()==foreign,"test code differs");
        File.WriteAllText("example-code.txt",foreign);
        SetCode(own);SetCode("  "+foreign+"  ");
        Require(register.Enabled && code.Text==foreign && OwnCode(worn)==own && current!.Target.Encode()==foreign,"pasted replaces, export uses own");
        Require(!Bridge.SameWear(new Hunter{Current=snap.Hunter.Current},snap.Hunter),"cannot verify missing gear");
        var first=current;
        for(int i=0;i<300;i++)SetCode(foreign);
        Require(ReferenceEquals(current,first),"identical paste short circuit");
        SetCode("other clipboard text");
        Require(!register.Enabled && current==null && code.Text=="" && rows.Controls.Count==0,"bad clipboard clears plan");
        SetCode(own);SetCode(new string('A',401));
        Require(!register.Enabled && current==null && code.Text=="","oversized clipboard");
        SetCode(foreign);code.Text+="a";Require(!register.Enabled && current==null,"edits cancel preview");
        ResetImport();Require(!register.Enabled && code.Text=="" && OwnCode(worn)==own,"reset");
        LoadSnapshot(snap!,null,foreign);FinishReading();
        Require(register.Enabled && code.Text==foreign,"reload retains import");
        unsaved=true;UpdateRegistration();Require(!register.Enabled,"unsaved");
        unsaved=false;UpdateRegistration();
        state=new Status(false,0,50,9,0);UpdateRegistration();
        Require(!register.Enabled,"pending quest");
        state=new Status(true,0,50,10,0);UpdateRegistration();
        Require(!register.Enabled,"new epoch requires reread");
        state=reading;UpdateRegistration();
        Require(register.Enabled && !slot.Enabled && !browse.Enabled,"fixed character and file");
        using var confirm=new ConfirmSet(current!,0);
        var choice=confirm.Controls.OfType<CheckBox>().SingleOrDefault();
        Require(choice!=null && !choice.Checked,"registration must offer local appearance as an opt-in");
        var liveHunter=snap.Hunter;
        var remembered=liveHunter.Layered;
        liveHunter.Layered=[101,102,103,104,105];
        var neutral=Bridge.Fields(liveHunter,current!);
        Require(neutral.Skip(42).Take(5).All(v=>v==-1),"appearance leaked into gear-only registration");
        Require(neutral[63]==0 && neutral[55..63].All(x=>x==0),"default opt-in");
        choice!.Checked=true;
        Require(confirm.IncludeLayers,"opt in ignored");
        var withLayers=Bridge.Fields(liveHunter,current!,true);
        Require(withLayers[63]==1 && withLayers[42..47].SequenceEqual(liveHunter.Layered),"missing layers");
        Require(Build.Export(liveHunter,liveHunter.Current).Encode()==own,"local appearance leaked to share code");
        liveHunter.Layered=remembered;choice.Checked=false;
        static void Create(Control item){_=item.Handle;foreach(Control c in item.Controls)Create(c);}
        Create(confirm);confirm.PerformLayout();
        using var image=new Bitmap(confirm.Width,confirm.Height);
        confirm.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
        image.Save("confirm.png",System.Drawing.Imaging.ImageFormat.Png);
        using var archive=new Archive(snap,new History(Path.Combine(Path.GetTempPath(),"kitlink-demo-"+Guid.NewGuid().ToString("N"))));
        Create(archive);
        archive.DemoBackup();
        Require(archive.Controls.OfType<Button>().Any(b=>b.Text.Contains("只备份角色")), "backup page has no role action");
        Require(archive.Controls.OfType<ComboBox>().Any(),"restore scope missing");
        archive.DemoScope();
        archive.PerformLayout();
        using var page=new Bitmap(archive.Width,archive.Height);
        archive.DrawToBitmap(page,new Rectangle(Point.Empty,page.Size));
        page.Save("roles.png",System.Drawing.Imaging.ImageFormat.Png);
        if(!showImport)ResetImport();
    }
}
internal static class TestPanel
{
    internal static string Isolated=>Environment.GetEnvironmentVariable("KITLINK_ISOLATED")??throw new Exception("missing isolated location");
    internal static string SaveCopy=>Path.Combine(Isolated,"SAVEDATA1000");
    internal static void Integrated(string sample,string runner){
        var dir=Directory.CreateTempSubdirectory("kitlink-bridge-");
        try{
        string source=Path.Combine(dir.FullName,"SAVEDATA1000");
        File.Copy(sample,source);
        var snap=Snapshot.Load(source,0);
        var options=new System.Diagnostics.ProcessStartInfo(runner){RedirectStandardInput=true,RedirectStandardOutput=true,
            UseShellExecute=false,CreateNoWindow=true};
        options.Environment["KITLINK_ISOLATED"]=dir.FullName;
        using var proc=System.Diagnostics.Process.Start(options)!;
        using(var writer=new BinaryWriter(proc.StandardInput.BaseStream)){
            writer.Write(snap.Hunter.MasterRank);writer.Write(Frame.Create(snap.Hunter));
        }
        string report=proc.StandardOutput.ReadToEnd();
        proc.WaitForExit();File.WriteAllText("integrated-results.txt",report);
        snap.CheckFile();
        Environment.ExitCode=proc.ExitCode;
        }finally{
            foreach(var child in dir.EnumerateDirectories()){
                if(child.Name is not ("Imports" or "Backups"))throw new InvalidDataException("unexpected test folder");
                foreach(var f in child.EnumerateFiles())f.Delete();
                child.Delete();
            }
            File.Delete(Path.Combine(dir.FullName,"SAVEDATA1000"));
            dir.Delete();
        }
    }
    static int RegisterCopy(Bridge link,Status state){
        var s=Snapshot.Load(SaveCopy,0);
        var h=s.Hunter;
        var actual=link.Wearing(state);
        Require(actual.Current.Same(h.Current) && Build.Export(actual,actual.Current).Encode()==Build.Export(h,h.Current).Encode(),"live vs saved round trip");
        var other=Snapshot.Load(SaveCopy,1).Hunter;
        var p=other.Sets.Prepend(other.Current).OfType<KitLink.Layout>().Select(x=>Match.Resolve(h,Build.Export(other,x)))
            .First(x=>x.Destination>=0 && x.Available>0 && x.Existing<0);
        var db=new History(Isolated);
        s.Backup(db.Backups);
        var old=db.List(true,out _).Single();
        var origin=db.FileOf(old)+".origin";
        try{
            File.WriteAllText(origin,"damaged");
            try{link.Register(state,s,p,"错误来源");throw new Exception("registered without a restorable backup");}
            catch(InvalidDataException){}
            Require(db.List(false,out _).Count==0,"rejected registration created history");
        }finally{File.Delete(origin);}
        string note=link.Register(state,s,p,"命名与回读");
        Require(note.Contains("已登记"),"register");
        try{link.Register(state,s,p,"重复");throw new Exception("duplicate accepted");}
        catch(InvalidDataException){}
        var backup=db.List(true,out _).Single();
        var saved=db.List(false,out _).Single();
        Require(backup.Title==saved.Title && saved.Title=="命名与回读" && saved.Code==p.Target.Encode(),"named history");
        Recovery.Bound(db,backup,SaveCopy);
        Require(Recovery.Signature(db.FileOf(backup))==s.Digest,"verified backup");
        s.CheckFile();return 0;
    }
    internal static void Native(string save,string runner){
        using var p=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(runner){
            RedirectStandardInput=true,RedirectStandardOutput=true,UseShellExecute=false,CreateNoWindow=true
        })!;
        var slots=Enumerable.Range(0,3).Select(i=>Snapshot.Load(save,i).Hunter).ToArray();
        foreach(var player in slots){
            var candidate=Match.Resolve(player,Build.Export(player,player.Current));
            // Start from the on-disk appearance, independent of the field types used by the plan.
            var bytes=File.ReadAllBytes(save);
            try{
                Save.Unlock(bytes);
                int off=0x3010D8+Array.IndexOf(slots,player)*0x209AC0;
                MHBuilder.SaveData.IceborneCrypto.DecryptRegion(bytes,off,0x2098C0);
                int Read(int n)=>BitConverter.ToInt32(bytes,off+n);
                var normal=Bridge.Fields(player,candidate,false);
                var paired=Bridge.Fields(player,candidate,true);
                Require(normal[47]==Read(0x1a55b8) && paired[55]==Read(0x1a55d8),"custom color flags missing");
                for(int k=0;k<6;k++)
                    Require(normal[49+k]==Read(0x1a55bc+4*k) && paired[49+k]==normal[49+k] && paired[57+k]==Read(0x1a55dc+4*k),"dye source");
                for(int k=0;k<5;k++)Require(normal[42+k]==-1 && paired[42+k]==Read(0x1a4d34+4*k),"layer id source");
                Require(normal[55..63].All(x=>x==0),"layer color leaked");
            }finally{System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes);}
        }
        var builds=slots.SelectMany(h=>h.Sets.Prepend(h.Current).OfType<KitLink.Layout>()
            .Select(l=>Build.Decode(Build.Export(h,l).Encode()))).ToList();
        try{
            using var w=new BinaryWriter(p.StandardInput.BaseStream);
            foreach(var h in slots){
                w.Write(Frame.Create(h));w.Flush();
                foreach(var layout in h.Sets.Prepend(h.Current).OfType<KitLink.Layout>()){
                    byte[] frame=new byte[10*NativeSet.GearStride];
                    p.StandardOutput.BaseStream.ReadExactly(frame);
                    var observed=Bridge.DecodeWorn(frame);
                    Require(observed.Current.Same(layout) &&
                        Build.Export(observed,observed.Current).Encode()==Build.Export(h,layout).Encode(),"live export drift");
                }
                var cases=builds.Select(b=>Match.Resolve(h,b)).Where(plan=>plan.Available>0 && plan.Destination>=0).ToArray();
                w.Write(cases.Length*2);
                foreach(var plan in cases)foreach(bool include in new[]{false,true}){
                    var values=Bridge.Fields(h,plan,include);
                    Require(values.Length==64 && values[63]==(include?1:0) &&
                        values[42..47].SequenceEqual(include?h.Layered:KitLink.Layout.Blank(5)) &&
                        values[47..55].SequenceEqual(h.ArmorDyes) && values[55..63].SequenceEqual(include?h.OverlayDyes:new int[8]),
                        "local appearance mapping");
                    w.Write(plan.Existing<0?1:0);
                    foreach(var f in values)w.Write(f);
                }
            }
        }catch(IOException){if(!p.WaitForExit(3000))throw;}
        string result=$"PASS both appearance modes / saved masks and colors / all three slots\nPASS live export simulation / {builds.Count} layouts / {builds.Select(b=>b.Keys[0].Family).Distinct().Count()} classes\n"+p.StandardOutput.ReadToEnd();
        p.WaitForExit();File.WriteAllText("native-results.txt",result);
        Environment.ExitCode=p.ExitCode;
    }
    internal static int Run(Bridge link){
        try{
            var state=link.Ask(1);
            if(Environment.GetEnvironmentVariable("KITLINK_ISOLATED")!=null)return RegisterCopy(link,state);
            Require(state.Ready && state.Slot==0 && state.Mr==47,"poll");
            Require(!link.Ask(2,state.Epoch+1).Ready,"stale session");
            var h=new Hunter{Rank=100,MasterRank=47};
            byte[] t=new byte[Gear.TuningSize];Array.Fill(t,(byte)255,19,12);
            h.GearBox[4]=new Gear(4,new Key(9,241),0,Layout.Blank(3),Layout.Blank(5),t);
            var ids=Layout.Blank(10);ids[0]=4;
            h.Current=h.FromCurrent(ids);Array.Fill(h.Empty,true);
            var p=Match.Resolve(h,Build.Decode(Build.Export(h,h.Current).Encode()));
            var live=link.Wearing(state);
            Require(live.Current.Indices[0]==4 && Build.Export(live,live.Current).Encode()==p.Target.Encode(),"live read");
            var stale=h.GearBox[4];
            h.GearBox[4]=stale with{Level=1};
            try{link.Verify(state,h,p);throw new Exception("stale weapon accepted");}catch(InvalidDataException){}
            h.GearBox[4]=stale;
            h.GearBox[4].Tuning[39]=10;
            try{link.Verify(state,h,p);throw new Exception("stale awakening accepted");}catch(InvalidDataException){}
            h.GearBox[4].Tuning[39]=0;
            h.Tools[1]=new Gear(1,new Key(21,1),1,[10,-1,-1],Layout.Blank(5),new byte[Gear.TuningSize]);
            try{link.Verify(state,h,p);throw new Exception("stale jewel on unworn mantle accepted");}catch(InvalidDataException){}
            h.Tools[1].Jewels[0]=-1;
            var again=link.Wearing(state);
            Require(again.Current.Same(live.Current),"fresh read");
            uint serial=link.Verify(state,h,p);
            var fields=Bridge.Fields(h,p);
            Require(fields.Length==64,"schema");
            Require(link.Ask(3,state.Epoch,serial,fields).Ready,"apply");
            Require(!link.Ask(3,state.Epoch,serial,fields).Ready,"replay");
            return 0;
        }catch(Exception ex){File.WriteAllText("failure.txt",ex.ToString());return 3;}
    }
}
