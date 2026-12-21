using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Nuonuo
{
    // Windows sends clicks through pixels whose per-pixel alpha is zero.
    class LayeredWindow : Form
    {
        const int WS_EX_LAYERED = 0x80000;
        const int WS_EX_TOOLWINDOW = 0x80;
        const int WS_EX_NOACTIVATE = 0x08000000;
        const int ULW_ALPHA = 2;

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct Blend
        {
            public byte Operation, Flags, Opacity, Format;
        }

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr target, ref Point pos,
            ref Size size, IntPtr source, ref Point start, int key, ref Blend blend, int flags);
        [DllImport("gdi32.dll", SetLastError = true)]
        static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")]
        static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")]
        static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr obj);

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected LayeredWindow()
        {
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
        }

        Rectangle excluded;
        internal Decoration Overlap { get; private set; }

        // The body and the bowl each have a mouse-transparent layer for the
        // exact pixels omitted from their interactive window over the app.
        internal void DrawOverlap(WindowTarget target,Rectangle app,Bitmap frame,bool repaint)
        {
            Rectangle old=excluded;
            Rectangle part=KeepClear(app);
            if (part.IsEmpty || target==null)
            {
                HideOverlap();
                return;
            }
            if (Overlap==null) Overlap=new Decoration();
            if (old!=part || !Overlap.Visible) Overlap.Region=new Region(part);
            Overlap.Present(repaint || !Overlap.Visible ? frame : null,Location);
            target.KeepInFront(Overlap.Handle);
        }

        protected void HideOverlap()
        {
            if (Overlap!=null && Overlap.Visible) Overlap.Hide();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            if (!Visible) HideOverlap();
            base.OnVisibleChanged(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && Overlap!=null) { Overlap.Dispose(); Overlap=null; }
            base.Dispose(disposing);
        }

        // Even a jump, a trip to the bowl or a fast window resize must not
        // turn the selected app's content into a desktop pet click target.
        internal Rectangle KeepClear(Rectangle app)
        {
            var cut=Rectangle.Intersect(Bounds,app);
            if (cut.Width<=0 || cut.Height<=0) cut=Rectangle.Empty;
            else cut.Offset(-Left,-Top);
            if (cut==excluded) return cut;
            excluded=cut;
            if (cut.IsEmpty) { Region=null; return cut; }
            var visible=new Region();
            visible.Exclude(cut);
            Region=visible;
            return cut;
        }

        // Keep movement independent of frame changes. Only upload a new bitmap
        // when appearance changes, not for every step across the screen.
        protected void PaintFrame(Bitmap frame, Point position)
        {
            if (frame.PixelFormat != PixelFormat.Format32bppPArgb)
                throw new ArgumentException("A premultiplied frame is required.");
            var dc = CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) throw new Win32Exception();
            IntPtr bitmap = IntPtr.Zero, previous = IntPtr.Zero;
            try
            {
                bitmap = frame.GetHbitmap(Color.FromArgb(0));
                previous = SelectObject(dc, bitmap);
                if (previous == IntPtr.Zero) throw new Win32Exception();
                var blend = new Blend { Opacity = 255, Format = 1 };
                var size = frame.Size;
                var source = Point.Empty;
                if (!UpdateLayeredWindow(Handle, IntPtr.Zero, ref position, ref size,
                    dc, ref source, 0, ref blend, ULW_ALPHA)) throw new Win32Exception();
                // UpdateLayeredWindow can bypass WinForms' cached Bounds.
                UpdateBounds();
            }
            finally
            {
                if (previous != IntPtr.Zero) SelectObject(dc, previous);
                if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
                DeleteDC(dc);
            }
        }
    }
}
