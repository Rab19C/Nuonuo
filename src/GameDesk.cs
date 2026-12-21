using System;
using System.Drawing;

namespace Nuonuo
{
    sealed class DeskLayout
    {
        public int Height,Edge;
        public Point Seat,Dish,Tower;
        public bool Fits;

        public Point Monitor;
        public static int EdgeFor(int h) { return Math.Max(14,Math.Min(32,h/9)); }
        public static int Gap(int h) { return Math.Max(3,h/25); }
        public static int Inset(int h) { return Math.Max(3,h/18); }

        // The console stays on the left and the pet hugs the right bezel.
        // If a side touches the edge of the desktop, try the lower corners.
        public static DeskLayout ForWindow(Rectangle app,Rectangle area,int wanted)
        {
            int b=EdgeFor(wanted),baseY=app.Bottom+DeskArt.Foot(b);
            var desk=new DeskLayout { Edge=b };
            for(int h=Math.Min(wanted,area.Height);h>=Preferences.Minimum;h--)
            {
                int cw=TowerWidth(h),ch=TowerHeight(h),pad=Inset(h);
                int half=(int)Math.Ceiling(h*.45);
                int tx=app.Left-b-Gap(h)-cw;
                int x=app.Right+half;
                int bottom=Math.Max(area.Top+h-pad,baseY);
                int under=app.Bottom+2*b+Gap(h);
                if (tx<area.Left) bottom=Math.Max(bottom,under+ch);
                if (x+half>area.Right) bottom=Math.Max(bottom,under+h-pad);
                if (bottom>area.Bottom-pad && (tx<area.Left || x+half>area.Right)) continue;
                bottom=Math.Min(bottom,area.Bottom-pad);
                tx=Math.Max(area.Left,tx);
                x=Math.Min(x,area.Right-half);
                if (x-half<tx+cw+Gap(h) || x<app.Left+app.Width/2 || tx+cw>app.Left+app.Width/2) continue;
                var seat=new Rectangle(x-half,bottom+pad-h,half*2,h);
                var tower=new Rectangle(tx,bottom-ch,cw,ch);
                if (!area.Contains(seat) || !area.Contains(tower) || seat.IntersectsWith(app) || tower.IntersectsWith(app)) continue;

                int d=Dining.DishWidth(area,h),dy=bottom+pad;
                int dx=x+half+Gap(h)+d/2;
                if (dx+(d+1)/2>area.Right)
                {
                    dx=area.Right-(d+1)/2;
                    dy=seat.Top-Gap(h);
                    if (dy-d<area.Top || dx-d/2<app.Right && dy>app.Top)
                    {
                        dy=seat.Bottom+d+Gap(h);
                        if (dy>area.Bottom || dx-d/2<app.Right && dy-d<app.Bottom)
                        {
                            dx=area.Left+d/2;
                            dy=tower.Top-Gap(h);
                            if (dy-d<area.Top || dx+(d+1)/2>app.Left && dy>app.Top) continue;
                        }
                    }
                }
                desk.Fits=true;
                desk.Height=h;
                desk.Seat=new Point(x,bottom+pad);
                desk.Tower=tower.Location;
                desk.Dish=new Point(dx,dy);
                break;
            }
            return desk;
        }

        public static DeskLayout ForPlay(Point feet,int height,Rectangle area)
        {
            int h=Math.Min(420,Math.Min(height,area.Height*9/10));
            int half=(int)Math.Ceiling(height*.45),overhang=(int)(height*.32);
            for(;h>=48;h--)
            {
                Size tv=DeskArt.MiniSize(h);
                int total=TowerWidth(h)+Gap(h)+tv.Width;
                if (total+overhang+half>area.Width) continue;
                int x=Math.Max(area.Left+total+overhang,Math.Min(feet.X,area.Right-half));
                int y=Math.Max(area.Top+Math.Max(height,tv.Height+Inset(height)),Math.Min(area.Bottom,feet.Y));
                int bottom=y-Inset(height);
                return new DeskLayout { Fits=true,Height=h,Seat=new Point(x,y),
                    Monitor=new Point(x-overhang-tv.Width,bottom-tv.Height),
                    Tower=new Point(x-overhang-total,bottom-TowerHeight(h)) };
            }
            return new DeskLayout {Seat=feet};
        }

        public static int TowerWidth(int height) { return Math.Max(20,(int)(height*.337)); }
        public static int TowerHeight(int height) { return (int)Math.Round(TowerWidth(height)*720.0/352); }
    }

