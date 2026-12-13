internal class Board:Form
{
    protected static readonly Color Ink=Color.FromArgb(14,17,23),PanelColor=Color.FromArgb(30,43,56),
        Pale=Color.FromArgb(232,235,241),Gold=Color.FromArgb(101,211,234),Mint=Color.FromArgb(160,226,129),
        Alert=Color.FromArgb(249,185,115),Dim=Color.FromArgb(179,190,201);
    protected static Font Face(float n,bool bold=false)=>new("Microsoft YaHei UI",n,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
    protected Board(string title,int w,int h){
        Text=title;StartPosition=FormStartPosition.CenterParent;BackColor=Ink;ForeColor=Pale;Font=Face(15);
        AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new(96,96);
        ClientSize=new Size(w,h);AutoScroll=true;AutoScrollMinSize=ClientSize;DoubleBuffered=true;
        Shown+=(_,_)=>{var area=Screen.FromControl(this).WorkingArea;
            if(Width>area.Width || Height>area.Height){Width=Math.Min(Width,area.Width);Height=Math.Min(Height,area.Height);CenterToScreen();}};
    }
    protected T Add<T>(T c,int x,int y,int w,int h)where T:Control{
        c.SetBounds(x,y,w,h);Controls.Add(c);return c;
    }
    protected Label L(string t,int x,int y,int w,int h,Color c,float px=15)=>Add(new Label{Text=t,ForeColor=c,
        AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Font=Face(px,px>=18)},x,y,w,h);
    protected Button B(string t,int x,int y,int w,Action click,bool primary=false,int height=35){
        var b=Add(new Button{Text=t,Cursor=Cursors.Hand,FlatStyle=FlatStyle.Flat,BackColor=primary?Gold:PanelColor,
            ForeColor=primary?Ink:Pale,AutoEllipsis=true,UseMnemonic=false,Font=Face(14,primary)},x,y,w,height);
        b.FlatAppearance.BorderSize=0;
        b.Click+=(_,_)=>{try{click();}catch(Exception ex){MessageBox.Show(this,ex.Message,"KitLink",MessageBoxButtons.OK,MessageBoxIcon.Information);}};
        return b;
    }
}
