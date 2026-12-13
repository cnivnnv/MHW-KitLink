using KitLink;
using System.Diagnostics;
using Microsoft.VisualBasic.FileIO;
using static KitLink.Book;

internal sealed class Archive:Board
{
    readonly History history;
    readonly Snapshot? snap;
    readonly ListView list;
    readonly Button imports,backups,reuse,remove,locate,create,createRole,restore;
    readonly ComboBox scope;
    readonly Label scopeLabel;
    readonly Button scopeChoice;
    readonly Label info;
    readonly TextBox name,path;
    readonly Panel detail;
    readonly TextBox notes;
    readonly bool restoreOnly;
    readonly Label? availability;
    bool restoring;
    bool backup;
    Record? Selected=>list.SelectedItems.Count==1?list.SelectedItems[0].Tag as Record:null;
    public string Output="";
    public bool Restored;
    public Archive(Snapshot? s,History? storage=null,bool restoreOnly=false,string? focus=null):base(restoreOnly?"KitLink   /   恢复存档":"KitLink   /   历史记录",997,645){
        this.restoreOnly=restoreOnly;
        history=storage??new(History.Folder);snap=s;
        L(restoreOnly?"◆   恢复存档":"◆   历史记录",25,14,232,48,Gold,22);
        imports=B("导入记录",265,20,150,()=>LoadRows(false));
        backups=B("存档备份",424,20,150,()=>LoadRows(true));
        createRole=B(s==null?"只备份角色":$"只备份角色 {s.Slot+1}",594,20,135,ManualRole,true);
        createRole.Enabled=s!=null && s.Hunter.PresetMismatchCount==0;
        if(s?.Hunter.PresetMismatchCount>0)createRole.Text="请备份全部";
        create=B("备份全部",737,20,125,Manual);
        create.Enabled=s!=null;
        B("刷新",873,20,99,()=>LoadRows(backup,Selected?.Id));
        info=L("",25,68,945,36,Dim);
        list=Add(new ListView{View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,HeaderStyle=ColumnHeaderStyle.Nonclickable,
            BackColor=PanelColor,ForeColor=Pale,BorderStyle=BorderStyle.None,Font=Face(15)},25,113,946,248);
        list.Columns.Add("名称",367);list.Columns.Add("记录时间",242);list.Columns.Add("角色",128);list.Columns.Add("内容",184);
        list.OwnerDraw=true;
        void PaintCell(Graphics g,Rectangle bounds,string text,Color fg,Color bg){
            using var brush=new SolidBrush(bg);g.FillRectangle(brush,bounds);
            bounds.Inflate(-6,0);
            TextRenderer.DrawText(g,text,list.Font,bounds,fg,TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
        }
        list.DrawColumnHeader+=(_,e)=>PaintCell(e.Graphics,e.Bounds,e.Header?.Text??"",Gold,Color.FromArgb(41,50,66));
        list.DrawSubItem+=(_,e)=>PaintCell(e.Graphics,e.Bounds,e.SubItem?.Text??"",Pale,
            e.Item?.Selected==true?Color.FromArgb(33,94,70):e.ItemIndex%2==0?PanelColor:Color.FromArgb(23,28,36));
        list.SelectedIndexChanged+=(_,_)=>ShowItem();
        L("名称",25,377,71,35,Gold);
        name=Add(new TextBox{MaxLength=36,BackColor=PanelColor,ForeColor=Pale,Font=Face(17),BorderStyle=BorderStyle.FixedSingle},92,382,412,30);
        B("保存名称",519,378,129,()=>{
            var r=history.Rename(Need(),name.Text);LoadRows(backup,r.Id);
        });
        locate=B("定位文件",658,378,143,()=>{
            var r=Need();var p=history.FileOf(r);
            var start=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")){UseShellExecute=false};
            start.ArgumentList.Add("/select,");start.ArgumentList.Add(p);Process.Start(start);
        });
        remove=B("移到回收站",811,378,161,Remove);remove.ForeColor=Alert;
        L("路径",25,428,70,30,Dim);
        path=Add(new TextBox{ReadOnly=true,BackColor=Ink,ForeColor=Mint,BorderStyle=BorderStyle.None,Font=Face(14)},92,434,873,30);
        detail=Add(new Panel{BackColor=PanelColor},25,470,947,84);
        notes=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=PanelColor,ForeColor=Pale,BorderStyle=BorderStyle.None,Font=Face(14),Bounds=new Rectangle(11,8,924,70)};
        detail.Controls.Add(notes);
        reuse=B("重新导入并检查",695,576,277,Recall,true,43);
        scopeLabel=L("恢复范围",25,574,90,46,Dim);
        scope=Add(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,
            Font=Face(16),BackColor=PanelColor,ForeColor=Pale},114,583,313,34);
        scope.DrawMode=DrawMode.OwnerDrawFixed;
        scope.ItemHeight=25;
        scope.DrawItem+=(_,e)=>{
            int index=e.Index>=0?e.Index:scope.SelectedIndex;
            if(index<0)return;
            var bg=e.State.HasFlag(DrawItemState.Selected)?Color.FromArgb(33,94,70):PanelColor;
            using var brush=new SolidBrush(bg);
            e.Graphics.FillRectangle(brush,e.Bounds);
            var rect=e.Bounds;rect.Inflate(-7,0);
            TextRenderer.DrawText(e.Graphics,scope.Items[index]?.ToString(),scope.Font,rect,
                index==4?Alert:Pale,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        };
        scope.Items.AddRange(["请选择恢复范围","只恢复角色 1","只恢复角色 2","只恢复角色 3","恢复全部角色"]);
        scopeChoice=B("请选择恢复范围   ▾",114,578,313,()=>{if(scope.Enabled){scope.Focus();scope.DroppedDown=true;}},false,40);
        scopeChoice.TextAlign=ContentAlignment.MiddleLeft;scopeChoice.Padding=new Padding(9,0,0,0);
        scopeChoice.BringToFront();scopeChoice.TabStop=false;
        scope.SelectedIndexChanged+=(_,_)=>PollAvailability();
        restore=B("核对并恢复…",442,576,235,Restore,false,43);restore.ForeColor=Alert;
        if(restoreOnly){
            imports.Visible=backups.Visible=create.Visible=createRole.Visible=false;
            availability=L("",218,14,650,46,Alert,15);
            var watch=new System.Windows.Forms.Timer{Interval=1800};
            watch.Tick+=(_,_)=>PollAvailability();
            Shown+=(_,_)=>{PollAvailability();watch.Start();};
            Disposed+=(_,_)=>watch.Dispose();
        }
        LoadRows(restoreOnly,focus);
    }
    void PollAvailability(){
        var r=Selected;
        scopeChoice.Text=scope.Text+(scope.Enabled?"   ▾":"");
        scopeChoice.Cursor=scope.Enabled?Cursors.Hand:Cursors.Default;
        scopeChoice.ForeColor=scope.SelectedIndex==4?Alert:scope.Enabled?Gold:Pale;
        restore.Enabled=false;
        if(restoring || !backup)return;
        bool ready=false;
        try{ready=Idle();}catch(Exception){/* fail closed if process state is unknown */}
        if(availability!=null){
            availability.ForeColor=ready?Mint:Alert;
            availability.Text=ready?"选中备份，确认下方的恢复范围。":"退出游戏 → 等云同步结束 → 完全退出 Steam。不会自动恢复。";
        }
        bool valid=r!=null && (r.Single?scope.SelectedIndex==r.Slot+1:scope.SelectedIndex is >=1 and <=4);
        restore.Text=valid?(ready?"核对并恢复…":"查看恢复步骤"):"请先选择范围";
        restore.Enabled=valid && (!restoreOnly || ready);
    }
#if PREVIEW_TEST
    internal void DemoBackup(){
        LoadRows(true);
        path.Text=@"%LOCALAPPDATA%\MHW-KitLink\Backups\1111…1111.bak";
    }
    internal void DemoScope(){
        LoadRows(true);
        var entry=new Record(true,new string('1',64),new DateTime(2026,12,1,10,30,0,DateTimeKind.Local).ToUniversalTime(),"进任务前","",-1,"");
        var single=entry with{Id=new string('2',64),Slot=1,Title="角色 2 · 刚到月辰"};
        void SelectFixture(Record r){
            list.Items.Clear();
            var row=new ListViewItem(new[]{r.Title,r.Date,r.Role,r.Single?"单角色备份":"完整存档"}){Tag=r};
            list.Items.Add(row);row.Selected=true;ShowItem();
        }
        SelectFixture(single);
        Require(!scope.Enabled && scope.SelectedIndex==2,"role backup can target a different slot");
        SelectFixture(entry);
        Require(scope.Enabled && scope.SelectedIndex==0 && !restore.Enabled,"whole backup defaults to overwriting something");
        scope.SelectedIndex=2;
        Require(restore.Enabled,"scoped preview not reachable");
        list.Items.Add(new ListViewItem(new[]{single.Title,single.Date,single.Role,"单角色备份"}){Tag=single});
        path.Text=@"%LOCALAPPDATA%\MHW-KitLink\Backups\1111…1111.bak";
        info.Text="自动和手动备份     2 条    /    恢复前自动留一份整档。";
        restore.Text="核对并恢复…";
    }
    internal void DemoImport(){path.Text=@"%LOCALAPPDATA%\MHW-KitLink\Imports\2222…2222.kit";}
#endif
    protected override void OnShown(EventArgs e){
        base.OnShown(e);ShowItem();
    }
    Record Need()=>Selected??throw new InvalidDataException("请先选一条记录。");
    void ShowItem(){
        var r=Selected;
        name.Text=r?.Title??"";
        path.Text=r==null?(backup?history.Backups:history.Imports):history.FileOf(r);
        scope.Enabled=backup && r!=null && !r.Single;
        scope.SelectedIndex=r?.Single==true?r.Slot+1:0;
        PollAvailability();
        locate.Enabled=remove.Enabled=r!=null;
        reuse.Enabled=r!=null && (backup || snap!=null);
        reuse.Text=backup?"复制备份路径":"重新导入并检查";
        if(r==null){notes.Text=restoreOnly?"请在上方选择要恢复的备份。若找不到指定记录，请先核对文件，切勿猜选其他备份。":
            backup?"没有找到备份。登记前会自动备份，也可以点右上角手动备份。":"成功登记后会保存原始分享码。选择记录后可按当前角色的装备箱重新匹配。";return;}
        if(backup){
            notes.Text=(r.Single?$"只含角色 {r.Slot+1}。只能恢复到同一账号的原角色。":"完整存档。下方可选一个角色，也可选择全部角色。")+
                "\r\n恢复前先退出游戏和 Steam。只想换装备，请在游戏道具箱中选择装备组合。";
            return;
        }
        var build=Build.Decode(r.Code);
        notes.Text=(build.Reference?"截图／文本参考码":"存档配装码")+"     "+build.Jewels.Count(i=>i>=0)+" 颗珠子    ·    "+
           "再次导入将检查当前角色库存\r\n"+string.Join("  /  ",build.Keys.Where(k=>!k.None).Select(k=>k.Label));
    }
    void LoadRows(bool showBackups,string? focus=null){
        backup=showBackups;
        scopeChoice.Visible=scopeLabel.Visible=scope.Visible=restore.Visible=backup;
        (backup?backups:imports).BackColor=Gold;(backup?backups:imports).ForeColor=Ink;
        (backup?imports:backups).BackColor=PanelColor;(backup?imports:backups).ForeColor=Pale;
        list.BeginUpdate();
        try{
            list.Items.Clear();
            var entries=history.List(backup,out int skipped);
            foreach(var r in entries){
                var row=new ListViewItem(new[]{r.Title,r.Date,r.Role,backup?(r.Single?"单角色备份":"完整存档"):r.Target}){Tag=r};
                list.Items.Add(row);
            }
            info.Text=(backup?"自动和手动备份":"成功登记的配装")+"     "+entries.Count+" 条    /    "+
                (backup?"手动备份读取上次保存的数据。恢复前自动留一份整档。":"选中记录可改名、重新检查装备箱或复制配装码。")+(skipped>0?$"   有 {skipped} 条异常记录未显示。":"");
            if(list.Items.Count>0){
                var selected=list.Items.Cast<ListViewItem>().FirstOrDefault(i=>((Record)i.Tag!).Id==focus);
                if(!restoreOnly && selected==null)selected=list.Items[0];
                if(selected!=null){selected.Selected=true;selected.EnsureVisible();}
                else if(focus!=null)info.Text="原备份已变化或不存在。已取消预选，请重新核对。";
            }
        }finally{list.EndUpdate();ShowItem();}
    }
    void ManualRole(){
        if(snap==null || restoring)return;
        Require(Path.GetFullPath(snap.Path).Equals(Paths.SavePath(),StringComparison.OrdinalIgnoreCase),
            "单角色备份只接受自动定位的 Steam 存档。请先重新读取。");
        createRole.Enabled=false;
        try{
            var saved=DesktopRecovery.CaptureRole(history,snap,$"角色 {snap.Slot+1} · "+DateTime.Now.ToString("MM-dd HH:mm"));
            LoadRows(true,saved.Id);
            info.Text=$"角色 {snap.Slot+1} 已备份。相同内容会复用已有记录。";
        }finally{createRole.Enabled=true;}
    }
    void Manual(){
        if(snap==null)return;
        Recovery.Exclusive(()=>{SaveManual(snap);return true;});
    }
    void SaveManual(Snapshot snap){
        snap.CheckFile();snap.Backup(history.Backups);
        try{
            if(Path.GetFullPath(snap.Path).Equals(Path.GetFullPath(Paths.SavePath()),StringComparison.OrdinalIgnoreCase))
                Recovery.Bind(history,snap.Digest,snap.Path);
        }catch(IOException){/* Files opened manually can still be backed up without a restore binding. */}
        history.NameBackup(snap.Digest,"手动备份 · "+DateTime.Now.ToString("MM-dd HH:mm"));
        LoadRows(true,snap.Digest);
    }
    static bool Idle(){
        foreach(string app in new[]{"MonsterHunterWorld","steam","steamwebhelper"}){
            var processes=Process.GetProcessesByName(app);
            foreach(var p in processes)p.Dispose();
            if(processes.Length>0)return false;
        }
        return true;
    }
    void Restore(){
        Require(Idle(),"请先退出游戏，等云同步结束后完全退出 Steam。\r\n再双击 KitLink.Panel.exe → 历史记录 → 存档备份，重新选中这条记录。");
        var entry=history.Check(Need());
        Require(entry.Backup,"请先选择一份备份。");
        string dest=Paths.SavePath(),expected=Recovery.Signature(dest);
        Recovery.Bound(history,entry,dest);
        Require(entry.Id!=expected,"当前已经是这份存档。");
        Require(scope.SelectedIndex is >=1 and <=4,"请先选择恢复范围。");
        int? selectedSlot=scope.SelectedIndex==4?null:scope.SelectedIndex-1;
        Require(!entry.Single || entry.Slot==selectedSlot,"单角色备份仅可恢复到原角色。");
        string title="恢复全部角色",detailText="将回退所有角色及共用数据。";
        if(selectedSlot is int slot){
            var preview=RoleRecovery.Prepare(history,entry,dest,expected,slot);
            title=$"只恢复角色 {slot+1}";
            detailText=$"当前　{preview.Live.Summary}\r\n备份　{preview.Prior.Summary}\r\n仅回退该角色的进度、道具和装备。保留其他角色和共用数据。";
        }
        if(MessageBox.Show(this,$"{title}？\r\n\r\n{entry.Title}    {entry.Date}\r\n{detailText}\r\n\r\n{dest}\r\n将先备份当前完整存档。恢复后请核对 Steam 云同步版本。",
            "确认"+title,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        try{
            restoring=true;
            UseWaitCursor=true;
            Recovery.Exclusive(()=>{
                Require(Paths.SavePath().Equals(dest,StringComparison.OrdinalIgnoreCase),"存档路径已变化，请重新检查。");
                DesktopRecovery.Restore(history,entry,dest,expected,()=>Idle() && Paths.SavePath().Equals(dest,StringComparison.OrdinalIgnoreCase),selectedSlot);
                return true;
            });
            Restored=true;
            MessageBox.Show(this,title+"完成，回读核对通过。原版本已保留在备份记录中。重新启动 Steam 时，请核对云同步选择。","KitLink");
            DialogResult=DialogResult.Retry;
            if(restoreOnly)Close();
        }finally{UseWaitCursor=false;restoring=false;}
    }
    void Recall(){
        var r=history.Check(Need());
        if(backup){Clipboard.SetText(history.FileOf(r));info.Text="已复制文件路径。";return;}
        Require(snap!=null,"请先读取角色。");
        snap!.CheckFile();
        Output=r.Code;
        DialogResult=DialogResult.OK;
    }
    void Remove(){
        var entry=Need();
        string type=entry.Backup?"存档备份":"导入记录";
        if(MessageBox.Show(this,"把这条"+type+"移到回收站？\r\n\r\n"+entry.Title+"\r\n"+history.FileOf(entry)+
            "\r\n\r\n当前游戏存档和已登记的装备组合都会保留。","确认移除",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        history.Remove(entry,p=>FileSystem.DeleteFile(p,UIOption.OnlyErrorDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException));
        LoadRows(backup);
    }
}
