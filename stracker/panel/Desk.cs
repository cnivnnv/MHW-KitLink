using KitLink;
using static KitLink.Book;

internal sealed partial class Desk
{
    readonly Button register=new();
    readonly Label reasonLabel=new();
    readonly System.Windows.Forms.Timer timer=new(){Interval=550};
    Bridge? live=null;
    bool Linked=>live!=null
#if STRACKER_TEST
        || demo
#endif
        ;
    Status state,reading,verified;
    bool polling,submitting,pending,disconnected,exporting,unsaved;
    string pendingName="";
    public static void RunPanel(string[] args){
        try{
#if STRACKER_TEST
            if(args is ["--frames",var save,var runner]){TestPanel.Native(save,runner);return;}
            if(args is ["--integrated",var isolated,var host]){TestPanel.Integrated(isolated,host);return;}
#endif
            if(args is ["--bridge",var input,var output]){
                using var connection=new Bridge(input,output);
#if STRACKER_TEST
                Environment.ExitCode=TestPanel.Run(connection);
#else
                using var window=new Desk{live=connection};
                Application.Run(window);
#endif
            }else if(args.Length==0)Application.Run(new Desk());
            else if(args is ["--restore"])Application.Run(new Archive(null,null,true));
            else throw new InvalidDataException("请在游戏中按快捷键，或直接打开 KitLink.Panel.exe。");
        }catch(Exception e){
#if STRACKER_TEST
            File.WriteAllText("failure.txt",e.ToString());Environment.ExitCode=4;
#else
            MessageBox.Show(e.Message,"KitLink",MessageBoxButtons.OK,MessageBoxIcon.Warning);
#endif
        }
    }
    void SetupPanel(){
        register.Enabled=false;
        reasonLabel.SetBounds(793,691,224,36);
        reasonLabel.Font=Face(15,true);reasonLabel.TextAlign=ContentAlignment.MiddleCenter;
        reasonLabel.BackColor=Surface;reasonLabel.ForeColor=Dim;
        Controls.Add(reasonLabel);reasonLabel.BringToFront();UpdateRegistration();
        Text="KitLink    /    猎装分享    ·    Stracker 版    /    离线预览";
        KeyPreview=true;
        KeyDown+=(_,e)=>{
            if(e.KeyCode==Keys.Escape || (live!=null && e.KeyCode>=Keys.F1 && e.KeyCode<=Keys.F12 && e.KeyCode.ToString()==KeySettings.KeyName())){
                e.SuppressKeyPress=true;
                if(!submitting && !exporting)Close();
            }
        };
        FormClosing+=(_,e)=>{if((submitting || exporting) && e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
        Disposed+=(_,_)=>timer.Dispose();
        timer.Tick+=async (_,_)=>await Poll();
    }
    void StartPanel(){
        if(live==null){Read(false);return;}
        LockBrowser();UpdateExportLabel();
        Text="KitLink    /    猎装分享    ·    Stracker 版    /    正在核对据点";
        slot.Enabled=load.Enabled=source.Enabled=copy.Enabled=false;
        info.Text="等待游戏角色。请先在据点保存游戏。";
        result.Text="等待据点状态稳定…";Message("已接任务、读图或切换角色时暂停登记。",false);
        timer.Start();_ = Poll();
    }
    void LockBrowser(){
        browse.Visible=false;browse.Enabled=false;
        var tag=new Label{Text="跟随游戏角色",Bounds=browse.Bounds,BackColor=Surface,ForeColor=Dim,
            Font=Face(14),TextAlign=ContentAlignment.MiddleCenter};
        Controls.Add(tag);tag.BringToFront();
    }
    async Task Poll(){
        if(polling || submitting || exporting || loading || disconnected || live==null || IsDisposed)return;
        polling=true;
        try{
            var latest=await Task.Run(()=>live.Ask(1));
            if(IsDisposed)return;
            bool fresh=!latest.Matches(state);
            state=latest;
            if(!latest.Ready){
                verified=default;
                copy.Enabled=false;
                Text="KitLink    /    Stracker 版    ·    等待未接任务的据点";
                load.Enabled=false;
                if(!loading && snap==null)result.Text="请回到据点，确认没有接任务，等待载入完成。";
            }else if(fresh && !loading){
                Text="KitLink    /    Stracker 版    ·    据点    /    角色 "+(latest.Slot+1);
                changing=true;slot.SelectedIndex=latest.Slot;changing=false;
                load.Enabled=true;
                if(snap!=null && snap.Slot!=latest.Slot){
                    snap=null;worn=null;ClearRows();changing=true;source.Items.Clear();code.Clear();changing=false;source.Enabled=false;
                    info.Text="已切换角色，请重新读取。";result.Text="上一个角色的预览已清除。";
                }
                if(snap==null && Enabled && OwnedForms.Length==0)Read(false);
                else {copy.Enabled=false;Message("角色或区域有变化。请先保存游戏，点击「重新读取」，再预览配装。",true);}
            }else if(!loading)load.Enabled=true;
        }catch(Exception){
            if(IsDisposed)return;
            timer.Stop();disconnected=true;verified=state=default;load.Enabled=copy.Enabled=false;
            Text="KitLink    /    游戏连接已断开";
            Message("连接已断开。请关闭窗口，在游戏里按快捷键重新打开。",true);
        }finally{polling=false;if(!IsDisposed)UpdateRegistration();}
    }
    void BeginReading(){reading=state;verified=default;unsaved=false;}
    async void Export(){
        if(exporting || submitting || loading || snap is not {} s || !copy.Enabled)return;
        var expected=verified;
        bool realtime=live!=null && SelectedPreset<0;
        exporting=true;Enabled=false;
        try{
            if(Linked){
                while(polling && !IsDisposed)await Task.Delay(15);
                if(IsDisposed)return;
                Require(expected.Matches(state) && s.Slot==state.Slot,"角色状态有变化，请先重新读取。");
            }
            Hunter? actual=worn;
            if(realtime)actual=await Task.Run(()=>live!.Wearing(expected));
            else await Task.Run(s.CheckFile);
            if(IsDisposed)return;
            if(realtime){
                worn=actual;
                unsaved=!Bridge.SameWear(actual!,s.Hunter);
                if(!importing)ShowOwn();
            }
            string share=OwnCode(actual);
            Clipboard.SetText(share);
            string label=SelectedPreset>=0?$"装备组合 {SelectedPreset+1:D3}":realtime?"当前穿戴":"上次保存的穿戴";
            Message($"已复制{label}的分享码。"+(importing?"已保留导入预览。":"可以直接发给其他玩家。"),false);
        }catch(Exception ex){
            if(!IsDisposed)Message("未导出。"+ex.Message,true);
        }finally{
            exporting=false;
            if(!IsDisposed){Enabled=true;UpdateRegistration();}
        }
    }
    void FinishReading(){
        if(!Linked || IsDisposed)return;
        slot.Enabled=browse.Enabled=false;load.Enabled=state.Ready;
        copy.Enabled=false;
        if(snap==null)info.Text="请确认 Steam 账号和存档，在据点保存游戏后重新读取。";
        else if(!reading.Matches(state) || snap.Slot!=state.Slot || snap.Hunter.MasterRank!=state.Mr)
            Message("存档与当前角色不一致。请在据点保存游戏后重新读取。",true);
        else{
            unsaved=worn==null || !Bridge.SameWear(worn,snap.Hunter);
            verified=reading;
            copy.Enabled=true;
            if(pending && (pendingSlot!=snap.Slot || snap.Hunter.Sets[pendingIndex]?.Same(pendingLayout!)==true))pending=false;
            if(pending)Message($"请先在游戏里确认 {pendingName} 并保存，再点击「重新读取」。",true);
        }
        UpdateRegistration();
    }
    void UpdateRegistration(){
        if(!importing || current==null){
            reasonLabel.Visible=register.Enabled=register.Visible=false;return;
        }
        string? reason=!Linked?"离线预览 · 游戏中按快捷键":disconnected?"游戏已断开":submitting?"核对并备份中…":loading?"正在读取…":
            !state.Ready?"等待据点":!verified.Matches(state)?"请重新读取":pending?"请先保存已登记组合":
            snap?.Hunter.PresetsReadOnly==true?"组合栏只读 · 暂停登记":
            unsaved?"请先在游戏保存并重新读取":current.Existing>=0?$"已有组合 {current.Existing+1:D3}":
            current.Destination<0?(snap?.Hunter.PresetMismatchCount>0?"没有可核实的空栏":"装备组合已满"):current.Available==0?"没有匹配的装备":null;
        reasonLabel.Text=reason??"";
        reasonLabel.Visible=reason!=null;
        register.Text=reason==null?$"登记到空栏  {current!.Destination+1:D3}":"";
        register.Enabled=register.Visible=reason==null;
    }
    async void Register(){
        if(submitting || exporting || loading || !importing || unsaved || live==null || !register.Enabled || snap is not {} s || s.Hunter.PresetsReadOnly || current is not {} p || !state.Matches(verified))return;
        if(p.Target.Encode()!=code.Text){Message("分享码已变化，请先重新预览。",true);return;}
        var expected=verified;
        submitting=true;UpdateRegistration();
        try{
            using var confirm=new ConfirmSet(p,s.Slot,s.Hunter.Layered.Any(x=>x>=0));
            if(confirm.ShowDialog(this)!=DialogResult.OK)return;
            string title=confirm.Title;
            bool includeLayers=confirm.IncludeLayers;
            Enabled=false;
            Message("正在备份并核对装备箱，请稍候。",false);
            while(polling)await Task.Delay(20);
            Require(state.Matches(expected),"角色状态有变化，请重新读取。");
            string tip=await Task.Run(()=>live.Register(expected,s,p,title,includeLayers));
            pending=true;pendingName=p.Name;pendingIndex=p.Destination;pendingLayout=p.Selected;pendingSlot=s.Slot;
            Message(tip,false);
            MessageBox.Show(this,tip,"KitLink   /   已登记",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }catch(Exception ex){
            verified=default;
            Message(ex.Message,true);
            MessageBox.Show(this,ex.Message,"KitLink   /   请核对",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }finally{
            submitting=false;Enabled=true;UpdateRegistration();
        }
    }
    int pendingIndex,pendingSlot;
    KitLink.Layout? pendingLayout;
}
internal sealed class ConfirmSet:Board
{
    readonly TextBox name;
    readonly CheckBox include;
    public bool IncludeLayers=>include.Enabled && include.Checked;
    public string Title=>string.IsNullOrWhiteSpace(name.Text)?"":History.Title(name.Text);
    public ConfirmSet(Plan p,int slot,bool hasLayers=true):base("KitLink   /   确认登记",612,415){
        L($"角色 {slot+1}     ›     装备组合 {p.Destination+1:D3}    ·    {p.Name}",26,15,556,46,Gold,21);
        L($"匹配 {p.Available} 件   /   {p.Issues.Count} 条差异提示"+(p.Target.Reference?"   /   截图或文本参考码":""),26,68,565,33,p.Complete?Mint:Alert);
        L("先备份全部角色，再登记到空栏。缺少的部位按预览处理。",26,104,560,32,Pale);
        include=Add(new CheckBox{Text=hasLayers?"同时登记本地外观和染色":"当前未穿外观装备",Enabled=hasLayers,
            Checked=false,ForeColor=Gold,Font=Face(16,true),UseMnemonic=false},27,148,554,32);
        L("沿用上次保存的防具染色。若要保留当前外观，游戏询问时选「否」。",26,182,560,36,Dim,14);
        L("记录名称（可选，稍后可在历史记录中修改）",26,231,554,30,Dim);
        name=Add(new TextBox{BorderStyle=BorderStyle.FixedSingle,Font=Face(16),BackColor=PanelColor,ForeColor=Pale,MaxLength=36},27,268,554,34);
        var cancel=B("返回核对",247,342,142,()=>DialogResult=DialogResult.Cancel);
        B("备份并登记",403,342,178,()=>{_ = Title;DialogResult=DialogResult.OK;},true);
        CancelButton=cancel;ActiveControl=cancel;
    }
}
