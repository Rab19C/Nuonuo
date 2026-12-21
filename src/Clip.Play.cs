using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Nuonuo
{
    sealed partial class Clip
    {
        // Reuse just one transparent surface for the moving device. Its bounds
        // may extend beyond the normal sprite, but the feet keep their anchor.
        Bitmap stage;
        internal bool IsStage(Bitmap frame) { return frame==stage; }

        internal Bitmap Act(Play play,bool game,Point feet,Rectangle screen,out Point location,bool mirror=false)
        {
            double t=play.Elapsed;
            bool leftFoot=t>=1450 && t<1780;
            string pose=play.Pose(game);
            Bitmap body=Load("play"+pose,mirror ^ (pose=="Stamp" && leftFoot));
            location=new Point(feet.X-body.Width/2,feet.Y-body.Height);
            if (play.State!=Response.Tantrum || t<Play.ThrowAt || t>=Play.TakeAt) return body;

            int side=Scale(570);
            var bounds=Rectangle.Intersect(screen,Rectangle.FromLTRB(feet.X-side,feet.Y-Scale(878),feet.X+side,feet.Y));
            location=bounds.Location;
            if (stage==null || stage.Size!=bounds.Size)
            {
                if (stage!=null) stage.Dispose();
                stage=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppPArgb);
            }
            int x=feet.X-bounds.Left,y=feet.Y-bounds.Top;
            double jump=(t-Play.JumpAt)/(Play.LandAt-Play.JumpAt);
            int lift=jump<=0 || jump>=1 ? 0 : (int)Math.Round(Scale(201)*4*jump*(1-jump));
            var device=Load(game?"playController":"playMobile",mirror);
            using (var g=Graphics.FromImage(stage))
            {
                g.Clear(Color.Transparent);
                g.DrawImageUnscaled(body,x-body.Width/2,Math.Max(0,y-body.Height-lift));
                // Compute in the original pose's coordinates, then mirror the flight with the hands.
                int room=mirror ? bounds.Width-x : x;
                int direction=room>=Scale(536) || room>=bounds.Width-room ? -1 : 1;
                int reach=Math.Min(Scale(407),(direction<0?room:bounds.Width-room)-device.Width/2-1);
                double dx=direction*reach,dy=0,angle=0;
                double flight=(t-Play.ThrowAt)/490;
                if (flight<1)
                {
                    dx= -Scale(216)*(1-flight)+dx*flight;
                    dy=Scale(388)*(1-flight)+Scale(218)*flight*(1-flight);
                    angle=(game ? -335 : -438)*(1-flight);
                }
                else if (t<1080)
                {
                    double bounce=(t-870)/210;
                    dy=Scale(42)*4*bounce*(1-bounce);
                    angle=12*(1-bounce);
                }
                else if (t>=Play.CollectAt)
                {
                    double reachBack=(t-Play.CollectAt)/(Play.TakeAt-Play.CollectAt);
                    reachBack=reachBack*reachBack*(3-2*reachBack);
                    dx=dx*(1-reachBack)-Scale(181)*reachBack;
                    dy=Scale(206)*reachBack;
                    angle=game ? -10*reachBack : -78*reachBack;
                }
                if (mirror) { dx=-dx; angle=-angle; }
                double radians=angle*Math.PI/180;
                double c=Math.Abs(Math.Cos(radians)),s=Math.Abs(Math.Sin(radians));
                int halfW=(int)Math.Ceiling((device.Width*c+device.Height*s)/2);
                int halfH=(int)Math.Ceiling((device.Width*s+device.Height*c)/2);
                int cx=Math.Max(halfW,Math.Min(stage.Width-halfW,x+(int)Math.Round(dx)));
                int cy=Math.Min(stage.Height-halfH,y-device.Height/2-(int)Math.Round(dy));
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.TranslateTransform(cx,cy);
                g.RotateTransform((float)angle);
                g.DrawImage(device,-device.Width/2f,-device.Height/2f,device.Width,device.Height);
            }
            return stage;
        }
    }
}
