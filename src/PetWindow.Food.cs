using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Nuonuo
{
    sealed partial class PetWindow
    {
        readonly ContextMenuStrip foodMenu = new ContextMenuStrip();
        BowlWindow bowl;
        FoodBowl stock;
        Dining dining;
        bool foodUnavailable,foodBusy;
        double refreshElapsed;

        void OpenBowl()
        {
            WithFood(delegate {
                stock = new FoodBowl(prefs.Root,recycle);
                bool paused=stock.Paused;
                dining = new Dining(motion,routine,stock,new Random());
                int total=stock.OfflineSnacks+stock.OfflineFiles;
                if (total>0)
                {
                    string receipt="离线吃了 "+total+" 份（口粮 "+stock.OfflineSnacks+" · 文件及文件夹 "+stock.OfflineFiles+"）";
                    foodMenu.Items.Insert(1,new ToolStripMenuItem(receipt) { Name="OfflineMeal",Enabled=false });
                    var items=((ToolStripMenuItem)menu.Items["Food"]).DropDownItems;
                    items.Insert(0,new ToolStripMenuItem(receipt) { Name="OfflineMeal",Enabled=false });
                    items.Insert(1,new ToolStripSeparator());
                }
                if (!paused && stock.Paused)
                    tray.ShowBalloonTip(5000,"文件投喂已暂停","离线进食时有原件无法回收。检查占用或回收站设置后，可右键饭盆重试。",ToolTipIcon.Warning);
                Point? saved=stock.LastPosition();
                if (previous!=null && saved.HasValue && previous.Area!=desktop)
                {
                    saved=previous.Map(saved.Value,home);
                    stock.Remember(saved.Value);
                }
                if (saved.HasValue && previous!=null && !missing)
                {
                    // Leave room to grab the bowl on a random restart.
                    int gap=Dining.Spacing(height,Dining.DishWidth(desktop,height));
                    for (int n=0;n<12 && Math.Abs(motion.X-saved.Value.X)<gap &&
                        Math.Abs(motion.Floor-saved.Value.Y)<height;n++)
                    {
                        var spawn=home.Spawn(clip.TravelSize,placement);
                        motion.Place(spawn.X,spawn.Y,desktop,clip.TravelSize);
                    }
                }
                dining.Arrange(desktop,clip.TravelSize,height,saved);
                RememberHome();
                dining.Save();
                bowl = new BowlWindow(foodMenu,OpenFolder,Feed,PlaceBowl);
                UpdateSprite();
            });
        }

        void WithFood(Action action)
        {
            if (foodUnavailable || foodBusy) return;
            foodBusy=true;
            try { action(); return; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            finally { foodBusy=false; }
            StopMeal();
            foodUnavailable = true;
            if (bowl!=null) bowl.Hide();
            tray.ShowBalloonTip(5000,"糯糯","饭盆读写失败，已暂停投喂。请检查目录权限和剩余空间后重启。",ToolTipIcon.Warning);
        }

        void SaveHunger()
        {
            if (dining==null || foodUnavailable) return;
            try { dining.SaveForExit(); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        void StopMeal()
        {
            if (dining!=null && dining.State!=Visit.Collapsed) dining.Cancel();
        }

        void ArrangeBowl()
        {
            WithFood(delegate { dining.Arrange(desktop,clip.TravelSize,height); });
        }

        bool AtTable(double ms,double actual)
        {
            bool occupied=false;
            WithFood(delegate {
                refreshElapsed+=actual;
                if (refreshElapsed>=600)
                {
                    stock.Refresh();
                    refreshElapsed=0;
                }
                bool paused=stock.Paused;
                occupied=dining.Advance(ms,actual);
                if (!paused && stock.Paused)
                    tray.ShowBalloonTip(5000,"文件投喂已暂停","暂时无法送入 Windows 回收站。请检查文件占用或回收站设置，右键饭盆可重试。",ToolTipIcon.Warning);
            });
            return occupied;
        }

        void OpenFolder()
        {
            OpenStorage(stock.Folder);
        }

        void OpenStorage(string path)
        {
            WithFood(delegate {
                Storage.EnsureDirectory(path);
                stock.Refresh();
                try { Process.Start(new ProcessStartInfo(path) { UseShellExecute=true }); }
                catch (System.ComponentModel.Win32Exception) {
                    tray.ShowBalloonTip(3000,"糯糯",path,ToolTipIcon.Info);
                }
            });
        }

        void PlaceBowl(Point foot, bool save)
        {
            WithFood(delegate { dining.Drag(foot,save); UpdateSprite(); });
        }

        bool Confirm(int count)
        {
            string message="将把 "+count+" 个项目的原件移入饭盆，原位置不再保留。\r\n"+
                "一个文件夹算一份，包含所有子目录。直接放到饭盆文件夹里的项目也会被吃。\r\n\r\n"+
                "退出后糯糯也会吃饭，下次启动时可能一次回收多份下线前投喂的原件。\r\n"+
                "糯糯吃掉的东西会进入 Windows 回收站。点「还原」后，原件会回到「糯糯回收站」。"+
                "清空 Windows 回收站后就无法从那里还原了。\r\n\r\n"+
                "确认后，此 Windows 用户再次拖入时直接移动，不再提示。确定投喂吗？";
            return MessageBox.Show(bowl,message,"首次投喂 · 移动原件",MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
        }

        void Feed(string[] paths)
        {
            WithFood(delegate {
                bool cancelled=false;
                int count=stock.Accept(paths,delegate(int n) { cancelled=!Confirm(n); return !cancelled; });
                if (cancelled) return;
                if (count>0) bowl.Acknowledge();
                if (count!=paths.Length)
                    tray.ShowBalloonTip(4500,"饭盆收到了 "+count+" 份",
                        "部分项目未接收。请检查原位置和饭盆。跨盘移动中断时也请检查糯糯数据目录下的「未完成的投喂」。",ToolTipIcon.Info);
                UpdateSprite();
            });
            clock.Restart();
        }

        void ChooseInterval(int minutes)
        {
            if (!testing || foodBusy || foodUnavailable || dining==null) return;
            foodBusy=true;
            try
            {
                if (minutes==0)
                {
                    using (var dialog=new HungerDialog(dining.IntervalMinutes))
                    {
                        if (dialog.ShowDialog(this)!=DialogResult.OK) return;
                        minutes=dialog.Minutes;
                    }
                }
                dining.SetInterval(minutes);
                return;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            finally { foodBusy=false; clock.Restart(); }
            tray.ShowBalloonTip(4000,"间隔未更改","无法保存饥饿间隔，请检查目录权限和剩余空间。",ToolTipIcon.Warning);
        }

        ToolStripMenuItem IntervalMenu()
        {
            var interval=new ToolStripMenuItem("饥饿间隔") { Name="HungerInterval" };
            foreach (int preset in new[]{15,30,Hunger.DefaultMinutes,90,120,180})
            {
                int minutes=preset;
                var choice=interval.DropDownItems.Add(minutes+" 分钟"+(minutes==Hunger.DefaultMinutes?"  ·  默认":""),
                    null,delegate { ChooseInterval(minutes); });
                choice.Tag=minutes;
            }
            interval.DropDownItems.Add(new ToolStripSeparator());
            interval.DropDownItems.Add("自定义…",null,delegate { ChooseInterval(0); }).Name="CustomInterval";
            return interval;
        }

        void AddFoodActions(ToolStripItemCollection items)
        {
            foreach (int amount in new[]{10,100})
            {
                int n=amount;
                items.Add("一键投喂 "+n+" 份",null,delegate {
                    WithFood(delegate { stock.AddSnacks(n); bowl.Acknowledge(); UpdateSprite(); });
                });
            }
            var clear=items.Add("清空口粮",null,delegate {
                WithFood(delegate { stock.ClearSnacks(); UpdateSprite(); });
            });
            clear.Name="ClearSnacks";
            items.Add(new ToolStripSeparator());
            var carry=items.Add("让糯糯搬饭盆",null,delegate { WithFood(delegate { dining.Call(true); }); });
            var retry=items.Add("重试未回收的项目",null,delegate { WithFood(delegate { stock.Retry(); }); });
            items.Add(new ToolStripSeparator());
            items.Add("打开饭盆文件夹",null,delegate { OpenFolder(); });
            items.Add("打开 Windows 回收站（还原）",null,delegate {
                try { Process.Start("explorer.exe","shell:RecycleBinFolder"); }
                catch (System.ComponentModel.Win32Exception) {
                    tray.ShowBalloonTip(3000,"糯糯","请从桌面打开 Windows 回收站。",ToolTipIcon.Info);
                }
            });
            items.Add("打开糯糯回收站（已还原）",null,delegate { OpenStorage(stock.Archive); });
            refreshMenu+=delegate {
                if (foodUnavailable || dining==null) return;
                clear.Text="清空口粮（"+stock.Snacks+" 份）";
                clear.Enabled=stock.Snacks>0;
                carry.Enabled=!InTransit && !Protesting && !dining.Collapsed && !dining.Active;
                retry.Visible=stock.Paused;
            };
        }

        string FoodStatus()
        {
            if (foodUnavailable || stock==null) return "饭盆暂不可用";
            string state=missing ? "等屏幕恢复" : trip!=null ? "搬家中" :
                dining.State==Visit.Waiting ? "恢复餐还差 "+dining.RecoveryLeft+" 份" :
                dining.State==Visit.Collapsed ? "饿瘫了 · 满 10 份起身" :
                dining.DragLocked && dining.State!=Visit.Preview ? "恢复中 · 暂不可拖动" :
                dining.Fullness<=0 ? "饿了 "+dining.MinutesEmpty+" 分钟" : "饱食 "+(int)Math.Ceiling(dining.Fullness)+"%";
            return "饭盆  ·  "+stock.Count+" 份（口粮 "+stock.Snacks+" · 文件及文件夹 "+stock.FileCount+"） · "+
                state+(stock.Paused?" · 文件暂停":"");
        }

        void FoodActions()
        {
            var food = new ToolStripMenuItem("饭盆") { Name="Food" };
            menu.Items.Add(food);
            AddFoodActions(food.DropDownItems);
            var info = new ToolStripMenuItem { Enabled=false };
            foodMenu.Items.Add(info);
            foodMenu.Items.Add(new ToolStripSeparator());
            AddFoodActions(foodMenu.Items);
            refreshMenu += delegate {
                info.Text=food.Text=FoodStatus();
                food.Enabled=!foodUnavailable;
            };
        }
    }
}
