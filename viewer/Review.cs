using KitLink;
using static KitLink.Book;
using System.Drawing.Drawing2D;

internal sealed class SelectName:Board
{
    public Key Picked {get;private set;}=Key.Empty;
    public SelectName(Hunter? h,Func<Key,bool> filter,string caption, Draft d,string query=""):base("选择"+caption,725,510){
        L("◆   "+caption+"    /    搜索名称或型号",20,12,695,36,Gold,19);
        var box=Add(new TextBox{Text=query,MaxLength=100,Font=Face(18),PlaceholderText="简中、繁中、English、日本語。留空优先显示截图候选"},20,58,682,35);
        var list=Add(new ListBox{BackColor=PanelColor,ForeColor=Pale,BorderStyle=BorderStyle.None,IntegralHeight=false,
            HorizontalScrollbar=true,Font=Face(16)},20,102,682,333);
        var choices=new List<Key>();
        var have=h?.GearBox.Values.Concat(h.Tools.Values).Select(x=>x.Key).ToHashSet();
        void Fill(){
            var suggestions=d.Suggestions.SelectMany(x=>x.Keys).Where(filter).Distinct().ToArray();
            choices=(string.IsNullOrWhiteSpace(box.Text)?suggestions:Enumerable.Empty<Key>()).Concat(Lookup.Search(filter,box.Text,h)).Distinct().ToList();
            list.BeginUpdate();list.Items.Clear();
            foreach(var k in choices){
                var e=Rows[k];
                string rarity=e.Rarity>0?"R"+e.Rarity:"";
                if(k.Weapon)rarity+="   "+Weapons[k.Family-6]+"   孔 "+string.Join("/",e.Sockets.Select(v=>v==0?"–":v.ToString()));
                string status=k.QuestOnly?"任务预设":h==null?"":k.Family==20?$"×{h.Stock.GetValueOrDefault(k.Id)}":have!.Contains(k)?"已有":"缺少";
                list.Items.Add($"{(suggestions.Contains(k)?"◆":"　")} {status}   {k.Label}   {rarity}   {e.Aliases[2]}    #{k.Family}/{k.Id}");
            }
            if(list.Items.Count>0)list.SelectedIndex=0;
            list.EndUpdate();
        }
        void Pick(){
            if(list.SelectedIndex<0)return;
            Picked=choices[list.SelectedIndex];DialogResult=DialogResult.OK;
        }
        B("清空此格",20,452,126,()=>{Picked=Key.Empty;DialogResult=DialogResult.OK;});
        B("取消",459,452,104,()=>DialogResult=DialogResult.Cancel);
        AcceptButton=B("确认选择",577,452,125,Pick,true);
        box.TextChanged+=(_,_)=>Fill();list.DoubleClick+=(_,_)=>Pick();
        Shown+=(_,_)=>box.Focus();Fill();
    }
}

