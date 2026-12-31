using OpenCvSharp;
namespace GuideRunner;

// The WebView sends the top of the video at a fixed width, preserving its aspect ratio.
// Only the normalized result is retained. Coordinates are relative to the entire video.
internal static class VideoMapDetector {
    public static double[]? Detect(byte[] jpeg,int height,int game,bool insetOnly=false){
        if(game==Profile.PlayerOnly||height is <180 or >1000)return null;
        using var image=Cv2.ImDecode(jpeg,ImreadModes.Color);
        if(image.Width!=800||image.Height>height||image.Height<100)return null;
        double best=0;
        double[]? crop=null;
        int width=image.Width,corner=width*44/100;
        int min=Math.Max(19,(int)(height*.055)),max=Math.Min(corner/2,(int)(height*.34));
        if(max<=min)return null;
        foreach(int left in new[]{0,width-corner}){
            using var roi=new Mat(image,new OpenCvSharp.Rect(left,0,corner,image.Height));
            using var gray=new Mat();
            using var edges=new Mat();
            Cv2.CvtColor(roi,gray,ColorConversionCodes.BGR2GRAY);
            Cv2.GaussianBlur(gray,gray,new OpenCvSharp.Size(3,3),.8);
            // Some guides replace the circular border with four outlined compass
            // labels. The four labels give the radius even on a soft, borderless inset.
            if(CompassInset(roi,gray,Math.Max(min,height/7),max,game) is {} inset&&105+Math.Min(28,inset.Radius*.24)>best){
                double side=Math.Ceiling(inset.Radius*2.17);
                double cx=inset.Center.X+left,cy=inset.Center.Y;
                // An editor's corner overlay often clips part of the top label.
                // Keep the entire circle even when the marker is slightly off center.
                double margin=Math.Max(Math.Min(cx,width-cx),cy);
                if(margin<inset.Radius*(game==Profile.Endfield?1.22:1.16))side=Math.Max(side,Math.Ceiling(margin*2.04));
                best=105+Math.Min(28,inset.Radius*.24);
                crop=[Math.Clamp(cx-side/2,0,width-side)/width,Math.Clamp(cy-side/2,0,height-side)/height,side/width,side/height];
            }
            if(insetOnly)continue;
            Cv2.Canny(gray,edges,40,100);
            var circles=Cv2.HoughCircles(gray,HoughModes.GradientAlt,1.5,12,200,.65,min,max);
            foreach(var ring in circles.Take(24)){
                double x=ring.Center.X,y=ring.Center.Y,r=ring.Radius;
                if(x-r < -5||y-r < -5||x+r>corner+4||y+r>roi.Height+4||y>height*.43)continue;
                // Score peripheral arcs, not just the number of edges in a busy scene.
                int hits=0,quarters=0;
                for(int q=0;q<4;q++){
                    int count=0;
                    for(int i=0;i<24;i++){
                        double angle=(q*24+i)*Math.PI/48;
                        double dx=Math.Cos(angle),dy=Math.Sin(angle);
                        for(int d=-2;d<=2;d++){
                            int px=(int)Math.Round(x+dx*(r+d)),py=(int)Math.Round(y+dy*(r+d));
                            if(px>=0&&py>=0&&px<corner&&py<roi.Height&&edges.At<byte>(py,px)!=0){count++;break;}
                        }
                    }
                    hits+=count;
                    if(count>=12)quarters++;
                }
                if(hits<69||quarters<4||!Marker(roi,x,y,r,game))continue;
                bool expected=(left!=0)==(game==Profile.Zen);
                // On footage with the native HUD, small party/skill icons elsewhere
                // in the corner can also form perfect circles.
                if((game is Profile.Promilia or Profile.Endfield)&&r<height*.115){
                    var preset=Profile.DefaultMap(game);
                    if(!expected||Math.Abs(x-preset[0]*width)>r*.44||Math.Abs(y-preset[1]*height)>r*.44)continue;
                    if(Math.Abs(x-preset[0]*width)<r*.21&&Math.Abs(y-preset[1]*height)<r*.21&&
                        Math.Abs(800d/height-16d/9)<.03&&Math.Abs(r-preset[2]*400)<r*.21){
                        x=preset[0]*width;y=preset[1]*height;r=preset[2]*400;
                    }
                }
                double score=hits+(expected?10:0)+Math.Min(28,r*.24);
                if(score<=best)continue;
                best=score;
                double side=Math.Min(Math.Ceiling(r*2.10+2),Math.Min(width,height));
                crop=[Math.Clamp(x+left-side/2,0,width-side)/width,Math.Clamp(y-side/2,0,height-side)/height,side/width,side/height];
            }
        }
        return crop;
    }
    static CircleSegment? CompassInset(Mat image,Mat gray,int min,int max,int game){
        using var markers=new Mat();
        // Endfield guides can show a white arrow with a thin yellow outline.
        // Keep the cyan search separate so adjacent scenery cannot merge the two.
        if(game==Profile.Endfield){
            Cv2.InRange(image,Scalar.All(190),Scalar.All(255),markers);
            if(FindCompass(image,gray,markers,min,max,game) is {} inset)return inset;
        }
        if(game is Profile.Zen or Profile.Promilia or Profile.Silver)
            Cv2.InRange(image,new Scalar(0,115,180),new Scalar(115,255,255),markers);
        else Cv2.InRange(image,new Scalar(176,140,0),new Scalar(255,255,103),markers);
        return FindCompass(image,gray,markers,min,max,game);
    }
    static CircleSegment? FindCompass(Mat image,Mat gray,Mat markers,int min,int max,int game){
        Cv2.FindContours(markers,out OpenCvSharp.Point[][] blobs,out _,RetrievalModes.External,ContourApproximationModes.ApproxSimple);
        bool Label(int x,int y,int extent){
            int dark=0,light=0;
            for(int j=Math.Max(y-extent,0);j<=Math.Min(y+extent,gray.Height-1);j++)
            for(int i=Math.Max(x-extent,0);i<=Math.Min(x+extent,gray.Width-1);i++){
                byte v=gray.At<byte>(j,i);
                // JPEG and two canvas resizes soften black outlines.
                if(v<(game is Profile.Rail or Profile.Endfield?68:42))dark++;
                if(v>(game==Profile.Endfield?162:177))light++;
            }
            return dark>extent*extent*.45&&light>extent*extent*.19;
        }
        foreach(var box in blobs.Select(Cv2.BoundingRect).Where(b=>b.Width>=7&&b.Height>=7&&b.Width<=50&&b.Height<=50)
                 .Where(b=>game!=Profile.Endfield||b.X+b.Width/2>=min-3&&b.Y+b.Height/2>=min-3)
                 .OrderByDescending(b=>b.Width*b.Height).Take(8)){
            int x=box.X+box.Width/2,y=box.Y+box.Height/2;
            int limit=Math.Min(max,Math.Min(Math.Min(x,y),Math.Min(image.Width-x,image.Height-y)))+3;
            int outer=0,inner=0;
            for(int r=limit;r>=Math.Max(min,box.Width*3);r-=3){
                int e=Math.Max(5,r/8);
                if(Label(x-r,y,e)&&Label(x+r,y,e)&&Label(x,y-r,e)&&Label(x,y+r,e)&&Marker(image,x,y,r,game)){
                    if(game!=Profile.Endfield)return new(new Point2f(x,y),r);
                    // Center the radius on the labels instead of their outer edges.
                    if(outer==0)outer=r;
                    inner=r;
                }else if(outer!=0)break;
            }
            if(outer!=0)return new(new Point2f(x,y),(outer+inner)/2f);
        }
        return null;
    }
    static bool Marker(Mat image,double cx,double cy,double radius,int game){
        int n=0,hit=0,lo=255,hi=0;
        int half=Math.Max(4,(int)(radius*.17));
        for(int y=(int)cy-half;y<=(int)cy+half;y++)
        for(int x=(int)cx-half;x<=(int)cx+half;x++){
            Vec3b p=image.At<Vec3b>(y,x);
            int b=p.Item0,g=p.Item1,r=p.Item2;
            lo=Math.Min(lo,(r+g+b)/3);hi=Math.Max(hi,(r+g+b)/3);
            bool cyan=b>155&&g>118&&b-r>55&&g-r>35;
            bool gold=r>177&&g>114&&r-b>42;
            bool white=Math.Min(r,Math.Min(g,b))>184;
            if(game switch{
                0=>cyan,Profile.Zen=>gold,Profile.Silver=>gold||white,
                _=>white||cyan||gold
            })hit++;
            n++;
        }
        return hit>=n*.035&&hit<=n*.70&&hi-lo>=55;
    }
    public static bool Consistent(double[]? first,double[] second)=>
        first!=null&&Math.Abs(first[2]-second[2])<second[2]*.08&&
        Math.Abs(first[0]+first[2]/2-second[0]-second[2]/2)<second[2]*.045&&
        Math.Abs(first[1]+first[3]/2-second[1]-second[3]/2)<second[3]*.045;
}
