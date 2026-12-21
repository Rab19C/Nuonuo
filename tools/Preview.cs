using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace Nuonuo
{
    static class Preview
    {
        // Render the real frames at desktop size, with a fixed origin in each column.
        static void Main(string[] args)
        {
            if (args.Length==0 || args[0]=="--videos") RenderVideos();
            if (args.Length!=0 && args[0]=="--videos") return;
            if (args.Length==0 || args[0]=="--exit") RenderExit();
            if (args.Length!=0 && args[0]=="--exit") return;
            if (args.Length==0 || args[0]=="--companion") RenderCompanion();
            if (args.Length!=0 && args[0]=="--companion") return;
            if (args.Length==0 || args[0]=="--move") RenderMove();
            if (args.Length!=0 && args[0]=="--move") return;
            RenderPlay();
            if (args.Length!=0 && args[0]=="--play") return;
            Render(false);
            Render(true);
            RenderMeals();
            RenderCarry();
            RenderHunger();
        }

        static void RenderVideos()
        {
            const int w=720,h=336,height=270,frames=30;
            var area=new Rectangle(0,0,w,h);
            var layout=DeskLayout.ForPlay(new Point(582,304),height,area);
            var names=new[]{"小爱","老己","菲比啾比"};
            using(var clip=new Clip())
            using(var sheet=new Bitmap(w,h*frames*names.Length))
            using(var g=Graphics.FromImage(sheet))
            using(var sky=new LinearGradientBrush(area,Color.FromArgb(76,88,141),Color.FromArgb(23,29,58),60))
            using(var tower=Clip.Render("console",DeskLayout.TowerWidth(height),true))
            using(var tv=DeskArt.Monitor(height,0))
            {
                clip.SetHeight(height);
                int index=0;
                foreach(string name in names)
                using(var video=new MovieReader("Games."+name+".mp4"))
                for (int n=0;n<frames+24;n++)
                {
                    long time;
                    using (var frame=video.Next(long.MinValue,()=>false,out time))
                    {
                        if (n<24) continue;
                        DeskArt.DrawVideo(tv,height,frame);
                    }
                    g.ResetTransform();
                    g.TranslateTransform(0,index*h);
                    g.FillRectangle(sky,area);
                    g.DrawImageUnscaled(tower,layout.Tower);
                    g.DrawImageUnscaled(tv,layout.Monitor);
                    var pet=clip.Get(Activity.Game,index*1000/GameVideos.Fps,true);
                    g.DrawImageUnscaled(pet,layout.Seat.X-pet.Width/2,layout.Seat.Y-pet.Height);
                    index++;
                }
                sheet.Save("build/videos.png",ImageFormat.Png);
            }
        }

        static void RenderExit()
        {
            const int w=820,h=420,height=156,frames=146;
            var area=new Rectangle(0,0,w,h);
            var start=new Point(462,376);
            var bowl=new Point(205,375);
            int width=Dining.DishWidth(area,height);
            using(var clip=new Clip())
            using(var act=new ExitScene(area,start,height,width,bowl))
            using(var movie=new Bitmap(w,h*frames))
            using(var g=Graphics.FromImage(movie))
            using(var bg=new LinearGradientBrush(area,Color.FromArgb(61,76,118),Color.FromArgb(23,29,58),66))
            using(var gold=new SolidBrush(Color.FromArgb(255,221,143)))
            using(var pale=new SolidBrush(Color.FromArgb(226,233,255)))
            using(var title=new Font("Microsoft YaHei UI",22,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var sub=new Font("Microsoft YaHei UI",16,GraphicsUnit.Pixel))
            using(var dish=Clip.Render("bowlFull",width,true))
            {
                bg.WrapMode=WrapMode.TileFlipXY;
                clip.SetHeight(height);
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                for(int i=0;i<frames;i++)
                {
                    g.ResetClip();
                    g.ResetTransform();
                    g.TranslateTransform(0,i*h);
                    g.SetClip(area);
                    g.FillRectangle(bg,area);
                    int t=i*50-650;
                    if (t>0) act.Advance(50,bowl);
                    g.DrawString("退出演出",title,gold,30,23);
                    string line=t<0 ? "清醒中，饭盆里有 99 份" : act.Done ? "还差一份，糯糯留下了" :
                        t>=act.AtBowl ? "她指了指饭盆" : t>=act.ReturnAt ? "跑回饭盆旁边" :
                        t>=act.ReturnAt-1900 ? "被她发现了！" : "点击「退出糯糯」";
                    g.DrawString(line,sub,pale,31,62);
                    Point pos;
                    Bitmap frame;
                    if(t<0 || act.Done)
                    {
                        var feet=t<0 ? start : act.Feet;
                        frame=clip.Get(Activity.Idle,i*50,true);
                        pos=new Point(feet.X-frame.Width/2,feet.Y-frame.Height);
                    }
                    else frame=act.Frame(clip,out pos);
                    g.DrawImageUnscaled(dish,bowl.X-dish.Width/2,bowl.Y-dish.Height);
                    g.DrawImageUnscaled(frame,pos);
                }
                movie.Save("build/exit.png",ImageFormat.Png);
            }
        }

        // The note is a synthetic window. Never sample the user's desktop.
        static void RenderCompanion()
        {
            const int w=820,h=420,count=152,standing=152,freeHeight=270;
            var app=new Rectangle(106,90,448,248);
            var layout=DeskLayout.ForWindow(app,new Rectangle(0,0,w,h),standing);
            var free=DeskLayout.ForPlay(new Point(630,370),freeHeight,new Rectangle(0,0,w,h));
            var notes=new[]{"今天，糯糯陪我写日记。","我才写了两行，她就睡着了……","睡醒第一件事，吃饭！","吃饱了，继续陪我。"};
            var starts=new[]{22,41,65,89};
            using(var clip=new Clip())
            using(var movie=new Bitmap(w,h*count))
            using(var g=Graphics.FromImage(movie))
            using(var title=new Font("Microsoft YaHei UI",20,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var body=new Font("Microsoft YaHei UI",17,GraphicsUnit.Pixel))
            using(var small=new Font("Microsoft YaHei UI",14,GraphicsUnit.Pixel))
            using(var ink=new SolidBrush(Color.FromArgb(54,63,96)))
            using(var caption=new SolidBrush(Color.FromArgb(208,224,255)))
            using(var gold=new SolidBrush(Color.FromArgb(255,219,137)))
            using(var sky=new LinearGradientBrush(new Rectangle(0,0,w,h),Color.FromArgb(63,73,112),Color.FromArgb(28,34,64),55))
            using(var tower=Clip.Render("console",DeskLayout.TowerWidth(standing),true))
            using(var bigTower=Clip.Render("console",DeskLayout.TowerWidth(freeHeight),true))
            using(var bowl=Clip.Render("bowlFull",Dining.DishWidth(app,standing),true))
            {
                var bezels=new Bitmap[4];
                for(int n=0;n<4;n++) bezels[n]=DeskArt.Frame(app.Size,layout.Edge,n);
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                clip.SetHeight(freeHeight);
                for(int i=0;i<count;i++)
                {
                    g.ResetTransform();
                    g.TranslateTransform(0,i*h);
                    g.FillRectangle(sky,0,0,w,h);
                    g.DrawString(i<22 ? "自由活动模式" : "陪伴模式",title,gold,30,19);
                    g.DrawString(i<22 ? "自己玩一会儿" : i<41 ? "窗口置顶，直接在里面操作" :
                        i<65 ? "她睡着了，你还可以继续写" : i<89 ? "她去吃饭，窗口留在原位" : i<110 ? "吃完又抱起了手柄" :
                        i<136 ? "窗口最小化，她去刷会儿手机" : "还原窗口，她回来接着玩",
                        body,caption,i<22?183:142,22);
                    if (i<22)
                    {
                        using(var mini=DeskArt.Monitor(freeHeight,(int)(i*.625)%12))
                        {
                            g.DrawImageUnscaled(bigTower,free.Tower);
                            g.DrawImageUnscaled(mini,free.Monitor);
                            var player=clip.Get(Activity.Game,i*100,true);
                            g.DrawImageUnscaled(player,free.Seat.X-player.Width/2,free.Seat.Y-player.Height);
                        }
                        continue;
                    }
                    if (i==22) clip.SetHeight(standing);
                    if (i>=110 && i<136)
                    {
                        int t=(i-110)*100;
                        var phone=clip.Get(Activity.Phone,t,false,t<Phone.Opening ? Phone.Start(t) :
                            t>=2100 && t<2350 ? PhonePose.Swipe : PhonePose.Look);
                        g.DrawImageUnscaled(phone,layout.Seat.X-phone.Width/2,layout.Seat.Y-phone.Height);
                        g.DrawImageUnscaled(bowl,layout.Dish.X-bowl.Width/2,layout.Dish.Y-bowl.Height);
                        continue;
                    }
                    for(int n=0;n<4;n++)
                    {
                        var r=DeskArt.Strip(app.Size,layout.Edge,n);
                        g.DrawImageUnscaled(bezels[n],app.Left+r.X,app.Top+r.Y);
                    }
                    g.FillRectangle(Brushes.White,app);
                    g.FillRectangle(Brushes.AliceBlue,app.Left,app.Top,app.Width,34);
                    g.DrawString("观察日记.txt    ·    记事本",small,ink,app.Left+12,app.Top+7);
                    g.DrawString("－     □     ×",small,ink,app.Right-91,app.Top+7);
                    g.DrawString("糯糯观察日记",title,ink,app.Left+23,app.Top+49);
                    for(int n=0;n<4 && starts[n]<=i;n++)
                    {
                        int letters=Math.Min(notes[n].Length,(i-starts[n])*4/5);
                        float y=app.Top+92+34*n;
                        string line=notes[n].Substring(0,letters);
                        g.DrawString(line,body,ink,app.Left+22,y);
                        if ((n==3 || i<starts[n+1]) && (i/5)%2==0)
                        {
                            float x=app.Left+25+g.MeasureString(line,body,1024,StringFormat.GenericTypographic).Width;
                            g.DrawLine(Pens.SlateBlue,x,y+2,x,y+22);
                        }
                    }
                    g.DrawImageUnscaled(tower,layout.Tower);
                    Bitmap pet;
                    if (i<41 || i>=89) pet=clip.Get(Activity.Game,(i-22)*100,true);
                    else if (i<65) pet=clip.Get(Activity.Sleep,(i-41)*100,false);
                    else pet=clip.Meal(Dining.BitePose(((i-65)*100)%1550),true);
                    int xFoot=layout.Seat.X;
                    int dishX=layout.Dish.X;
                    if (i>=65 && i<89) xFoot=dishX-Dining.Spacing(standing,bowl.Width);
                    g.DrawImageUnscaled(pet,xFoot-pet.Width/2,layout.Seat.Y-pet.Height);
                    g.DrawImageUnscaled(bowl,dishX-bowl.Width/2,layout.Seat.Y-bowl.Height);
                }
                foreach (var bezel in bezels) bezel.Dispose();
                movie.Save("build/companion.png",ImageFormat.Png);
            }
        }

        static void RenderMove()
        {
            const int w=820,h=338,standing=172,count=193;
            var r1=new Rectangle(20,60,390,232);
            var r2=new Rectangle(410,60,390,232);
            var left=new Display("A",r1,r1);
            var right=new Display("B",r2,r2);
            var both=new[]{left,right};
            var width=Dining.DishWidth(r1,standing);
            using (var clip=new Clip())
            using (var film=new Bitmap(w,h*count))
            using (var g=Graphics.FromImage(film))
            using (var title=new Font("Microsoft YaHei UI",19,FontStyle.Bold,GraphicsUnit.Pixel))
            using (var small=new Font("Microsoft YaHei UI",15,FontStyle.Regular,GraphicsUnit.Pixel))
            using (var ink=new SolidBrush(Color.FromArgb(222,234,252)))
            using (var muted=new SolidBrush(Color.FromArgb(147,166,199)))
            using (var off=new SolidBrush(Color.FromArgb(18,24,38)))
            using (var divider=new Pen(Color.FromArgb(19,27,45),4))
            using (var center=new StringFormat { Alignment=StringAlignment.Center })
            {
                clip.SetHeight(standing);
                g.Clear(Color.FromArgb(27,35,54));
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                Relocation trip=null;
                for (int i=0;i<count;i++)
                {
                    g.ResetTransform();
                    g.TranslateTransform(0,h*i);
                    if (i==0) trip=new Relocation(both,left,right,new Point(606,271),new Point(224,271),clip.TravelSize,width);
                    if (i==48) trip=new Relocation(both,right,left,new Point(171,271),new Point(711,271),clip.TravelSize,width);
                    if (i==51) trip.Reflow(new[]{left},left,clip.TravelSize);
                    if (i==91) trip=new Relocation(both,left,right,new Point(606,271),new Point(224,271),clip.TravelSize,width);
                    if (i==108) trip.ReturnToSource(new[]{left},left,clip.TravelSize,new Point(194,271));
                    if (i==142) trip=new Relocation(new[]{right},null,right,new Point(611,r2.Bottom),Point.Empty,clip.TravelSize,width);
                    string label=i<48 ? "搬家  ·  跑回原屏，把饭盆搬过来" :
                        i<91 ? "还没拿到盆，原屏断开了" : i<142 ? "刚抱起饭盆，新屏断开了" :
                        "定居屏幕断开 5 秒后，爬到另一块屏幕";
                    g.DrawString(label,title,ink,w/2,16,center);
                    for(int n=0;n<2;n++)
                    {
                        var panel=both[n].Area;
                        bool lost=n==0 ? i>=142 : (i>=51 && i<91) || (i>=108 && i<142);
                        int x=panel.Left+panel.Width/2;
                        if (lost)
                        {
                            g.FillRectangle(off,panel);
                            g.DrawString("已断开",small,muted,x,165,center);
                        }
                        else using (var sky=new LinearGradientBrush(panel,Color.FromArgb(73,94,132),
                            Color.FromArgb(42,58,89),LinearGradientMode.Vertical))
                            g.FillRectangle(sky,panel);
                        g.DrawString("屏幕 "+(n+1),small,lost?muted:ink,x,302,center);
                    }
                    g.DrawLine(divider,410,60,410,292);
                    Point point;
                    var body=trip.Frame(clip,out point);
                    g.DrawImageUnscaled(body,point);
                    if (trip.BowlVisible)
                    using (var bowl=Clip.Render("bowlFull",trip.BowlWidth,true))
                        DrawBowl(g,bowl,trip.Bowl.X,trip.Bowl.Y,trip.Grip,trip.Right,new Rectangle(point,body.Size));
                    for(int tick=0;tick<5;tick++) trip.Advance(16);
                }
                film.Save("build/move.png",ImageFormat.Png);
            }
        }

        static void RenderPlay()
        {
            const int w=744,h=356,standing=231,floor=305,count=175;
            using (var clip=new Clip())
            using (var film=new Bitmap(w,h*count))
            using (var g=Graphics.FromImage(film))
            using (var font=new Font("Microsoft YaHei UI",18,FontStyle.Bold,GraphicsUnit.Pixel))
            using (var small=new Font("Microsoft YaHei UI",15,FontStyle.Regular,GraphicsUnit.Pixel))
            using (var title=new SolidBrush(Color.FromArgb(239,245,255)))
            using (var caption=new SolidBrush(Color.FromArgb(177,202,231)))
            using (var line=new Pen(Color.FromArgb(64,169,193,232)))
            using (var center=new StringFormat { Alignment=StringAlignment.Center })
            {
                clip.SetHeight(standing);
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                var play=new Play();
                int t=0;
                for (int i=0;i<count;i++)
                {
                    if (t==1200 || t==3000 || t==4800 || t==6500 || t==8200 || t==12200) play.Click(t);
                    int y=i*h;
                    var box=new Rectangle(0,y,w,h);
                    using (var panel=new LinearGradientBrush(box,Color.FromArgb(44,59,87),
                        Color.FromArgb(24,32,51),LinearGradientMode.Vertical))
                        g.FillRectangle(panel,box);
                    string label=t<1200 ? "糯糯在玩，点一下试试" : t<3000 ? "第一次  ·  疑惑" :
                        t<4800 ? "第二次  ·  疑惑" : t<6500 ? "第三次  ·  生气" :
                        t<8200 ? "第四次  ·  生气" : t<11300 ? "第五次  ·  暴怒跺脚" :
                        t<12200 ? "接着玩" : "5 分钟内再点  ·  只挠痒痒";
                    g.DrawString(label,font,title,w/2,y+15,center);
                    g.DrawLine(line,w/2,y+76,w/2,y+302);
                    for(int column=0;column<2;column++)
                    {
                        bool game=column==0;
                        var feet=new Point(column*w/2+w/4+8,y+floor);
                        Point origin;
                        Bitmap frame;
                        if (play.Active) frame=clip.Act(play,game,feet,box,out origin);
                        else
                        {
                            frame=clip.Get(game?Activity.Game:Activity.Phone,t+420,true,
                                t==400 || t==700?PhonePose.Touch:t>=500 && t<700?PhonePose.Swipe:PhonePose.Look);
                            origin=new Point(feet.X-frame.Width/2,feet.Y-frame.Height);
                        }
                        g.DrawImageUnscaled(frame,origin);
                        g.DrawString(game?"打游戏":"刷手机",small,caption,feet.X,y+318,center);
                    }
                    int ms=t>=8200 && t<11300 ? 50 : 100;
                    play.Advance(ms);
                    t+=ms;
                }
                film.Save("build/play.png",ImageFormat.Png);
            }
        }

        static void RenderHunger()
        {
            const int w=826,h=380,height=306,width=(int)(height*.52),floor=352;
            const int bx=135,start=640;
            int seat=bx+Dining.Spacing(height,width);
            using (var clip=new Clip())
            using (var film=new Bitmap(w,h*40))
            using (var g=Graphics.FromImage(film))
            using (var font=new Font("Microsoft YaHei UI",20,FontStyle.Regular,GraphicsUnit.Pixel))
            using (var ink=new SolidBrush(Color.FromArgb(225,235,249)))
            using (var empty=Clip.Render("bowlEmpty",width,true))
            using (var full=Clip.Render("bowlFull",width,true))
            {
                clip.SetHeight(height);
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                for(int i=0;i<40;i++)
                {
                    int t=i==0 ? 0 : i==1 ? 1900 : i==2 ? 3200 : i==3 ? 3600 :
                        i<16 ? 4000+(i-4)*50 : 4600+(i-16)*100;
                    int x=start, y=h*i+floor;
                    var bounds=new Rectangle(0,h*i,w,h);
                    using(var panel=new LinearGradientBrush(bounds,Color.FromArgb(48,64,86),
                        Color.FromArgb(24,33,51),LinearGradientMode.Vertical))
                        g.FillRectangle(panel,bounds);
                    Bitmap pet;
                    if(t<3200) pet=clip.Meal(Dining.HungryPose(t),false);
                    else if(t<4000) pet=clip.Meal(Dining.RisePose(t-3200),false);
                    else if(t<4600)
                    {
                        double step=(t-4000)*2.3;
                        pet=clip.Get(Activity.Walk,step,true);
                        x=Math.Max(seat,start-(int)Math.Round(step*height*Clip.Stride/Clip.WalkPeriod));
                    }
                    else
                    {
                        x=seat;
                        int bite=t-5150;
                        pet=clip.Meal(bite<0?"Peek":Dining.BitePose(bite%Dining.BiteTime),false);
                    }
                    g.DrawImageUnscaled(pet,x-pet.Width/2,y-pet.Height);
                    Bitmap bowl=t<3200 ? empty : full;
                    g.DrawImageUnscaled(bowl,bx-bowl.Width/2,y-bowl.Height);
                    string label=t<3200?"饿了 1 小时":t<4600?"补齐 10 份":t<5980?"开饭啦":"还剩 9 份";
                    g.DrawString(label,font,ink,32,h*i+24);
                }
                film.Save("build/hunger.png",ImageFormat.Png);
            }
        }

        static void DrawBowl(Graphics g, Bitmap bowl, int bx, int by,
            string pose, bool right, Rectangle pet)
        {
            Point origin = new Point(bx-bowl.Width/2,by-bowl.Height);
            if (pose==null) g.DrawImageUnscaled(bowl,origin);
            else
            {
                var grip = new BowlGrip(pose,right,pet,origin);
                using (var masked = grip.Render(bowl)) g.DrawImageUnscaled(masked,origin);
            }
        }

        static void RenderCarry()
        {
            const int w=900, h=408, height=360, width=(int)(height*.52);
            using (var clip=new Clip())
            using (var film=new Bitmap(w,h*4))
            using (var g=Graphics.FromImage(film))
            using (var empty=Clip.Render("bowlEmpty",width,true))
            using (var full=Clip.Render("bowlFull",width,true))
            {
                clip.SetHeight(height);
                Point offset=Dining.CarryOffset(height,width);
                for(int i=0;i<4;i++)
                {
                    var bounds=new Rectangle(0,h*i,w,h);
                    using(var panel=new LinearGradientBrush(bounds,Color.FromArgb(45,61,83),
                        Color.FromArgb(25,34,52),LinearGradientMode.Vertical))
                        g.FillRectangle(panel,bounds);
                    string pose=Dining.CarryPose(i*Clip.WalkPeriod/4);
                    foreach(bool right in new[]{false,true})
                    {
                        int x=right?160:w-160, y=h*i+h-24;
                        Bitmap pet=clip.Meal(pose,right);
                        var rect=new Rectangle(x-pet.Width/2,y-pet.Height,pet.Width,pet.Height);
                        g.DrawImageUnscaled(pet,rect.Location);
                        DrawBowl(g,right?empty:full,x+(right?1:-1)*offset.X,y-offset.Y,pose,right,rect);
                    }
                }
                film.Save("build/carry.png",ImageFormat.Png);
            }
        }

        static void RenderMeals()
        {
            const int w=864,h=248,width=93;
            using (var clip=new Clip())
            using (var film=new Bitmap(w,h*64))
            using (var g=Graphics.FromImage(film))
            using (var font=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel))
            using (var ink=new SolidBrush(Color.FromArgb(214,225,239)))
            using (var empty=Clip.Render("bowlEmpty",width,true))
            using (var full=Clip.Render("bowlFull",width,true))
            using (var center=new StringFormat { Alignment=StringAlignment.Center })
            {
                clip.SetHeight(180);
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                string[] labels={"搬饭盆","吃掉 3 份样例粮","空盆时失望地走开"};
                for(int i=0;i<64;i++)
                {
                    int t=i*100, y=i*h+200;
                    var bounds=new Rectangle(0,h*i,w,h);
                    using(var panel=new LinearGradientBrush(bounds,Color.FromArgb(45,61,83),
                        Color.FromArgb(25,34,52),LinearGradientMode.Vertical))
                        g.FillRectangle(panel,bounds);
                    for(int k=0;k<3;k++)
                    {
                        int x=288*k+195;
                        int bx=x-Dining.Spacing(180,width), by=y;
                        Bitmap pet,bowl;
                        string grip=null;
                        if(k==0)
                        {
                            grip=t<4500 ? Dining.CarryPose(t) : t<5450 ? "Hold" : null;
                            pet=grip!=null ? clip.Meal(grip,false) : clip.Get(Activity.Idle,t,true);
                            Point offset=Dining.CarryOffset(180,width);
                            double f=Math.Min(1,Math.Max(0,(5350-t)/550.0));
                            bx+=(int)((x-offset.X-bx)*f);
                            by-=(int)(offset.Y*f);
                            bowl=full;
                        }
                        else if(k==1)
                        {
                            int bite=t-550;
                            string pose=bite<0?"Peek":bite>=3*Dining.BiteTime?"Happy":Dining.BitePose(bite%Dining.BiteTime);
                            pet=clip.Meal(pose,false);
                            bowl=bite<2*Dining.BiteTime+830?full:empty;
                        }
                        else
                        {
                            bowl=empty;
                            if(t<1800) pet=clip.Meal(t<550?"Peek":"Sad",false);
                            else
                            {
                                pet=clip.Get(Activity.Walk,t-1800,false);
                                x+=(int)((t-1800)*180*Clip.Stride/Clip.WalkPeriod);
                            }
                        }
                        var rect=new Rectangle(x-pet.Width/2,y-pet.Height,pet.Width,pet.Height);
                        g.DrawImageUnscaled(pet,rect.Location);
                        DrawBowl(g,bowl,bx,by,grip,false,rect);
                        g.DrawString(labels[k],font,ink,144+288*k,y+13,center);
                    }
                }
                film.Save("build/meal.png",ImageFormat.Png);
            }
        }

        static PhonePose Pose(int t, Reaction type)
        {
            if (t < Phone.Opening) return Phone.Start(t);
            int elapsed = t - 1750;
            if (elapsed >= 0 && elapsed < Phone.Duration(type)) return Phone.Video(elapsed, type);
            return t < 5400 ? PhonePose.Look : Phone.Finish(t-5400,false);
        }

        static void Render(bool phone)
        {
            string[] names = phone ? new string[]{ "轻笑", "大笑", "笑到踢脚" }
                                   : new string[]{ "发会儿呆", "走一走", "打个盹" };
            const int w = 648, h = 248;
            using (var clip = new Clip())
            using (var film = new Bitmap(w, h*64))
            using (var g = Graphics.FromImage(film))
            using (var font = new Font("Microsoft YaHei UI", 14, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var ink = new SolidBrush(Color.FromArgb(214,225,239)))
            using (var center = new StringFormat { Alignment = StringAlignment.Center })
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                clip.SetHeight(180);
                for(int i=0; i<64; i++)
                {
                    var bounds = new Rectangle(0, h*i, w,h);
                    using (var panel = new LinearGradientBrush(bounds, Color.FromArgb(45,61,83),
                               Color.FromArgb(25,34,52), LinearGradientMode.Vertical))
                        g.FillRectangle(panel,bounds);
                    for (int j=0; j<3; j++)
                    {
                        int x = (1+2*j)*w/6;
                        Bitmap frame = phone ? clip.Get(Activity.Phone,0,true,Pose(i*100,(Reaction)j))
                                             : clip.Get((Activity)j, i*Clip.WalkPeriod/8, true);
                        g.DrawImageUnscaled(frame, x - frame.Width/2, h*i + 200 - frame.Height);
                        g.DrawString(names[j], font, ink, x, h*i + 213, center);
                    }
                }
                film.Save(phone ? "build/phone.png":"build/poses.png",ImageFormat.Png);
            }
        }
    }
}
