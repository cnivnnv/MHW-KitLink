using KitLink;
using static KitLink.Book;
using System.Runtime.Versioning;

[SupportedOSPlatform("windows")]
internal static class LocationTests
{
    public static void Run(){
        string primary=Path.GetTempPath(),secondary=Environment.GetEnvironmentVariable("KITLINK_TEST_LIBRARY_BASE")??primary;
        Case(primary,secondary);
        if(Path.GetPathRoot(primary)!=Path.GetPathRoot(secondary))Case(secondary,primary);
    }
    static void Case(string primary,string secondary){
        string id="KitLink-"+Guid.NewGuid().ToString("N");
        string home=Path.Combine(primary,id+" Steam 客户端");
        string library=Path.Combine(secondary,id+" 游戏库");
        var files=new List<string>();
        var directories=new HashSet<string>();
        string Put(string parent,string suffix,string text=""){
            string file=Path.GetFullPath(Path.Combine(parent,suffix));
            for(var d=new DirectoryInfo(Path.GetDirectoryName(file)!);d!=null && !d.Exists;d=d.Parent)directories.Add(d.FullName);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            using var stream=File.Open(file,FileMode.CreateNew,FileAccess.Write);
            files.Add(file);
            stream.Write(System.Text.Encoding.UTF8.GetBytes(text));
            return file;
        }
        static void Blocked(Action read){
            try{read();}catch(IOException){return;}
            throw new InvalidDataException("ambiguous or wrong account accepted");
        }
        try{
            Blocked(()=>SteamFolders.Save(home,0));
            var first=Put(home,@"userdata\1234\582010\remote\SAVEDATA1000");
            Put(home,@"userdata\not-a-user\582010\remote\SAVEDATA1000");
            Put(home,@"userdata\0\582010\remote\SAVEDATA1000");
            Require(SteamFolders.Save(home,0)==first,"unique local save");
            Blocked(()=>SteamFolders.Save(home,42));
            var next=Put(home,@"userdata\5678\582010\remote\SAVEDATA1000");
            Blocked(()=>SteamFolders.Save(home,0));
            Require(SteamFolders.Save(home,5678u)==next && SteamFolders.Save(home,1234)==first,"account choice");
            Put(home,@"steamapps\libraryfolders.vdf","\"libraryfolders\"\n{\n\"1\"\n{\n\t\"path\"\t\""+library.Replace(@"\",@"\\")+"\"\n}\n}");
            Put(library,@"steamapps\appmanifest_582010.acf","\"AppState\"\n{\n\"installdir\" \"测试 World\"\n}");
            var game=Put(library,@"steamapps\common\测试 World\MonsterHunterWorld.exe");
            Require(SteamFolders.Game(home)==Path.GetDirectoryName(game),"secondary Steam library");
            Put(home,@"steamapps\common\Monster Hunter World\MonsterHunterWorld.exe");
            Require(SteamFolders.Game(home)=="","multiple game copies");
            Console.WriteLine($"paths PASS: userdata {Path.GetPathRoot(home)}, game {Path.GetPathRoot(library)}, Unicode and spaces, 2 accounts, missing/ambiguous accounts, multiple libraries");
        }finally{
            foreach(string file in files)File.Delete(file);
            foreach(string dir in directories.OrderByDescending(d=>d.Length))Directory.Delete(dir);
        }
    }
}
