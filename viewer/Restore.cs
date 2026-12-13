using static KitLink.Book;
using static KitLink.Recovery;
namespace KitLink;

// Only in the two out-of-game tools and tests. Never included in the SPL plugin.
internal static class DesktopRecovery
{
    internal static Record CaptureRole(History db,Snapshot snap,string title)=>
        Exclusive(()=>RoleRecovery.Capture(db,snap,title));
    static void ValidateReadable(string file,string digest){
        for(int i=0;i<3;i++){
            try{
                var s=Snapshot.Load(file,i);
                Require(s.Digest==digest,"备份已变化。");return;
            }catch(InvalidDataException)when(i<2){}
        }
        throw new InvalidDataException("备份中没有可读取的角色。");
    }
    // Replace on the same volume and retain the exact displaced bytes until verification succeeds.
    internal static void Restore(History db,Record selected,string target,string expected,Func<bool> idle,int? slot=null)=>Exclusive(()=>{
        Require(!selected.Single || slot==selected.Slot,"单角色备份不能覆盖整档。");
        Require(idle(),"请先退出怪猎世界和 Steam，再恢复存档。");
        Bound(db,selected,target);
        string file=db.FileOf(db.Check(selected));
        Require(Signature(target)==expected,"当前存档已变化，已停止。");
        Require(expected!=selected.Id,"当前已经是这份存档。");
        using var source=HoldBackup(db,selected,target);
        byte[]? merged=slot is int k?RoleRecovery.Prepare(db,selected,target,expected,k).Merged:null;
        if(merged==null)ValidateReadable(file,selected.Id);
        string wanted=merged==null?selected.Id:Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(merged));
        Require(wanted!=expected,"当前已是所选版本。");
        var old=new Snapshot(target,0,expected,new Hunter());
        var saved=db.Capture(old,"恢复前 · "+DateTime.Now.ToString("yyyy-MM-dd HH:mm"),()=>true);
        using var held=HoldBackup(db,saved,target);
        string temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        string displaced=temp+".prev";
        try{
            using(var copy=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                if(merged!=null)copy.Write(merged);
                else{using var input=File.OpenRead(file);input.CopyTo(copy);}
                copy.Flush(true);
            }
            Require(Signature(temp)==wanted,"临时文件校验失败。");
            Bound(db,selected,target);
            db.Check(selected);
            old.CheckFile();
            Require(idle(),"游戏或 Steam 已启动，恢复已取消。");
            File.Replace(temp,target,displaced);
            try{
                Require(Signature(displaced)==expected && Signature(target)==wanted,"替换期间文件发生变化。");
                Require(idle(),"恢复期间检测到游戏或 Steam 启动。");
                if(slot is int restored)Require(Snapshot.Load(target,restored).Digest==wanted,"角色回读失败。");
                else ValidateReadable(target,wanted);
            }catch(Exception ex){
                if(File.Exists(displaced) && Signature(target)==wanted){
                    File.Replace(displaced,target,null);
                    throw new InvalidDataException("恢复未通过复核，已撤回本次替换。",ex);
                }
                throw new IOException("文件已被其他程序改动，请核对恢复前备份和 "+displaced,ex);
            }
            // Failure to remove the extra copy is not a reason to repeat the replacement.
            try{File.Delete(displaced);}catch(IOException){}catch(UnauthorizedAccessException){}
        }finally{if(File.Exists(temp))File.Delete(temp);}
        return true;
    });
}
