using System;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Nuonuo
{
    static partial class Tests
    {
        // Optional desktop test. Only click a verified control of the
        // disposable editor or our own windows, and restore the pointer.
        [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint dx,uint dy,uint data,UIntPtr extra);
        static void ClickAt(Point at,IntPtr owner,bool right=false)
        {
            PumpUntil(delegate {return Control.MouseButtons==MouseButtons.None;},300,"Pointer is busy");
            Cursor.Position=at;
            var hit=WindowFromPoint(at);
            Check(Cursor.Position==at && (hit==owner || IsChild(owner,hit)),"Target covered, no click");
            mouse_event(right ? 8u : 2u,0,0,0,UIntPtr.Zero);
            mouse_event(right ? 16u : 4u,0,0,0,UIntPtr.Zero);
            Application.DoEvents();
        }

        static void ClickMenuItem(ToolStripItem item)
        {
            var strip=item.GetCurrentParent();
            var rect=item.Bounds;
            Check(strip.Visible && item.Available && item.Enabled,"Menu item unavailable "+item.Name);
            ClickAt(strip.PointToScreen(new Point(rect.Left+rect.Width/2,rect.Top+rect.Height/2)),strip.Handle);
        }

        static void TestOutsideClick(string root)
        {
            var saved=Cursor.Position;
            var token="Nuonuo-Menu-"+Guid.NewGuid().ToString("N").Substring(0,8);
            using(var app=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--editor "+token)
                { UseShellExecute=false,CreateNoWindow=true }))
            try
            {
                PumpUntil(delegate { app.Refresh(); return app.MainWindowHandle!=IntPtr.Zero; },5000,"Editor not ready");
                IntPtr editor=app.MainWindowHandle;
                var target=WindowTarget.OpenWindows().Find(t=>t.Handle==editor && t.Title==token);
                Check(target!=null,"Wrong editor");
                Point outside=target.Bounds.Location;
                outside.Offset(54,88);
                using(var pet=NewPet(root))
                {
                    var main=Member<ContextMenuStrip>(pet,"menu");
                    var bowl=Member<BowlWindow>(pet,"bowl");
                    var food=Member<ContextMenuStrip>(pet,"foodMenu");
                    pet.Switch(Activity.Idle);
                    var motion=Member<Motion>(pet,"motion");
                    motion.Place(1130,540,Member<Rectangle>(pet,"desktop"),new Size(162,180));
                    pet.UpdateSprite();
                    ClickAt(outside,editor);
                    PumpUntil(delegate {return GetForegroundWindow()==editor;},1000,"Editor did not activate");
                    ClickAt(pet.PointToScreen(new Point(pet.Width/2,70)),pet.Handle,true);
                    PumpUntil(delegate {return main.Visible;},1500,"No pet menu");
                    Check(!main.Bounds.Contains(outside),"Reposition test target");
                    ClickAt(outside,editor);
                    PumpUntil(delegate {return !main.Visible;},800,"Pet menu stayed open after clicking active app");
                    Check(GetForegroundWindow()==editor,"Did not pass click to editor");
                    ClickAt(bowl.PointToScreen(new Point(bowl.Width/2,bowl.Height-12)),bowl.Handle,true);
                    PumpUntil(delegate {return food.Visible;},1500,"No bowl menu");
                    Check(food.Items["HungerInterval"]==null && food.Items["VideoFolder"]==null,"Test settings in bowl");
                    ClickAt(outside,editor);
                    PumpUntil(delegate {return !food.Visible;},800,"Bowl menu stayed open");
                    var tray=Member<NotifyIcon>(pet,"tray");
                    tray.ContextMenuStrip.Show(new Point(970,135));
                    Application.DoEvents();
                    Check(main.Visible,"Missing tray menu");
                    var sub=(ToolStripMenuItem)main.Items["Food"];
                    sub.ShowDropDown();
                    PumpUntil(delegate {return sub.DropDown.Visible;},1200,"No food submenu");
                    var blank=new Point(target.Bounds.Left+40,target.Bounds.Bottom-40);
                    Check(WindowFromPoint(blank)==editor,"Blank area covered");
                    ClickAt(blank,editor);
                    PumpUntil(delegate {
                        app.Refresh();
                        return !main.Visible && !sub.DropDown.Visible && app.MainWindowTitle==token+"-blank";
                    },1200,"Tray menu stayed open or consumed the blank area click");
                    Console.WriteLine("PASS pet, bowl and tray with submenu / clicks on editor and blank background");
                    ClickAt(pet.PointToScreen(new Point(pet.Width/2,70)),pet.Handle,true);
                    PumpUntil(delegate {return main.Visible;},1500,"No second pet menu");
                    EnterPhrase(pet,false,true);
                    var tools=(ToolStripMenuItem)main.Items["TestMode"];
                    PumpUntil(delegate {return main.Visible && tools.DropDown.Visible;},1200,"Test menu lost after click");
                    Check(!main.Items["ExitNow"].Available,"Unlock changed pet menu to tray menu");
                    var demos=(ToolStripMenuItem)tools.DropDownItems["Demos"];
                    ClickMenuItem(demos);
                    PumpUntil(delegate {return demos.DropDown.Visible;},1200,"Missed nested menu");
                    ClickMenuItem(demos.DropDownItems["DemoPhone"]);
                    PumpUntil(delegate {return !main.Visible && motion.State==Activity.Phone;},1200,"Lost action click");
                    ClickAt(pet.PointToScreen(new Point(pet.Width/2,70)),pet.Handle,true);
                    PumpUntil(delegate {return main.Visible;},1500,"No unlocked pet menu");
                    ClickMenuItem(tools);
                    PumpUntil(delegate {return tools.DropDown.Visible;},1200,"No test submenu");
                    ClickMenuItem(tools.DropDownItems["LockTests"]);
                    PumpUntil(delegate {return !main.Visible && !Member<bool>(pet,"testing");},1000,"Test submenu stayed open");
                    Console.WriteLine("PASS mouse enters and leaves test mode / three-level menu selection");
                }
            }
            finally
            {
                Cursor.Position=saved;
                if (!app.HasExited) app.CloseMainWindow();
            }
        }
    }
}
