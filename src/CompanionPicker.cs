using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Nuonuo
{
    sealed class CompanionPicker : Form
    {
        static readonly Color Ink=Color.FromArgb(47,52,85), Muted=Color.FromArgb(92,100,137);
        readonly ListBox windows=new ListBox();
        readonly TextBox filter=new TextBox();
        readonly CheckBox arrange=new CheckBox();
        readonly Label hint=new Label();
        readonly Button accept=new Button();
        readonly PictureBox finder=new PictureBox();
        readonly Font bold;
        List<WindowTarget> all;
        bool picking;
        internal WindowTarget Choice { get; private set; }
        internal bool Arrange { get { return arrange.Checked; } }

        public CompanionPicker()
        {
            SuspendLayout();
            AutoScaleDimensions=new SizeF(96,96);
            AutoScaleMode=AutoScaleMode.Dpi;
            Font=new Font("Microsoft YaHei UI",9.5f);
            bold=new Font(Font,FontStyle.Bold);
            Text="糯糯 · 陪伴模式";
            ClientSize=new Size(514,476);
            BackColor=Color.FromArgb(247,248,255);
            ForeColor=Ink;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=MinimizeBox=ShowIcon=ShowInTaskbar=false;
            StartPosition=FormStartPosition.CenterScreen;
            TopMost=true;
            var title=new Label {Text="选一个窗口，陪你一起玩",Location=new Point(23,17),
                Font=new Font(Font.FontFamily,14,FontStyle.Bold),AutoSize=true};
            hint.SetBounds(25,53,385,27);
            hint.ForeColor=Muted;
            hint.Text="双击窗口名称，或把右侧星星拖到目标窗口上。";
            finder.SetBounds(423,12,68,64);
            finder.Cursor=Cursors.Hand;
            finder.Paint+=delegate(object sender,PaintEventArgs e) {
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                var r=finder.ClientRectangle;
                e.Graphics.FillEllipse(Brushes.Lavender,2,1,r.Width-5,r.Height-4);
                DeskArt.Star(e.Graphics,r.Width/2f,r.Height/2f,r.Height*.34f);
            };
            finder.MouseDown+=delegate(object sender,MouseEventArgs e) {
                if (e.Button!=MouseButtons.Left) return;
                picking=true;
                finder.Capture=true;
                finder.Cursor=Cursors.Cross;
                hint.Text="将鼠标移到要陪伴的窗口内，松开即可选择。";
            };
            finder.MouseUp+=delegate(object sender,MouseEventArgs e) {
                if (!picking) return;
                picking=false;
                finder.Capture=false;
                finder.Cursor=Cursors.Hand;
                Choose(Nuonuo.WindowTarget.At(Cursor.Position));
            };
            var search=new Label { Text="搜索",Left=26,Top=90,AutoSize=true,ForeColor=Muted };
            filter.SetBounds(72,87,328,30);
            filter.Name="Search";
            filter.AccessibleName="按窗口标题或软件名查找";
            filter.TabIndex=0;
            filter.TextChanged+=delegate { ApplyFilter(); };
            filter.KeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.KeyCode==Keys.Down && windows.Items.Count>0) { windows.Focus(); e.Handled=true; }
            };
            var reload=MakeButton("刷新",408,84,80,false);
            reload.Click+=delegate { Reload(); };
            windows.SetBounds(26,123,462,230);
            windows.Name="OpenWindows";
            windows.BorderStyle=BorderStyle.None;
            windows.IntegralHeight=false;
            windows.DrawMode=DrawMode.OwnerDrawFixed;
            windows.ItemHeight=46;
            windows.DrawItem+=DrawItem;
            windows.SelectedIndexChanged+=delegate {
                var choice=windows.SelectedItem as WindowTarget;
                accept.Enabled=choice!=null;
                if (choice==null) return;
                hint.Text=choice.Minimized ? "开始陪伴时，会还原这个已最小化的窗口。" :
                    "双击窗口名称，或把右侧星星拖到目标窗口上。";
            };
            windows.MouseDoubleClick+=delegate(object sender,MouseEventArgs e) {
                if (windows.IndexFromPoint(e.Location)>=0) Choose(windows.SelectedItem as WindowTarget);
            };
            arrange.SetBounds(26,364,466,26);
            arrange.Name="LeaveRoom";
            arrange.Text="调整原窗口大小，为糯糯留出位置";
            var info=new Label { Left=26,Top=392,Width=472,Height=26,ForeColor=Muted,
                Text="陪伴时窗口会置顶。最大化时建议勾选留边，结束后尝试还原。" };
            var cancel=MakeButton("取消",267,426,92,false);
            cancel.DialogResult=DialogResult.Cancel;
            StyleButton(accept,"开始陪伴",370,426,118,true);
            accept.Name="Accept";
            accept.Click+=delegate { Choose(windows.SelectedItem as WindowTarget); };
            AcceptButton=accept;
            CancelButton=cancel;
            Controls.AddRange(new Control[]{title,hint,finder,search,filter,reload,windows,arrange,info,cancel,accept});
            Shown+=delegate { windows.ItemHeight=Math.Max(46,Font.Height*2+10); Reload(); filter.Focus(); };
            ResumeLayout(true);
        }

        void StyleButton(Button b,string label,int x,int y,int width,bool primary)
        {
            b.SetBounds(x,y,width,33);
            b.Text=label;
            b.Cursor=Cursors.Hand;
            b.FlatStyle=FlatStyle.Flat;
            b.FlatAppearance.BorderSize=0;
            b.BackColor=primary ? Color.FromArgb(85,83,175) : Color.FromArgb(231,234,250);
            b.ForeColor=primary ? Color.White : Ink;
            b.Font=bold;
        }

        Button MakeButton(string label,int x,int y,int width,bool primary)
        {
            var b=new Button();
            StyleButton(b,label,x,y,width,primary);
            return b;
        }

        void DrawItem(object sender,DrawItemEventArgs e)
        {
            if (e.Index<0) return;
            var item=(WindowTarget)windows.Items[e.Index];
            var r=e.Bounds;
            bool selected=(e.State&DrawItemState.Selected)!=0;
            using(var b=new SolidBrush(selected ? Color.FromArgb(222,228,254) : Color.White))
                e.Graphics.FillRectangle(b,r);
            var flags=TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter;
            int h=r.Height/2;
            TextRenderer.DrawText(e.Graphics,item.Title,bold,new Rectangle(12,r.Y+2,r.Width-22,h),Ink,flags);
            TextRenderer.DrawText(e.Graphics,item.App+(item.Minimized?"   ·   已最小化":""),
                Font,new Rectangle(12,r.Y+h-1,r.Width-22,h),Muted,flags);
        }

        void Choose(WindowTarget target)
        {
            if (target==null || !target.Exists)
            {
                hint.Text="没选到可用窗口，请刷新列表或重新拖一下。";
                return;
            }
            Choice=target;
            DialogResult=DialogResult.OK;
        }

        void Reload()
        {
            all=Nuonuo.WindowTarget.OpenWindows();
            ApplyFilter();
        }

        void ApplyFilter()
        {
            if (all==null) return;
            var key=filter.Text.Trim();
            windows.BeginUpdate();
            windows.Items.Clear();
            foreach (var item in all)
                if ((item.Title+" "+item.App).IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0)
                    windows.Items.Add(item);
            accept.Enabled=windows.Items.Count!=0;
            if (accept.Enabled) windows.SelectedIndex=0;
            if (!accept.Enabled) hint.Text="没有匹配的窗口。请打开软件后刷新。";
            windows.EndUpdate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && bold!=null) bold.Dispose();
            base.Dispose(disposing);
        }
    }
}
