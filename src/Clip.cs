using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;

namespace Nuonuo
{
    sealed partial class Clip : IDisposable
    {
        // Distance per two steps, in units of standing height.
        internal const double Stride = 0.66;
        internal const int WalkPeriod = 896;
        readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();
        int height;
        internal Size TravelSize { get { return new Size((int)Math.Ceiling(height * .9), height); } }

        internal int Fit(Size area)
        {
            return Math.Min(Preferences.Maximum, Math.Min(area.Height, (int)(area.Width / .9)));
        }

        internal Size Envelope(Activity action)
        {
            if (Play.IsPlaying(action)) return TravelSize;
            if (action == Activity.Sleep) return new Size((int)Math.Ceiling(height * .83), Scale(632));
            if (action == Activity.Walk) return new Size((int)Math.Ceiling(height * .71), height);
            return new Size(Scale(554), height);
        }

        internal void SetHeight(int value)
        {
            if (height == value) return;
            Dispose();
            height = value;
        }

        Bitmap climbSlice;
        internal Bitmap Moving(string pose,bool right) { return Load("move"+pose,right); }
        internal Bitmap ExitPose(string name,bool mirror) { return Load(name,mirror); }

        // Only paint above the bottom of this work area. A second monitor
        // below it must not reveal the part that has yet to emerge.
        internal Bitmap Climb(double ms)
        {
            string pose=ms<800 ? "Reach" : ms<1450 ? "Pull" : ms<1660 ? "Reach" :
                ms<1920 ? "Pull" : ms<2150 ? "Knee" : ms<2510 ? "Rest" : "Knee";
            var body=Moving(pose,false);
            if (climbSlice!=null) { climbSlice.Dispose(); climbSlice=null; }
            if (ms>=2150) return body;
            double fraction=ms<640 ? .53*Math.Sin(ms*Math.PI/1280) :
                ms<800 ? .53 : ms<1280 ? .53+.19*(ms-800)/480 :
                ms<1550 ? .72-.17*(ms-1280)/270 : .55+.45*(ms-1550)/600;
            int rows=Math.Max(1,Math.Min(body.Height,(int)Math.Round(body.Height*fraction)));
            climbSlice=body.Clone(new Rectangle(0,0,body.Width,rows),PixelFormat.Format32bppPArgb);
            return climbSlice;
        }

        internal Bitmap Meal(string pose, bool faceRight)
        {
            if (pose=="Hungry" || pose=="Drool")
            {
                string key=pose+(faceRight?"Right":"Left");
                Bitmap frame;
                if (cache.TryGetValue(key,out frame)) return frame;
                var source=Load("meal"+pose,faceRight);
                frame=new Bitmap(source.Width,source.Height,PixelFormat.Format32bppPArgb);
                using (var attr=new ImageAttributes())
                using (var g=Graphics.FromImage(frame))
                {
                    var gray=new ColorMatrix();
                    gray.Matrix00=gray.Matrix01=gray.Matrix02=.299f;
                    gray.Matrix10=gray.Matrix11=gray.Matrix12=.587f;
                    gray.Matrix20=gray.Matrix21=gray.Matrix22=.114f;
                    attr.SetColorMatrix(gray);
                    g.DrawImage(source,new Rectangle(Point.Empty,source.Size),0,0,
                        source.Width,source.Height,GraphicsUnit.Pixel,attr);
                }
                cache.Add(key,frame);
                return frame;
            }
            return Load("meal" + pose,faceRight);
        }

        int Scale(int value) { return (int)Math.Round(height * value / 720.0); }

        internal Bitmap Get(Activity state, double ms, bool left, PhonePose pose = PhonePose.Look)
        {
            if (state == Activity.Game) return Load("play"+Play.GameFrame(ms),!left);
            if (state == Activity.Phone) return Load("phone" + pose, false);
            if (state == Activity.Walk)
            {
                int index = (int)(ms % WalkPeriod * 8 / WalkPeriod);
                return Load("walk" + index, !left);
            }
            if (state == Activity.Sleep)
            {
                double t = ms % 3440;
                int index = t < 520 ? 0 : t < 980 ? 1 : t < 1420 ? 2 :
                            t < 2030 ? 3 : t < 2490 ? 2 : t < 2960 ? 1 : 0;
                return Load("sleep" + index, false);
            }
            double beat = ms % 10300;
            bool blink = (beat >= 2240 && beat < 2420) || (beat >= 6100 && beat < 6260)
                       || (beat >= 6470 && beat < 6600);
            int relax = (int)Math.Round(height * 0.006 * (1 - Math.Cos(ms * 2 * Math.PI / 3600)));
            return Stand(relax, blink);
        }

        Bitmap Load(string name, bool mirror)
        {
            var key = mirror ? name + "-right" : name;
            Bitmap frame;
            if (cache.TryGetValue(key, out frame)) return frame;
            frame = Render(name, height, false);
            if (mirror) frame.RotateFlip(RotateFlipType.RotateNoneFlipX);
            cache.Add(key, frame);
            return frame;
        }

        internal static Bitmap Render(string name, int size, bool byWidth)
        {
            Bitmap frame;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".png"))
            using (var source = new Bitmap(stream))
            using (var attr = new ImageAttributes())
            {
                double scale = (double)size / (byWidth ? source.Width : 720);
                int w = (int)Math.Round((name == "blink" ? 554 : source.Width)*scale);
                frame = new Bitmap(w, (int)Math.Round(source.Height*scale), PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(frame))
                {
                    attr.SetWrapMode(WrapMode.TileFlipXY);
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(source, new Rectangle(Point.Empty, frame.Size),
                        0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attr);
                }
            }
            return frame;
        }

        // Both poses share a locked waist and feet. Move the chest and head
        // together over the belly, using the second portrait only for the blink.
        Bitmap Stand(int drop, bool blink)
        {
            var body = Load("idle",false);
            if (drop == 0 && !blink) return body;
            string key = (blink ? "closed" : "open") + drop;
            Bitmap result;
            if (cache.TryGetValue(key, out result)) return result;
            result = new Bitmap(body.Width, height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(result))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(body, 0, 0);
                g.SetClip(new Rectangle(0, 0, result.Width, Scale(526) + drop));
                g.DrawImageUnscaled(body, 0, drop);
                if (drop > 0)
                {
                    g.ResetClip();
                    g.FillRectangle(Brushes.Transparent, 0, 0, result.Width, drop);
                }
                if (blink)
                {
                    g.SetClip(new Rectangle(0, drop, result.Width, Scale(355)));
                    g.DrawImageUnscaled(Load("blink",false), 0, drop);
                }
            }
            cache.Add(key, result);
            return result;
        }

        public void Dispose()
        {
            foreach (var frame in cache.Values) frame.Dispose();
            cache.Clear();
            if (climbSlice!=null) { climbSlice.Dispose(); climbSlice=null; }
            if (stage!=null) { stage.Dispose(); stage=null; }
        }
    }
}
