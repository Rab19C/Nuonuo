using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nuonuo
{
    sealed class TestModeDialog : Form
    {
        const string Phrase="糯糯弗糯糯";
        readonly Bitmap portrait=Clip.Render("idle",128,true);
        public TestModeDialog(Point anchor)
        {
            SuspendLayout();
            AutoScaleDimensions=new SizeF(96,96);
            AutoScaleMode=AutoScaleMode.Dpi;
            Font=SystemFonts.MessageBoxFont;
            Text="糯糯 · 测试模式";
            FormBorderStyle=FormBorderStyle.FixedDialog;
            ShowInTaskbar=ShowIcon=MinimizeBox=MaximizeBox=false;
            StartPosition=FormStartPosition.Manual;
            TopMost=true;
            ClientSize=new Size(366,182);
            BackColor=SystemColors.Window;
            var pet=new PictureBox { Image=portrait,SizeMode=PictureBoxSizeMode.Zoom,
                Left=17,Top=22,Width=72,Height=94,TabStop=false };
            var label=new Label { Name="Instruction",AutoSize=true,Left=105,Top=22,Text="为防误触，请输入「"+Phrase+"」" };
            // Keep Chinese IME composition and pasting available.
            var input=new TextBox { Name="Phrase",Left=106,Top=49,Width=238,TabIndex=0,MaxLength=64 };
            var hint=new Label { AutoSize=true,Left=105,Top=85 };
            var enter=new Button { Name="Enter",Text="进入",Left=173,Top=132,Width=80,Height=30,TabIndex=1 };
            var cancel=new Button { Name="Cancel",Text="取消",Left=264,Top=132,Width=80,Height=30,
                TabIndex=2,DialogResult=DialogResult.Cancel };
            EventHandler reset=delegate {
                enter.Enabled=input.Text.Trim().Length>0;
                hint.Text="仅本次运行有效，可随时退出。";
                hint.ForeColor=SystemColors.GrayText;
            };
            input.TextChanged+=reset;
            reset(null,EventArgs.Empty);
            enter.Click+=delegate {
                if (input.Text.Trim()==Phrase) { DialogResult=DialogResult.OK; return; }
                hint.ForeColor=Color.Firebrick;
                hint.Text="口令不对，请再试一次。";
                input.Focus();
                input.SelectAll();
            };
            Controls.AddRange(new Control[]{pet,label,input,hint,enter,cancel});
            AcceptButton=enter;
            CancelButton=cancel;
            Load+=delegate {
                var area=Screen.FromPoint(anchor).WorkingArea;
                Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
            };
            Shown+=delegate { input.Focus(); };
            ResumeLayout(true);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) portrait.Dispose();
        }
    }
}