internal sealed class Review:Board
{
    Draft draft=new();
    readonly PictureBox picture=new(){BackColor=Color.FromArgb(11,16,17),SizeMode=PictureBoxSizeMode.Zoom};
    readonly TextBox facts=new(){ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=PanelColor,ForeColor=Pale,BorderStyle=BorderStyle.None};
    readonly Label state;
    readonly Button[,] cells=new Button[10,4];
    readonly CheckBox[] upgrade=new CheckBox[2];
    readonly CheckBox consent=new(){Text="已核对高亮候选、部位及珠子。指定部位的空孔将清空。",ForeColor=Gold};
    readonly ToolTip tips=new();
    readonly Hunter? hunter;
    readonly bool gameReview;
    readonly CancellationTokenSource cancel=new();
    readonly Button open,paste,read,web,copy,preview,reset;
    Point? origin;
    Rectangle crop;
    bool busy,changing;
    public string Output="";
#if PREVIEW_TEST
    internal void Demo(Bitmap bmp,List<Line> lines){
        SetImage(bmp);draft.AddLines(lines);RefreshDraft();
    }
    internal void DemoConfirm(){consent.Checked=true;Finish(false);}
#endif
    public Review(Hunter? hunter):this(hunter,false){}
    public Review(Hunter? hunter,bool gameReview):base(gameReview?"KitLink   /   识别截图 · 核对后返回游戏":"KitLink   /   截图与配装文本",1180,738){
        this.hunter=hunter;this.gameReview=gameReview;
        if(gameReview)StartPosition=FormStartPosition.CenterScreen;
        L("◆   识别攻略截图",22,11,290,39,Gold,22);
        L("简中   /   繁中   /   EN   /   日本語",253,15,244,34,Dim,14);
        open=B("选择图片",22,65,103,Open);
        paste=B("粘贴图片",133,65,103,Paste);
        web=B("粘贴猎人工坊文本",244,65,161,()=>{draft.AddText(Clipboard.GetText());RefreshDraft();});
        reset=B("重置",413,65,68,()=>{draft=new();SetImage(null);RefreshDraft();});
        Add(picture,22,114,459,258);
        read=B("识别框选区域",22,382,146,()=>Scan());
        L("可拖入图片、框选重识别或追加下一张图",180,381,314,36,Dim,14);
        L("需要核对    /    点击右侧橙色格子修改",22,432,450,31,Gold);
        Add(facts,22,469,459,244);
        L("◆   攻略配装草稿",512,11,244,39,Gold,22);
        L("橙色为待核对  ·  未指定的部位沿用接收者现有装备",755,15,406,34,Dim,14);
        L("部位",512,66,80,33,Dim);L("装备",595,66,200,33,Dim);
        for(int j=0;j<3;j++)L("孔位 "+(j+1),836+j*108,77,103,25,Dim,14);
        for(int i=0;i<9;i++){
            int slot=i,y=111+i*46;
            L(i>=7?"衣装 "+(i-6):Positions[i],512,y,77,i>=7?18:40,Dim);
            cells[i,0]=B("",591,y,225,()=>Choose(slot,0),false,39);
            for(int j=1;j<=3;j++){
                int gem=j;
                cells[i,j]=B("",828+(j-1)*109,y,102,()=>Choose(slot,gem),false,39);
            }
            if(i>=7){
                upgrade[i-7]=Add(new CheckBox{Text="改",ForeColor=Gold,Font=Face(13)},512,y+18,65,21);
                upgrade[i-7].CheckedChanged+=(_,_)=>{if(!changing){draft.Up[slot]=upgrade[slot-7].Checked;RefreshDraft();}};
            }
        }
        state=L("",512,531,648,41,Mint);
        L("猎虫",512,574,77,38,Dim);
        cells[9,0]=B("",591,574,225,()=>Choose(9,0),false,38);
        L("仅操虫棍可选。属性沿用本地。",827,574,328,38,Dim,14);
        Add(consent,512,616,637,35);
        consent.CheckedChanged+=(_,_)=>UpdateActions();
        copy=B("生成并复制参考码",512,669,270,()=>Finish(true),false,43);
        preview=B(gameReview?"返回游戏预览":"预览当前角色的装备箱",793,669,359,()=>Finish(false),true,43);
        AllowDrop=true;
        DragEnter+=(_,e)=>{if(!busy && e.Data?.GetDataPresent(DataFormats.FileDrop)==true)e.Effect=DragDropEffects.Copy;};
        DragDrop+=(_,e)=>{try{if(!busy && e.Data?.GetData(DataFormats.FileDrop) is string[] paths && paths.Length>0)FileImage(paths[0]);}
            catch(Exception ex){state.Text=ex.Message;}};
        picture.Paint+=(_,e)=>{
            if(picture.Image==null){TextRenderer.DrawText(e.Graphics,"拖入截图，或按 Ctrl + V 粘贴",Font,picture.ClientRectangle,Dim,
                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);return;}
            if(crop.Width>1){using var pen=new Pen(Gold,2);e.Graphics.DrawRectangle(pen,crop);}
        };
        picture.MouseDown+=(_,e)=>{if(!busy && picture.Image!=null){origin=e.Location;crop=Rectangle.Empty;picture.Invalidate();}};
        picture.MouseMove+=(_,e)=>{
            if(origin is not {} a)return;
            crop=Rectangle.Intersect(picture.ClientRectangle,Rectangle.FromLTRB(Math.Min(a.X,e.X),Math.Min(a.Y,e.Y),Math.Max(a.X,e.X),Math.Max(a.Y,e.Y)));
            picture.Invalidate();
        };
        picture.MouseUp+=(_,_)=>origin=null;
        KeyPreview=true;
        KeyDown+=(_,e)=>{
            if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;Close();return;}
            if(!busy && e.Control && e.KeyCode==Keys.V){
            e.SuppressKeyPress=true;try{if(Clipboard.ContainsImage())Paste();else web.PerformClick();}catch(Exception ex){state.Text=ex.Message;}
        }};
        FormClosed+=(_,_)=>{cancel.Cancel();picture.Image?.Dispose();tips.Dispose();};
        RefreshDraft();
    }
    void UpdateActions(){
        preview.Enabled=!busy && consent.Checked && (gameReview || hunter!=null);
        preview.BackColor=preview.Enabled?Gold:PanelColor;
        copy.Enabled=!busy && consent.Checked;
        read.Enabled=!busy && picture.Image!=null;
        foreach(var b in new[]{open,paste,web,reset})b.Enabled=!busy;
    }
    void Choose(int i,int col){
        if(busy)return;
        using var picker=new SelectName(hunter,k=>col==0?k.Fits(i):k.Family==20,col==0?Positions[i]:Positions[i]+" • 孔 "+col,draft);
        if(picker.ShowDialog(this)!=DialogResult.OK)return;
        if(col==0)draft.Change(i,picker.Picked,i>=7 && !picker.Picked.None &&
            draft.Suggestions.Any(s=>s.Keys.Contains(picker.Picked) && Lookup.Up(s.Source)));
        else{
            draft.Gems[3*i+col-1]=picker.Picked.Id;
            draft.ReviewGems.Remove(3*i+col-1);
            if(i>=7 && !picker.Picked.None)draft.Up[i]=true;
        }
        RefreshDraft();
    }
    void RefreshDraft(){
        changing=true;consent.Checked=false;
        for(int i=0;i<9;i++){
            var k=draft.Gear[i];var b=cells[i,0];
            b.Text=k.None?(draft.Review.Contains(i)?"＋  请选择型号":"＋  未指定"):k.Display;b.ForeColor=draft.Review.Contains(i)?Alert:k.None?Dim:Pale;
            tips.SetToolTip(b,k.None?"选择装备":Rows[k].Aliases[2]+"   #"+k.Id+"\n"+Guide.Describe(k));
            if(i>=7){upgrade[i-7].Enabled=!k.None;upgrade[i-7].Checked=draft.Up[i];}
            for(int j=0;j<3;j++){
                var cell=cells[i,j+1];int z=draft.Gems[i*3+j];
                int size=k.None?0:Rows[k].Sockets[j];
                cell.Enabled=!k.None && i!=6 && (size!=0 || k.Weapon || z>=0);
                cell.Text=z>=0?Jewel(z).Split('【')[0]:!cell.Enabled?"—":size>0?"空   ◇"+size:"＋";
                cell.ForeColor=draft.ReviewGems.Contains(i*3+j)?Alert:z>=0?Pale:Dim;tips.SetToolTip(cell,z>=0?Jewel(z):cell.Text);
            }
        }
        var bug=draft.Gear[9];
        var insect=cells[9,0];
        insect.Enabled=draft.Gear[0].Glaive || !bug.None;
        insect.Text=!bug.None?bug.Label:insect.Enabled?"＋  沿用本地猎虫":"—";
        insect.ForeColor=draft.Review.Contains(9)?Alert:bug.None?Dim:Pale;
        tips.SetToolTip(insect,bug.None?"选择操虫棍后可指定猎虫型号":Guide.Describe(bug));
        facts.Text=draft.Notes();
        state.Text=!bug.None && !draft.Gear[0].Glaive?"已识别猎虫，请先指定操虫棍或清空猎虫格。":
            draft.Gear[0].QuestOnly?"任务预设武器只供识别，登记时保留现用武器。":
            $"已选 {draft.Gear.Count(k=>!k.None)} 件   /   {draft.Gems.Count(z=>z>=0)} 颗珠子    ·    已选部位将按上表重新配珠";
        state.ForeColor=draft.Review.Count+draft.ReviewGems.Count>0?Alert:Mint;
        changing=false;UpdateActions();
    }
    void Finish(bool clipboard){
        Require(consent.Checked && !busy,"请先核对部位与孔位。");
        string code=draft.Build().Encode();
        if(clipboard){
            Clipboard.SetText(code);
            if(gameReview){state.Text="已复制参考码。要在游戏里检查装备箱，请点「返回游戏预览」。";return;}
        }
        Output=code;DialogResult=clipboard?DialogResult.Yes:DialogResult.OK;
    }
    void SetImage(Image? image){
        if(image!=null)Require((long)image.Width*image.Height<=24000000 && image.Width>=12 && image.Height>=12,"请选择 2400 万像素以内的清晰图片。");
        var old=picture.Image;picture.Image=image==null?null:new Bitmap(image);old?.Dispose();crop=Rectangle.Empty;origin=null;
    }
    void FileImage(string p){
        Require(new FileInfo(p).Length<=32*1024*1024,"请使用小于 32 MB 的图片。");
        using var img=Image.FromFile(p);SetImage(img);Scan();
    }
    void Open(){
        using var dialog=new OpenFileDialog{Filter="攻略截图|*.png;*.jpg;*.jpeg;*.bmp"};
        if(dialog.ShowDialog(this)==DialogResult.OK)FileImage(dialog.FileName);
    }
    void Paste(){
        using var image=Clipboard.GetImage()??throw new InvalidDataException("请先复制截图。");
        SetImage(image);Scan();
    }
    async void Scan(){
        if(busy || picture.Image is not Bitmap bmp)return;
        busy=true;UpdateActions();consent.Checked=false;
        try{
            var region=new Rectangle(Point.Empty,bmp.Size);
            if(crop.Width>5 && crop.Height>5){
                double zoom=Math.Min((double)picture.Width/bmp.Width,(double)picture.Height/bmp.Height);
                var sub=new Rectangle((int)((crop.X-(picture.Width-bmp.Width*zoom)/2)/zoom),(int)((crop.Y-(picture.Height-bmp.Height*zoom)/2)/zoom),(int)(crop.Width/zoom),(int)(crop.Height/zoom));
                region=Rectangle.Intersect(region,sub);
                Require(region.Width>10 && region.Height>10,"请重新框选文字区域。");
            }
            state.Text="正在本地识别，图片不会上传…";state.ForeColor=Gold;
            using var source=bmp.Clone(region,System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            var results=await Task.Run(()=>{using var ocr=new Recognition();return ocr.Scan(source,cancel.Token);});
            if(IsDisposed)return;
            draft.AddLines(results);
            RefreshDraft();
        }catch(Exception ex){if(!IsDisposed){state.Text="识别未完成，请核对图片。";facts.Text=ex.Message;}}
        finally{busy=false;if(!IsDisposed)UpdateActions();}
    }
}
