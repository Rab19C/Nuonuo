using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Nuonuo
{
    static partial class Tests
    {
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,int command);

        static WindowTarget FindTestEditor(Process app,string token)
        {
            PumpUntil(delegate { app.Refresh(); return app.MainWindowHandle!=IntPtr.Zero; },5000,"No test editor");
            var window=WindowTarget.OpenWindows().Find(t=>t.Title==token && t.Handle==app.MainWindowHandle);
            Check(window!=null,"Wrong test window");
            return window;
        }

        static void CheckCompanionLayers(PetWindow pet,WindowTarget target,WindowTarget other,Rectangle original)
        {
            var sample=new Point(original.Left+120,original.Top+110);
            PumpUntil(()=>target.Pinned && IsChild(target.Handle,WindowFromPoint(sample)),2000,
                "Another window covered the selected editor");
            Check(target.Bounds==original && GetForegroundWindow()==other.Handle,"Moved target or stole focus");
            int pieces=0;
            foreach(Form f in Application.OpenForms)
            {
                if (!f.Visible || (f!=pet && !(f is Decoration))) continue;
                Check((GetWindowLong(f.Handle,-20)&8)!=0,"Companion artwork lost topmost");
                IntPtr current=f.Handle;
                for(int i=0;i<256 && current!=IntPtr.Zero;i++)
                {
                    current=GetWindow(current,3);
                    Check(current!=other.Handle,"Other editor above TV or pet");
                }
                pieces++;
            }
            Check(pieces==6,"Missing pet, edge or console");
        }

        // Two real, overlapping windows outside the pet process. Click only the
        // verified test controls and put the mouse back afterwards.
        static void TestCompanionPin(string root)
        {
            var mouse=Cursor.Position;
            string token="Nuonuo-Pin-"+Guid.NewGuid().ToString("N").Substring(0,8);
            using (var a=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--editor "+token+"A")
                { UseShellExecute=false,CreateNoWindow=true }))
            using (var b=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--editor "+token+"B")
                { UseShellExecute=false,CreateNoWindow=true }))
            try
            {
                var target=FindTestEditor(a,token+"A");
                var other=FindTestEditor(b,token+"B");
                Check(SetWindowPos(other.Handle,IntPtr.Zero,50,45,1140,780,16),"Cannot place background editor");
                var original=target.Bounds;
                var outside=new Point(103,97);
                var inside=new Point(original.Left+120,original.Top+110);
                using (var pet=NewPet(root))
                {
                    var menu=Member<ContextMenuStrip>(pet,"menu");
                    pet.StartCompanion(target,false);
                    ClickAt(inside,target.Handle);
                    ClickAt(outside,other.Handle);
                    PumpUntil(()=>GetForegroundWindow()==other.Handle,1200,"Background editor not active");
                    CheckCompanionLayers(pet,target,other,original);
                    Console.WriteLine("PASS ordinary background click / editor, TV and pet still above it");

                    // Simulate a player which clears WS_EX_TOPMOST when it loses focus.
                    ClickAt(inside,target.Handle);
                    Check(SetWindowPos(target.Handle,new IntPtr(-2),0,0,0,0,19) && !target.Pinned,"Cannot simulate unpin");
                    ClickAt(outside,other.Handle);
                    CheckCompanionLayers(pet,target,other,original);
                    Check(SetWindowPos(target.Handle,new IntPtr(-2),0,0,0,0,19) && !target.Pinned,"Cannot simulate delayed unpin");
                    CheckCompanionLayers(pet,target,other,original);
                    Console.WriteLine("PASS recovered a lost pin without moving the window or taking keyboard focus");

                    ClickAt(inside,target.Handle);
                    Check(SetWindowPos(other.Handle,new IntPtr(-1),0,0,0,0,19),"Cannot raise second editor");
                    ClickAt(outside,other.Handle);
                    CheckCompanionLayers(pet,target,other,original);
                    Check(other.Pinned,"Changed a different app's topmost flag");
                    SetWindowPos(other.Handle,new IntPtr(-2),0,0,0,0,19);
                    Console.WriteLine("PASS other topmost editor remains focused behind all six pieces and target");

                    ChangeVisibility(target,pet,true);
                    SetWindowPos(target.Handle,new IntPtr(-2),0,0,0,0,19);
                    pet.UpdateSprite();
                    Check(target.Minimized && !target.Pinned,"Re-pinned or restored minimized target");
                    ChangeVisibility(target,pet,false);
                    PumpUntil(()=>target.Pinned,1800,"No pin after restoring editor");
                    pet.StartCompanion(other,false);
                    Check(!target.Pinned && other.Pinned,"Switch left previous editor pinned");
                    menu.Items["EndCompanion"].PerformClick();
                    Check(!other.Pinned,"New pin survived detach");

                    ShowWindowAsync(other.Handle,6);
                    PumpUntil(()=>other.Minimized,1500,"Second editor not minimized");
                    ClickAt(inside,target.Handle);
                    Check(SetWindowPos(target.Handle,new IntPtr(-1),0,0,0,0,19),"Cannot seed original pin");
                    PumpUntil(()=>target.Pinned,1200,"Original pin missing before selection");
                    pet.StartCompanion(target,false);
                    Check(Member<WindowTarget>(pet,"partner")==target && target.Pinned,"Lost pin on selecting target again");
                    Check(SetWindowPos(target.Handle,new IntPtr(-2),0,0,0,0,19) && !target.Pinned,"Cannot clear original pin");
                    PumpUntil(()=>target.Pinned,1800,"Original pin did not recover");
                    menu.Items["EndCompanion"].PerformClick();
                    Check(target.Pinned,"A repaired pre-existing pin disappeared on exit");
                    pet.Close();
                    Console.WriteLine("PASS minimize / restore / change target / preserve original pin after repair");
                }
            }
            finally
            {
                Cursor.Position=mouse;
                if (!a.HasExited) a.CloseMainWindow();
                if (!b.HasExited) b.CloseMainWindow();
            }
        }
    }
}
