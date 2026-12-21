using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;

namespace Nuonuo
{
    internal static class Storage
    {
        internal static void EnsureDirectory(string path)
        {
            for (var dir=new DirectoryInfo(path); dir!=null; dir=dir.Parent)
                if (dir.Exists && (dir.Attributes & FileAttributes.ReparsePoint)!=0)
                    throw new IOException("目录不能是链接。");
            Directory.CreateDirectory(path);
        }

        public static void Write(string path,string contents)
        {
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            using (var s=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using (var writer=new StreamWriter(s,Encoding.UTF8))
            {
                writer.Write(contents);
                writer.Flush();
                s.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temp,path,null);
            else File.Move(temp,path);
        }
    }

    internal sealed partial class FoodBowl
    {
        sealed class Serving
        {
            internal string FileName, Id;
        }

        readonly List<Serving> queue=new List<Serving>();
        readonly Func<string,string,bool> recycle;
        readonly HashSet<string> retired=new HashSet<string>(StringComparer.Ordinal);
        readonly string pantry, history, position, consent;
        string blocked;
        public readonly string Folder, Root, Archive;
        public int Snacks { get; private set; }
        public bool Paused { get { return blocked.Length!=0; } }
        public int FileCount { get { return queue.Count; } }
        public int Count { get { return Snacks+FileCount; } }
        public int Available { get { return Paused ? Snacks : Count; } }
        public bool Confirmed { get { return File.Exists(consent) && File.ReadAllText(consent)=="move-to-bowl-v1"; } }

        public FoodBowl(string root,Func<string,string,bool> recycle)
        {
            this.recycle=recycle;
            Root=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
            Folder=Path.Combine(Root,"饭盆");
            Archive=Path.Combine(Root,"糯糯回收站");
            pantry=Path.Combine(Root,"pantry.txt");
            history=Path.Combine(Root,"eaten-ids.txt");
            position=Path.Combine(Root,"bowl-position.txt");
            consent=Path.Combine(Root,"move-consent.txt");
            Storage.EnsureDirectory(Folder);
            Storage.EnsureDirectory(Archive);
            blocked="";
            if (File.Exists(pantry))
            {
                string[] state=File.ReadAllLines(pantry);
                int snacks;
                if (state.Length>0 && Int32.TryParse(state[0],out snacks) && snacks>=0) Snacks=snacks;
                if (state.Length>1) blocked=state[1];
            }
            if (File.Exists(history))
                foreach (var line in File.ReadLines(history))
                    if (line.StartsWith("+")) retired.Add(line.Substring(1));
                    else if (line.StartsWith("-")) retired.Remove(line.Substring(1));
            Refresh();
        }

        void Save()
        {
            Storage.Write(pantry,Snacks+"\r\n"+blocked);
        }

        public void AddSnacks(int n)
        {
            if (n!=10 && n!=100) throw new ArgumentOutOfRangeException("n");
            Snacks=checked(Snacks+n);
            Save();
        }

        public void ClearSnacks()
        {
            if (Snacks==0) return;
            Snacks=0;
            Save();
        }

        // Record identity, not path, so a recovered original stays safe even
        // after a rename. A new file with the same name has its own identity.
        void Retire(string id,bool value)
        {
            if (retired.Contains(id)==value) return;
            File.AppendAllText(history,(value?"+":"-")+id+"\r\n",Encoding.UTF8);
            if (value) retired.Add(id);
            else retired.Remove(id);
        }

        static bool PlainName(string name)
        {
            // No extension filter. Skip Explorer metadata and Office owner files.
            return name.Length>0 && name.IndexOfAny(Path.GetInvalidFileNameChars())<0 &&
                name==name.TrimEnd(' ','.') && !name.Equals("desktop.ini",StringComparison.OrdinalIgnoreCase) &&
                !name.Equals("thumbs.db",StringComparison.OrdinalIgnoreCase) && !name.StartsWith("~$");
        }

