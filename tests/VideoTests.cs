using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Nuonuo
{
    static partial class Tests
    {
        static void TestVideoFit()
        {
            foreach (int height in new[]{72,180,270,420})
            using (var tv=DeskArt.Monitor(height,0))
            using (var original=(Bitmap)tv.Clone())
            {
                var screen=DeskArt.ScreenRect(height);
                foreach (var size in new[]{new Size(480,222),new Size(270,480),new Size(480,270),new Size(200,200)})
                using (var picture=new Bitmap(size.Width,size.Height))
                {
                    using (var g=Graphics.FromImage(picture)) g.Clear(Color.Lime);
                    var box=DeskArt.FitVideo(size,screen);
                    Check(screen.Contains(box) && (screen.Width==box.Width || screen.Height==box.Height),"Not fitted");
                    Check(Math.Abs((box.Left-screen.Left)-(screen.Right-box.Right))<=1 &&
                        Math.Abs((box.Top-screen.Top)-(screen.Bottom-box.Bottom))<=1,"Not centered");
                    Check(Math.Abs(box.Width*size.Height-box.Height*size.Width)<=Math.Max(size.Width,size.Height)/2,"Stretched");
                    DeskArt.DrawVideo(tv,height,picture);
                    for(int y=0;y<tv.Height;y++)
                    for(int x=0;x<tv.Width;x++)
                    {
                        var pixel=tv.GetPixel(x,y);
                        if (!screen.Contains(x,y)) Check(pixel==original.GetPixel(x,y),"Painted outside the TV");
                        else if (!box.Contains(x,y)) Check(pixel.ToArgb()==Color.Black.ToArgb(),"Stale bars");
                        else Check(pixel.G>80,"Lost edge of picture");
                    }
                }
            }
            Console.WriteLine("PASS centered portrait, landscape, square and ultrawide / 4 scales / TV frame unchanged");
        }

        static void TestBundled(string name,int height,double seconds)
        {
            using (var movie=new MovieReader("Games."+name+".mp4"))
            {
                int count=0,changes=0;
                long first=0,last=0,time;
                Color old=Color.Empty;
                while (true)
                using (var frame=movie.Next(long.MinValue,()=>false,out time))
                {
                    if (frame==null) break;
                    if (count==0) first=time;
                    Check(frame.Width==480 && frame.Height==height && time>=last,"Bad output size or timestamp");
                    var pixel=frame.GetPixel(240,height/2);
                    if (pixel!=old) changes++;
                    old=pixel;
                    last=time;
                    count++;
                }
                double duration=(last-first)/(double)TimeSpan.TicksPerSecond;
                Console.WriteLine("Decoded {0}: {1} frames in source, {2:F2}s from first to last",name,count,duration);
                Check(Math.Abs(count-seconds*12)<3 && Math.Abs(seconds-duration)<.3 && changes>40,"Wrong movie timing or still image");
            }
        }

        static void TestVideos(string root)
        {
            TestVideoFit();
            TestBundled("小爱",222,102.98);
            TestBundled("老己",222,114.78);
            TestBundled("菲比啾比",270,63.72);
            string dir=GameVideos.Folder(root);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir,"没写完.mp4"),"invalid");
            File.WriteAllText(Path.Combine(dir,"忽略.txt"),"ignore");
            string custom=Path.Combine(dir,"我的 录屏.MP4"),outside=Path.Combine(root,"暂存.mp4");
            using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("Games.小爱.mp4"))
            using(var copy=File.Create(outside)) source.CopyTo(copy);
            using(var player=new GameVideos(root))
            {
                Func<bool> bundled=delegate {return player.Current!=null && player.Current.StartsWith("Games.");};
                PumpUntil(bundled,3000,"No fallback for bad clip");
                using (var start=player.Take()) Check(start!=null,"No first frame");
                int frames=0;
                var watch=Stopwatch.StartNew();
                PumpUntil(delegate {
                    using(var frame=player.Take()) if (frame!=null) frames++;
                    return watch.ElapsedMilliseconds>=2000;
                },3500,"Blocked playback");
                Check(frames>=19 && frames<=26,"Bad playback rate "+frames);
                Console.WriteLine("PASS {0} new frames in 2 seconds",frames);
                File.Move(outside,custom);
                PumpUntil(()=>player.Current==custom,4200,"Custom recording did not replace defaults");
                File.Move(custom,outside);
                PumpUntil(bundled,4200,"Did not switch back to defaults");
                Check(new FileInfo(outside).Length>7000000,"Changed recording");
            }
            Console.WriteLine("PASS corrupt clip skipped / add and remove while playing / personal files preserved");
            File.Move(outside,custom);
            using(var pet=NewPet(root))
            using(new SimulatedDrag(pet))
            {
                var menu=Member<ContextMenuStrip>(pet,"menu");
                for (int pass=0;pass<3;pass++)
                {
                    pet.Switch(Activity.Game);
                    var desk=Member<GameDesk>(pet,"desk");
                    SendMouse(pet,0x201,1,60,60);
                    PumpUntil(()=>desk.MonitorVisible && desk.PlayingVideo,3000,"No free-play TV");
                    SendMouse(pet,0x200,1,20,40);
                    var picture=typeof(GameDesk).GetField("picture",BindingFlags.Instance|BindingFlags.NonPublic);
                    var before=picture.GetValue(desk);
                    PumpUntil(()=>picture.GetValue(desk)!=before && desk.PlayingVideo,1000,"Video paused with mouse still down");
                    SendMouse(pet,0x202,0,60,60);
                    menu.Show(pet,new Point(20,20));
                    Application.DoEvents();
                    Check(desk.PlayingVideo && menu.Visible,"Menu interrupted TV");
                    menu.Close();
                    pet.Switch(Activity.Phone);
                    Check(!desk.PlayingVideo && !desk.MonitorVisible,"TV still showing");
                }
                pet.Close();
            }
            PumpUntil(delegate {
                try { using(var file=File.Open(custom,FileMode.Open,FileAccess.Read,FileShare.None)) return true; }
                catch (IOException) { return false; }
            },2500,"Recording still in use");
            Console.WriteLine("PASS live TV / menus / repeated game to phone / released recording");
        }
    }
}
