// Shared with the .NET Framework installation checker. Keep this file compatible with C# 5.
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace KitLink
{
#if NET8_0_OR_GREATER
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
#endif
    internal static class SteamFolders
    {
        static string Setting(string key,string name){
            try{return Registry.GetValue(key,name,"") as string ?? "";}
            catch(System.Security.SecurityException){return "";}
            catch(UnauthorizedAccessException){return "";}
        }
        internal static string Home(){
            const string user=@"HKEY_CURRENT_USER\Software\Valve\Steam";
            string steamExe=Setting(user,"SteamExe");
            var choices=new[]{
                Setting(user,"SteamPath"),
                string.IsNullOrWhiteSpace(steamExe)?"":Path.GetDirectoryName(steamExe),
                Setting(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam","InstallPath"),
                Setting(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam","InstallPath"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam")
            };
            foreach(var dir in choices){
                if(string.IsNullOrWhiteSpace(dir) || !Path.IsPathRooted(dir))continue;
                if(File.Exists(Path.Combine(dir,"steam.exe")) || Directory.Exists(Path.Combine(dir,"userdata")))
                    return Path.GetFullPath(dir);
            }
            return "";
        }
        internal static string Save(string steam,uint active){
            if(string.IsNullOrWhiteSpace(steam))throw new IOException("未找到 Steam 目录。可在桌面工具中手选存档。");
            string root=Path.Combine(steam,"userdata");
            if(!Directory.Exists(root))throw new IOException("未找到 Steam 用户目录。请先登录并确认存档已下载。");
            const string suffix=@"582010\remote\SAVEDATA1000";
            if(active!=0){
                string selected=Path.Combine(root,active.ToString(),suffix);
                if(File.Exists(selected))return Path.GetFullPath(selected);
                throw new IOException("当前 Steam 账号没有找到本地存档。请检查云同步或手选文件预览。");
            }
            var files=new List<string>();
            foreach(var folder in Directory.EnumerateDirectories(root)){
                uint id;
                if(!uint.TryParse(Path.GetFileName(folder),out id) || id==0 || Path.GetFileName(folder)!=id.ToString())continue;
                string file=Path.Combine(folder,suffix);
                if(File.Exists(file))files.Add(Path.GetFullPath(file));
            }
            if(files.Count!=1)throw new IOException(files.Count==0?"未找到冰原存档。可在桌面工具中选择 SAVEDATA1000。":"发现多个账号，请先登录要使用的账号。手选文件只供预览和备份。");
            return files[0];
        }
        internal static string CurrentSave(){
            object value;
            const string denied="无法核对当前 Steam 账号，请使用桌面工具手选存档预览。";
            try{value=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess","ActiveUser",0) ?? 0;}
            catch(System.Security.SecurityException){throw new IOException(denied);}
            catch(UnauthorizedAccessException){throw new IOException(denied);}
            if(!(value is int))throw new IOException(denied);
            return Save(Home(),unchecked((uint)(int)value));
        }
        static IEnumerable<string> Values(string file,string key){
            if(!File.Exists(file) || new FileInfo(file).Length>4194304)yield break;
            var rowPattern=new Regex("^\\s*\"(?:"+key+")\"\\s+\"([^\"]+)\"",RegexOptions.IgnoreCase);
            foreach(var line in File.ReadLines(file)){
                var m=rowPattern.Match(line);
                if(m.Success)yield return m.Groups[1].Value.Replace(@"\\",@"\");
            }
        }
        // The Steam client owns userdata. Secondary library folders only locate the executable.
        internal static string Game(string steam){
            if(string.IsNullOrWhiteSpace(steam))return "";
            var candidates=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase){steam};
            foreach(var file in new[]{@"steamapps\libraryfolders.vdf",@"config\libraryfolders.vdf"}){
                foreach(var raw in Values(Path.Combine(steam,file),"path|[0-9]+")){
                    if(Regex.IsMatch(raw,@"^[a-zA-Z]:[\\/]") && raw.IndexOfAny(Path.GetInvalidPathChars())<0)roots.Add(raw);
                }
            }
            foreach(string library in roots){
                string games=Path.Combine(library,"steamapps");
                var dirs=Values(Path.Combine(games,"appmanifest_582010.acf"),"installdir").Concat(new[]{"Monster Hunter World"});
                foreach(string dir in dirs){
                    if(dir.Length==0 || dir=="." || dir==".." || dir.IndexOfAny(Path.GetInvalidFileNameChars())>=0)continue;
                    var target=Path.Combine(games,"common",dir);
                    if(File.Exists(Path.Combine(target,"MonsterHunterWorld.exe")))candidates.Add(Path.GetFullPath(target));
                }
            }
            return candidates.Count==1?candidates.Single():"";
        }
    }
}
