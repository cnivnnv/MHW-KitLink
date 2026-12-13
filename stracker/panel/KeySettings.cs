using KitLink;
using System.Text;

internal sealed class KeySettings:Board
{
    static string FileName=>Path.Combine(History.Folder,"Stracker.key");
    internal static string KeyName(){
        try{
            if(new FileInfo(FileName).Length<=3){
                string s=File.ReadAllText(FileName,Encoding.ASCII);
                if(Enumerable.Range(1,12).Any(i=>s=="F"+i))return s;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return "F9";
    }
    internal static void Store(string path,string value){
        Book.Require(Enumerable.Range(1,12).Any(i=>value=="F"+i),"请选择 F1 至 F12。");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(temp,value,Encoding.ASCII);
            File.Move(temp,path,true);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal KeySettings():base("KitLink   /   快捷键",526,246){
        L("打开配装面板",25,15,254,40,Gold,20);
        var list=Add(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,BackColor=PanelColor,ForeColor=Pale,FlatStyle=FlatStyle.Flat,Font=Face(17)},333,21,155,35);
        for(int i=1;i<=12;i++)list.Items.Add("F"+i);
        list.SelectedItem=KeyName();
        L("只改变 KitLink 的快捷键。游戏在前台时生效。",25,72,470,33,Pale);
        L("请避开其他模组和截图键。笔记本可能需要同时按 Fn。",25,108,478,37,Dim);
        B("默认 F9",25,177,124,()=>list.SelectedItem="F9");
        B("保存",330,177,158,()=>{Store(FileName,list.Text);Close();},true);
    }
}
