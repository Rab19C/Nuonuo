using System;
using System.IO;

namespace Nuonuo
{
    static partial class Tests
    {
        // Regular tests keep the real Windows bin untouched. Simulate both the
        // original-location move and a distinct system bin in the trial root.
        static string Bin(FoodBowl bowl) { return Path.Combine(bowl.Root,"test-bin"); }
        static FoodBowl TestBowl(string root) { return new FoodBowl(root,SimulateRecycle); }

        static bool SimulateRecycle(string staged,string id)
        {
            string parent=Path.GetDirectoryName(staged);
            Check(Path.GetFileName(parent)=="糯糯回收站" && FileIdentity.Single(staged)==id,"Restore path or id");
            string bin=Path.Combine(Path.GetDirectoryName(parent),"test-bin");
            Directory.CreateDirectory(bin);
            string name=Path.GetFileName(staged);
            string destination=Path.Combine(bin,name);
            if (File.Exists(destination) || Directory.Exists(destination))
                destination=Path.Combine(bin,Guid.NewGuid().ToString("N")+name);
            if (Directory.Exists(staged)) Directory.Move(staged,destination);
            else File.Move(staged,destination);
            return true;
        }

        static void TestFolders(string root)
        {
            var b=TestBowl(Path.Combine(root,"nested"));
            string name="旅行.2026";
            string original=Path.Combine(b.Folder,name);
            string relative=Path.Combine("第一级","第二级","图.png");
            string nested=Path.Combine(original,relative);
            Directory.CreateDirectory(Path.GetDirectoryName(nested));
            File.WriteAllText(nested,"nested");
            File.WriteAllText(Path.Combine(original,"压缩包.zip"),"zip");
            b.Refresh();
            Check(b.Count==1 && b.FileCount==1,"Nested folder counted more than once");
            string other=Path.Combine(root,name);
            Directory.CreateDirectory(other);
            string child=Path.Combine(other,"新文件");
            File.WriteAllText(child,"duplicate");
            Check(b.Accept(new[]{root,b.Root,b.Archive,b.Folder,child,other,Path.GetPathRoot(root)},
                delegate(int count){return count==1;})==1,"Self-feeding/overlapping selection");
            Check(b.Count==2 && File.ReadAllText(Path.Combine(b.Folder,name+" (2)","新文件"))=="duplicate","Folder suffix");
            Directory.CreateDirectory(Path.Combine(b.Archive,name));
            Check(b.EatOne() && !Directory.Exists(original) &&
                File.ReadAllText(Path.Combine(Bin(b),name+" (2)",relative))=="nested","Directory restore collision");
            Check(Directory.GetFileSystemEntries(Path.Combine(b.Archive,name)).Length==0,"Existing restore changed");
            Directory.Move(Path.Combine(Bin(b),name+" (2)"),Path.Combine(b.Archive,name+" (2)"));
            b=TestBowl(b.Root);
            Check(b.Count==1 && File.ReadAllText(Path.Combine(b.Archive,name+" (2)",relative))=="nested",
                "Restored directory returned to queue");
            Check(b.EatOne() && b.Count==0 && File.Exists(Path.Combine(Bin(b),name+" (2) (2)","新文件")),"Second folder");
            string returned=Path.Combine(b.Archive,name+" (2)");
            Check(b.Accept(new[]{returned},delegate { throw new Exception("Second prompt"); })==1 &&
                b.Count==1 && File.Exists(Path.Combine(b.Folder,name+" (2)",relative)),"Explicitly refeed a restored folder");
            Check(b.EatOne(),"Re-fed folder");
            string[] names={"图.png","一个.zip","无扩展名","普通.tmp","数据.xyz","空白.txt"};
            foreach (string file in names) File.WriteAllText(Path.Combine(b.Folder,file),file);
            Directory.CreateDirectory(Path.Combine(b.Folder,"空目录"));
            b.Refresh();
            Check(b.Count==names.Length+1,"Format or empty folder ignored");
            for (int i=0;i<=names.Length;i++) Check(b.EatOne(),"Format blocked");
            foreach (string file in names) Check(File.ReadAllText(Path.Combine(Bin(b),file))==file,"Payload changed");
            Check(Directory.Exists(Path.Combine(Bin(b),"空目录")),"Empty folder");
            var failure=new FoodBowl(Path.Combine(root,"rollback"),delegate { return false; });
            string folder=Path.Combine(failure.Folder,"整份");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder,"保留"),"intact");
            failure.Refresh();
            Check(!failure.EatOne() && failure.Paused && failure.Count==1 &&
                Directory.GetFileSystemEntries(failure.Archive).Length==0 &&
                File.ReadAllText(Path.Combine(folder,"保留"))=="intact","Failed recycle did not roll back");
            var retry=TestBowl(failure.Root);
            retry.Retry();
            Check(retry.EatOne() && !retry.Paused && retry.Count==0,"Retry folder");
            var sink=new RecycleSink();
            Check(sink.PreDeleteItem(0,IntPtr.Zero)<0,"Permanent delete not vetoed");
            sink.PostDeleteItem(128,IntPtr.Zero,0,IntPtr.Zero);
            Check(!sink.Recycled,"Missing bin item counted");
            Console.WriteLine("PASS nested and empty folders / formats / restore location / collision / failure rollback / retry");
        }
    }
}
