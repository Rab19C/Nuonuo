using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace Nuonuo
{
    // A playback session lasts only while the free-play TV is on screen.
    // The UI takes ownership of at most one pending frame, never a queue.
    sealed class GameVideos : IDisposable
    {
        internal const int Fps=12;
        static readonly string[] defaults=Assembly.GetExecutingAssembly().GetManifestResourceNames()
            .Where(name=>name.StartsWith("Games.",StringComparison.Ordinal)).ToArray();
        static readonly string[] extensions={".mp4",".m4v",".mov",".wmv",".avi"};
        readonly Random random=new Random();
        readonly object gate=new object();
        readonly string folder;
        volatile bool stopped;
        volatile string current;
        Bitmap pending;
        string previous;

        public static string Folder(string root) { return Path.Combine(root,"游戏视频"); }

        public GameVideos(string root)
        {
            folder=Folder(root);
            var worker=new Thread(Run) { IsBackground=true,Name="Nuonuo TV" };
            worker.SetApartmentState(ApartmentState.MTA);
            worker.Start();
        }

        public string Current { get { return current; } }

        public Bitmap Take()
        {
            lock (gate)
            {
                var frame=pending;
                pending=null;
                return frame;
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                stopped=true;
                current=null;
                if (pending!=null) { pending.Dispose(); pending=null; }
                Monitor.PulseAll(gate);
            }
        }

        bool Wait(int milliseconds)
        {
            lock (gate)
            {
                if (!stopped && milliseconds>0) Monitor.Wait(gate,milliseconds);
                return !stopped;
            }
        }

        FileInfo[] Recordings()
        {
            try
            {
                var dir=new DirectoryInfo(folder);
                if (dir.Exists && (dir.Attributes&FileAttributes.ReparsePoint)==0)
                    return dir.GetFiles().Where(file=>
                        (file.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))==0 &&
                        extensions.Contains(file.Extension,StringComparer.OrdinalIgnoreCase) && file.Length>0)
                        .OrderBy(file=>file.Name,StringComparer.OrdinalIgnoreCase).ToArray();
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return new FileInfo[0];
        }

        static bool SameFiles(FileInfo[] a,FileInfo[] b)
        {
            if (a.Length!=b.Length) return false;
            for (int i=0;i<a.Length;i++)
                if (a[i].Name!=b[i].Name || a[i].Length!=b[i].Length ||
                    a[i].LastWriteTimeUtc!=b[i].LastWriteTimeUtc) return false;
            return true;
        }

        IEnumerable<string> Shuffle(IEnumerable<string> names)
        {
            var bag=names.ToList();
            for (int i=bag.Count-1;i>0;i--)
            {
                int index=random.Next(i+1);
                string temp=bag[i]; bag[i]=bag[index]; bag[index]=temp;
            }
            if (bag.Count>1 && bag[0]==previous) { bag.Add(previous); bag.RemoveAt(0); }
            return bag;
        }

        void Run()
        {
            while (!stopped)
            {
                var files=Recordings();
                if (PlayList(files.Select(file=>file.FullName),files) || PlayList(defaults,files)) continue;
                current=null;
                Wait(2000);
            }
        }

        bool PlayList(IEnumerable<string> names,FileInfo[] files)
        {
            bool played=false;
            foreach (string name in Shuffle(names))
            {
                if (stopped) return true;
                // The small built-in clips need no GPU. Retry personal recordings
                // in software if the device or the hardware codec is unavailable.
                if ((Path.IsPathRooted(name) && TryPlay(name,files,true)) ||
                    (!stopped && TryPlay(name,files,false)))
                {
                    played=true;
                    previous=name;
                }
                if (stopped) return true;
                if (!SameFiles(files,Recordings()))
                {
                    if (!played) Wait(300);
                    return true;
                }
            }
            return played;
        }

        bool TryPlay(string name,FileInfo[] files,bool hardware)
        {
            try
            {
                using (var reader=new MovieReader(name,hardware))
                    return Play(reader,name,files);
            }
            catch (Exception error)
            {
                // A missing Windows media component or a bad clip must not take down the pet.
                Debug.WriteLine(error.Message);
                return false;
            }
        }

        bool Play(MovieReader reader,string name,FileInfo[] files)
        {
            const long second=TimeSpan.TicksPerSecond;
            long origin=0,slot=0,checkAt=2000;
            var clock=new Stopwatch();
            while (!stopped)
            {
                // Sample on an absolute grid so 30/60 fps recordings keep their speed.
                long stamp;
                long earliest=slot==0 ? long.MinValue : origin+slot*second/Fps-second/1000;
                var frame=reader.Next(earliest,()=>stopped,out stamp);
                if (frame==null) break;
                if (slot==0) { origin=stamp; clock.Start(); }
                long due=Math.Max(slot,(long)Math.Round((stamp-(double)origin)*Fps/second));
                long delay=due*1000/Fps-clock.ElapsedMilliseconds;
                if (delay>10000 || !Wait((int)Math.Max(0,delay))) { frame.Dispose(); break; }
                lock (gate)
                {
                    if (stopped) { frame.Dispose(); return false; }
                    if (pending!=null) pending.Dispose();
                    pending=frame;
                    current=name;
                }
                slot=Math.Max(due+1,clock.ElapsedMilliseconds*Fps/1000);
                if (clock.ElapsedMilliseconds>=checkAt)
                {
                    if (!SameFiles(files,Recordings())) return true;
                    checkAt=clock.ElapsedMilliseconds+2000;
                }
            }
            if (slot>0) Wait((int)Math.Max(0,slot*1000/Fps-clock.ElapsedMilliseconds));
            return slot>0;
        }
    }
}
