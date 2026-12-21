using System;
using System.Drawing;

namespace Nuonuo
{
    internal enum Activity { Idle, Walk, Sleep, Phone, Game }

    // Position is the midpoint between the feet, shared by all the clips.
    sealed class Motion
    {
        public Activity State { get; private set; }
        public bool FacesLeft { get; private set; }
        public double X { get; private set; }
        double floor;
        Point? destination;
        public int Floor { get { return (int)Math.Round(floor); } }
        public bool Arrived { get { return !destination.HasValue; } }
        // A held pet can keep animating without using up her activity time.
        public double AnimationTime { get; private set; }
        public double Elapsed { get; private set; }

        public Motion() { FacesLeft = true; }

        public void Change(Activity activity)
        {
            State = activity;
            AnimationTime = Elapsed = 0;
            destination = null;
        }

        public void Place(double x, int y, Rectangle screen, Size envelope)
        {
            int left = screen.Left + envelope.Width / 2;
            int right = Math.Max(left, screen.Right - (envelope.Width + 1) / 2);
            X = Math.Max(left, Math.Min(x, right));
            floor = Math.Max(screen.Top + envelope.Height, Math.Min(y, screen.Bottom));
        }

        public void WalkTo(Point target)
        {
            destination = target;
            FacesLeft = target.X < X;
        }

        public void Animate(double ms) { AnimationTime+=ms; }

        public void Advance(double ms, int height, Size envelope, Rectangle screen)
        {
            Animate(ms);
            Elapsed += ms;
            if (State != Activity.Walk) return;
            double left = screen.Left + envelope.Width / 2;
            double right = screen.Right - (envelope.Width + 1) / 2;
            double step = height * Clip.Stride * ms / Clip.WalkPeriod;
            if (destination.HasValue)
            {
                Point end = destination.Value;
                double dx = end.X - X, dy = end.Y - floor;
                double distance = Math.Sqrt(dx*dx + dy*dy);
                if (distance <= step)
                {
                    X = end.X;
                    floor = end.Y;
                    destination = null;
                }
                else
                {
                    X += dx * step / distance;
                    floor += dy * step / distance;
                }
                return;
            }
            if (right <= left) return;
            X += FacesLeft ? -step : step;
            if (X >= right) { FacesLeft = true; X = Math.Max(left, 2 * right - X); }
            if (X <= left) { FacesLeft = false; X = Math.Min(right, 2 * left - X); }
        }

        public Point TopLeft(Size size)
        {
            return new Point((int)Math.Round(X) - size.Width / 2, Floor - size.Height);
        }
    }
}
