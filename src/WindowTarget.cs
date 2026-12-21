using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace Nuonuo
{
    // Only the picker reads window titles. A session follows one top-level HWND,
    // never the foreground window or other windows with the same executable.
    sealed class WindowTarget
    {
        public readonly IntPtr Handle;
        public readonly string Title, App;
        readonly int process;
        readonly uint thread;
        readonly string kind;
        static readonly int self=Process.GetCurrentProcess().Id;
        const int FrameBounds=9, Cloaked=14;
        const int NoSize=1, NoMove=2, NoActivate=16, NoZOrder=4, NoOwnerZOrder=0x200, Async=0x4000;
        const int Topmost=8, ToolWindow=0x80, ThickFrame=0x40000;
        [StructLayout(LayoutKind.Sequential)]
        struct Rect
        {
            public int L,T,R,B;
            public Rectangle Value { get { return Rectangle.FromLTRB(L,T,R,B); } }
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Placement
        {
            public int Length, Flags, Show;
            public Point Min,Max;
            public Rect Normal;
        }
        delegate bool Visitor(IntPtr handle,IntPtr state);
        [DllImport("user32.dll")] static extern bool EnumWindows(Visitor visit,IntPtr state);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr handle);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr handle);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr handle);
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr handle);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr handle,int index);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr handle,int command);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr handle,int flags);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle,out int process);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr handle,StringBuilder s,int size);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr handle,StringBuilder s,int size);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr handle,out Rect rect);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int id,out Rect value,int length);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int id,out int value,int length);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,int flags);
        [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h,ref Placement placement);
        [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr h,ref Placement placement);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int command);

        WindowTarget(IntPtr h,int pid,uint tid,string title,string className)
        {
            Handle=h; process=pid; thread=tid; Title=title; kind=className;
            App=className;
            try { using (var p=Process.GetProcessById(pid)) App=p.ProcessName; }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        static string Class(IntPtr h)
        {
            var s=new StringBuilder(256);
            GetClassName(h,s,s.Capacity);
            return s.ToString();
        }

        static bool Hidden(IntPtr h)
        {
            int hidden;
            return !IsWindowVisible(h) || (DwmGetWindowAttribute(h,Cloaked,out hidden,4)==0 && hidden!=0);
        }

        public bool Exists
        {
            get
            {
                int pid;
                return GetWindowThreadProcessId(Handle,out pid)==thread && process==pid && Class(Handle)==kind;
            }
        }
        public bool Minimized { get { return IsIconic(Handle); } }

        public Rectangle Bounds
        {
            get
            {
                if (Minimized || Hidden(Handle)) return Rectangle.Empty;
                Rect r;
                if (DwmGetWindowAttribute(Handle,FrameBounds,out r,16)!=0 && !GetWindowRect(Handle,out r))
                    return Rectangle.Empty;
                return r.R>r.L && r.B>r.T ? r.Value : Rectangle.Empty;
            }
        }

        static WindowTarget Read(IntPtr h)
        {
            int pid;
            uint tid=GetWindowThreadProcessId(h,out pid);
            if (tid==0 || pid==self || Hidden(h) || (GetWindowLong(h,-20)&ToolWindow)!=0) return null;
            string cls=Class(h);
            if (cls=="Progman" || cls=="WorkerW" || cls=="Shell_TrayWnd" || cls=="Shell_SecondaryTrayWnd") return null;
            var title=new StringBuilder(384);
            GetWindowText(h,title,title.Capacity);
            string text=title.ToString().Trim();
            return text.Length==0 ? null : new WindowTarget(h,pid,tid,text,cls);
        }

        public static List<WindowTarget> OpenWindows()
        {
            var result=new List<WindowTarget>();
            EnumWindows(delegate(IntPtr h,IntPtr arg) {
                var item=Read(h);
                if (item!=null) result.Add(item);
                return true;
            },IntPtr.Zero);
            return result;
        }

        public static WindowTarget At(Point pointer)
        {
            return Read(GetAncestor(WindowFromPoint(pointer),2));
        }

        // Keep the artwork immediately below the pet.
        public static void Behind(IntPtr decoration,IntPtr after)
        {
            if (GetWindow(after,2)!=decoration)
                SetWindowPos(decoration,after,0,0,0,0,NoMove|NoSize|NoActivate);
        }

        static bool Above(IntPtr window,IntPtr reference)
        {
            const int Previous=3;
            for (int i=0;i<256;i++)
            {
                reference=GetWindow(reference,Previous);
                if (reference==IntPtr.Zero) break;
                if (reference==window) return true;
            }
            return false;
        }

        public void KeepInFront(IntPtr overlay)
        {
            EnsureAbove(overlay,Handle);
        }

        public static void EnsureAbove(IntPtr overlay,IntPtr lower)
        {
            if ((GetWindowLong(overlay,-20)&Topmost)==0 || Above(lower,overlay))
                SetWindowPos(overlay,new IntPtr(-1),0,0,0,0,NoMove|NoSize|NoActivate);
        }

        Placement original;
        Rectangle arranged;
        bool restore, pinnedByPet;
        bool? originalPin;
        IntPtr lastForeground;
        readonly Stopwatch pinCheck=new Stopwatch();
        public bool Pinned { get { return (GetWindowLong(Handle,-20)&Topmost)!=0; } }
        bool Pin(bool enable)
        {
            return SetWindowPos(Handle,new IntPtr(enable ? -1 : -2),0,0,0,0,
                NoMove|NoSize|NoActivate|NoOwnerZOrder);
        }

        void RaiseTarget()
        {
            if (IsHungAppWindow(Handle) || !Pin(true)) return;
            if (originalPin==false) pinnedByPet=true;
        }

        // Switching applications can either clear WS_EX_TOPMOST or put a
        // different topmost window above us. Leave menus and owned dialogs alone.
        bool OvertakenBy(IntPtr active)
        {
            const int RootOwner=3;
            int pid;
            return active!=IntPtr.Zero && active!=Handle &&
                GetWindowThreadProcessId(active,out pid)!=0 && pid!=self &&
                (GetWindowLong(active,-20)&ToolWindow)==0 &&
                GetAncestor(active,RootOwner)!=GetAncestor(Handle,RootOwner) &&
                Above(active,Handle);
        }

        // Called only while the target is visible. A repair must never activate
        // the target, restore it from minimized or change the original pin record.
        public void MaintainPin(IntPtr pet)
        {
            IntPtr active=GetForegroundWindow();
            if (active==lastForeground && pinCheck.IsRunning && pinCheck.ElapsedMilliseconds<250) return;
            lastForeground=active;
            pinCheck.Restart();
            if (!Pinned || OvertakenBy(active)) RaiseTarget();
            KeepInFront(pet);
        }

        public void Select()
        {
            if (!Exists) return;
            if (!originalPin.HasValue) originalPin=Pinned;
            pinCheck.Reset();
            if (Minimized) ShowWindowAsync(Handle,9);
            if (!Pinned) RaiseTarget();
            SetForegroundWindow(Handle);
        }

        // Only requested by the explicit space option in the picker.
        public bool LeaveRoom(Rectangle area,int standing)
        {
            if (!Exists || Minimized || IsHungAppWindow(Handle) || (GetWindowLong(Handle,-16)&ThickFrame)==0) return false;
            Rect prior;
            if (restore && GetWindowRect(Handle,out prior) && prior.Value==arranged) return true;
            restore=false;
            original=new Placement { Length=Marshal.SizeOf(typeof(Placement)) };
            if (!GetWindowPlacement(Handle,ref original)) return false;
            int edge=DeskLayout.EdgeFor(standing);
            int left=Math.Min(area.Width/5,edge+DeskLayout.TowerWidth(standing)+DeskLayout.Gap(standing)+16);
            int right=Math.Min(area.Width/3,Math.Max(196,(int)(standing*1.5)+32));
            int top=edge+12,bottom=DeskArt.Foot(edge)+DeskLayout.Inset(standing)+16;
            var box=new Rectangle(area.Left+left,area.Top+top,area.Width-left-right,area.Height-top-bottom);
            if (box.Width<300 || box.Height<180) return false;
            if (IsZoomed(Handle))
            {
                var normal=original;
                normal.Show=4; // SW_SHOWNOACTIVATE
                if (!SetWindowPlacement(Handle,ref normal)) return false;
            }
            if (!SetWindowPos(Handle,IntPtr.Zero,box.X,box.Y,box.Width,box.Height,NoActivate|NoZOrder))
            {
                SetWindowPlacement(Handle,ref original);
                return false;
            }
            Rect result;
            restore=GetWindowRect(Handle,out result);
            arranged=result.Value;
            return restore;
        }

        public void Restore()
        {
            if (!Exists) return;
            if (pinnedByPet && Pinned) Pin(false);
            pinnedByPet=false;
            originalPin=null;
            Rect r;
            if (!restore || Minimized || IsZoomed(Handle) ||
                !GetWindowRect(Handle,out r) || r.Value!=arranged) return;
            restore=false;
            if (original.Show==1) original.Show=4;
            original.Flags|=Async;
            SetWindowPlacement(Handle,ref original);
        }
    }
}
