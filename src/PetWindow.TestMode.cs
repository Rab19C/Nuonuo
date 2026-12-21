using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Nuonuo
{
    sealed partial class PetWindow
    {
        static readonly string[] ActionLabels={"发会儿呆","走一走","打个盹","刷手机","打游戏"};
        bool testing;

        void TestActions()
        {
            var tools=new ToolStripMenuItem("测试模式") { Name="TestMode",Checked=true,Visible=false };
            var unlock=menu.Items.Add("测试模式…",null,delegate { AskForTestMode(tools); });
            unlock.Name="UnlockTests";
            menu.Items.Add(tools);

            var demos=new ToolStripMenuItem("动作演示") { Name="Demos" };
            tools.DropDownItems.Add(demos);
            var actions=new ToolStripMenuItem[ActionLabels.Length];
            for(int i=0;i<actions.Length;i++)
            {
                var state=(Activity)i;
                actions[i]=new ToolStripMenuItem(ActionLabels[i],null,delegate { if (testing) Switch(state); });
                actions[i].Name="Demo"+state;
                demos.DropDownItems.Add(actions[i]);
            }
            demos.DropDownItems.Add(new ToolStripSeparator());
            var fast=new ToolStripMenuItem("快速体验一轮",null,delegate { if (testing) Resume(true); }) { Name="Fast" };
            demos.DropDownItems.Add(fast);
            var preview=demos.DropDownItems.Add("饿瘫与起身（不耗粮）",null,delegate {
                if (testing) WithFood(delegate { dining.Preview(); });
            });
            preview.Name="PreviewCollapse";
            var meal=tools.DropDownItems.Add("现在开饭",null,delegate {
                if (testing) WithFood(delegate { dining.Call(false); });
            });
            meal.Name="EatNow";
            var interval=IntervalMenu();
            tools.DropDownItems.Add(interval);
            var videos=tools.DropDownItems.Add("打开视频文件夹",null,delegate { if (testing) OpenVideos(); });
            videos.Name="VideoFolder";
            tools.DropDownItems.Add(new ToolStripSeparator());
            tools.DropDownItems.Add("退出测试模式",null,delegate {
                testing=false;
                if (dining!=null && dining.State==Visit.Preview) { dining.Cancel(); UpdateSprite(); }
                else if (!routine.Automatic || routine.Fast) Resume(false);
                refreshMenu();
            }).Name="LockTests";

            refreshMenu+=delegate {
                unlock.Visible=!testing;
                tools.Visible=testing;
                videos.Enabled=testing;
                interval.Enabled=testing && !foodUnavailable && dining!=null;
                if (interval.Enabled)
                {
                    interval.Text="饥饿间隔  ·  "+dining.IntervalMinutes+" 分钟";
                    foreach (ToolStripItem option in interval.DropDownItems)
                        if (option.Tag is int) ((ToolStripMenuItem)option).Checked=(int)option.Tag==dining.IntervalMinutes;
                }
                bool manual=testing && !DragLocked && partner==null;
                for(int i=0;i<actions.Length;i++)
                {
                    actions[i].Enabled=manual;
                    actions[i].Checked=!routine.Automatic && (int)motion.State==i;
                }
                fast.Enabled=manual;
                fast.Checked=routine.Automatic && routine.Fast;
                bool ready=testing && !DragLocked && !foodUnavailable && dining!=null && !dining.Active;
                preview.Enabled=ready;
                demos.Enabled=manual || ready;
                meal.Enabled=ready && (!stock.Paused || stock.Snacks>0);
                meal.Text=stock!=null && stock.Snacks>0 ? "现在开饭（先吃口粮，再吃文件或文件夹）" : "现在开饭（吃文件或文件夹）";
            };
        }

        void OpenVideos()
        {
            string folder=GameVideos.Folder(prefs.Root);
            try
            {
                Storage.EnsureDirectory(folder);
                Process.Start(new ProcessStartInfo(folder) { UseShellExecute=true });
                return;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.ComponentModel.Win32Exception) { }
            tray.ShowBalloonTip(4000,"无法打开视频文件夹",folder,ToolTipIcon.Warning);
        }

        void AskForTestMode(ToolStripMenuItem tools)
        {
            if (testing) return;
            bool fromPet=menu.SourceControl==this;
            Point anchor=menu.Location;
            if (!menu.Visible && anchor==Point.Empty) anchor=Cursor.Position;
            menu.Close();
            using(var dialog=new TestModeDialog(anchor))
                if (dialog.ShowDialog(this)!=DialogResult.OK) return;
            testing=true;
            refreshMenu();
            // Wait for the click that launched the dialog to finish closing
            // its menu before opening the unlocked submenu at the same spot.
            BeginInvoke(new Action(delegate {
                if (!testing || IsDisposed || Disposing) return;
                if (fromPet) menu.Show(this,PointToClient(anchor));
                else menu.Show(anchor);
                if (menu.Visible) { tools.Select(); tools.ShowDropDown(); }
            }));
        }
    }
}
