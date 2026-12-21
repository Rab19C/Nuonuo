using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nuonuo
{
    sealed class HungerDialog : Form
    {
        readonly NumericUpDown value;
        public int Minutes { get { return (int)value.Value; } }

        public HungerDialog(int minutes)
        {
            SuspendLayout();
            AutoScaleDimensions=new SizeF(96,96);
            AutoScaleMode=AutoScaleMode.Dpi;
            Font=SystemFonts.MessageBoxFont;
            Text="糯糯 · 饥饿间隔";
            FormBorderStyle=FormBorderStyle.FixedDialog;
            ShowInTaskbar=ShowIcon=MinimizeBox=MaximizeBox=false;
            StartPosition=FormStartPosition.CenterScreen;
            ClientSize=new Size(368,204);
            BackColor=SystemColors.Window;
            Controls.Add(new Label { Left=20, Top=19, AutoSize=true, Text="从吃饱到饿，发呆、散步和玩耍都用这个时长。" });
            value=new NumericUpDown { Left=20, Top=49, Width=100, Minimum=1, Maximum=Hunger.MaxMinutes, Value=minutes };
            Controls.Add(value);
            Controls.Add(new Label { Left=130, Top=52, AutoSize=true, Text="分钟（1～1440）" });
            var hint=new Label { Left=20, Top=87, AutoSize=true };
            Controls.Add(hint);
            EventHandler preview=delegate {
                int seconds=(int)Math.Round(Minutes*60/Hunger.SleepRate);
                string duration=(seconds>=3600 ? seconds/3600+" 小时 " : "")+
                    (seconds%3600>=60 ? seconds/60%60+" 分 " : "")+(seconds%60>0 ? seconds%60+" 秒" : "");
                hint.Text="睡觉时消耗翻倍，连续睡 "+duration.TrimEnd()+" 会饿。";
            };
            value.ValueChanged+=preview;
            preview(null,EventArgs.Empty);
            Controls.Add(new Label { Left=20, Top=112, AutoSize=true, ForeColor=SystemColors.GrayText,
                Text="调整后保留当前饱食度。饿满 1 小时仍会瘫下。" });
            var reset=new Button { Left=20, Top=155, Width=114, Height=30, Text="恢复默认值" };
            reset.Click+=delegate { value.Value=Hunger.DefaultMinutes; };
            var ok=new Button { Left=180, Top=155, Width=80, Height=30, Text="确定", DialogResult=DialogResult.OK };
            var cancel=new Button { Left=268, Top=155, Width=80, Height=30, Text="取消", DialogResult=DialogResult.Cancel };
            Controls.AddRange(new Control[]{reset,ok,cancel});
            AcceptButton=ok;
            CancelButton=cancel;
            Shown+=delegate { value.Select(0,value.Text.Length); };
            ResumeLayout(true);
        }
    }
}
