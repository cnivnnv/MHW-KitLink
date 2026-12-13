using KitLink;
using static KitLink.Book;

internal static class Program
{
    [STAThread]
    static void Main(string[] args){
        ApplicationConfiguration.Initialize();
#if PREVIEW_TEST
        if(args is ["--test-ocr",var folder]){RecognitionTests.Run(folder);return;}
        if(args is ["--test-render",var path,var png]){
            using var w=new Desk();
            if(png.Contains("tutorial")){
                var h=new Hunter{Rank=100,MasterRank=50};
                int[] ids=Layout.Blank(10);
                string[] pieces=["黑龙歼灭刀","精英·雪崩头盔γ","精英·雪崩铠甲γ","精英·雪崩腕甲γ","精英·龙脊椎α","精英·雪崩护腿γ","挑战护石5"];
                for(int i=0;i<7;i++){
                    var k=Book.Rows.First(p=>p.Key.Fits(i)&&p.Value.Name==pieces[i]).Key;
                    var g=new Gear(i,k,i is >=1 and <=5?19:0,Layout.Blank(3),Layout.Blank(5),new byte[Gear.TuningSize]);
                    Array.Fill(g.Tuning,(byte)255,19,12);if(i==0)g.Tuning[17]=1;
                    if(i<2){g.Jewels[0]=156;g.Jewels[1]=155;h.Add(156);h.Add(155);}
                    if(i==1){g.Jewels[2]=10;h.Add(10);}
                    h.GearBox.Add(i,g);ids[i]=i;
                }
                h.Current=h.FromCurrent(ids);Array.Fill(h.Empty,true);
                w.LoadSnapshot(new Snapshot(path,0,"",h));
#if STRACKER_TEST
                w.Example(png.Contains("import"));
#endif
            }else w.LoadSnapshot(Snapshot.Load(path,0));
            if(png.Contains("cross")){var other=Snapshot.Load(path,1).Hunter; w.SetCode(Build.Export(other,other.Current).Encode());}
            static void CreateHandles(Control c){_ = c.Handle;foreach(Control child in c.Controls)CreateHandles(child);}
            CreateHandles(w);
            w.PerformLayout();
            using var bmp=new Bitmap(w.Width,w.Height);
            w.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
            bmp.Save(png,System.Drawing.Imaging.ImageFormat.Png);
            return;
        }
#endif
#if STRACKER
        Desk.RunPanel(args);
#else
        Application.Run(new Desk());
#endif
    }
}
internal sealed partial class Desk:Form
{
    static readonly Color Ink=Color.FromArgb(14,17,23), Surface=Color.FromArgb(30,43,56),
        Dim=Color.FromArgb(168,190,196), Main=Color.FromArgb(236,244,241), Tint=Color.FromArgb(100,211,234),
        Alert=Color.FromArgb(252,191,116);
    static Font Face(float size,bool bold=false)=>new("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
    string file="";
    Snapshot? snap;
    bool loading,changing;
    readonly ComboBox slot=new(),source=new();
    readonly ImportBox code=new();
    readonly Label info=new(),result=new(),foot=new();
    readonly Panel rows=new();
    readonly Button load=new(),browse=new(),copy=new(),paste=new(),clear=new(),scan=new(),guide=new(),history=new();
    readonly Label itemHeading=new(),matchHeading=new();
    Hunter? worn;
    bool importing;
    sealed class ImportBox:TextBox{
        public Action? ReplacePaste;
        protected override void WndProc(ref Message m){
            if(m.Msg==0x302 && ReplacePaste!=null){ReplacePaste();return;}
            base.WndProc(ref m);
        }
    }
    Plan? current;
    public Desk(){
        Text="KitLink    |    猎装分享    ·    配装与备份"; Font=Face(15);
        StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        ClientSize=new Size(1050,745); FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        BackColor=Ink;ForeColor=Main;DoubleBuffered=true;
        Label L(string text,int x,int y,int width,int height,Color c,float px=15,bool bold=false,Label? old=null,Control? parent=null){
            var label=old??new Label();label.Text=text;label.ForeColor=c;label.Font=Face(px,bold);label.SetBounds(x,y,width,height);
            label.TextAlign=ContentAlignment.MiddleLeft;label.AutoEllipsis=true;(parent??this).Controls.Add(label);return label;
        }
        void Drop(ComboBox list,int x,int width){
            list.SetBounds(x,113,width,32); list.DropDownStyle=ComboBoxStyle.DropDownList;
            list.FlatStyle=FlatStyle.Flat;list.BackColor=Surface;list.ForeColor=Main;list.Font=Face(17);
            list.IntegralHeight=false;list.DropDownHeight=280;list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=27;
            list.DrawItem+=(_,e)=>{
                if(e.Index<0 || e.Index>=list.Items.Count)return;
                var back=e.State.HasFlag(DrawItemState.Selected)?Color.FromArgb(47,80,83):Surface;
                using var brush=new SolidBrush(back);
                e.Graphics.FillRectangle(brush,e.Bounds);
                var bounds=e.Bounds;bounds.X+=5;bounds.Width-=5;
                TextRenderer.DrawText(e.Graphics,list.Items[e.Index]?.ToString(),list.Font,bounds,Main,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            };
            Controls.Add(list);
            var current=new Button {TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(7,0,0,0),
                FlatStyle=FlatStyle.Flat,BackColor=Surface,ForeColor=Main,Font=Face(16),TabStop=false,
                Bounds=new Rectangle(x,109,width,36),Cursor=Cursors.Hand};
            current.FlatAppearance.BorderSize=0;
#if STRACKER
            var locked=L("",x+6,109,width-6,36,Dim,16);
            locked.BackColor=Surface;locked.Visible=false;
            list.SelectedIndexChanged+=(_,_)=>locked.Text="  "+list.Text;
            list.EnabledChanged+=(_,_)=>{locked.Text="  "+list.Text;locked.Visible=!list.Enabled;if(locked.Visible)locked.BringToFront();};
#endif
            var arrow=new Label{Text="▾",TextAlign=ContentAlignment.MiddleCenter,Width=33,Dock=DockStyle.Right,
                Font=new Font("Segoe UI Symbol",16,GraphicsUnit.Pixel),ForeColor=Tint};
            current.Controls.Add(arrow);
            void Open(object? sender,EventArgs ev){if(list.Enabled){list.Focus();list.DroppedDown=true;}}
            current.Click+=Open;arrow.Click+=Open;
            list.SelectedIndexChanged+=(_,_)=>current.Text=list.Text;
            list.EnabledChanged+=(_,_)=>{current.Enabled=list.Enabled;current.Text=list.Text;};
            Controls.Add(current);current.BringToFront();
        }
        void Btn(Button btn,string title,int x,int y,int width,bool primary,Action click){
            btn.SetBounds(x,y,width,36);btn.BackColor=primary?Tint:Surface;
            btn.FlatStyle=FlatStyle.Flat;btn.FlatAppearance.BorderSize=0;btn.ForeColor=primary?Ink:Main;
            btn.Text=title;btn.Font=Face(15,true);btn.Cursor=Cursors.Hand;Controls.Add(btn);
            btn.Click+=(_,_)=>{try{click();}catch(Exception ex){Message(ex.Message,true);}};
        }
        L("猎装分享",30,18,128,41,Tint,24,true);
        Btn(new Button(),"快捷键",175,20,112,false,()=>{using var settings=new KeySettings();settings.ShowDialog(this);});
        Btn(history,"历史记录",300,20,111,false,()=>{
            using var dialog=new Archive(snap);
            if(dialog.ShowDialog(this)==DialogResult.OK)SetCode(dialog.Output);
            if(dialog.Restored){file="";Read(false);}
        });
        Btn(scan,"识别截图 / 导入文本",421,20,210,true,OpenReview);
        Btn(guide,"缺装获取途径",645,20,158,false,OpenGuide);
        guide.Visible=guide.Enabled=false;
        L("读取存档中…",31,59,986,39,Dim,15,false,info);
        Btn(new Button(),"查看路径",887,20,130,false,()=>{
            string loaded=snap==null?"还未载入":snap.Digest.Length==0?"教程演示数据":Path.GetFullPath(snap.Path);
            string auto;
            try{auto=Paths.SavePath();}catch(Exception e){auto=e.Message;}
            MessageBox.Show(this,PathHelp+$"\r\n\r\n当前读取的文件\r\n{loaded}\r\n\r\nSteam 自动定位\r\n{auto}\r\n\r\nMOD 备份目录\r\n{Paths.BackupFolder}",
                "存档与备份位置",MessageBoxButtons.OK,MessageBoxIcon.Information);
        });
        Drop(slot,32,157);slot.Items.AddRange(["角色 1","角色 2","角色 3"]);slot.SelectedIndex=0;
        Drop(source,205,270);
        Btn(load,"重新读取",490,109,116,false,()=>Read(false));
        Btn(browse,"选择存档",618,109,118,false,()=>Read(true));
        Btn(copy,"导出上次保存的穿戴并复制分享码",757,109,260,true,Export);
        code.SetBounds(32,165,707,34); code.Font=new Font("Consolas",17,FontStyle.Regular,GraphicsUnit.Pixel);
        code.AutoSize=false;code.Height=32;
        code.BorderStyle=BorderStyle.FixedSingle;code.BackColor=Surface;code.ForeColor=Main;
        code.PlaceholderText="粘贴分享码，或输入后按 Enter";code.MaxLength=400;Controls.Add(code);
        Btn(paste,"粘贴并预览",757,163,148,true,PasteCode);
        Btn(clear,"清空",917,163,100,false,ResetImport);
        code.ReplacePaste=PasteCode;
        code.KeyDown+=(_,e)=>{
            if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;SetCode(code.Text);}
            else if(e.Control && e.KeyCode==Keys.V){e.SuppressKeyPress=true;PasteCode();}
        };
        L("选择存档后即可导出",31,211,991,38,Tint,19,true,result);
        var bar=new Panel{Bounds=new Rectangle(32,257,985,34),BackColor=Surface};Controls.Add(bar);
        L("部位",12,1,108,32,Dim,14,true,null,bar);
        L("我的装备",122,1,255,32,Dim,14,true,itemHeading,bar);
        L("装饰品   ·   按孔位排列",385,1,421,32,Dim,14,true,null,bar);
        L("穿戴状态",823,1,156,32,Dim,14,true,matchHeading,bar);
        rows.SetBounds(32,291,985,389);rows.AutoScroll=true;Controls.Add(rows);
        L("预览仅读取存档。可在历史记录中备份单个角色或全部角色。",31,691,986,38,Dim,14,false,foot);
#if STRACKER
        foot.Width=752;
        Btn(register,"仅供预览",793,691,224,true,Register);
        SetupPanel();
#endif
        slot.SelectedIndexChanged+=(_,_)=>{if(!changing)Read(false);};
        source.SelectedIndexChanged+=(_,_)=>{if(!changing && snap!=null) ShowOwn();};
        code.TextChanged+=(_,_)=>{
            if(changing || loading)return;
            if(code.TextLength==0){ResetImport();return;}
            BeginImport();ClearRows();result.Text="按 Enter 预览输入的分享码";result.ForeColor=Dim;
            Message("点「粘贴并预览」可直接换一套，点「清空」返回自己的穿戴。",false);
        };
        copy.Enabled=false;
        Shown+=(_,_)=>{AutoScroll=true;AutoScrollMinSize=ClientSize;var area=Screen.FromControl(this).WorkingArea;
            if(Height>area.Height||Width>area.Width){Height=Math.Min(Height,area.Height);Width=Math.Min(Width,area.Width);CenterToScreen();}
#if STRACKER
            StartPanel();
#else
            Read(false);
#endif
        };
    }
    const string PathHelp="这里只显示文件位置。\r\n想备份或恢复存档？请打开「历史记录」→「存档备份」。\r\n恢复前请退出游戏，等云同步完成后退出 Steam。可选择只恢复一个角色或恢复全部角色。";
    void OpenReview(){
        using var dialog=new Review(snap?.Hunter);
        var action=dialog.ShowDialog(this);
        if(action!=DialogResult.OK && action!=DialogResult.Yes)return;
        SetCode(dialog.Output);
        if(action==DialogResult.Yes)Message("参考码已复制。接收者需使用 KitLink 0.2 或更新版本。",false);
    }
    void OpenGuide(){
        if(current==null)return;
        using var w=new Form{Text="KitLink    /    缺少装备与获取途径",StartPosition=FormStartPosition.CenterParent,Size=new Size(840,570),BackColor=Ink};
        var panel=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=57,Padding=new Padding(12,8,0,0)};
        foreach(var (name,url) in new[]{("CAPCOM 大师活动表",Guide.Master),("CAPCOM 初阶 / 进阶",Guide.Base),("官方游戏手册",Guide.Manual)}){
            var b=new Button{Text=name,BackColor=Surface,ForeColor=Tint,Font=Face(15),FlatStyle=FlatStyle.Flat,Size=new Size(220,35)};
            b.Click+=(_,_)=>{try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(w,ex.Message);}};
            panel.Controls.Add(b);
        }
        var details=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Surface,ForeColor=Main,
            Font=Face(17),Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,Text="已按装备箱去重。配方为全量材料，未扣减素材库存。\r\n\r\n"+
            string.Join("\r\n\r\n",current.Missing.Select(k=>"◆  "+k.Label+"\r\n"+Guide.Describe(k)))+
            "\r\n\r\n活动条件请以 CAPCOM 公告为准。加工屋配方来自装备数据库，衣装解锁参考社区攻略。"};
        w.Padding=new Padding(15);w.Controls.Add(details);w.Controls.Add(panel);w.ShowDialog(this);
    }
    void ClearRows(){
        current=null;guide.Visible=guide.Enabled=false;
#if STRACKER
        UpdateRegistration();
#endif
        foreach(Control c in rows.Controls.Cast<Control>().ToArray())c.Dispose();
    }
    void Message(string message,bool alert){
        foot.Text=message;foot.ForeColor=alert?Alert:Tint;
    }
    sealed record Choice(int Id,string Name){public override string ToString()=>Name;}
    int SelectedPreset=>!importing && source.SelectedItem is Choice c?c.Id:-1;
    bool Connected {
        get{
#if STRACKER
            return Linked;
#else
            return false;
#endif
        }
    }
    void UpdateExportLabel(){
        copy.Text=SelectedPreset>=0?$"导出组合 {SelectedPreset+1:D3} 并复制分享码":Connected?"导出当前穿戴并复制分享码":"导出上次保存的穿戴并复制分享码";
    }
    void PasteCode(){
        try{SetCode(Clipboard.GetText());}
        catch(Exception){ResetImport();Message("暂时无法访问剪贴板，请重新复制分享码。",true);}
    }
    void BeginImport(){
        changing=true;importing=true;
        if(source.Items.Count>0)source.SelectedIndex=0;
        changing=false;UpdateExportLabel();
    }
    void ResetImport(){
        changing=true;
        if(source.Items.Count>0)source.SelectedIndex=0;
        changing=false;
        ShowOwn();
    }
    void ShowOwn(){
        changing=true;importing=false;code.Clear();changing=false;
        UpdateExportLabel();ClearRows();
        itemHeading.Text="我的装备";matchHeading.Text="穿戴状态";
        int id=SelectedPreset;
        var h=id>=0?snap?.Hunter:worn;
        if(h==null){
            result.Text=Connected?"请在据点重新读取当前穿戴":"请先读取一个角色";
            result.ForeColor=Dim;Message("粘贴分享码即可检查对方的配装。",false);return;
        }
        try{
            var set=id<0?h.Current:h.Sets[id]!;
            var b=Build.Export(h,set);
            string label=id>=0?$"装备组合 {id+1:D3}":Connected?"当前穿戴":"上次保存的穿戴";
            DrawPreview(h,b,new Plan(b,set,[],-1,0),label);
            if(snap?.Hunter.PresetsReadOnly==true)
                Message("已跳过无法确认的组合。可先在据点保存，再点「重新读取」。仍提示只读时请用游戏道具箱换装。",true);
            else Message("导出会把自己的分享码复制到剪贴板。收到别人的码，点「粘贴并预览」。",false);
        }catch(Exception ex){ClearRows();result.Text="穿戴数据无法显示";Message(ex.Message,true);}
    }
    string OwnCode(Hunter? actual){
        int id=SelectedPreset;
        if(id>=0 && snap is {} s && s.Hunter.Sets[id] is {} set)return Build.Export(s.Hunter,set).Encode();
        var h=actual??throw new InvalidDataException("请先读取当前穿戴。");
        return Build.Export(h,h.Current).Encode();
    }