    sealed class GameDesk : IDisposable
    {
        readonly Decoration[] borders=new Decoration[4];
        readonly Decoration console=new Decoration(), screen=new Decoration();
        int width,edge,miniHeight,phase=-1;
        Size frameSize;
        bool attached;
        double elapsed;
        readonly Bitmap[] lights=new Bitmap[12];
        int lightHeight;

        readonly string root;
        GameVideos videos;
        Bitmap picture,tv;

        public GameDesk(string root)
        {
            this.root=root;
            for(int i=0;i<4;i++) borders[i]=new Decoration();
        }

        internal bool PlayingVideo { get { return picture!=null; } }
        public bool TowerVisible { get { return console.Visible; } }
        public bool MonitorVisible { get { return attached ? borders[0].Visible : screen.Visible; } }
        public Rectangle TowerBounds { get { return console.Bounds; } }
        public Rectangle MonitorBounds { get { return screen.Bounds; } }

        void Tower(int w,Point at)
        {
            if (w!=width)
            {
                using(var frame=Clip.Render("console",w,true)) console.Present(frame,at);
                width=w;
            }
            else console.Present(null,at);
        }

        public void Hide()
        {
            StopVideo();
            if (console.Visible) console.Hide();
            if (screen.Visible) screen.Hide();
            foreach (var part in borders) if (part.Visible) part.Hide();
        }

        void Mode(bool bind)
        {
            if (attached==bind) return;
            Hide();
            attached=bind;
        }

        public void Border(IntPtr pet,Rectangle app,DeskLayout layout)
        {
            Mode(true);
            if (app.Width<60 || app.Height<32 || app.Width>32700 || app.Height>32700) { Hide(); return; }
            bool update=frameSize!=app.Size || edge!=layout.Edge;
            edge=layout.Edge;
            frameSize=app.Size;
            IntPtr above=pet;
            for (int i=0;i<4;i++)
            {
                var r=DeskArt.Strip(frameSize,edge,i);
                r.Offset(app.Location);
                using(var bitmap=update ? DeskArt.Frame(frameSize,edge,i) : null)
                    borders[i].Present(bitmap,r.Location);
                WindowTarget.Behind(borders[i].Handle,above);
                above=borders[i].Handle;
            }
            if (layout.Fits)
            {
                Tower(DeskLayout.TowerWidth(layout.Height),layout.Tower);
                WindowTarget.Behind(console.Handle,above);
            }
            else console.Hide();
        }

        // A small free-play desk follows the toy, even during a click reaction.
        public void Mini(DeskLayout layout,IntPtr pet,double ms)
        {
            Mode(false);
            elapsed+=ms;
            int h=layout.Height;
            if (!layout.Fits) { Hide(); return; }
            if (videos==null) videos=new GameVideos(root);
            var next=videos.Take();
            if (next!=null || videos.Current==null)
            {
                if (picture!=null) picture.Dispose();
                picture=next;
            }
            Bitmap update=null;
            if (picture!=null)
            {
                if (tv==null || tv.Size!=DeskArt.MiniSize(h))
                {
                    if (tv!=null) tv.Dispose();
                    tv=DeskArt.Monitor(h,0);
                }
                if (next!=null || miniHeight!=h)
                {
                    DeskArt.DrawVideo(tv,h,picture);
                    update=tv;
                }
                phase=-1;
            }
            else
            {
                int current=(int)(elapsed/160)%lights.Length;
                if (lightHeight!=h) { ReleaseLights(); lightHeight=h; }
                if (lights[current]==null) lights[current]=DeskArt.Monitor(h,current);
                if (miniHeight!=h || phase!=current) update=lights[current];
                phase=current;
            }
            screen.Present(update,layout.Monitor);
            miniHeight=h;
            Tower(DeskLayout.TowerWidth(h),layout.Tower);
            WindowTarget.Behind(screen.Handle,pet);
            WindowTarget.Behind(console.Handle,screen.Handle);
        }

        void StopVideo()
        {
            if (videos==null) return;
            videos.Dispose();
            videos=null;
            if (picture!=null) { picture.Dispose(); picture=null; }
            if (tv!=null) { tv.Dispose(); tv=null; }
            phase=-1;
        }

        void ReleaseLights()
        {
            for(int i=0;i<lights.Length;i++)
                if (lights[i]!=null) { lights[i].Dispose(); lights[i]=null; }
        }

        public void Dispose()
        {
            StopVideo();
            ReleaseLights();
            foreach(var part in borders) part.Dispose();
            screen.Dispose();
            console.Dispose();
        }
    }
}
