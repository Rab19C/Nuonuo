using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Nuonuo
{
    internal static class FileIdentity
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Info
        {
            public uint Attributes, CreatedLow, CreatedHigh, AccessLow, AccessHigh, WrittenLow, WrittenHigh;
            public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
        }

        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,
            uint disposition,uint flags,IntPtr template);
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool GetFileInformationByHandle(SafeFileHandle handle,out Info info);

        // Capture the actual file, not just its name. Opening for metadata also
        // lets the menu show an occupied item until we can safely recycle it.
        static string Read(string path, out uint links,bool nested)
        {
            Info info;
            using (var handle=CreateFile(path,0,7,IntPtr.Zero,3,0x02000000 | 0x00200000,IntPtr.Zero))
            {
                if (handle.IsInvalid || !GetFileInformationByHandle(handle,out info))
                    throw new IOException("无法读取文件标识",new Win32Exception(Marshal.GetLastWin32Error()));
            }
            links=info.Links;
            var attributes=(FileAttributes)info.Attributes;
            // Hidden children (e.g. desktop.ini) are part of a whole folder.
            // They are never offered as standalone servings.
            var excluded=FileAttributes.ReparsePoint | FileAttributes.Offline | FileAttributes.Device;
            if (!nested) excluded|=FileAttributes.Hidden | FileAttributes.System | FileAttributes.Temporary;
            if ((attributes & excluded)!=0) return null;
            if ((attributes & FileAttributes.Directory)!=0)
            {
                // Directory link counts and modification times vary with the children.
                links=1;
                return String.Format("D{0:X8}{1:X8}{2:X8}-{3:X8}{4:X8}",info.Volume,
                    info.IndexHigh,info.IndexLow,info.CreatedHigh,info.CreatedLow);
            }
            return String.Format("{0:X8}{1:X8}{2:X8}-{3:X8}{4:X8}-{5:X8}{6:X8}-{7:X8}{8:X8}",
                info.Volume,info.IndexHigh,info.IndexLow,info.CreatedHigh,info.CreatedLow,
                info.WrittenHigh,info.WrittenLow,info.SizeHigh,info.SizeLow);
        }

        public static string Single(string path,bool nested=false)
        {
            uint links;
            string id=Read(path,out links,nested);
            return links==1 ? id : null;
        }
    }
}
