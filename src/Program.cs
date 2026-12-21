using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("糯糯桌宠")]
[assembly: AssemblyProduct("糯糯")]
[assembly: AssemblyDescription("糯糯 · 桌面上的毛绒小伙伴")]
[assembly: AssemblyVersion("1.3.3.0")]
[assembly: AssemblyFileVersion("1.3.3.0")]

namespace Nuonuo
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool first;
            using (var instance = new Mutex(true, @"Local\Nuonuo.Desktop", out first))
            {
                if (!first)
                {
                    MessageBox.Show("糯糯已经在桌面上了。右键点击托盘里的糯糯就能找到她。", "糯糯");
                    return;
                }
                using (var pet = new PetWindow(new Preferences(Preferences.DefaultPath)))
                    Application.Run(pet);
                GC.KeepAlive(instance);
            }
        }
    }

    sealed class Preferences
    {
        internal const int DefaultHeight = 180;
        internal const int Minimum = 72;
        internal const int Maximum = 720;
        internal static readonly string DefaultPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Nuonuo", "height.txt");
        readonly string path;
        internal string Root { get { return Path.GetDirectoryName(path); } }
        internal Preferences(string path) { this.path = path; }

        internal int Read()
        {
            try
            {
                int n;
                if (int.TryParse(File.ReadAllText(path), out n) && n >= Minimum && n <= Maximum)
                    return n;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return DefaultHeight;
        }

        internal bool Save(int height)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, height.ToString());
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }
}
