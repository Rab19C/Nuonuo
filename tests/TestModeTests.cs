using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nuonuo
{
    static partial class Tests
    {
        static void EnterPhrase(PetWindow pet,bool cancel,bool click=false)
        {
            var menu=Member<ContextMenuStrip>(pet,"menu");
            bool seen=false,rejected=false;
            using (var fill=new Timer { Interval=70 })
            {
                fill.Tick+=delegate {
                    TestModeDialog dialog=null;
                    foreach(Form form in Application.OpenForms)
                        if(form is TestModeDialog) dialog=(TestModeDialog)form;
                    if (dialog==null) return;
                    fill.Stop();
                    var input=(TextBox)dialog.Controls["Phrase"];
                    var enter=(Button)dialog.Controls["Enter"];
                    seen=!enter.Enabled && dialog.Controls["Instruction"].Text.Contains("糯糯弗糯糯");
                    input.Text="糯糯不糯糯";
                    enter.PerformClick();
                    rejected=dialog.DialogResult==DialogResult.None && !Member<bool>(pet,"testing") &&
                        dialog.Controls["Instruction"].Text.Contains("糯糯弗糯糯");
                    if (cancel) ((Button)dialog.CancelButton).PerformClick();
                    else
                    {
                        input.Text="糯糯弗糯糯";
                        ((Button)dialog.AcceptButton).PerformClick();
                        if (dialog.DialogResult!=DialogResult.OK) dialog.Close();
                    }
                };
                fill.Start();
                if (click)
                {
                    ClickMenuItem(menu.Items["UnlockTests"]);
                    PumpUntil(delegate {return seen;},2000,"No dialog after mouse click");
                }
                else menu.Items["UnlockTests"].PerformClick();
                Application.DoEvents();
            }
            Check(seen && rejected && Member<bool>(pet,"testing")!=cancel,"Phrase, cancel or acceptance");
        }

        static void Unlock(PetWindow pet)
        {
            var menu=Member<ContextMenuStrip>(pet,"menu");
            menu.Show(pet,new Point(30,40));
            EnterPhrase(pet,false);
            var tools=(ToolStripMenuItem)menu.Items["TestMode"];
            Check(menu.Visible && tools.Available && tools.DropDown.Visible && !menu.Items["UnlockTests"].Available,"No tools after unlock");
            menu.Close();
        }

        static void TestMode(string root)
        {
            using(var pet=NewPet(root))
            {
                var menu=Member<ContextMenuStrip>(pet,"menu");
                var food=Member<ContextMenuStrip>(pet,"foodMenu");
                var routine=Member<Routine>(pet,"routine");
                var dining=Member<Dining>(pet,"dining");
                var tests=(ToolStripMenuItem)menu.Items["TestMode"];
                var interval=(ToolStripMenuItem)tests.DropDownItems["HungerInterval"];
                var videos=tests.DropDownItems["VideoFolder"];
                menu.Show(pet,new Point(50,50));
                Check(!interval.Enabled && !videos.Enabled && menu.Items["VideoFolder"]==null &&
                    menu.Items["HungerInterval"]==null && food.Items["VideoFolder"]==null && food.Items["HungerInterval"]==null,
                    "Exposed settings");
                interval.DropDownItems[0].PerformClick();
                Check(dining.IntervalMinutes==60,"Hidden interval changed");
                Check(!tests.Available && menu.Items["UnlockTests"].Available && menu.Items["Demos"]==null &&
                    menu.Items["EatNow"]==null && food.Items["EatNow"]==null && food.Items["ClearSnacks"]!=null &&
                    ((ToolStripMenuItem)menu.Items["Food"]).DropDownItems["EatNow"]==null,"Test commands leaked");
                EnterPhrase(pet,true);
                Check(!tests.Available && !menu.Visible,"Cancelled unlock");
                SendMouse(pet,0x203,1,65,88);
                SendMouse(pet,0x202,0,65,88);
                tests.DropDownItems["EatNow"].PerformClick();
                menu.Items.Find("Fast",true)[0].PerformClick();
                Check(routine.Automatic && !routine.Fast && !dining.Active && dining.Fullness>99,"Hidden shortcut");
                Unlock(pet);
                Check(videos.Enabled && interval.Enabled && videos.Text=="打开视频文件夹","Settings unavailable");
                var demos=(ToolStripMenuItem)tests.DropDownItems["Demos"];
                foreach (Activity state in Enum.GetValues(typeof(Activity)))
                {
                    demos.DropDownItems["Demo"+state].PerformClick();
                    Check(!routine.Automatic && Member<Motion>(pet,"motion").State==state,"Missing "+state);
                }
                tests.DropDownItems["LockTests"].PerformClick();
                Check(!interval.Enabled && !videos.Enabled,"Settings still enabled");
                Check(routine.Automatic && !routine.Fast && !tests.Available && menu.Items["UnlockTests"].Available,"Manual mode after locking");
                Unlock(pet);
                demos.DropDownItems["PreviewCollapse"].PerformClick();
                Check(dining.State==Visit.Preview,"Missing preview");
                tests.DropDownItems["LockTests"].PerformClick();
                Check(!dining.DragLocked && dining.Fullness>99,"Preview lock leaked");
                Unlock(pet);
                var stock=Member<FoodBowl>(pet,"stock");
                stock.AddSnacks(10);
                tests.DropDownItems["EatNow"].PerformClick();
                Check(dining.Active && dining.Fullness==0,"Missing test meal");
                tests.DropDownItems["LockTests"].PerformClick();
                Check(dining.Active,"Real meal cancelled on lock");
                RunVisit(dining,10);
                Unlock(pet);
                pet.Close();
            }
            using(var pet=NewPet(root))
                Check(!Member<bool>(pet,"testing"),"Test mode persisted");
            Console.WriteLine("PASS hidden tools, cancelled/wrong/right phrase, five actions, unlock shortcut, exit mode, meal and restart");
        }
    }
}
