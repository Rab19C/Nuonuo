using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Nuonuo
{
    internal sealed partial class FoodBowl
    {
        string MenuPath { get { return Path.Combine(Root,"offline-bowl.txt"); } }
        internal int OfflineSnacks { get; private set; }
        internal int OfflineFiles { get; private set; }

        // A folder keeps its own identity even if new files are put inside.
        // Include the names and file identities of its contents, without
        // reading file payloads or following links outside the bowl.
        static void DescribeFolder(BinaryWriter writer,string path)
        {
            foreach (var child in Directory.EnumerateFileSystemEntries(path).OrderBy(x=>x,StringComparer.Ordinal))
            {
                string id=FileIdentity.Single(child,true);
                if (id==null) throw new IOException("无法核对文件夹内容。");
                writer.Write(Path.GetFileName(child));
                writer.Write(id);
                if (Directory.Exists(child)) DescribeFolder(writer,child);
            }
            writer.Write("");
        }

        string Stamp(Serving item)
        {
            string path=Path.Combine(Folder,item.FileName);
            try
            {
                if (FileIdentity.Single(path)!=item.Id) return null;
                if (!Directory.Exists(path)) return "-";
                using(var hash=SHA256.Create())
                {
                    using(var stream=new CryptoStream(Stream.Null,hash,CryptoStreamMode.Write))
                    using(var writer=new BinaryWriter(stream,Encoding.UTF8)) DescribeFolder(writer,path);
                    return Convert.ToBase64String(hash.Hash);
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        internal void RememberMenu(long ticks,int remaining)
        {
            var text=new StringBuilder();
            text.AppendLine(ticks+"|"+Snacks+"|"+remaining);
            foreach (var item in queue)
            {
                var stamp=Stamp(item);
                if (stamp!=null) text.AppendLine(item.Id+"\t"+stamp+"\t"+item.FileName);
            }
            Storage.Write(MenuPath,text.ToString());
        }

        // Use only objects already admitted by Refresh. Never interpret a
        // name from the saved menu as a filesystem path.
        internal OfflineMenu LoadMenu(long ticks)
        {
            OfflineSnacks=OfflineFiles=0;
            var lines=File.Exists(MenuPath) ? File.ReadAllLines(MenuPath) : new string[0];
            var fields=lines.Length>0 ? lines[0].Split('|') : new string[0];
            int initial,remaining;
            if (fields.Length!=3 || fields[0]!=ticks.ToString() ||
                !Int32.TryParse(fields[1],out initial) || initial<Snacks ||
                !Int32.TryParse(fields[2],out remaining) || remaining<0 || remaining>Dining.MealSize)
            {
                // An old save or interrupted session has no reliable file list.
                // Its persisted virtual stock is still available.
                if (Snacks>0) Storage.Write(MenuPath,ticks+"|"+Snacks+"|0");
                return new OfflineMenu(this,0,0,0);
            }

            var current=queue.ToDictionary(item=>item.Id,StringComparer.Ordinal);
            var seen=new HashSet<string>(StringComparer.Ordinal);
            var eligible=new List<Serving>();
            OfflineSnacks=initial-Snacks;
            for(int i=1;i<lines.Length;i++)
            {
                var entry=lines[i].Split('\t');
                if (entry.Length!=3 || !seen.Add(entry[0])) continue;
                // Already debited before a previous launch was interrupted.
                if (retired.Contains(entry[0])) { OfflineFiles++; continue; }
                Serving item;
                if (current.TryGetValue(entry[0],out item) && item.FileName==entry[2] && Stamp(item)==entry[1])
                    eligible.Add(item);
            }
            var ordered=new HashSet<Serving>(eligible);
            queue.RemoveAll(ordered.Contains);
            queue.InsertRange(0,eligible);
            return new OfflineMenu(this,remaining,OfflineSnacks+OfflineFiles,Paused ? 0 : eligible.Count);
        }

        internal sealed class OfflineMenu
        {
            readonly FoodBowl bowl;
            int credited,files;
            internal readonly int Remaining;
            internal int Available { get { return credited+bowl.Snacks+files; } }

            internal OfflineMenu(FoodBowl bowl,int remaining,int paid,int count)
            {
                this.bowl=bowl;
                Remaining=remaining;
                credited=paid;
                files=count;
            }

            internal int Take(int wanted)
            {
                int taken=Math.Min(wanted,credited);
                credited-=taken;
                int snacks=Math.Min(wanted-taken,bowl.Snacks);
                if (snacks>0)
                {
                    bowl.Snacks-=snacks;
                    bowl.Save();
                    bowl.OfflineSnacks+=snacks;
                    taken+=snacks;
                }
                while (taken<wanted && files>0)
                {
                    // Use the same identity check, rollback and Windows-only
                    // recycling as a visible bite. A failure stops this replay.
                    if (!bowl.EatOne()) { files=0; break; }
                    bowl.OfflineFiles++;
                    files--;
                    taken++;
                }
                return taken;
            }
        }
    }
}
