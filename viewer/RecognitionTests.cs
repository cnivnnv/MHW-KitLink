#if PREVIEW_TEST
using KitLink;
using System.Drawing.Imaging;
internal static class RecognitionTests
{
    internal static void Run(string folder){
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder,"ocr.log"),"");
        void Log(string s)=>File.AppendAllText(Path.Combine(folder,"ocr.log"),s+'\n');
        try{
            LocationTests.Run();
            Scenarios.Test();
            Extreme.Test();
            Log("Paths, inventory, corrupt codes, backups and concurrent writes PASS");
#if STRACKER_TEST
            Desk.TestPresetNumbers();
            Book.Require(Book.Rows.Count==6186 && Book.Rows.Keys.Count(k=>k.Family==22)==105 &&
                Book.Rows.Keys.Count(k=>k.Weapon)==3695 && Book.Rows.Values.All(e=>e.Name!="Unavailable"),"catalog coverage");
            foreach(var (key,row) in Book.Rows){
                foreach(string alias in row.Aliases){
                    var result=Lookup.Find(alias);
                    Book.Require(result.Exact && result.Hits.Contains(key),"localized lookup "+key.Label);
                }
                if(key.Family<20)Book.Require(row.Route.Length>0 && !Guide.Describe(key).Contains("未核实配方"),"missing route "+key.Label);
            }
            Book.Require(new Key(5,199).Label=="耐瘴护石3" && new Key(5,201).Label=="威吓护石2" &&
                new Key(22,192).Label=="龙魂虫·极" && new Key(22,74).Label.Contains("红枫虫"),"confirmed save IDs");
            Book.Require(Guide.Describe(new Key(0,520)).Contains("管家") && Guide.Describe(new Key(1,164)).Contains("特典") &&
                Guide.Describe(new Key(5,368)).Contains("铁明") && Guide.Describe(new Key(0,463)).Contains("斗技大会"),"special rewards");
            var named=new Draft();
            named.AddText("[武器] 真·黑龙棍\n[猎虫] Foliacath III Medis\n[身体] 精英·阿尔忒弥斯铠甲α\n[护石] Miasma Charm III");
            var check=Build.Decode(named.Build().Encode());
            Book.Require(check.Keys[9]==new Key(22,74) && check.Keys[2]==new Key(1,725) && check.Keys[6]==new Key(5,199) &&
                check.InsectElement==-1 && check.Reference,"kinsect reference");
            named.Change(0,new Key(9,241));
            Book.Require(named.Build().Keys[9].None,"stale kinsect after weapon change");
            var imageDraft=new Draft();
            imageDraft.AddLines([new(new Rectangle(4,6,150,22),"真·黑龙棍",1),
                new(new Rectangle(4,54,150,22),"龙魂虫·极",1)]);
            Book.Require(imageDraft.Build().Keys[9]==new Key(22,192) && imageDraft.Gems.Length==27,"insect OCR slot");
            var equalNames=Lookup.Find("金色的大剑·水");
            Book.Require(equalNames.Hits.Length==2 && Lookup.Find("金色的大剑·水 稀有度 10").Hits.SequenceEqual([new Key(6,262)]) &&
                Lookup.Find("Gold Water Fellsword R6").Hits.SequenceEqual([new Key(6,100)]) &&
                Lookup.Find("金色的大剑·水 R12").Hits.Length==0 && Lookup.Find("赤龙闪光刃·火 R12").Hits.Length==2,"rarity filtering");
            var maybe=new Draft();
            maybe.AddText("[武器] 金色的大剑·水");
            Book.Require(maybe.Gear[0].None && maybe.Suggestions.Any(s=>s.Keys.Length==2),"no name-only guesses");
            Log("6186 catalog rows / all four languages / kinsect / ambiguous weapon PASS");
            Log("Preset ID mismatch, inventory, export, read-only guard and recovery on reload PASS");
#endif
            CompanionCardTests.Run();
            Log("MHW companion cards PASS");
            using var engine=new Recognition();
            using(var sample=new Bitmap(850,340)){
                using(var g=Graphics.FromImage(sample)){
                    g.Clear(Color.FromArgb(30,40,47));
                    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using var f=new Font("Microsoft YaHei",30,FontStyle.Regular,GraphicsUnit.Pixel);
                    string[] lines=["真·黑龙棍","精英·阿尔忒弥斯头饰α","耐瘴护石3","龙魂虫·极"];
                    for(int i=0;i<lines.Length;i++)g.DrawString(lines[i],f,Brushes.White,32,22+i*77);
                }
                var found=engine.Scan(sample);
                var photographed=new Draft();photographed.AddLines(found);
                Log("Equipment OCR: "+string.Join(" / ",found.Select(l=>l.Text)));
                Book.Require(photographed.Gear[0]==new Key(16,244) && photographed.Gear[9]==new Key(22,192)
                    && photographed.Gear[6]==new Key(5,199) && photographed.Gear[1]==new Key(0,725),"new equipment OCR");
                Log("Artemis, charm and kinsect rendered OCR PASS");
            }
            foreach(var (tag,font,gear,gem) in new[]{
                ("chs","Microsoft YaHei","精英·雪崩头盔伽马","攻击珠【1】"),
                ("cht","Microsoft YaHei","精英‧雪崩頭盔 γ","攻擊珠【１】"),
                ("eng","Segoe UI","Rimeguard Helm γ+","Attack Jewel 1"),
                ("jpn","Yu Gothic","EXラヴィーナヘルム γ","攻撃珠【１】")}){
                using var bmp=new Bitmap(800,190);
                using(var g=Graphics.FromImage(bmp)){
                    g.Clear(Color.FromArgb(30,40,47));g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using var f=new Font(font,27,FontStyle.Regular,GraphicsUnit.Pixel);
                    g.DrawString(gear,f,Brushes.White,27,32);
                    g.DrawString(gem,f,Brushes.LightYellow,436,32);
                    g.DrawString("KitLink",f,Brushes.Silver,27,106);
                }
                bmp.Save(Path.Combine(folder,tag+".png"),ImageFormat.Png);
                var result=engine.Scan(bmp);
                Log(tag+" "+string.Join(" | ",result.Select(l=>$"{l.Text} {l.Confidence:P0}")));
                var d=new Draft();d.AddLines(result);
                Book.Require(d.Gear[1]==new Key(0,527) && d.Suggestions.Any(s=>s.Keys.Contains(new Key(20,10))),"name resolution "+tag);
                Book.Require(d.Gems.All(x=>x<0),"incomplete sockets should not auto-fill");
                Log($"  head=527, attack=10, check head={d.Review.Contains(1)}");
            }
            var t=new Draft();
            t.AddText("[武器类型] 太刀\n[武器] 黑龙歼灭刀 <ID:99999> <客制:攻击>  —  达人珠2【4】, 空\n[头部] 精英·雪崩头盔伽马 <ID:666>  —  攻击珠2【4】, 空, 攻击珠【1】\n[衣装1] 转身衣装·改");
            var code=t.Build().Encode();var decoded=Build.Decode(code);
            Book.Require(decoded.Keys[0]==new Key(9,241) && decoded.Keys[1]==new Key(0,527) && decoded.Jewels[4]==-1 && decoded.Jewels[5]==10 && decoded.ToolUp==1,"builder text");
            Book.Require(Lookup.Find("赤龙闪光刃·火").Hits.Length>1 && Lookup.Find("精英·雪崩头盔").Hits.Length>1,"ambiguous");
            Log("builder text + ambiguity PASS");
            string sampleDir=Path.Combine(folder,"history-"+Guid.NewGuid().ToString("N"));
            var db=new History(sampleDir);
            Directory.CreateDirectory(sampleDir);
#if STRACKER_TEST
            string file=Path.Combine(sampleDir,"Stracker.key");
            for(int k=1;k<=12;k++){
                KeySettings.Store(file,"F"+k);
                Book.Require(File.ReadAllText(file)=="F"+k && Directory.GetFiles(sampleDir).Length==1,"key storage");
            }
            try{KeySettings.Store(file,"F13");throw new Exception("invalid key accepted");}catch(InvalidDataException){}
            File.Delete(file);Log("Stracker F1-F12 + invalid key + repeated requests PASS");
            using(var settings=new KeySettings()){
#else
            string file=Path.Combine(sampleDir,"loader-config.json");
            File.WriteAllText(file,"{\"SPL\":{\"MenuKey\":\"F9\",\"Other\":32},\"more\":true}");
            MenuKey.Change(file,"F9","F8",()=>true);
            Book.Require(MenuKey.Read(file)=="F8" && MenuKey.Read(file+".kitlink-prev")=="F9","menu key");
            try{MenuKey.Change(file,"F8","F10",()=>false);throw new Exception("running change");}catch(InvalidDataException){}
            for(int i=0;i<50;i++)MenuKey.Change(file,"F8","F8",()=>true);
            MenuKey.Change(file,"F8","F9",()=>true);
            Book.Require(MenuKey.Read(file)=="F9" && File.ReadAllText(file).Contains("\"Other\": 32") && Directory.GetFiles(sampleDir).Length==2,"key preservation");
            File.Delete(file);File.Delete(file+".kitlink-prev");Log("hotkey change/reset + busy + repeated requests PASS");
            using(var settings=new KeySettings(true)){
#endif
                Handles(settings);settings.PerformLayout();
                using var pic=new Bitmap(settings.Width,settings.Height);
                settings.DrawToBitmap(pic,new Rectangle(Point.Empty,pic.Size));
                pic.Save(Path.Combine(folder,"keys.png"),ImageFormat.Png);
            }
            var data=new Hunter{Rank=60};
            var dummy=new Plan(decoded,new Layout(Layout.Blank(10),Layout.Blank(27),Layout.Blank(5)),[],3,1);
            db.Add(dummy,0,"黑龙太刀 · 配装示例");
            db.Add(dummy with{Destination=8},1,"雪崩套 · 攻略参考");
            Directory.CreateDirectory(db.Backups);
            string sha=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(new byte[Save.Size]));
            using(var fake=File.Create(Path.Combine(db.Backups,sha+".bak")))fake.SetLength(Save.Size);
            db.NameBackup(sha,"黑龙太刀 · 换装前");
            using(var archive=new Archive(new Snapshot("",0,"",data),db)){
                Handles(archive);archive.PerformLayout();
                using var pic=new Bitmap(archive.Width,archive.Height);
                archive.DemoImport();archive.DrawToBitmap(pic,new Rectangle(Point.Empty,pic.Size));
                pic.Save(Path.Combine(folder,"history.png"),ImageFormat.Png);
                archive.DemoBackup();archive.DrawToBitmap(pic,new Rectangle(Point.Empty,pic.Size));
                pic.Save(Path.Combine(folder,"backups.png"),ImageFormat.Png);
            }
            foreach(var rec in db.List(false,out _))db.Remove(rec,File.Delete);
            foreach(var rec in db.List(true,out _))db.Remove(rec,File.Delete);
            Directory.Delete(db.Backups);Directory.Delete(db.Imports);Directory.Delete(sampleDir);
            using var demo=new Bitmap(1060,540);
            using(var g=Graphics.FromImage(demo)){
                g.Clear(Color.FromArgb(12,22,23));g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                using var f=new Font("Microsoft YaHei",24,FontStyle.Regular,GraphicsUnit.Pixel);
                string[] pieces=["黑龙歼灭刀","精英·雪崩头盔伽马","精英·雪崩铠甲伽马","精英·雪崩腕甲伽马","精英·龙脊椎阿尔法","精英·雪崩护腿伽马","挑战护石5"];
                g.DrawString("装备一览",f,Brushes.Wheat,32,12);
                for(int i=0;i<7;i++){
                    int y=70+i*64;
                    g.DrawString(Book.Positions[i],f,Brushes.LightGray,30,y);
                    g.DrawString(pieces[i],f,Brushes.White,157,y);
                    if(i<=1){
                        g.DrawString("达人珠2【4】",f,Brushes.LightGreen,470,y);
                        g.DrawString("攻击珠2【4】",f,Brushes.LightGreen,665,y);
                        if(i==1)g.DrawString("攻击珠【1】",f,Brushes.LightGreen,860,y);
                    }
                }
            }
            demo.Save(Path.Combine(folder,"sample.jpg"),ImageFormat.Jpeg);
            using var compressed=new Bitmap(Path.Combine(folder,"sample.jpg"));
            var start=System.Diagnostics.Stopwatch.StartNew();
            var rows=engine.Scan(compressed);
            Log("JPEG "+start.ElapsedMilliseconds+"ms "+string.Join(" ",rows.Select(r=>r.Text)));
            var d2=new Draft();d2.AddLines(rows);
            int before=d2.Messages.Count,options=d2.Suggestions.Count;
            for(int i=0;i<200;i++)d2.AddLines(rows);
            Book.Require(before==d2.Messages.Count && options==d2.Suggestions.Count,"repeating identical image");
            Log("200 repeated OCR drafts PASS");
            Log("JPEG found "+string.Join(" / ",d2.Gear.Select(k=>k.Label))+" jewels "+string.Join(" ",d2.Gems.Take(6)));
            Book.Require(d2.Gear.Count(g=>!g.None)==7 && d2.Gems.Take(6).SequenceEqual(new[]{156,155,-1,156,155,10}),"JPEG rows");
#if STRACKER_TEST
            using var screen=new Review(data,false);
#else
            using var screen=new Review(null,true);
#endif
            screen.Demo(demo,rows);
            var consent=screen.Controls.OfType<CheckBox>().Single(c=>c.Text.StartsWith("已核对"));
#if STRACKER_TEST
            var toGame=screen.Controls.OfType<Button>().Single(c=>c.Text=="预览当前角色的装备箱");
#else
            var toGame=screen.Controls.OfType<Button>().Single(c=>c.Text=="返回游戏预览");
#endif
            Book.Require(!toGame.Enabled,"review without consent");
            consent.Checked=true;
            Book.Require(toGame.Enabled,"review should allow direct return without opening a save");
            Log("confirm image before returning to game PASS");
            static void Handles(Control c){_=c.Handle;foreach(Control child in c.Controls)Handles(child);}
            Handles(screen);screen.PerformLayout();
            using var render=new Bitmap(screen.Width,screen.Height);
            screen.DrawToBitmap(render,new Rectangle(Point.Empty,render.Size));
            render.Save(Path.Combine(folder,"review.png"),ImageFormat.Png);
        }catch(Exception ex){Log(ex.ToString());Environment.ExitCode=1;}
    }
}
#endif
