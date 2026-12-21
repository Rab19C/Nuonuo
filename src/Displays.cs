using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Nuonuo
{
    // Bounds includes the taskbar and is used for pointer hit testing. Area
    // is the usable region for a settled pet. Both are physical pixels.
    sealed class Display
    {
        public readonly string Id;
        public readonly Rectangle Bounds, Area;
        public Display(string id,Rectangle bounds,Rectangle area)
        {
            Id=id; Bounds=bounds; Area=area;
        }

        public Point Map(Point position,Display target)
        {
            return new Point(target.Area.Left+(int)Math.Round((position.X-Area.Left)*(double)target.Area.Width/Area.Width),
                target.Area.Top+(int)Math.Round((position.Y-Area.Top)*(double)target.Area.Height/Area.Height));
        }

        public Point Clamp(Point feet,Size size)
        {
            int left=Area.Left+size.Width/2, top=Area.Top+size.Height;
            return new Point(Math.Max(left,Math.Min(Area.Right-(size.Width+1)/2,feet.X)),
                Math.Max(top,Math.Min(Area.Bottom,feet.Y)));
        }

        public Point Spawn(Size size,Random random)
        {
            int margin=Math.Min(Area.Width/8,size.Width);
            return Clamp(new Point(Area.Left+random.Next(margin,Area.Width-margin),
                Area.Top+size.Height+random.Next(Math.Max(1,Area.Height-size.Height+1))),size);
        }

        public void Remember(string root)
        {
            Storage.Write(Path.Combine(root,"home-screen.txt"),
                String.Join("|",Id,Area.Left,Area.Top,Area.Width,Area.Height));
        }

        public static Display Previous(string root)
        {
            try
            {
                string path=Path.Combine(root,"home-screen.txt");
                if (!File.Exists(path)) return null;
                var v=File.ReadAllText(path).Split('|');
                int x,y,w,h;
                if (v.Length==5 && v[0].Length!=0 && Int32.TryParse(v[1],out x) && Int32.TryParse(v[2],out y)
                    && Int32.TryParse(v[3],out w) && Int32.TryParse(v[4],out h) && w>0 && h>0)
                {
                    var r=new Rectangle(x,y,w,h);
                    return new Display(v[0],r,r);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }

        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct DisplayDevice
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Description;
            public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Id;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Key;
        }

        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern bool EnumDisplayDevices(string device,int index,ref DisplayDevice result,int flags);

        public static Display[] Connected()
        {
            var list=new List<Display>();
            foreach (var screen in Screen.AllScreens.OrderByDescending(s=>s.Primary))
            {
                if (screen.WorkingArea.Width<=0 || screen.WorkingArea.Height<=0) continue;
                // Monitor interface paths survive changes to primary screen and DISPLAY numbers.
                var info=new DisplayDevice { Size=Marshal.SizeOf(typeof(DisplayDevice)) };
                string id=EnumDisplayDevices(screen.DeviceName,0,ref info,1) && !String.IsNullOrEmpty(info.Id)
                    && Find(list,info.Id)==null ? info.Id : screen.DeviceName;
                list.Add(new Display(id,screen.Bounds,screen.WorkingArea));
            }
            return list.ToArray();
        }

        public static Display Find(IEnumerable<Display> screens,string id)
        {
            return screens.FirstOrDefault(d=>String.Equals(d.Id,id,StringComparison.OrdinalIgnoreCase));
        }

        public static Display At(Display[] screens,Point p)
        {
            foreach (var screen in screens) if (screen.Bounds.Contains(p)) return screen;
            return screens.OrderBy(d=>Distance(p,d.Bounds)).First();
        }

        static double Distance(Point p,Rectangle b)
        {
            double x=Math.Max(0,Math.Max(b.Left-p.X,p.X-b.Right));
            double y=Math.Max(0,Math.Max(b.Top-p.Y,p.Y-b.Bottom));
            return x*x+y*y;
        }

        public static Rectangle Union(Display[] screens)
        {
            return screens.Select(s=>s.Bounds).Aggregate(Rectangle.Union);
        }

        // Route via a shared edge on offset and L-shaped desktops instead
        // of taking a diagonal through the empty part of the virtual desktop.
        static bool Touch(Rectangle a,Rectangle b)
        {
            return ((a.Right==b.Left || b.Right==a.Left) && Math.Min(a.Bottom,b.Bottom)>Math.Max(a.Top,b.Top)) ||
                ((a.Bottom==b.Top || b.Bottom==a.Top) && Math.Min(a.Right,b.Right)>Math.Max(a.Left,b.Left));
        }

        static int Crossing(int a,int b,int inset,int desired)
        {
            return b-a<2*inset ? (a+b)/2 : Math.Max(a+inset,Math.Min(b-inset,desired));
        }

        public static Queue<Point> Route(Display[] screens,Display start,Display end,Point target,Size size)
        {
            var previous=new Dictionary<Display,Display>();
            var visit=new Queue<Display>();
            previous.Add(start,null);
            visit.Enqueue(start);
            while (visit.Count>0 && !previous.ContainsKey(end))
            {
                var current=visit.Dequeue();
                foreach (var next in screens)
                {
                    if (previous.ContainsKey(next) || !Touch(current.Bounds,next.Bounds)) continue;
                    previous.Add(next,current);
                    visit.Enqueue(next);
                }
            }
            var path=new Stack<Display>();
            if (!previous.ContainsKey(end)) previous[end]=start;
            for (var d=end;d!=start;d=previous[d]) path.Push(d);
            var route=new Queue<Point>();
            foreach (var dest in path)
            {
                var a=start.Bounds;
                var b=dest.Bounds;
                Point seam;
                if (b.Left>=a.Right || a.Left>=b.Right)
                {
                    int y=Crossing(Math.Max(a.Top,b.Top),Math.Min(a.Bottom,b.Bottom),size.Height/2,target.Y-size.Height/2);
                    seam=new Point(b.Left>=a.Right ? a.Right : a.Left,y+size.Height/2);
                }
                else
                {
                    int x=Crossing(Math.Max(a.Left,b.Left),Math.Min(a.Right,b.Right),size.Width/2,target.X);
                    seam=new Point(x,(b.Top>=a.Bottom ? a.Bottom : a.Top)+size.Height/2);
                }
                route.Enqueue(start.Clamp(seam,size));
                route.Enqueue(dest.Clamp(seam,size));
                start=dest;
            }
            route.Enqueue(end.Clamp(target,size));
            return route;
        }
    }
}
