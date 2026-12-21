using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nuonuo
{
    sealed class BowlWindow : LayeredWindow
    {
        Bitmap empty, full, last, masked;
        BowlGrip lastGrip;
        readonly System.Diagnostics.Stopwatch received = new System.Diagnostics.Stopwatch();
        Point grab;
        readonly ContextMenuStrip menu;
        readonly Action open;
        readonly Action<string[]> add;
        readonly Action<Point, bool> drag;
        internal bool Holding { get; private set; }

        public BowlWindow(ContextMenuStrip menu, Action open, Action<string[]> add,
            Action<Point,bool> drag)
        {
            Text = "糯糯的饭盆";
            this.menu = menu;
            this.open = open;
            this.add = add;
            this.drag = drag;
            Cursor = Cursors.Hand;
            AllowDrop = true;
        }

        public void Acknowledge() { received.Restart(); }

        public void Display(Dining dining, bool filled, Rectangle pet,Relocation trip,WindowTarget partner,Rectangle app)
        {
            moving=trip!=null;
            Point foot = moving ? trip.Bowl : dining.Bowl;
            int width = moving ? trip.BowlWidth : dining.DisplayWidth;
            if (empty == null || empty.Width != width)
            {
                FreeImages();
                empty = Clip.Render("bowlEmpty",width,true);
                full = Clip.Render("bowlFull",width,true);
            }
            var frame = filled ? full : empty;
            Point location = new Point(foot.X-frame.Width/2, foot.Y-frame.Height);
            if (received.IsRunning)
            {
                double progress=received.ElapsedMilliseconds/360.0;
                if (progress>=1 || Holding) received.Reset();
                else location.Y=Math.Max(Screen.FromPoint(foot).WorkingArea.Top,
                    location.Y-(int)Math.Round(Math.Sin(progress*Math.PI)*Math.Min(12,width*.075)));
            }
            string gripPose=moving ? trip.Grip : dining.HoldingBowl ? dining.Pose : null;
            var grip=gripPose!=null ? new BowlGrip(gripPose,moving?trip.Right:dining.Right,pet,location) : default(BowlGrip);
            bool repaint=frame!=last || !grip.Equals(lastGrip);
            if (repaint)
            {
                // A move alone can bring the existing frame over the window.
                // Reuse the same paw cutout on both sides of the boundary.
                if (masked!=null) masked.Dispose();
                masked=grip.Active ? grip.Render(frame) : null;
                PaintFrame(masked ?? frame,location);
                last = frame;
                lastGrip = grip;
            }
            else if (Location!=location) Location=location;
            DrawOverlap(partner,app,masked ?? frame,repaint);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button!=MouseButtons.Left) return;
            if (e.Clicks==2) { open(); return; }
            if (moving) { Capture=false; return; }
            grab = new Point(e.X-Width/2,e.Y-Height);
            Capture = true;
            Holding = true;
        }

        bool moving;
        bool moved;
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!Holding) return;
            if (!moved && Math.Abs(e.X-Width/2-grab.X)+Math.Abs(e.Y-Height-grab.Y)<4) return;
            moved = true;
            var screen = PointToScreen(e.Location);
            drag(new Point(screen.X-grab.X,screen.Y-grab.Y),false);
        }

        void ReleaseBowl()
        {
            Holding = false;
            if (moved) drag(new Point(Left+Width/2,Bottom),true);
            moved = false;
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && Holding) ReleaseBowl();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button==MouseButtons.Left && Holding) { ReleaseBowl(); Capture=false; }
            if (e.Button==MouseButtons.Right) menu.Show(PointToScreen(e.Location));
        }

        // Advertise a move. The target performs it itself and returns None
        // on completion so the source never deletes skipped files.
        static DragDropEffects Effect(DragEventArgs e)
        {
            return e.Data.GetDataPresent(DataFormats.FileDrop)
                ? e.AllowedEffect & DragDropEffects.Move : DragDropEffects.None;
        }

        protected override void OnDragEnter(DragEventArgs e) { e.Effect=Effect(e); }
        protected override void OnDragOver(DragEventArgs e) { e.Effect=Effect(e); }
        protected override void OnDragDrop(DragEventArgs e)
        {
            e.Effect=DragDropEffects.None;
            if (Effect(e)!=DragDropEffects.Move) return;
            var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths!=null && paths.Length>0) add(paths);
        }

        void FreeImages()
        {
            if (empty!=null) empty.Dispose();
            if (full!=null) full.Dispose();
            if (masked!=null) masked.Dispose();
            last = empty = full = masked = null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) FreeImages();
            base.Dispose(disposing);
        }
    }
}
