using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using KitLink;

internal record Line(Rectangle Area,string Text,float Confidence);
internal sealed class Recognition : IDisposable
{
    readonly InferenceSession detector,reader;
    readonly string[] alphabet;
    static InferenceSession Open(string name,string digest){
        string file=Path.Combine(AppContext.BaseDirectory,"ocr",name+".onnx");
        using var f=File.OpenRead(file);
        Book.Require(Convert.ToHexString(SHA256.HashData(f))==digest,"识别模型校验失败，请重新解压完整工具包。");
        using var settings=new SessionOptions{IntraOpNumThreads=Math.Min(4,Environment.ProcessorCount),InterOpNumThreads=1,EnableMemoryPattern=false};
        return new InferenceSession(file,settings);
    }
    public Recognition(){
        detector=Open("det","4D97C44A20D30A81AAD087D6A396B08F786C4635742AFC391F6621F5C6AE78AE");
        try{
            reader=Open("rec","5825FC7EBF84AE7A412BE049820B4D86D77620F204A041697B0494669B1742C5");
            alphabet=["",..reader.ModelMetadata.CustomMetadataMap["character"].TrimEnd('\n','\r').Split('\n')," "];
        }catch{detector.Dispose();reader?.Dispose();throw;}
    }
    public void Dispose(){reader.Dispose();detector.Dispose();}
    static DenseTensor<float> Pixels(Bitmap original,Rectangle source,int w,int h,bool detect){
        using var image=new Bitmap(w,h,PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(image)){
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.DrawImage(original,new Rectangle(0,0,w,h),source,GraphicsUnit.Pixel);
        }
        var data=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
        byte[] pixels=new byte[data.Stride*h];
        try{Marshal.Copy(data.Scan0,pixels,0,pixels.Length);}finally{image.UnlockBits(data);}
        int size=w*h;
        float[] input=new float[size*3];
        float[] means=detect?[.485f,.456f,.406f]:[.5f,.5f,.5f];
        float[] sd=detect?[.229f,.224f,.225f]:[.5f,.5f,.5f];
        for(int c=0;c<3;c++){
            int at=c*size;
            for(int y=0;y<h;y++){
                int p=y*data.Stride+c;
                for(int x=0;x<w;x++,p+=3)input[at++]=(pixels[p]/255f-means[c])/sd[c];
            }
        }
        return new DenseTensor<float>(input,[1,3,h,w]);
    }
    static IDisposableReadOnlyCollection<DisposableNamedOnnxValue> Run(InferenceSession model,DenseTensor<float> input)
        => model.Run(new[]{NamedOnnxValue.CreateFromTensor(model.InputMetadata.Keys.Single(),input)});
    // Horizontal text only. Group the detector's text pixels and restore the edges around each line.
    static IEnumerable<Rectangle> Boxes(float[] map,int w,int h,Size original){
        var queue=new int[map.Length];
        for(int p=0;p<map.Length;p++){
            if(map[p]<.27f)continue;
            int left=w,right=0,top=h,bottom=0,count=1;
            float score=map[p];map[p]=0;queue[0]=p;
            for(int j=0;j<count;j++){
                int x=queue[j]%w,y=queue[j]/w;
                left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);
                for(int v=Math.Max(0,y-1);v<=Math.Min(h-1,y+1);v++)
                for(int u=Math.Max(0,x-1);u<=Math.Min(w-1,x+1);u++){
                    int t=v*w+u;
                    if(map[t]<.27f)continue;
                    queue[count++]=t;score+=map[t];map[t]=0;
                }
            }
            int a=right-left+1,b=bottom-top+1;
            if(count<14 || b<3 || a<6 || score/count<.46 || b>1.7*a)continue;
            float pad=.82f*a*b/(a+b);
            int X(float x)=>Math.Clamp((int)Math.Round(x*original.Width/w),0,original.Width);
            int Y(float y)=>Math.Clamp((int)Math.Round(y*original.Height/h),0,original.Height);
            var box=Rectangle.FromLTRB(X(left-pad),Y(top-pad),X(right+1+pad),Y(bottom+1+pad));
            if(box.Width>=6 && box.Height>=5)yield return box;
        }
    }
    Line Read(Bitmap bmp,Rectangle region){
        int width=Math.Clamp((int)Math.Ceiling(48d*region.Width/region.Height),32,1152);
        using var values=Run(reader,Pixels(bmp,region,width,48,false));
        var logits=(DenseTensor<float>)values.First().AsTensor<float>();
        var data=logits.Buffer.Span;
        int n=logits.Dimensions[^1];
        Book.Require(n==alphabet.Length || n==alphabet.Length-1,$"字典与模型不一致（{n} / {alphabet.Length}）。");
        int last=-1,chars=0;
        float score=0;
        var text=new System.Text.StringBuilder();
        for(int i=0;i<data.Length;i+=n){
            int best=0;
            for(int j=1;j<n;j++)if(data[i+j]>data[i+best])best=j;
            if(best>0 && last!=best){
                text.Append(alphabet[best]);score+=data[i+best];chars++;
            }
            last=best;
        }
        return new(region,text.ToString().Trim(),score/Math.Max(1,chars));
    }
    public List<Line> Scan(Bitmap bmp, CancellationToken token=default){
        double factor=Math.Min(2.0,1664d/Math.Max(bmp.Width,bmp.Height));
        int Fit(int n)=>Math.Clamp((int)Math.Round(n*factor/32)*32,32,1664);
        int w=Fit(bmp.Width),h=Fit(bmp.Height);
        using var result=Run(detector,Pixels(bmp,new(Point.Empty,bmp.Size),w,h,true));
        var output=result.First().AsTensor<float>();
        Book.Require(output.Length==w*h,"不支持的文字检测尺寸。");
        var boxes=Boxes(output.ToArray(),w,h,bmp.Size).OrderBy(r=>r.Top+r.Height/2).ThenBy(r=>r.Left).Take(151).ToList();
        Book.Require(boxes.Count<=150,"文字太多，请框选配装区域后再识别。");
        if(boxes.Count==0 && bmp.Width>bmp.Height*2)boxes.Add(new(Point.Empty,bmp.Size));
        var lines=new List<Line>();
        foreach(var box in boxes){
            token.ThrowIfCancellationRequested();
            var item=Read(bmp,box);
            if(item.Text.Length>0 && item.Confidence>.24f)lines.Add(item);
        }
        return lines;
    }
}