#if !STRACKER
    void Export(){
        snap?.CheckFile();
        Clipboard.SetText(OwnCode(worn));Message("已复制所选存档中的配装，可直接发给其他玩家。",false);
    }
#endif
    async void Read(bool select){
        if(loading)return;
        if(select){
            using var dialog=new OpenFileDialog{Title="选择 Steam 本地存档或它的备份",Filter="游戏存档|SAVEDATA1000;*.bak|所有文件|*.*"};
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            file=dialog.FileName;
        }
        int number=slot.SelectedIndex;
        string input=!select && importing && (snap==null || snap.Slot==number)?code.Text:"";
        Control[] busy=[slot,source,load,browse,copy,paste,clear,code,scan,history];
        try{
            loading=true;snap=null;worn=null;
            foreach(var control in busy)control.Enabled=false;
            ClearRows();changing=true;source.Items.Clear();code.Text=input;changing=false;
            result.Text="正在校验存档…";result.ForeColor=Dim;
#if STRACKER
            BeginReading();
#endif
            string selectedFile=file.Length==0?Paths.SavePath():file;
            var s=await Task.Run(()=>Snapshot.Load(selectedFile,number,preview:true));
            if(IsDisposed)return;
            Hunter? actual=null;
#if STRACKER
            if(live!=null){
                while(polling && !IsDisposed)await Task.Delay(15);
                if(IsDisposed)return;
                Require(reading.Matches(state) && reading.Slot==number && reading.Mr==s.Hunter.MasterRank,"请在据点保存游戏，再重新读取。");
                actual=await Task.Run(()=>live.Wearing(reading));
                if(IsDisposed)return;
            }
#endif
            LoadSnapshot(s,actual,input);
        }catch(Exception ex){
            if(!IsDisposed){
                snap=null;worn=null;ClearRows();
                info.Text="可以手动选择游戏存档或备份。";result.Text="未读取角色数据";Message(ex.Message,true);
            }
        }finally{
            loading=false;
            if(!IsDisposed){
                foreach(var control in busy)control.Enabled=true;
                copy.Enabled=source.Enabled=snap!=null;
#if STRACKER
                FinishReading();
#endif
            }
        }
    }
    public void LoadSnapshot(Snapshot s,Hunter? actual=null,string input=""){
        snap=s;worn=actual??s.Hunter;var h=s.Hunter;
        changing=true;
        slot.SelectedIndex=s.Slot;source.Items.Clear();
        source.Items.Add(new Choice(-1,Connected?"当前穿戴":"上次保存时的穿戴"));
        for(int i=0;i<h.Sets.Length;i++)if(h.Sets[i] is {} set)
            source.Items.Add(new Choice(i,$"组合 {i+1:D3}   ·   "+h.Find(0,set.Indices[0])?.Key.Label));
        source.SelectedIndex=0;changing=false;
        string origin=s.Digest.Length==0?"演示数据":(file.Length==0?"Steam 存档 ":"手选文件 ")+Path.GetPathRoot(Path.GetFullPath(s.Path));
        string stamp=s.Digest.Length==0?"":$"    /    {File.GetLastWriteTime(s.Path):yyyy-MM-dd HH:mm}";
        info.ForeColor=h.PresetMismatchCount>0?Alert:Dim;
        info.Text=h.PresetsReadOnly
            ? $"角色 {s.Slot+1}    {h.RankText}    /    {h.FreeSets}    ·    可导出和预览，暂停登记"
            : h.PresetMismatchCount>0?$"角色 {s.Slot+1}    {h.RankText}    /    {h.FreeSets}"
            : $"{origin}     {h.RankText}    /    {h.GearBox.Count} 件装备    /    {h.FreeSets}"+stamp;
        if(string.IsNullOrWhiteSpace(input))ShowOwn();else SetCode(input);
    }
    public void SetCode(string text){
        if(text.Length<=400 && current!=null && importing && code.Text==text.Trim())return;
        BeginImport();ClearRows();
        changing=true;code.Clear();changing=false;
        try{
            var b=Build.Decode(text);
            changing=true;code.Text=text.Trim();changing=false;
            if(snap is not {} s)throw new InvalidDataException("请先选择有存档的角色。");
            var plan=Match.Resolve(s.Hunter,b);
            DrawPreview(s.Hunter,b,plan,null);
            current=plan;guide.Visible=guide.Enabled=plan.Missing.Any();
            string note=s.Hunter.UnrecognizedStock>0 ? $"有 {s.Hunter.UnrecognizedStock} 条库存未计入，已穿珠子单独统计。" : "";
            bool layered=plan.Existing>=0 && s.Hunter.HasLayered[plan.Existing];
            string action=plan.Existing>=0?$"第 {plan.Existing+1:D3} 栏已有相同配装。"+
                (layered?"该栏带外观，想保留现在的外观和染色，游戏询问时选「否」。":"无需重复登记。"):
                b.Reference?Plan.ReferenceNote:plan.Complete?"配装已匹配。请核对部位和装饰品。":"请先核对橙色提示，缺少的装备不会自动获得。";
            Message(note+action,note!=""||b.Reference||layered);
#if STRACKER
            UpdateRegistration();
#endif
        }catch(Exception ex){
            changing=false;ClearRows();result.Text="无法预览";result.ForeColor=Alert;Message(ex.Message,true);
        }
    }
    readonly Font cellFont=Face(15),smallCellFont=Face(14);
    protected override void Dispose(bool disposing){
        if(disposing){cellFont.Dispose();smallCellFont.Dispose();}
        base.Dispose(disposing);
    }
    void DrawPreview(Hunter h,Build b,Plan plan,string? label){
        rows.SuspendLayout();
        try{
            rows.AutoScrollPosition=Point.Empty;
            bool own=label!=null;
            itemHeading.Text=own?"我的装备":"目标装备";matchHeading.Text=own?"穿戴状态":"本地匹配";
            string counts=$"{b.Keys.Count(k=>!k.None)} 件装备    /    {b.Jewels.Count(j=>j>=0)} 颗装饰品";
            result.Text=own?$"{label}    /    {counts}":(b.Reference?"参考配装    /    ":"导入预览    /    ")+counts+"    /    "+
                (plan.Complete?"没有已知差异":$"匹配 {plan.Available} 件，查看橙色提示");
            result.ForeColor=plan.Complete?Tint:Alert;
            int y=0;
            void Cell(string t,int x,int w,Color c,int size=15){
                var label=new Label{Text=t,AutoEllipsis=true,Bounds=new Rectangle(x,y,w,37),TextAlign=ContentAlignment.MiddleLeft,ForeColor=c,Font=size==14?smallCellFont:cellFont};
                rows.Controls.Add(label);
            }
            for(int i=0;i<10;i++){
                var key=b.Keys[i];
                var g=h.Find(i,plan.Selected.Indices[i]);
                if(i==9 && key.None && g==null) continue;
                string name=key.Display;
                if(b.Unspecified(i))name=g?.Key.Label??"—";
                if(i==0 && key.Weapon)name=Weapons[key.Family-6]+" · "+name;
                if(i is 7 or 8 && (b.ToolUp&(1<<(i-7)))!=0)name+="·改";
                string status=g==null?(key.None?"—":"缺少，留空"):g.Key!=key?"保留现用":i is >=1 and <=5?$"已拥有    Lv.{g.Level+1}":"已拥有";
                if(i==0 && key.QuestOnly && !own)status="任务预设";
                if(own && g!=null)status=(Connected && SelectedPreset<0?"已穿戴":"已保存")+(i is >=1 and <=5?$"  Lv.{g.Level+1}":"");
                Cell(Positions[i],12,106,Dim);
                Cell(name,122,257,Main);
                if(i<9 && i!=6 && (!key.None || g!=null))Cell(string.Join("    ",(b.Unspecified(i)?plan.Selected.Jewels:b.Jewels).Skip(i*3).Take(3).Select(id=>id<0?"—":Jewel(id))),385,433,Main,14);
                Cell(status,823,132,plan.Issues.Any(it=>it.Position==i)?Alert:Tint);
                y+=37;
                if(i==0 && key.Gun){Cell("弩枪零件    "+string.Join(" / ",(b.Reference?plan.Selected.Parts:b.Mods).Select(x=>x<0?"空":"#"+x)),122,815,Dim);y+=37;}
                if(i==9 && !key.None){Cell("猎虫属性    "+(b.Reference?"沿用本地":b.InsectElement switch{1=>"火",2=>"水",3=>"冰",4=>"雷",5=>"龙",_=>"无属性"}),122,815,Dim);y+=37;}
                foreach(var it in plan.Issues.Where(it=>it.Position==i)){Cell("·  "+it.Detail,122,815,Alert,14);y+=33;}
            }
            if(!b.Reference && Tuning.Describe(b) is {Length:>0} detail){Cell(detail,12,942,Tint,14);y+=36;}
        }finally{rows.ResumeLayout();}
    }
}