        static bool Inside(string path,string parent)
        {
            return path.Equals(parent,StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(parent+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
        }

        bool Candidate(string path)
        {
            if (!PlainName(Path.GetFileName(path)) || !Exists(path) ||
                (Inside(path,Root) && !String.Equals(Path.GetDirectoryName(path),Archive,StringComparison.OrdinalIgnoreCase)) ||
                Inside(Root,path) || Inside(System.Windows.Forms.Application.ExecutablePath,path) ||
                new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed) return false;
            for (var dir=Directory.GetParent(path);dir!=null;dir=dir.Parent)
                if ((dir.Attributes & FileAttributes.ReparsePoint)!=0 ||
                    dir.Name.Equals("$Recycle.Bin",StringComparison.OrdinalIgnoreCase)) return false;
            return FileIdentity.Single(path)!=null;
        }

        static bool Exists(string path) { return File.Exists(path) || Directory.Exists(path); }

        static string UnusedPath(string folder,string name,bool directory)
        {
            string dest=Path.Combine(folder,name);
            string ext=directory ? "" : Path.GetExtension(name);
            string stem=name.Substring(0,name.Length-ext.Length);
            for (int suffix=2;Exists(dest);suffix++)
                dest=Path.Combine(folder,stem+" ("+suffix+")"+ext);
            return dest;
        }

        static void Move(string path,string dest,bool directory)
        {
            if (directory) Directory.Move(path,dest);
            else
            {
                using (File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None)) { }
                File.Move(path,dest);
            }
        }

        void Import(string source,string dest,bool directory)
        {
            if (!directory || String.Equals(Path.GetPathRoot(source),Path.GetPathRoot(dest),StringComparison.OrdinalIgnoreCase))
            {
                Move(source,dest,directory);
                return;
            }
            string imported=ShellTransfer.ImportFolder(source,Root);
            Storage.EnsureDirectory(Folder);
            Directory.Move(imported,dest);
            // Only remove our own empty staging directory, never its children.
            try { Directory.Delete(Path.GetDirectoryName(imported),false); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public int Accept(string[] paths,Func<int,bool> confirm)
        {
            if (paths==null || paths.Length==0) return 0;
            Storage.EnsureDirectory(Folder);
            var items=new List<string>();
            foreach (var file in paths)
            {
                try
                {
                    if (String.IsNullOrEmpty(file) || !Path.IsPathRooted(file)) continue;
                    string path=Path.GetFullPath(file);
                    if (path.Length<=Path.GetPathRoot(path).Length) continue;
                    path=path.TrimEnd(Path.DirectorySeparatorChar);
                    if (Candidate(path)) items.Add(path);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (ArgumentException) { }
                catch (NotSupportedException) { }
            }
            // A selection containing a parent and one of its children is still one serving.
            items=items.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var selected=new HashSet<string>(items,StringComparer.OrdinalIgnoreCase);
            items.RemoveAll(delegate(string path) {
                for (var dir=Directory.GetParent(path);dir!=null;dir=dir.Parent)
                    if (selected.Contains(dir.FullName)) return true;
                return false;
            });
            if (items.Count==0) return 0;
            if (!Confirmed)
            {
                if (!confirm(items.Count)) return 0;
                Storage.Write(consent,"move-to-bowl-v1");
            }
            Storage.EnsureDirectory(Folder);
            Refresh();
            int accepted=0;
            foreach (string file in items)
            {
                try
                {
                    if (!Candidate(file)) continue;
                    bool directory=Directory.Exists(file);
                    string dest=UnusedPath(Folder,Path.GetFileName(file),directory);
                    Import(file,dest,directory);
                    string id=FileIdentity.Single(dest);
                    if (id==null || Exists(file)) continue;
                    Retire(id,false); // Explicitly feeding a rescued file again.
                    accepted++;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            Refresh();
            return accepted;
        }

        // The bowl's immediate children are the source of truth. Keep the
        // relative order of existing items, then append new arrivals.
        public void Refresh()
        {
            Storage.EnsureDirectory(Folder);
            var found=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach (var path in Directory.EnumerateFileSystemEntries(Folder))
            {
                try
                {
                    string name=Path.GetFileName(path);
                    if (!PlainName(name)) continue;
                    string id=FileIdentity.Single(path);
                    if (id!=null && !retired.Contains(id)) found[name]=id;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            queue.RemoveAll(delegate(Serving s) {
                string current;
                if (!found.TryGetValue(s.FileName,out current) || current!=s.Id) return true;
                found.Remove(s.FileName);
                return false;
            });
            foreach (var entry in found.OrderBy(p=>p.Key,StringComparer.OrdinalIgnoreCase))
                queue.Add(new Serving {FileName=entry.Key,Id=entry.Value});
            if (Paused && !queue.Any(s=>s.Id==blocked)) { blocked=""; Save(); }
        }

        public void Retry() { Refresh(); blocked=""; Save(); }

        public bool EatOne()
        {
            if (Snacks>0)
            {
                Snacks--;
                Save();
                return true;
            }
            if (Paused || FileCount==0) return false;
            var next=queue[0];
            string path=Path.Combine(Folder,next.FileName);
            try
            {
                Storage.EnsureDirectory(Folder);
                Storage.EnsureDirectory(Archive);
                if (FileIdentity.Single(path)!=next.Id) { Refresh(); return false; }
                // Explorer restores to the location from which an item was recycled.
                // Stage the whole serving there so restore works even if the pet is off.
                bool directory=Directory.Exists(path);
                string staged=UnusedPath(Archive,next.FileName,directory);
                Move(path,staged,directory);
                bool done=false;
                try { done=recycle(staged,next.Id); }
                finally
                {
                    if (!done && Exists(staged) && FileIdentity.Single(staged)==next.Id)
                    {
                        Storage.EnsureDirectory(Folder);
                        Move(staged,UnusedPath(Folder,next.FileName,directory),directory);
                    }
                }
                if (!done) return Failed(next);
            }
            catch (IOException) { return Failed(next); }
            catch (UnauthorizedAccessException) { return Failed(next); }
            queue.RemoveAt(0);
            Retire(next.Id,true);
            return true;
        }

        bool Failed(Serving next)
        {
            blocked=next.Id;
            Refresh();
            Save();
            return false;
        }

        public Point? LastPosition()
        {
            if (!File.Exists(position)) return null;
            string[] values=File.ReadAllText(position).Split(',');
            int x,y;
            if (values.Length==2 && int.TryParse(values[0],out x) && int.TryParse(values[1],out y))
                return new Point(x,y);
            return null;
        }

        public void Remember(Point point) { Storage.Write(position,point.X+","+point.Y); }
    }
}
