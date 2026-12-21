using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Nuonuo
{
    // Synchronous Media Foundation reader. Created, used and released on
    // one worker thread. No player window, audio renderer or external codec.
    internal sealed class MovieReader : IDisposable
    {
        const int Video=-4, All=-2, EndOfStream=2, Changed=32;
        static Guid Processing=new Guid("0f81da2c-b537-4672-a8b2-a681b17307a3");
        static Guid Major=new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
        static Guid VideoType=new Guid("73646976-0000-0010-8000-00aa00389b71");
        static Guid Subtype=new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        static Guid Rgb32=new Guid("00000016-0000-0010-8000-00aa00389b71");
        static Guid SizeKey=new Guid("1652c33d-d6b2-4012-b834-72030849a37d");
        static Guid StrideKey=new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
        static Guid RotationKey=new Guid("c380465d-2271-428c-9b83-ecea3b4a85c1");
        static Guid AspectKey=new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
        IReader reader;
        bool started;
        int width,height,stride,visibleWidth,visibleHeight;

        public MovieReader(string path,bool hardware=false)
        {
            IType options=null,output=null,native=null;
            try
            {
                MFStartup(0x20070,0);
                started=true;
                MFCreateAttributes(out options,2);
                options.SetUINT32(ref Processing,1);
                if (hardware) EnableGpu(options);
                if (Path.IsPathRooted(path)) MFCreateSourceReaderFromURL(path,options,out reader);
                else OpenResource(path,options);
                reader.SetStreamSelection(All,0);
                reader.SetStreamSelection(Video,1);
                reader.GetNativeMediaType(Video,0,out native);
                SetDimensions(native);
                MFCreateMediaType(out output);
                output.SetGUID(ref Major,ref VideoType);
                output.SetGUID(ref Subtype,ref Rgb32);
                // Advanced video processing rotates and scales before RGB readback.
                output.SetUINT64(ref SizeKey,((long)visibleWidth<<32)+(long)visibleHeight);
                output.SetUINT64(ref AspectKey,0x100000001L);
                reader.SetCurrentMediaType(Video,IntPtr.Zero,output);
                Format();
            }
            catch { Dispose(); throw; }
            finally { Release(native); Release(options); Release(output); }
        }

        // Bundled clips are resources. Never unpack them over a player's files.
        void OpenResource(string name,IType options)
        {
            IntPtr memory=IntPtr.Zero,stream=IntPtr.Zero;
            try
            {
                using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                {
                    if (source==null) throw new FileNotFoundException(name);
                    using(var bytes=new BinaryReader(source))
                    {
                        byte[] data=bytes.ReadBytes(checked((int)source.Length));
                        memory=SHCreateMemStream(data,data.Length);
                    }
                }
                if (memory==IntPtr.Zero) throw new IOException("无法打开内置视频");
                MFCreateMFByteStreamOnStream(memory,out stream);
                MFCreateSourceReaderFromByteStream(stream,options,out reader);
            }
            finally
            {
                if (stream!=IntPtr.Zero) Marshal.Release(stream);
                if (memory!=IntPtr.Zero) Marshal.Release(memory);
            }
        }

        void SetDimensions(IType native)
        {
            long size,aspect;
            int rotation;
            Marshal.ThrowExceptionForHR(native.GetUINT64(ref SizeKey,out size));
            double w=(int)(size>>32),h=(int)size;
            if (w<1 || h<1 || w>8192 || h>8192) throw new InvalidDataException("视频尺寸无效");
            if (native.GetUINT64(ref AspectKey,out aspect)>=0 && (int)aspect>0 && (aspect>>32)>0)
                w*=(double)(aspect>>32)/(int)aspect;
            if (native.GetUINT32(ref RotationKey,out rotation)>=0 && (rotation==90 || rotation==270))
            {
                double swap=w; w=h; h=swap;
            }
            double scale=Math.Min(1,480/Math.Max(w,h));
            visibleWidth=Math.Max(2,(int)Math.Round(w*scale));
            visibleHeight=Math.Max(2,(int)Math.Round(h*scale));
        }

        void Format()
        {
            IType type;
            reader.GetCurrentMediaType(Video,out type);
            try
            {
                long size;
                Marshal.ThrowExceptionForHR(type.GetUINT64(ref SizeKey,out size));
                width=(int)(size>>32);
                height=(int)size;
                if (type.GetUINT32(ref StrideKey,out stride)<0) stride=width*4;
                if (visibleWidth<=0 || visibleHeight<=0 || width<visibleWidth || height<visibleHeight ||
                    width>8192 || height>8192 ||
                    Math.Abs((long)stride)<width*4 || Math.Abs((long)stride)*height>268435456)
                    throw new InvalidDataException("视频尺寸无效");
            }
            finally { Release(type); }
        }

        // Skip frames before the next presentation time without copying them.
        public Bitmap Next(long earliest,Func<bool> stopped,out long time)
        {
            time=0;
            int empty=0;
            while (!stopped())
            {
                int stream,flags;
                ISample sample;
                reader.ReadSample(Video,0,out stream,out flags,out time,out sample);
                try
                {
                    if ((flags&1)!=0) throw new InvalidDataException("视频解码失败");
                    if ((flags&EndOfStream)!=0) return null;
                    if ((flags&Changed)!=0) Format();
                    if (sample==null)
                    {
                        if (++empty>100) return null;
                        continue;
                    }
                    if (time<earliest) continue;
                    IBuffer buffer;
                    sample.ConvertToContiguousBuffer(out buffer);
                    try { return CopyFrame(buffer); }
                    finally { Release(buffer); }
                }
                finally { Release(sample); }
            }
            return null;
        }

        Bitmap CopyFrame(IBuffer buffer)
        {
            IntPtr data;
            int capacity,length;
            buffer.Lock(out data,out capacity,out length);
            try
            {
                if (length<Math.Abs(stride)*height) throw new InvalidDataException("视频帧不完整");
                if (stride<0) data=IntPtr.Add(data,-stride*(height-1));
                // The H.264 decoder can pad the RGB buffer out to a macroblock.
                // Keep its stride but expose only the actual source pixels.
                using(var frame=new Bitmap(visibleWidth,visibleHeight,stride,PixelFormat.Format32bppRgb,data))
                {
                    return frame.Clone(new Rectangle(Point.Empty,frame.Size),PixelFormat.Format32bppPArgb);
                }
            }
            finally { buffer.Unlock(); }
        }

        static void Release(object value) { if (value!=null) Marshal.ReleaseComObject(value); }
        public void Dispose()
        {
            Release(reader);
            reader=null;
            if (started) { MFShutdown(); started=false; }
        }

        [DllImport("mfplat.dll",PreserveSig=false)] static extern void MFStartup(int version,int flags);
        [DllImport("mfplat.dll")] static extern int MFShutdown();
        [DllImport("mfplat.dll",PreserveSig=false)] static extern void MFCreateAttributes(out IType attributes,int capacity);
        [DllImport("mfplat.dll",PreserveSig=false)] static extern void MFCreateMediaType(out IType type);
        [DllImport("mfreadwrite.dll",CharSet=CharSet.Unicode,ExactSpelling=true,PreserveSig=false)]
        static extern void MFCreateSourceReaderFromURL(string url,IType attributes,out IReader reader);
        [DllImport("shlwapi.dll")] static extern IntPtr SHCreateMemStream(byte[] bytes,int count);
        [DllImport("mfplat.dll",PreserveSig=false)] static extern void MFCreateMFByteStreamOnStream(IntPtr memory,out IntPtr bytes);
        [DllImport("mfreadwrite.dll",PreserveSig=false)]
        static extern void MFCreateSourceReaderFromByteStream(IntPtr bytes,IType attributes,out IReader reader);

        [DllImport("d3d11.dll",PreserveSig=false)] static extern void D3D11CreateDevice(
            IntPtr adapter,int driverType,IntPtr software,int flags,IntPtr levels,int count,int sdk,
            out IntPtr device,IntPtr featureLevel,IntPtr context);
        [DllImport("mfplat.dll",PreserveSig=false)]
        static extern void MFCreateDXGIDeviceManager(out int token,out IManager manager);

        [ComImport,Guid("eb533d5d-2db6-40f8-97a9-494692014f07"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IManager
        {
            void _VtblGap1_4();
            void ResetDevice(IntPtr device,int token);
        }

        [ComImport,Guid("9b7e4e00-342c-4106-a19f-4f2704f689f0"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMultiThread
        {
            void _VtblGap1_2();
            [PreserveSig] int SetMultithreadProtected(int value);
        }

        // Let Media Foundation use D3D11 for players' full-size recordings.
        // The manager retains the device, which can be called by decoder threads.
        static void EnableGpu(IType options)
        {
            IntPtr device=IntPtr.Zero;
            IManager manager=null;
            object threaded=null;
            try
            {
                const int hardware=1,videoSupport=0x800,bgraSupport=0x20,sdk=7;
                D3D11CreateDevice(IntPtr.Zero,hardware,IntPtr.Zero,videoSupport|bgraSupport,
                    IntPtr.Zero,0,sdk,out device,IntPtr.Zero,IntPtr.Zero);
                threaded=Marshal.GetObjectForIUnknown(device);
                ((IMultiThread)threaded).SetMultithreadProtected(1);
                int token;
                MFCreateDXGIDeviceManager(out token,out manager);
                manager.ResetDevice(device,token);
                var key=new Guid("ec822da2-e1e9-4b29-a0d8-563c719f5269");
                options.SetUnknown(ref key,manager);
            }
            finally
            {
                Release(manager);
                Release(threaded);
                if (device!=IntPtr.Zero) Marshal.Release(device);
            }
        }

        // The media type starts with the IMFAttributes vtable. Gaps stand for
        // methods not used by this reader, in the order defined by mfobjects.h.
        [ComImport,Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IType
        {
            void _VtblGap1_4();
            [PreserveSig] int GetUINT32(ref Guid key,out int value);
            [PreserveSig] int GetUINT64(ref Guid key,out long value);
            void _VtblGap2_12();
            void SetUINT32(ref Guid key,int value);
            void SetUINT64(ref Guid key,long value);
            void _VtblGap3_1();
            void SetGUID(ref Guid key,ref Guid value);
            void _VtblGap4_2();
            void SetUnknown(ref Guid key,[MarshalAs(UnmanagedType.IUnknown)] object value);
        }

        [ComImport,Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IReader
        {
            void GetStreamSelection(int index,out int selected);
            void SetStreamSelection(int index,int selected);
            void GetNativeMediaType(int index,int typeIndex,out IType type);
            void GetCurrentMediaType(int index,out IType type);
            void SetCurrentMediaType(int index,IntPtr reserved,IType type);
            void SetCurrentPosition(ref Guid format,IntPtr position);
            void ReadSample(int index,int control,out int actual,out int flags,out long time,out ISample sample);
        }

        [ComImport,Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISample
        {
            void _VtblGap1_38();
            void ConvertToContiguousBuffer(out IBuffer buffer);
        }

        [ComImport,Guid("045fa593-8799-42b8-bc8d-8968c6453507"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IBuffer
        {
            void Lock(out IntPtr data,out int capacity,out int length);
            void Unlock();
        }
    }
}
