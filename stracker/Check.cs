using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Windows.Forms;
using Microsoft.Win32;
using KitLink;

static class CheckStracker {
    const string Plugin=@"nativePC\plugins\KitLink.Stracker.dll",Panel=@"nativePC\KitLink\Stracker";
    static string Sha(string path){
        using(var h=SHA256.Create())using(var f=File.OpenRead(path))
            return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant();
    }
    static string Detect(){
        string dir=AppDomain.CurrentDomain.BaseDirectory;
        if(File.Exists(Path.Combine(dir,"MonsterHunterWorld.exe")))return dir;
        try{return SteamFolders.Game(SteamFolders.Home());}catch{return "";}
    }
    static string Hotkey(){
        try{
            var key=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"MHW-KitLink\Stracker.key");
            if(new FileInfo(key).Length<=3){
                string value=File.ReadAllText(key);
                if(Regex.IsMatch(value,@"\AF([1-9]|1[0-2])\z"))return value;
            }
        }catch{}
        return "F9";
    }
    // Never run a dotnet.exe found on PATH or load code from the installation being inspected.
    static bool X64(string path){
        try{
            using(var stream=File.OpenRead(path))using(var r=new BinaryReader(stream)){
                if(r.ReadUInt16()!=0x5a4d)return false;
                stream.Position=60;
                stream.Position=r.ReadUInt32();
                return r.ReadUInt32()==0x4550 && r.ReadUInt16()==0x8664;
            }
        }catch{return false;}
    }
    static string DotnetHome(){
        foreach(string key in new[]{"DOTNET_ROOT_X64","DOTNET_ROOT"}){
            string env=Environment.GetEnvironmentVariable(key);
            if(!String.IsNullOrWhiteSpace(env) && Directory.Exists(env))return env;
        }
        using(var machine=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry32))
        using(var setup=machine.OpenSubKey(@"SOFTWARE\dotnet\Setup\InstalledVersions\x64")){
            string dir=setup==null?null:setup.GetValue("InstallLocation") as string;
            if(!String.IsNullOrEmpty(dir))return dir;
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"dotnet");
    }
    static Version Desktop8(){
        try{
            string home=DotnetHome(), shared=Path.Combine(home,"shared");
            if(!Directory.EnumerateDirectories(Path.Combine(home,"host","fxr")).Any(d=>X64(Path.Combine(d,"hostfxr.dll"))))return null;
            Version core=null,desktop=null,v;
            foreach(string d in Directory.EnumerateDirectories(Path.Combine(shared,"Microsoft.NETCore.App"),"8.0.*")){
                if(Version.TryParse(Path.GetFileName(d),out v) && v.Major==8 && v.Minor==0 && (core==null || v>core) &&
                    X64(Path.Combine(d,"coreclr.dll")) && X64(Path.Combine(d,"hostpolicy.dll")) &&
                    File.Exists(Path.Combine(d,"System.Private.CoreLib.dll")))core=v;
            }
            if(core==null)return null;
            foreach(string d in Directory.EnumerateDirectories(Path.Combine(shared,"Microsoft.WindowsDesktop.App"),"8.0.*")){
                if(Version.TryParse(Path.GetFileName(d),out v) && v.Major==8 && v.Minor==0 && v<=core && (desktop==null || v>desktop) &&
                    File.Exists(Path.Combine(d,"System.Windows.Forms.dll")) &&
                    File.Exists(Path.Combine(d,"Microsoft.WindowsDesktop.App.deps.json")) &&
                    File.Exists(Path.Combine(d,"Microsoft.WindowsDesktop.App.runtimeconfig.json")))desktop=v;
            }
            return desktop;
        }catch{return null;}
    }
    static string Report(string root){
        var b=new StringBuilder();
        b.AppendLine("KitLink    /    Stracker 0.4.0 beta 6    ·    当前快捷键 "+Hotkey());
        var runtime=Desktop8();
        b.AppendLine(runtime==null?"未检测到 .NET 8 桌面运行库 x64。请用完整版，或先安装桌面运行库再用精简版。":
            "检测到 .NET 8 桌面运行库 x64（"+runtime+"）。可用精简版，已有完整版可继续用。");
        try{
            var version=Convert.ToInt32(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","CurrentBuildNumber","0"));
            b.AppendLine("Windows "+(version>=22000?"11":version>=10240?"10":"未知")+"    Build "+version+"    "+(Environment.Is64BitOperatingSystem?"64 位":"请使用 x64 系统"));
            if(new[]{"vcruntime140.dll","vcruntime140_1.dll","msvcp140.dll"}.Any(x=>!File.Exists(Path.Combine(Environment.SystemDirectory,x))))
                b.AppendLine("识图可能缺少运行库。请查看说明中的微软 VC++ x64 链接。");
            try{b.AppendLine("Steam 存档    "+Path.GetPathRoot(SteamFolders.CurrentSave())+"    详细位置见面板「查看路径」。");}
            catch{b.AppendLine("未能确定当前 Steam 存档。请登录正确账号，在据点保存。");}
            b.AppendLine("备份盘    "+Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))+"    位置见「历史记录」。");
            if(String.IsNullOrEmpty(root)||!File.Exists(Path.Combine(root,"MonsterHunterWorld.exe")))return b.AppendLine("请选择 MonsterHunterWorld.exe。").ToString();
            b.AppendLine("游戏盘    "+Path.GetPathRoot(Path.GetFullPath(root))+"\r\n");
            Func<string,bool> has=n=>File.Exists(Path.Combine(root,n));
            string pluginHash=has(Plugin)?Sha(Path.Combine(root,Plugin)):"";
            string configName=@"KitLink.Panel.runtimeconfig.json";
            string configPath=Path.Combine(root,Panel,configName);
            string configHash=File.Exists(configPath)?Sha(configPath):"";
            bool full=pluginHash==Manifest.Root[Plugin], lite=pluginHash==Manifest.LitePlugin;
            bool isLite=lite || (!full && configHash==Manifest.Lite[configName]);
            var panelFiles=isLite?Manifest.Lite:Manifest.Panel;
            if(full || lite)b.AppendLine("已安装本体    "+(lite?"精简版":"完整版"));
            if(isLite && runtime==null)b.AppendLine("精简版缺少所需环境。安装说明中提供微软桌面运行库下载链接。");
            bool localRuntime=new[]{"hostfxr.dll","hostpolicy.dll","coreclr.dll","System.Private.CoreLib.dll","System.Windows.Forms.dll"}
                .Any(item=>has(Path.Combine(Panel,item)));
            if((isLite && (localRuntime || configHash==Manifest.Panel[configName])) || (full && configHash==Manifest.Lite[configName]))
                b.AppendLine("检测到完整版与精简版混装。请退出游戏和面板，备份并移走旧 KitLink 后只装一份本体。");
            foreach(var f in Manifest.Root){
                if(!has(f.Key))b.AppendLine((f.Key==Plugin?"未安装    ":"前置缺少    ")+f.Key);
                else if(f.Key==Plugin?!(full || lite):Sha(Path.Combine(root,f.Key))!=f.Value)b.AppendLine("不匹配    "+f.Key+
                    (f.Key=="MonsterHunterWorld.exe"?"    当前版本将停用游戏连接。":f.Key==Plugin?"    请核对 KitLink 本体。":"    与 4.0 样本不同，请先确认来源，勿直接覆盖。"));
                else b.AppendLine("一致    "+f.Key);
            }
            // A second nativePC can belong to another mod. Check only KitLink entry points.
            if(has(@"nativePC\"+Plugin) || has(@"nativePC\"+Panel+@"\KitLink.Panel.exe")){
                if(has(Plugin) && has(Panel+@"\KitLink.Panel.exe"))
                    b.AppendLine(@"额外副本    第二层 nativePC 中也有 KitLink 文件。请保留第一层的本体和其他 MOD，不要整夹删除。");
                else
                    b.AppendLine(@"目录重复    KitLink 文件在 nativePC\nativePC。请先停用装错的 KitLink，再按安装说明重装。保留其他 MOD。");
            }
            if(has(@"plugins\KitLink.Stracker.dll") || has("KitLink.Stracker.dll") || has(@"KitLink\Stracker\KitLink.Panel.exe"))
                b.AppendLine("层级错误    KitLink 缺少外层 nativePC。请将本体 ZIP 拖入狩技盒子，或把包内的 nativePC 合并到游戏主程序所在目录。正确位置为 "+Plugin);
            if(has(@"nativePC\plugins\CSharp\KitLink\KitLink.dll"))
                b.AppendLine(has("winmm.dll")?"检测到旧版 KitLink 和 winmm.dll。新版将暂停打开。请停用旧版 KitLink。":"发现旧版 KitLink 文件，请勿同时启用两个版本。");
            if(has("winmm.dll") && has(@"nativePC\plugins\CSharp\Loader\SharpPluginLoader.Core.dll"))
                b.AppendLine("发现 SPL 文件。若其他模组依赖它，请保留并避开重复快捷键。");
            if(has(@"nativePC\plugins\JureiSojutsu.dll"))
                b.AppendLine("发现咒灵操术文件。请保留原有依赖与设置，共存情况需要进游戏验证。");
            string config=Path.Combine(root,"loader-config.json");
            if(!File.Exists(config))b.AppendLine("未发现 loader-config.json，请按 Stracker 作者说明核对前置。");
            else if(new FileInfo(config).Length<1048576){
                string data=File.ReadAllText(config);
                if(Regex.IsMatch(data,"\"enablePluginLoader\"\\s*:\\s*false",RegexOptions.IgnoreCase))
                    b.AppendLine("插件加载已关闭    请先备份配置，再核对 enablePluginLoader。");
                else if(!Regex.IsMatch(data,"\"enablePluginLoader\"\\s*:\\s*true",RegexOptions.IgnoreCase))
                    b.AppendLine("未能确认 enablePluginLoader 开关，请核对原配置。");
            }
            int ok=0,total=panelFiles.Count;
            string first="";
            foreach(var f in panelFiles){
                string path=Path.Combine(root,Panel,f.Key);
                if(File.Exists(path) && Sha(path)==f.Value)ok++;
                else if(first=="")first=f.Key;
            }
            b.AppendLine("\r\n独立面板    "+ok+" / "+total+" 个文件一致");
            if(ok!=total)b.AppendLine("请补齐本体中的 "+Panel+"。首先检查 "+first+"。");
            else b.AppendLine("识图、历史记录、恢复和面板运行文件均已找到。");
            b.AppendLine("文件检查无法验证游戏内的加载、登记和其他模组能否同时运行。");
        }catch(Exception ex){b.AppendLine("未能完成检查。请确认路径长度及文件读取权限。错误类型 "+ex.GetType().Name);}
        return b.ToString();
    }
    [STAThread]
    static void Main(string[] args){
        if(args.Length==2 && args[0]=="--report"){
            byte[] data=Encoding.UTF8.GetBytes(Report(args[1]));
            using(var output=Console.OpenStandardOutput())output.Write(data,0,data.Length);
            return;
        }
        Application.EnableVisualStyles();
        var form=new Form{Text="KitLink    /    Stracker 版安装检查",ClientSize=new Size(845,590),StartPosition=FormStartPosition.CenterScreen,Font=new Font("Microsoft YaHei UI",11)};
        var body=new TextBox{Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,BackColor=Color.FromArgb(17,28,36),ForeColor=Color.White};
        var bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=60,Padding=new Padding(9,7,0,0)};
        var choose=new Button{Text="选择游戏主程序",Size=new Size(177,39)};
        var refresh=new Button{Text="重新检查",Size=new Size(147,39)};
        var copy=new Button{Text="复制检查结果",Size=new Size(161,39)};
        bar.Controls.AddRange(new Control[]{choose,refresh,copy});form.Controls.Add(body);form.Controls.Add(bar);
        string root="";
        choose.Click+=delegate{using(var dialog=new OpenFileDialog{Filter="怪物猎人世界|MonsterHunterWorld.exe"}){
            if(dialog.ShowDialog(form)==DialogResult.OK){root=Path.GetDirectoryName(dialog.FileName);body.Text=Report(root);}}};
        refresh.Click+=delegate{body.Text=Report(root);};
        copy.Click+=delegate{try{Clipboard.SetText(body.Text);}catch{MessageBox.Show("请稍后重试。");}};
        form.Shown+=delegate{root=Detect();body.Text=Report(root);};
        Application.Run(form);
    }
}
