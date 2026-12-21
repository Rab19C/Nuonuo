using System;
using System.Drawing;

namespace Nuonuo
{
    // A separate actor keeps her walk, meal and companion state untouched.
    // The render path is shared by the desktop and the release preview.
    sealed class ExitScene : IDisposable
    {
        internal const int Required=100;
        const int Pout=180,Peek=480,Glare=330,PointAtPlayer=870,Retreat=420,Scold=1940;
        readonly Point start;
        readonly int height,edge,dishWidth;
        readonly double outTime;
        double time;
        Bitmap peek,accuse;
        internal readonly Rectangle Area;
        internal Point Feet { get; private set; }
        internal bool PointsRight { get; private set; }
        internal int HeadWidth { get; private set; }
        internal double ReturnAt { get { return Pout+outTime+Peek+Glare+PointAtPlayer+Retreat; } }
        internal double AtBowl { get; private set; }
        internal bool Done { get { return time>=AtBowl+Scold; } }

        internal ExitScene(Rectangle area,Point from,int standing,int width,Point bowl)
        {
            Area=area;
            start=from;
            height=standing;
            dishWidth=width;
            edge=area.Right+standing/2;
            outTime=RunTime(edge-from.X);
            HeadWidth=Math.Max(1,Math.Min(2160,Math.Min((int)(area.Width*.535),(int)(area.Height*1.05))));
            peek=Clip.Render("exitPeek",HeadWidth,true);
            accuse=Clip.Render("exitAccuse",HeadWidth,true);
            AimAt(bowl);
        }

        double RunTime(int distance)
        {
            return Math.Max(390,Math.Min(1420,distance*1250.0/Area.Width));
        }

        void AimAt(Point bowl)
        {
            int half=(int)Math.Ceiling(height*.46);
            int gap=dishWidth/2+(int)(height*.395);
            PointsRight=bowl.X+gap+half>Area.Right && bowl.X-Area.Left>Area.Right-bowl.X;
            int x=bowl.X+(PointsRight ? -gap : gap);
            int y=Math.Min(Area.Bottom,Math.Max(Area.Top+height,bowl.Y));
            Feet=new Point(Math.Max(Area.Left+half,Math.Min(Area.Right-half,x)),y);
            AtBowl=ReturnAt+RunTime(edge-Feet.X);
        }

        internal void Advance(double ms,Point bowl)
        {
            time+=ms;
            AimAt(bowl);
        }

        static double Smooth(double v)
        {
            v=Math.Max(0,Math.Min(1,v));
            return v*v*(3-2*v);
        }

        internal Bitmap Frame(Clip clip,out Point at)
        {
            Bitmap frame;
            if (time<Pout)
            {
                frame=clip.ExitPose("playPout",false);
                at=new Point(start.X-frame.Width/2,start.Y-frame.Height);
                return frame;
            }
            if (time<Pout+outTime)
            {
                double t=(time-Pout)/outTime;
                frame=clip.Get(Activity.Walk,(time-Pout)*3.1,false);
                at=new Point(start.X+(int)Math.Round((edge-start.X)*t*t*(2-t))-frame.Width/2,start.Y-frame.Height);
                return frame;
            }
            if (time<ReturnAt)
            {
                double t=time-Pout-outTime;
                // Keep both eyes and the pointing hand in view, leaving the
                // far locks of hair beyond the right edge throughout the shot.
                const double look=.835,reachOut=.90,hold=.865;
                double amount=look*Smooth(t/Peek);
                bool point=t>=Peek+Glare && t<Peek+Glare+PointAtPlayer;
                if (point)
                {
                    double reach=t-Peek-Glare;
                    amount+=(reachOut-look)*Smooth(reach/95)-(reachOut-hold)*Smooth((reach-95)/180);
                }
                if (t>=Peek+Glare+PointAtPlayer) amount=hold*Smooth((ReturnAt-time)/Retreat);
                frame=point ? accuse : peek;
                at=new Point(Area.Right-(int)Math.Round(amount*frame.Width),Area.Bottom-frame.Height);
                return frame;
            }
            if (time<AtBowl)
            {
                double t=(time-ReturnAt)/(AtBowl-ReturnAt);
                frame=clip.Get(Activity.Walk,(time-ReturnAt)*3.1,true);
                at=new Point(edge-(int)Math.Round((edge-Feet.X)*t*(1+t-t*t))-frame.Width/2,Feet.Y-frame.Height);
                return frame;
            }
            double beat=time-AtBowl;
            bool warn=beat<360 || beat>=915 && beat<1160;
            frame=clip.ExitPose(warn ? "exitWarn" : "exitPoint",!PointsRight);
            // The extended arm shifts the centre of the cutout, not her feet.
            int pivot=(int)Math.Round(frame.Width*(warn ? .516 : .462));
            at=new Point(Feet.X-(PointsRight ? pivot : frame.Width-pivot),Feet.Y-frame.Height);
            return frame;
        }

        public void Dispose()
        {
            peek.Dispose();
            accuse.Dispose();
        }
    }
}
