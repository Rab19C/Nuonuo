using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Nuonuo
{
    static partial class Tests
    {
        [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr process,int kind);

        static void TestStability(string root)
        {
            // Simulate an eight-hour day with the production clocks, stock
            // and checkpoint format. This does not wait eight wall hours.
            var folder=Path.Combine(root,"day");
            var food=TestBowl(folder);
            food.AddSnacks(100);
            var motion=new Motion();
            var life=new Routine(motion,new Random(923));
            var table=new Dining(motion,life,food,new Random(16));
            var area=new Rectangle(0,0,1920,1040);
            var size=new Size(162,180);
            motion.Place(740,800,area,size);
            table.Arrange(area,size,180);
            int naps=0,meals=0;
            for(int i=0;i<8*3600*1000;i+=80)
            {
                var state=motion.State;
                var visit=table.State;
                if (!table.Advance(80)) life.Advance(80,180,size,area);
                if (motion.State==Activity.Sleep && state!=Activity.Sleep) naps++;
                if (table.State==Visit.Full && visit!=Visit.Full) meals++;
                Check(!table.Collapsed && life.Fatigue>=0 && life.Fatigue<=1 && table.Fullness>=0 && table.Fullness<=100,"Workday clocks");
            }
            Check(naps>=8 && meals>=7 && food.Count>=10 && food.Count<=30,"Workday drift");
            var loaded=TestBowl(folder);
            var checkpoint=new Hunger(folder,DateTime.UtcNow);
            Check(loaded.Count==food.Count && loaded.LastPosition()==food.LastPosition() &&
                Math.Abs(checkpoint.Fullness-table.Fullness)<.6,"Reopened last periodic checkpoint");
            Console.WriteLine("PASS simulated 8 hours / {0} naps / {1} meals / {2} left / restart from checkpoint",naps,meals,food.Count);
            var resumeDir=Path.Combine(root,"resume");
            var afterSleep=TestBowl(resumeDir);
            afterSleep.AddSnacks(10);
            var wake=new Dining(motion,life,afterSleep,new Random(1));
            wake.Arrange(area,size,180,new Point(600,600));
            wake.Advance(40,3*3600000);
            Check(wake.Collapsed && afterSleep.Count==10,"Unexpected offline meal");
            RunVisit(wake,10);
            Check(wake.Fullness==100 && !wake.Collapsed,"Failed recovery after long clock gap");
            Console.WriteLine("PASS simulated 3-hour timer gap / recovery");

            string ui=Path.Combine(root,"windows");
            using(var process=Process.GetCurrentProcess())
            using(var pet=NewPet(ui))
            {
                var menu=Member<ContextMenuStrip>(pet,"menu");
                pet.Switch(Activity.Idle);
                var watch=Stopwatch.StartNew();
                var before=process.TotalProcessorTime;
                menu.Show(new Point(240,240));
                PumpUntil(delegate {return watch.ElapsedMilliseconds>5000;},7000,"Timed menu");
                Check(menu.Visible,"Lost menu");
                double cpu=(process.TotalProcessorTime-before).TotalMilliseconds*100/watch.ElapsedMilliseconds;
                menu.Close();
                Console.WriteLine("SAMPLE 5s open menu: {0:F2}% of one CPU core, {1} MiB working set",cpu,process.WorkingSet64/1048576);
                Member<Timer>(pet,"timer").Stop();
                int handles=0,windows=0;
                long memory=0;
                for (int pass=0;pass<=12;pass++)
                {
                    menu.Items["Exit"].PerformClick();
                    var scene=Member<ExitScene>(pet,"protest");
                    Check(scene!=null,"No portrait");
                    var dining=Member<Dining>(pet,"dining");
                    while(!scene.Done)
                    {
                        scene.Advance(95,dining.Bowl);
                        pet.UpdateSprite();
                    }
                    pet.AdvanceProtest(20);
                    Check(Member<Decoration>(pet,"actor")==null,"Leaked exit actor");
                    for(int i=0;i<5;i++)
                    {
                        menu.Show(new Point(50,50));
                        menu.Close();
                        Application.DoEvents();
                    }
                    if(pass==0 || pass==12)
                    {
                        GC.Collect();
                        GC.WaitForPendingFinalizers();
                        GC.Collect();
                        process.Refresh();
                        int gdi=GetGuiResources(process.Handle,0),user=GetGuiResources(process.Handle,1);
                        long used=process.PrivateMemorySize64;
                        if (pass==0) { handles=gdi; windows=user; memory=used; }
                        else
                        {
                            Console.WriteLine("12 repeated exits + 60 menus: GDI {0}->{1}, USER {2}->{3}, private MiB {4}->{5}",
                                handles,gdi,windows,user,memory/1048576,used/1048576);
                            Check(gdi<=handles+6 && user<=windows+6,"GDI or USER handles grew");
                        }
                    }
                }
                pet.Close();
            }
            using(var restored=NewPet(ui))
            {
                Check(Member<FoodBowl>(restored,"stock").Count==0 && restored.Height==180,"Restart");
                restored.Close();
            }
            Console.WriteLine("PASS menu and portrait resource release / restart");
        }
    }
}
