using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Nuonuo
{
    static class ShellTransfer
    {
        public static bool Recycle(string path,string id)
        {
            if (FileIdentity.Single(path)!=id) return false;
            return Run(path,null) && !File.Exists(path) && !Directory.Exists(path);
        }

        public static string ImportFolder(string path,string root)
        {
            string staging=Path.Combine(root,"未完成的投喂",Guid.NewGuid().ToString("N"));
            Storage.EnsureDirectory(staging);
            string imported=Path.Combine(staging,Path.GetFileName(path));
            if (!Run(path,staging) || Directory.Exists(path) || FileIdentity.Single(imported)==null)
                throw new IOException("跨盘移动未完成。");
            return imported;
        }

        [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
        static extern void SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,
            out IntPtr item);

        // A null destination selects recycling. Cross-volume folders are moved by
        // Explorer into an empty staging directory outside the food queue.
        static bool Run(string path,string destination)
        {
            var iid=new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
            IntPtr item=IntPtr.Zero, target=IntPtr.Zero;
            IFileOperation op=null;
            try
            {
                SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out item);
                op=(IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(
                    new Guid("3AD05575-8857-4850-9277-11B85BDB8E09")));
                const uint silent=4, noConfirm=0x10, noErrorUI=0x400, noConnected=0x2000,
                    warnOnDestroy=0x4000, recycle=0x80000, earlyFailure=0x100000;
                var sink=new RecycleSink();
                if (destination==null)
                {
                    op.SetOperationFlags(recycle | warnOnDestroy | noConnected | earlyFailure |
                        noErrorUI | noConfirm | silent);
                    op.DeleteItem(item,sink);
                }
                else
                {
                    SHCreateItemFromParsingName(destination,IntPtr.Zero,ref iid,out target);
                    op.SetOperationFlags(noConnected | earlyFailure | noErrorUI);
                    op.MoveItem(item,target,null,null);
                }
                op.PerformOperations();
                bool aborted;
                op.GetAnyOperationsAborted(out aborted);
                return !aborted && (destination!=null || sink.Recycled);
            }
            catch (COMException) { return false; }
            catch (OperationCanceledException) { return false; }
            finally
            {
                if (target!=IntPtr.Zero) Marshal.Release(target);
                if (item!=IntPtr.Zero) Marshal.Release(item);
                if (op!=null) Marshal.ReleaseComObject(op);
            }
        }

        [ComImport, Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileOperation
        {
            void Advise(); void Unadvise();
            void SetOperationFlags(uint flags);
            void SetProgressMessage(); void SetProgressDialog(); void SetProperties(); void SetOwnerWindow();
            void ApplyPropertiesToItem(); void ApplyPropertiesToItems(); void RenameItem(); void RenameItems();
            void MoveItem(IntPtr item,IntPtr target,[MarshalAs(UnmanagedType.LPWStr)] string name,IProgressSink sink);
            void MoveItems(); void CopyItem(); void CopyItems();
            void DeleteItem(IntPtr item,IProgressSink sink);
            void DeleteItems(); void NewItem();
            void PerformOperations();
            void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
        }
    }

    [ComVisible(true), Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IProgressSink
    {
        [PreserveSig] int StartOperations();
        [PreserveSig] int FinishOperations(int result);
        [PreserveSig] int PreRenameItem(uint flags,IntPtr item,IntPtr name);
        [PreserveSig] int PostRenameItem(uint flags,IntPtr item,IntPtr name,int hr,IntPtr created);
        [PreserveSig] int PreMoveItem(uint flags,IntPtr item,IntPtr dst,IntPtr name);
        [PreserveSig] int PostMoveItem(uint flags,IntPtr item,IntPtr dst,IntPtr name,int hr,IntPtr created);
        [PreserveSig] int PreCopyItem(uint flags,IntPtr item,IntPtr dst,IntPtr name);
        [PreserveSig] int PostCopyItem(uint flags,IntPtr item,IntPtr dst,IntPtr name,int hr,IntPtr created);
        [PreserveSig] int PreDeleteItem(uint flags,IntPtr item);
        [PreserveSig] int PostDeleteItem(uint flags,IntPtr item,int hr,IntPtr created);
        [PreserveSig] int PreNewItem(uint flags,IntPtr dst,IntPtr name);
        [PreserveSig] int PostNewItem(uint flags,IntPtr dst,IntPtr name,IntPtr template,uint attributes,int hr,IntPtr created);
        [PreserveSig] int UpdateProgress(uint total,uint completed);
        [PreserveSig] int ResetTimer();
        [PreserveSig] int PauseTimer();
        [PreserveSig] int ResumeTimer();
    }

    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    public sealed class RecycleSink : IProgressSink
    {
        public bool Recycled;
        const uint RecycleIfPossible=0x80;
        public int PreDeleteItem(uint flags,IntPtr item)
        {
            // Veto any request for ordinary deletion, including a fallback.
            return (flags & RecycleIfPossible)!=0 ? 0 : unchecked((int)0x80004004);
        }
        public int PostDeleteItem(uint flags,IntPtr item,int hr,IntPtr created)
        {
            // Windows also returns positive success codes (e.g. 0x270008).
            Recycled=hr>=0 && created!=IntPtr.Zero && (flags & RecycleIfPossible)!=0;
            return 0;
        }
        public int StartOperations() { return 0; }
        public int FinishOperations(int result) { return 0; }
        public int PreRenameItem(uint flags,IntPtr item,IntPtr name) { return 0; }
        public int PostRenameItem(uint flags,IntPtr item,IntPtr name,int hr,IntPtr created) { return 0; }
        public int PreMoveItem(uint flags,IntPtr item,IntPtr dst,IntPtr name) { return 0; }
        public int PostMoveItem(uint flags,IntPtr item,IntPtr dst,IntPtr name,int hr,IntPtr created) { return 0; }
        public int PreCopyItem(uint flags,IntPtr item,IntPtr dst,IntPtr name) { return 0; }
        public int PostCopyItem(uint flags,IntPtr item,IntPtr dst,IntPtr name,int hr,IntPtr created) { return 0; }
        public int PreNewItem(uint flags,IntPtr dst,IntPtr name) { return 0; }
        public int PostNewItem(uint flags,IntPtr dst,IntPtr name,IntPtr template,uint attributes,int hr,IntPtr created) { return 0; }
        public int UpdateProgress(uint total,uint completed) { return 0; }
        public int ResetTimer() { return 0; }
        public int PauseTimer() { return 0; }
        public int ResumeTimer() { return 0; }
    }
}
