using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Nuonuo
{
    // The interior of the bezel is a hole in the desktop version. The
    // little free-play monitor uses the same shell around a video or animated light.
    static class DeskArt
    {
        static Color Hex(int rgb) { return Color.FromArgb(255,Color.FromArgb(rgb)); }
        internal static void Star(Graphics g,float x,float y,float r)
        {
            var points=new PointF[10];
            for (int i=0;i<10;i++)
            {
                double a=Math.PI*(i*.2-.5);
                float k=r*(i%2==0 ? .88f : .51f);
                points[i]=new PointF(x+k*(float)Math.Cos(a),y+k*(float)Math.Sin(a));
            }
            using (var gold=new LinearGradientBrush(new PointF(x,y-r),new PointF(x,y+r),Hex(0xfff8c7),Hex(0xffbf4e)))
            using (var seam=new Pen(Hex(0xe1a04e),Math.Max(1,r*.28f)))
            {
                seam.LineJoin=LineJoin.Round;
                g.DrawPolygon(seam,points);
                g.FillPolygon(gold,points);
                seam.Color=Hex(0xffda75);
                seam.Width=Math.Max(1,r*.16f);
                g.DrawPolygon(seam,points);
            }
        }

        // The 1536 x 1024 plush frame has a window from (112,112) to (1424,701).
        // Repeat short runs of embroidery. Keep the corners, star and stand intact.
        static readonly Lazy<Bitmap> plush=new Lazy<Bitmap>(()=>Clip.Render("television",1536,true));
        internal static int Foot(int edge) { return (307*edge+48)/96; }

        static void Tile(Graphics g,Rectangle src,Rectangle dst,bool across)
        {
            int length=across ? dst.Width : dst.Height;
            int pitch=across ? src.Width*dst.Height/src.Height : src.Height*dst.Width/src.Width;
            int n=Math.Max(1,(int)Math.Round((double)length/Math.Max(1,pitch)));
            for (int i=0;i<n;i++)
            {
                int a=length*i/n,d=length*(i+1)/n-a;
                var piece=across ? new Rectangle(dst.X+a,dst.Y,d,dst.Height) :
                    new Rectangle(dst.X,dst.Y+a,dst.Width,d);
                if (piece.Width>0 && piece.Height>0) g.DrawImage(plush.Value,piece,src,GraphicsUnit.Pixel);
            }
        }

        static void Band(Graphics g,Size size,int b,int part)
        {
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            int w=size.Width+2*b;
            if (part>=2)
            {
                Tile(g,new Rectangle(part==2?16:1424,112,96,589),new Rectangle(0,0,b,size.Height),false);
                return;
            }
            int h=part==0 ? b : Foot(b);
            int top=part==0 ? 16 : 701, rows=part==0 ? 96 : 307;
            int cap=Math.Min((int)Math.Round(2.5*b),w/4);
            int mid=part==0 ? 0 : Math.Min((int)Math.Round(6.5*b),w-2*cap);
            int center=(w-mid)/2;
            g.DrawImage(plush.Value,new Rectangle(0,0,cap,h),new Rectangle(16,top,240,rows),GraphicsUnit.Pixel);
            g.DrawImage(plush.Value,new Rectangle(w-cap,0,cap,h),new Rectangle(1280,top,240,rows),GraphicsUnit.Pixel);
            if (part==0)
                Tile(g,new Rectangle(256,16,1024,96),new Rectangle(cap,0,w-2*cap,h),true);
            else
            {
                Tile(g,new Rectangle(256,701,200,307),new Rectangle(cap,0,center-cap,h),true);
                g.DrawImage(plush.Value,new Rectangle(center,0,mid,h),new Rectangle(456,701,624,307),GraphicsUnit.Pixel);
                Tile(g,new Rectangle(1080,701,200,307),new Rectangle(center+mid,0,w-cap-center-mid,h),true);
            }
        }

        internal static Rectangle Strip(Size s,int b,int part)
        {
            switch(part)
            {
                case 0: return new Rectangle(-b,-b,s.Width+2*b,b);
                case 1: return new Rectangle(-b,s.Height,s.Width+2*b,Foot(b));
                case 2: return new Rectangle(-b,0,b,s.Height);
                default: return new Rectangle(s.Width,0,b,s.Height);
            }
        }

        internal static Bitmap Frame(Size screen,int edge,int part)
        {
            var r=Strip(screen,edge,part);
            var frame=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppPArgb);
            using (var g=Graphics.FromImage(frame)) Band(g,screen,edge,part);
            return frame;
        }

        static int MiniEdge(int height) { return Math.Max(5,height/12); }
        internal static Rectangle ScreenRect(int height)
        {
            int b=MiniEdge(height),w=(int)(height*1.16);
            return new Rectangle(b,b,w,(int)(w*.5625));
        }

        internal static Size MiniSize(int height)
        {
            var screen=ScreenRect(height);
            return new Size(screen.Right+screen.Left,screen.Bottom+Foot(screen.Top));
        }

        internal static Rectangle FitVideo(Size picture,Rectangle screen)
        {
            double scale=Math.Min((double)screen.Width/picture.Width,(double)screen.Height/picture.Height);
            int w=Math.Max(1,(int)Math.Round(picture.Width*scale));
            int h=Math.Max(1,(int)Math.Round(picture.Height*scale));
            return new Rectangle(screen.Left+(screen.Width-w)/2,screen.Top+(screen.Height-h)/2,w,h);
        }

        internal static void DrawVideo(Bitmap tv,int height,Bitmap picture)
        {
            var screen=ScreenRect(height);
            using(var g=Graphics.FromImage(tv))
            {
                g.SetClip(screen);
                g.FillRectangle(Brushes.Black,screen);
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(picture,FitVideo(picture.Size,screen),0,0,picture.Width,picture.Height,GraphicsUnit.Pixel);
            }
        }

        internal static Bitmap Monitor(int height,int phase)
        {
            var screen=ScreenRect(height);
            int b=screen.Left,w=screen.Width,h=screen.Height;
            var dimensions=MiniSize(height);
            var frame=new Bitmap(dimensions.Width,dimensions.Height,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(frame))
            {
                for(int i=0;i<4;i++)
                {
                    var strip=Strip(new Size(w,h),b,i);
                    g.ResetTransform();
                    g.TranslateTransform(b+strip.X,b+strip.Y);
                    Band(g,new Size(w,h),b,i);
                }
                g.ResetTransform();
                g.TranslateTransform(b,b);
                g.PixelOffsetMode=PixelOffsetMode.Default;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                double t=phase*Math.PI/6;
                int light=(int)(15*Math.Sin(t));
                using(var sky=new LinearGradientBrush(new Rectangle(0,0,w,h),
                    Color.FromArgb(67+light,83+light,170+light),Color.FromArgb(255,174-light,205),65f))
                    g.FillRectangle(sky,0,0,w,h);
                g.SetClip(new Rectangle(0,0,w,h));
                for(int row=0;row<3;row++)
                {
                    var p=new PointF[33];
                    for (int i=0;i<=32;i++)
                        p[i]=new PointF(w*i/32f,h*(.57f+.13f*row+.11f*(float)Math.Sin(t+i*.21+row*1.7)));
                    using (var path=new GraphicsPath())
                    using (var wave=new LinearGradientBrush(new Point(0,0),new Point(w,h),
                        Color.FromArgb(180,133,233,244),Color.FromArgb(135,237,210,255)))
                    {
                        path.AddCurve(p);
                        path.AddLine(w,h,0,h);
                        path.CloseFigure();
                        g.FillPath(wave,path);
                    }
                }
                for (int i=0;i<24;i++)
                {
                    float x=w*((i*47+8)%100)/100f,y=h*((i*29+11)%73)/100f;
                    float size=h*(.012f+.011f*(float)Math.Sin(t+i*1.2));
                    g.FillEllipse(Brushes.White,x-size,y-size,2*size,2*size);
                    if (i%4==1)
                    {
                        g.DrawLine(Pens.White,x-size*2,y,x+size*2,y);
                        g.DrawLine(Pens.White,x,y-size*2,x,y+size*2);
                    }
                }
                Star(g,w*.42f,h*(.41f+.04f*(float)Math.Sin(t)),h*.20f);
            }
            return frame;
        }
    }

    // These windows display artwork only. Even opaque pixels pass input
    // straight to the underlying application, including its resize handles.
    sealed class Decoration : LayeredWindow
    {
        protected override CreateParams CreateParams
        {
            get { var p=base.CreateParams; p.ExStyle|=0x20; return p; }
        }

        internal void Present(Bitmap image,Point at)
        {
            if (image!=null) PaintFrame(image,at);
            else if (Location!=at) Location=at;
            if (!Visible) Show();
        }
    }
}
