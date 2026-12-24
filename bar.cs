// Island Search: a bar of glass that drops out of Fenn's island and finds apps, files, settings and chats, does
// sums, and runs small actions. main.py decides what is found; this program draws it, takes the keyboard, asks
// Windows for apps, files, pictures and the clipboard's history, and starts what you choose.
// The glass is drawn by the graphics card in a window of its own, right below this one with the text. What is
// behind it is captured with Windows.Graphics.Capture while the bar is open, stays on the graphics card and is
// never saved.
//
// Compiled on this PC by bar.py with .NET Framework's own compiler (C# 5 only). One line per message, fields
// split by "|", texts in base64; in tables 0x1F between fields and 0x1E between lines. See Bar.Got and Bar.Say.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Path = System.IO.Path;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using WGC = Windows.Graphics.Capture;
using WDX = Windows.Graphics.DirectX;

namespace FennSearch {

[ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IGraphicsCaptureItemInterop {
    IntPtr CreateForWindow(IntPtr window, [In] ref Guid iid);
    IntPtr CreateForMonitor(IntPtr monitor, [In] ref Guid iid);
}
[ComImport, Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDirect3DDxgiInterfaceAccess { IntPtr GetInterface([In] ref Guid iid); }

[StructLayout(LayoutKind.Sequential)] struct TEX2D { public uint Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality, Usage, BindFlags, CPUAccessFlags, MiscFlags; }
[StructLayout(LayoutKind.Sequential)] struct MAPPED { public IntPtr Data; public uint RowPitch, DepthPitch; }
[StructLayout(LayoutKind.Sequential)] struct BOX { public uint L, T, Front, R, B, Back; }
[StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
[StructLayout(LayoutKind.Sequential)] struct VIEWPORT { public float X, Y, W, H, MinZ, MaxZ; }
[StructLayout(LayoutKind.Sequential)] struct BUFFERD { public uint Bytes, Usage, Bind, Cpu, Misc, Stride; }
[StructLayout(LayoutKind.Sequential)] struct SAMPLER { public uint Filter, U, V, W; public float Bias; public uint Aniso, Compare; public float B0, B1, B2, B3, Min, Max; }
[StructLayout(LayoutKind.Sequential)] struct RASTER { public uint Fill, Cull, Ccw; public int Bias; public float Clamp, Slope; public uint DepthClip, Scissor, Multi, Lines; }
[StructLayout(LayoutKind.Sequential)] struct SWAPD { public uint Width, Height, Format, Stereo, Count, Quality, Usage, Buffers, Scaling, Effect, Alpha, Flags; }

// The Direct3D 11, DXGI and DirectComposition calls needed, through their vtables.
static class Gpu {
    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr software, uint flags, IntPtr levels, uint nLevels, uint sdk, out IntPtr device, out int level, out IntPtr context);
    [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgiDevice, out IntPtr inspectable);
    [DllImport("dcomp.dll")] static extern int DCompositionCreateDevice(IntPtr dxgiDevice, ref Guid iid, out IntPtr device);
    [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)] static extern int D3DCompile(byte[] src, IntPtr len, string name, IntPtr defines, IntPtr include, string entry, string target, uint f1, uint f2, out IntPtr code, out IntPtr errors);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int F0(IntPtr s);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr FP(IntPtr s);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FO(IntPtr s, out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int F1(IntPtr s, IntPtr a);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FI(IntPtr s, int a);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FGet(IntPtr s, ref Guid id, out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FTex(IntPtr s, ref TEX2D d, IntPtr init, out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FBuf(IntPtr s, ref BUFFERD d, IntPtr init, out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FView(IntPtr s, IntPtr res, IntPtr desc, out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FShader(IntPtr s, IntPtr code, IntPtr len, IntPtr link, out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FSmp(IntPtr s, ref SAMPLER d, out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FRas(IntPtr s, ref RASTER d, out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void FCopy(IntPtr s, IntPtr dst, uint ds, uint x, uint y, uint z, IntPtr src, uint ss, ref BOX b);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void FCopyRes(IntPtr s, IntPtr dst, IntPtr src);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FMap(IntPtr s, IntPtr res, uint sub, uint type, uint flags, out MAPPED m);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void FUnmap(IntPtr s, IntPtr res, uint sub);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void FUpdate(IntPtr s, IntPtr res, uint sub, IntPtr box, float[] data, uint row, uint depth);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void FDesc(IntPtr s, out TEX2D d);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void FSetN(IntPtr s, uint start, uint n, IntPtr[] v);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void FSetSh(IntPtr s, IntPtr sh, IntPtr cls, uint n);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void FTargets(IntPtr s, uint n, IntPtr[] v, IntPtr depth);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void FV1(IntPtr s, IntPtr a);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void FU1(IntPtr s, uint a);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void FDraw(IntPtr s, uint n, uint start);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void FPorts(IntPtr s, uint n, ref VIEWPORT v);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void FRects(IntPtr s, uint n, ref RECT r);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void FClear(IntPtr s, IntPtr view, float[] c);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FSwap(IntPtr s, IntPtr dev, ref SWAPD d, IntPtr output, out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FBack(IntPtr s, uint i, ref Guid id, out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FPresent(IntPtr s, uint sync, uint flags);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int FTargetFor(IntPtr s, IntPtr hwnd, int top, out IntPtr o);

    static T Fn<T>(IntPtr o, int i) where T : class { return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), i * IntPtr.Size), typeof(T)) as T; }
    static void Ok(int hr) { Marshal.ThrowExceptionForHR(hr); }
    static readonly Guid TexId = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

    static IntPtr dev, ctx, dcomp, factory;
    static FCopy copy; static FCopyRes copyRes; static FMap map; static FUnmap unmap; static FUpdate update; static FDraw draw;
    static FSetN srv; static FSetSh ps; static FTargets targets; static FPorts ports; static FRects rects; static FClear clear;
    static IntPtr vsMain, cb, smp, ras;
    static readonly Dictionary<string, IntPtr> shaders = new Dictionary<string, IntPtr>();
    public static WDX.Direct3D11.IDirect3DDevice Device;
    public static readonly object Lock = new object();   // the device context takes one caller at a time

    static IntPtr Query(IntPtr o, string iid) { Guid id = new Guid(iid); IntPtr r; Ok(Marshal.QueryInterface(o, ref id, out r)); return r; }

    static IntPtr Compile(byte[] src, string entry, string target) {
        IntPtr code, err;
        int hr = D3DCompile(src, new IntPtr(src.Length), "bar", IntPtr.Zero, IntPtr.Zero, entry, target, 0, 0, out code, out err);
        if (hr < 0) throw new Exception(entry + ": " + (err != IntPtr.Zero ? Marshal.PtrToStringAnsi(Fn<FP>(err, 3)(err)) : hr.ToString("x")));
        if (err != IntPtr.Zero) Marshal.Release(err);
        return code;
    }

    public static void Init(byte[] shader) {
        int lvl;
        Ok(D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out dev, out lvl, out ctx));
        // The captures use this device from their own threads too.
        IntPtr multi = Query(dev, "9B7E4E00-342C-4106-A19F-4F2704F689F0");
        Fn<FI>(multi, 5)(multi, 1);
        Marshal.Release(multi);
        IntPtr dxgi = Query(dev, "54ec77fa-1377-44e6-8c32-88fd5f44c84c"), insp, adapter;
        Ok(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out insp));
        Device = (WDX.Direct3D11.IDirect3DDevice)Marshal.GetObjectForIUnknown(insp);
        Marshal.Release(insp);
        Ok(Fn<FO>(dxgi, 7)(dxgi, out adapter));
        Guid fid = new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0");
        Ok(Fn<FGet>(adapter, 6)(adapter, ref fid, out factory));
        Marshal.Release(adapter);
        Guid did = new Guid("C37EA93A-E7AA-450D-B16F-9746CB0407F3");
        Ok(DCompositionCreateDevice(dxgi, ref did, out dcomp));
        Marshal.Release(dxgi);

        copy = Fn<FCopy>(ctx, 46); copyRes = Fn<FCopyRes>(ctx, 47); map = Fn<FMap>(ctx, 14); unmap = Fn<FUnmap>(ctx, 15); update = Fn<FUpdate>(ctx, 48);
        draw = Fn<FDraw>(ctx, 13); srv = Fn<FSetN>(ctx, 8); ps = Fn<FSetSh>(ctx, 9); targets = Fn<FTargets>(ctx, 33);
        ports = Fn<FPorts>(ctx, 44); rects = Fn<FRects>(ctx, 45); clear = Fn<FClear>(ctx, 50);

        foreach (var name in new[] { "vs", "soft", "glass" }) {
            IntPtr code = Compile(shader, name, name == "vs" ? "vs_4_0" : "ps_4_0"), sh;
            Ok(Fn<FShader>(dev, name == "vs" ? 12 : 15)(dev, Fn<FP>(code, 3)(code), Fn<FP>(code, 4)(code), IntPtr.Zero, out sh));
            Marshal.Release(code);
            if (name == "vs") vsMain = sh; else shaders[name] = sh;
        }
        var bd = new BUFFERD { Bytes = 15 * 16, Bind = 4 };
        Ok(Fn<FBuf>(dev, 3)(dev, ref bd, IntPtr.Zero, out cb));
        var sd = new SAMPLER { Filter = 0x15, U = 3, V = 3, W = 3, Aniso = 1, Compare = 8, Max = float.MaxValue };
        Ok(Fn<FSmp>(dev, 23)(dev, ref sd, out smp));
        var rd = new RASTER { Fill = 3, Cull = 1, DepthClip = 1, Scissor = 1 };
        Ok(Fn<FRas>(dev, 22)(dev, ref rd, out ras));
        Fn<FU1>(ctx, 24)(ctx, 4);                       // triangles
        Fn<FSetSh>(ctx, 11)(ctx, vsMain, IntPtr.Zero, 0);
        Fn<FSetN>(ctx, 16)(ctx, 0, 1, new[] { cb });
        Fn<FSetN>(ctx, 10)(ctx, 0, 1, new[] { smp });
        Fn<FV1>(ctx, 43)(ctx, ras);
    }

    public static IntPtr Texture(int w, int h, uint usage, uint bind, uint cpu, uint format = 87) {
        var d = new TEX2D { Width = (uint)w, Height = (uint)h, MipLevels = 1, ArraySize = 1, Format = format, SampleCount = 1, Usage = usage, BindFlags = bind, CPUAccessFlags = cpu };
        IntPtr t; Ok(Fn<FTex>(dev, 5)(dev, ref d, IntPtr.Zero, out t)); return t;
    }
    public static IntPtr Read(IntPtr tex) { IntPtr v; Ok(Fn<FView>(dev, 7)(dev, tex, IntPtr.Zero, out v)); return v; }
    public static IntPtr Write(IntPtr tex) { IntPtr v; Ok(Fn<FView>(dev, 9)(dev, tex, IntPtr.Zero, out v)); return v; }
    public static TEX2D Desc(IntPtr tex) { TEX2D d; Fn<FDesc>(tex, 10)(tex, out d); return d; }
    public static void Copy(IntPtr dst, int x, int y, IntPtr src, int l, int t, int r, int b) {
        var box = new BOX { L = (uint)l, T = (uint)t, R = (uint)r, B = (uint)b, Back = 1 };
        copy(ctx, dst, 0, (uint)x, (uint)y, 0, src, 0, ref box);
    }
    public static void CopyAll(IntPtr dst, IntPtr src) { copyRes(ctx, dst, src); }
    public static MAPPED Map(IntPtr tex) { MAPPED m; Ok(map(ctx, tex, 0, 1, 0, out m)); return m; }
    public static void Unmap(IntPtr tex) { unmap(ctx, tex, 0); }
    public static void Free(ref IntPtr p) { if (p != IntPtr.Zero) Marshal.Release(p); p = IntPtr.Zero; }

    static readonly IntPtr[] none = new IntPtr[3];
    /// Draws one pass into `to` (w x h), only the pixels in `where`.
    public static void Pass(string shader, int slot, IntPtr to, int w, int h, RECT where, float[] values, params IntPtr[] from) {
        update(ctx, cb, 0, IntPtr.Zero, values, 0, 0);
        srv(ctx, 0, 3, none);
        targets(ctx, 1, new[] { to }, IntPtr.Zero);
        srv(ctx, (uint)slot, (uint)from.Length, from);
        var v = new VIEWPORT { W = w, H = h, MaxZ = 1 };
        ports(ctx, 1, ref v);
        rects(ctx, 1, ref where);
        ps(ctx, shaders[shader], IntPtr.Zero, 0);
        draw(ctx, 3, 0);
    }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void FFill(IntPtr s, IntPtr res, uint sub, IntPtr box, IntPtr data, uint row, uint depth);
    public static void Fill(IntPtr tex, IntPtr px, int row) { Fn<FFill>(ctx, 48)(ctx, tex, 0, IntPtr.Zero, px, (uint)row, 0); }
    public static void Unshow() { if (target == IntPtr.Zero) return; Ok(Fn<F1>(visual, 15)(visual, IntPtr.Zero)); Ok(Fn<F0>(dcomp, 3)(dcomp)); }
    public static void Clear(IntPtr view) { clear(ctx, view, new float[4]); }

    public static IntPtr Swap(int w, int h) {
        var d = new SWAPD { Width = (uint)w, Height = (uint)h, Format = 87, Count = 1, Usage = 0x20, Buffers = 2, Effect = 3, Alpha = 1 };
        IntPtr s; Ok(Fn<FSwap>(factory, 24)(factory, dev, ref d, IntPtr.Zero, out s)); return s;
    }
    public static IntPtr Back(IntPtr swap) {
        Guid id = TexId; IntPtr t; Ok(Fn<FBack>(swap, 9)(swap, 0, ref id, out t));
        try { return Write(t); } finally { Marshal.Release(t); }
    }
    public static void Present(IntPtr swap) { Ok(Fn<FPresent>(swap, 8)(swap, 0, 0)); }

    static IntPtr target, visual;
    public static void Show(IntPtr hwnd, IntPtr swap) {
        if (target == IntPtr.Zero) {
            Ok(Fn<FTargetFor>(dcomp, 6)(dcomp, hwnd, 1, out target));
            Ok(Fn<FO>(dcomp, 7)(dcomp, out visual));
            Ok(Fn<F1>(target, 3)(target, visual));
        }
        Ok(Fn<F1>(visual, 15)(visual, swap));
        Ok(Fn<F0>(dcomp, 3)(dcomp));
    }
}

// One window being captured: its latest frame, kept on the graphics card.
sealed class Layer {
    public readonly IntPtr Hwnd;
    public IntPtr Tex;
    public int W, H;
    public long Count;
    public bool Checked;
    public readonly Stopwatch Age = Stopwatch.StartNew();
    readonly WGC.GraphicsCaptureItem item;
    readonly WGC.Direct3D11CaptureFramePool pool;
    readonly WGC.GraphicsCaptureSession session;
    readonly Action changed;
    Windows.Graphics.SizeInt32 size;
    bool closed;

    public Layer(IntPtr hwnd, Action onChanged) {
        Hwnd = hwnd; changed = onChanged;
        var interop = (IGraphicsCaptureItemInterop)System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeMarshal.GetActivationFactory(typeof(WGC.GraphicsCaptureItem));
        Guid id = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
        IntPtr p = interop.CreateForWindow(hwnd, ref id);
        item = (WGC.GraphicsCaptureItem)Marshal.GetObjectForIUnknown(p);
        Marshal.Release(p);
        size = item.Size;
        pool = WGC.Direct3D11CaptureFramePool.CreateFreeThreaded(Gpu.Device, WDX.DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, size);
        session = pool.CreateCaptureSession(item);
        session.IsBorderRequired = false;   // no yellow frame around the app (Windows 11)
        try { session.IsCursorCaptureEnabled = false; } catch { }
        pool.FrameArrived += OnFrame;
        session.StartCapture();
    }

    void OnFrame(WGC.Direct3D11CaptureFramePool p, object o) {
        try {
            lock (Gpu.Lock) {
                if (closed) return;
                using (var frame = p.TryGetNextFrame()) {
                    if (frame == null) return;
                    var cs = frame.ContentSize;
                    object surface = frame.Surface;
                    Guid id = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
                    IntPtr tex = ((IDirect3DDxgiInterfaceAccess)surface).GetInterface(ref id);
                    try {
                        var d = Gpu.Desc(tex);
                        if (Tex == IntPtr.Zero || d.Width != W || d.Height != H) {
                            Gpu.Free(ref Tex);
                            W = (int)d.Width; H = (int)d.Height;
                            Tex = Gpu.Texture(W, H, 0, 0x8, 0);
                        }
                        Gpu.CopyAll(Tex, tex);
                        Count++;
                    } finally {
                        Marshal.Release(tex);
                        Marshal.ReleaseComObject(surface);
                    }
                    if (cs.Width != size.Width || cs.Height != size.Height) {
                        size = cs;
                        pool.Recreate(Gpu.Device, WDX.DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, size);
                    }
                }
            }
            changed();
        } catch { }   // the window closed meanwhile
    }

    public void Dispose() {
        lock (Gpu.Lock) { closed = true; Gpu.Free(ref Tex); }
        try { pool.FrameArrived -= OnFrame; } catch { }
        try { session.Dispose(); } catch { }
        try { pool.Dispose(); } catch { }
    }
}

struct Sheet { public double L, T, R, B, Rad, Show, Ear; }   // pixels in the window, radius in points

// The window with the glass, and what is behind it.
static class Glass {
    delegate bool EnumProc(IntPtr h, IntPtr l);
    delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct WNDCLASS { public uint style; public WndProc proc; public int ce, we; public IntPtr inst, icon, cursor, brush; public string menu, name; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public int x, y; public uint p; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClass(ref WNDCLASS c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(uint ex, string c, string t, uint style, int x, int y, int w, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG m);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int c);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr h, out uint a);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);

    static readonly Stopwatch clock = Stopwatch.StartNew();
    static readonly double slow = double.Parse(Environment.GetEnvironmentVariable("FENN_TEST_SLOW") ?? "1", CultureInfo.InvariantCulture);     // tests look at the motion slowly
    public static double Now { get { return clock.Elapsed.TotalMilliseconds / slow; } }
    static readonly AutoResetEvent wake = new AutoResetEvent(false);
    static WndProc proc;
    static IntPtr win, above;
    public static IntPtr Window { get { return win; } }
    static volatile bool open, dirty, frosted;
    static volatile int turn;
    public static volatile bool Works, Ready;
    public static Action<string> Failed;
    public static Action First;
    static readonly List<double> beats = new List<double>();
    public static string[] Beats(double from) { lock (beats) { var r = beats.Select(b => (b - from).ToString("0")).ToArray(); beats.Clear(); return r; } }
    static RECT at;
    static double scale = 1;
    static byte[] photo;
    static readonly List<KeyValuePair<double, Sheet[]>> states = new List<KeyValuePair<double, Sheet[]>>();

    /// Starts the graphics part; false: there is only the plain look.
    public static bool Init(string dir) {
        try {
            // (Environment.OSVersion says Windows 8 to programs without a manifest.)
            object build = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "0");
            int b; if (!int.TryParse(build as string, out b) || b < 22000) return false;
            Gpu.Init(File.ReadAllBytes(System.IO.Path.Combine(dir, "bar.hlsl")));
        } catch (Exception e) { if (Failed != null) Failed(e.Message.Replace('\n', ' ').Replace('\r', ' ')); return false; }
        var made = new ManualResetEvent(false);
        new Thread(() => {
            proc = (h, m, w, l) => m == 0x21 ? new IntPtr(3) : DefWindowProc(h, m, w, l);
            var c = new WNDCLASS { proc = proc, name = "FennSearchGlass" };
            RegisterClass(ref c);
            // Click-through and disabled: never active, whatever else closes.
            win = CreateWindowEx(0x00200000 | 0x00080000 | 0x20 | 0x80 | 0x8 | 0x08000000, "FennSearchGlass", "Fenn Island Search glass", 0x88000000, 0, 0, 16, 16, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            SetLayeredWindowAttributes(win, 0, 255, 2);
            made.Set();
            MSG msg;
            while (GetMessage(out msg, IntPtr.Zero, 0, 0) > 0) DispatchMessage(ref msg);
        }) { IsBackground = true }.Start();
        made.WaitOne(3000);
        new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.AboveNormal }.Start();
        return Works = win != IntPtr.Zero;
    }

    /// `px`: the screen there right now (BGRA), shown until the live windows are in.
    public static void Open(IntPtr content, RECT where, double dpi, bool frost, byte[] px) {
        lock (states) states.Clear();
        above = content; at = where; scale = dpi; frosted = frost; photo = px;
        Ready = false; turn++; open = true; dirty = true;
        wake.Set();
    }
    /// The bar, the panel, and up to five round buttons (their middle in L and T, the radius in Rad, all in pixels).
    public static void Set(Sheet bar, Sheet list, params Sheet[] discs) {
        lock (states) states.Add(new KeyValuePair<double, Sheet[]>(Now, new[] { bar, list }.Concat(discs).ToArray()));
        dirty = true; wake.Set();
    }
    static volatile bool trim;
    public static void Trim() { trim = true; wake.Set(); }
    public static void Close() { open = false; wake.Set(); }
    /// The text window moved in the order of the windows: the glass goes along at once.
    public static void Follow() { wake.Set(); }

    static List<Layer> layers = new List<Layer>();
    static readonly System.Collections.Concurrent.ConcurrentDictionary<IntPtr, bool> refused = new System.Collections.Concurrent.ConcurrentDictionary<IntPtr, bool>();
    static bool Bounds(IntPtr h, out RECT r) { return DwmGetWindowAttribute(h, 9, out r, 16) == 0; }

    static List<Layer> Look(List<Layer> have0) {
        uint fenn = 0, me = (uint)Process.GetCurrentProcess().Id;
        IntPtr fw = FindWindow("FennBackdrop", null);
        if (fw != IntPtr.Zero) GetWindowThreadProcessId(fw, out fenn);
        var want = new List<IntPtr>();
        RECT a = at;
        EnumWindows((h, l) => {
            if (!IsWindowVisible(h) || IsIconic(h)) return true;
            RECT r; uint pid, aff; int v, ex = GetWindowLong(h, -20);
            GetWindowThreadProcessId(h, out pid);
            if (pid == me || (pid == fenn && (ex & 8) != 0)) return true;
            if (!Bounds(h, out r) || r.L >= a.R || r.R <= a.L || r.T >= a.B || r.B <= a.T) return true;
            if (DwmGetWindowAttribute(h, 14, out v, 4) == 0 && v != 0) return true;
            if ((ex & 0x20) != 0 || ((ex & 0x00080000) != 0 && (ex & 0x08000088) != 0)) return true;
            if (GetWindowDisplayAffinity(h, out aff) && aff != 0) return true;
            var c = new StringBuilder(64); GetClassName(h, c, 64);
            bool desk = c.ToString() == "Progman" || c.ToString() == "WorkerW";
            if (!refused.ContainsKey(h)) want.Add(h);
            return !desk && want.Count < 5 && !(r.L <= a.L && r.T <= a.T && r.R >= a.R && r.B >= a.B);
        }, IntPtr.Zero);
        if (want.Count == have0.Count && want.Zip(have0, (x, y) => x == y.Hwnd).All(x => x)) return null;
        var next = new List<Layer>();
        foreach (var h in want) {
            var have = have0.Find(l => l.Hwnd == h);
            if (have == null) try { have = new Layer(h, () => { dirty = true; wake.Set(); }); } catch { refused[h] = true; continue; }
            next.Add(have);
        }
        return next;
    }

    // Starting a capture takes a moment. It happens on the side, so the motion never waits for it.
    sealed class Found { public int Turn; public List<Layer> Next; }
    static volatile Found found;
    static volatile bool looking;
    static void LookAside(int forTurn) {
        looking = true;
        var have0 = new List<Layer>(layers);
        ThreadPool.QueueUserWorkItem(x => {
            List<Layer> next = null;
            try { next = Look(have0); } catch { }
            found = new Found { Turn = forTurn, Next = next };
            looking = false; wake.Set();
        });
    }
    static void TakeFound(int turnNow) {
        var f = found;
        if (f == null) return;
        found = null;
        if (f.Next == null) return;
        if (f.Turn != turnNow || !open) { foreach (var l in f.Next) if (!layers.Contains(l)) l.Dispose(); return; }   // closed meanwhile
        foreach (var l in layers) if (!f.Next.Contains(l)) l.Dispose();
        layers = f.Next; dirty = true;
    }

    /// Nothing drawn in it at all: a see-through window, it would be a black hole.
    static bool Hollow(Layer l) {
        if (l.Checked || l.Tex == IntPtr.Zero || l.Age.ElapsedMilliseconds < 400) return false;
        l.Checked = true;
        bool layered = (GetWindowLong(l.Hwnd, -20) & 0x00080000) != 0;
        IntPtr t = Gpu.Texture(l.W, 1, 3, 0, 0x20000);
        try {
            for (int k = 1; k < 8; k++) {
                int y = l.H * k / 8;
                Gpu.Copy(t, 0, 0, l.Tex, 0, y, l.W, y + 1);
                var m = Gpu.Map(t);
                bool drawn = false;
                for (int x = 0; x < l.W && !drawn; x += 7) { int v = Marshal.ReadInt32(m.Data, x * 4); drawn = (v & 0xFFFFFF) != 0 || (!layered && v != 0); }
                Gpu.Unmap(t);
                if (drawn) return false;
            }
        } finally { Gpu.Free(ref t); }
        return true;
    }

    const int Q = 4;
    static IntPtr swap, basis, scene, sceneR, a1, a1R, a1W, a2, a2R, a2W, b1, b1R, b1W, b2, b2R, b2W;
    static int picW, picH;

    static void Free() {
        Gpu.Free(ref sceneR); Gpu.Free(ref a1R); Gpu.Free(ref a1W); Gpu.Free(ref a2R); Gpu.Free(ref a2W); Gpu.Free(ref b1R); Gpu.Free(ref b1W); Gpu.Free(ref b2R); Gpu.Free(ref b2W);
        Gpu.Free(ref basis); Gpu.Free(ref scene); Gpu.Free(ref a1); Gpu.Free(ref a2); Gpu.Free(ref b1); Gpu.Free(ref b2); Gpu.Free(ref swap);
        picW = picH = 0;
    }
    static void Size(int w, int h) {
        if (w == picW && h == picH) return;
        Free();
        picW = w; picH = h;
        basis = Gpu.Texture(w, h, 0, 0x8, 0);
        scene = Gpu.Texture(w, h, 0, 0x8, 0); sceneR = Gpu.Read(scene);
        a1 = Gpu.Texture(w, h, 0, 0x28, 0); a1R = Gpu.Read(a1); a1W = Gpu.Write(a1);
        a2 = Gpu.Texture(w, h, 0, 0x28, 0); a2R = Gpu.Read(a2); a2W = Gpu.Write(a2);
        int qw = (w + Q - 1) / Q, qh = (h + Q - 1) / Q;
        b1 = Gpu.Texture(qw, qh, 0, 0x28, 0); b1R = Gpu.Read(b1); b1W = Gpu.Write(b1);
        b2 = Gpu.Texture(qw, qh, 0, 0x28, 0); b2R = Gpu.Read(b2); b2W = Gpu.Write(b2);
        swap = Gpu.Swap(w, h);
        Gpu.Show(win, swap);
    }

    static void Draw(Sheet[] s) {
        float S = (float)scale;
        lock (Gpu.Lock) {
            for (int i = layers.Count - 1; i >= 0; i--) if (Hollow(layers[i])) { refused[layers[i].Hwnd] = true; layers[i].Dispose(); layers.RemoveAt(i); }
            Size(at.R - at.L, at.B - at.T);
            if (photo != null) {
                var pin = GCHandle.Alloc(photo, GCHandleType.Pinned);
                try { Gpu.Fill(basis, pin.AddrOfPinnedObject(), picW * 4); } finally { pin.Free(); }
                photo = null;
            }
            // Only where there is glass, and what its blur and rim reach.
            double pad = 60 * scale, l0 = 1e9, t0 = 1e9, r0 = -1, b0 = -1;
            for (int n = 0; n < s.Length; n++) { var x = s[n]; if (x.Show <= 0) continue; if (n > 1) x = new Sheet { L = x.L - x.Rad, R = x.L + x.Rad, T = x.T - x.Rad, B = x.T + x.Rad }; l0 = Math.Min(l0, x.L); t0 = Math.Min(t0, x.T); r0 = Math.Max(r0, x.R); b0 = Math.Max(b0, x.B); }
            IntPtr to;
            if (r0 < 0) { to = Gpu.Back(swap); Gpu.Clear(to); Gpu.Free(ref to); Gpu.Present(swap); return; }
            var a = new RECT { L = Math.Max(0, (int)(l0 - pad)), T = Math.Max(0, (int)(t0 - pad)), R = Math.Min(picW, (int)(r0 + pad)), B = Math.Min(picH, (int)(b0 + pad)) };
            Gpu.Copy(scene, a.L, a.T, basis, a.L, a.T, a.R, a.B);
            for (int i = layers.Count - 1; i >= 0; i--) {
                var l = layers[i]; RECT r;
                if (l.Tex == IntPtr.Zero || !Bounds(l.Hwnd, out r)) continue;
                int x0 = Math.Max(at.L + a.L, r.L), y0 = Math.Max(at.T + a.T, r.T), x1 = Math.Min(at.L + a.R, Math.Min(r.R, r.L + l.W)), y1 = Math.Min(at.T + a.B, Math.Min(r.B, r.T + l.H));
                if (x1 > x0 && y1 > y0) Gpu.Copy(scene, x0 - at.L, y0 - at.T, l.Tex, x0 - r.L, y0 - r.T, x1 - r.L, y1 - r.T);
            }
            var v = new float[60];
            float step = 1.6f * S / 3;
            v[32] = step / picW; v[33] = 0; Gpu.Pass("soft", 0, a1W, picW, picH, a, v, sceneR);
            v[32] = 0; v[33] = step / picH; Gpu.Pass("soft", 0, a2W, picW, picH, a, v, a1R);
            int qw = (picW + Q - 1) / Q, qh = (picH + Q - 1) / Q;
            var qa = new RECT { L = a.L / Q, T = a.T / Q, R = Math.Min(qw, a.R / Q + 1), B = Math.Min(qh, a.B / Q + 1) };
            step = 13f * S / 3;
            v[32] = step / picW; v[33] = 0; Gpu.Pass("soft", 0, b1W, qw, qh, qa, v, a2R);
            v[32] = 0; v[33] = step / picH; Gpu.Pass("soft", 0, b2W, qw, qh, qa, v, b1R);
            bool f = frosted;
            float[] g = {
                (float)s[0].L, (float)s[0].T, (float)s[0].R, (float)s[0].B, (float)s[1].L, (float)s[1].T, (float)s[1].R, (float)s[1].B,
                (float)s[0].Rad, (float)s[0].Show, 1, f ? 0.30f : 0.14f, (float)s[1].Rad, (float)s[1].Show, 0, f ? 0.50f : 0.40f,
                picW, picH, S, 0.6f,
                1.5f, 0.05f, f ? 0.7f : 0.9f, 1.3f,
                17, 3.2f, 12, 0.8f,
                f ? 0.32f : 0.40f, f ? 1 : 0.25f, f ? 1 : 0.62f, 0.34f,
                (float)s[0].Ear, 0, 0, 0 };
            Array.Resize(ref g, 60);
            for (int n = 2; n < s.Length && n < 7; n++) { g[28 + n * 4] = (float)s[n].L; g[29 + n * 4] = (float)s[n].T; g[30 + n * 4] = (float)s[n].Rad; g[31 + n * 4] = (float)s[n].Show; }
            to = Gpu.Back(swap);
            try {
                Gpu.Clear(to);
                Gpu.Pass("glass", 0, to, picW, picH, new RECT { L = Math.Max(0, (int)(l0 - 50 * S)), T = Math.Max(0, (int)(t0 - 50 * S)), R = Math.Min(picW, (int)(r0 + 50 * S)), B = Math.Min(picH, (int)(b0 + 60 * S)) }, g, a2R, b2R);
            } finally { Gpu.Free(ref to); }
            Gpu.Present(swap);
        }
    }

    static void Loop() {
        double looked = 0, drawn = 0, closed = 0;
        int seen = 0, fails = 0;
        bool shown = false;
        string where = "";
        Sheet[] s = null;
        while (true) {
            try {
                if (!open) {
                    TakeFound(-1);
                    if (shown) {
                        ShowWindowAsync(win, 0); shown = false; closed = Now;
                        foreach (var l in layers) l.Dispose();
                        layers.Clear(); s = null;
                    }
                    if (trim) { trim = false; lock (Gpu.Lock) { Gpu.Unshow(); Free(); } }
                    wake.WaitOne(5000);
                    continue;
                }
                if (seen != turn) { seen = turn; looked = Now + 260; s = null; refused.Clear(); }   // the photo first; the live windows once the bar has landed
                double now = Now;
                // The text's window shows its new size a moment after it was set: the glass waits for it.
                bool waiting = false;
                lock (states) {
                    int n = 0;
                    while (n < states.Count && (now - states[n].Key >= 10 || s == null)) { s = states[n].Value; n++; dirty = true; }
                    states.RemoveRange(0, n);
                    waiting = states.Count > 0;
                }
                if (s == null) { wake.WaitOne(20); continue; }
                TakeFound(seen);
                if (now - looked > 200 && !looking) { LookAside(seen); looked = now; }
                var p = new StringBuilder();
                foreach (var l in layers) { RECT r; if (Bounds(l.Hwnd, out r)) p.Append(r.L).Append(' ').Append(r.T).Append(';'); }
                if (p.ToString() != where) { where = p.ToString(); dirty = true; }
                if (dirty) {
                    if (now - drawn < 4) { Thread.Sleep(1); continue; }
                    dirty = false; drawn = now;
                    Draw(s);
                    lock (beats) if (beats.Count < 400) beats.Add(Now);
                    if (!shown) {
                        shown = true; Ready = true;
                        if (First != null) { First(); First = null; }
                        SetWindowPos(win, above, at.L, at.T, at.R - at.L, at.B - at.T, 0x0010 | 0x4000 | 0x0040);
                    }
                }
                if (shown && (GetWindow(above, 2) != win || IsIconic(win))) {
                    if (IsIconic(win)) ShowWindowAsync(win, 4);
                    SetWindowPos(win, above, at.L, at.T, at.R - at.L, at.B - at.T, 0x0010 | 0x4000);
                }
                fails = 0;
                wake.WaitOne(waiting ? 3 : 30);
            } catch (Exception e) {
                if (Failed != null) Failed(e.GetType().Name + " " + e.Message.Replace('\n', ' ').Replace('\r', ' '));
                if (++fails > 3) Environment.Exit(3);
                Thread.Sleep(200);
            }
        }
    }
}

// A value that moves like something with weight: response in seconds, damping 1: no bounce.
sealed class Spring {
    public double X, V, To, W, Z;
    public Spring(double x, double response, double damping) { X = To = x; Set(response, damping); }
    public void Set(double response, double damping) { W = 2 * Math.PI / response; Z = damping; }
    public void Jump(double x) { X = To = x; V = 0; }
    public bool Step(double dt) {
        if (X == To && V == 0) return false;
        for (int n = Math.Max(1, (int)Math.Ceiling(dt / 0.002)), i = 0; i < n; i++) { double h = dt / n; V += (W * W * (To - X) - 2 * Z * W * V) * h; X += V * h; }
        if (Math.Abs(To - X) < 0.02 && Math.Abs(V) < 0.5) { X = To; V = 0; }
        return true;
    }
}

static class UI {
    public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI"), Big = new FontFamily("Segoe UI Variable Display, Segoe UI"), Glyphs = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
    public static readonly Color Dim = Color.FromArgb(0xA8, 255, 255, 255), Blue = Color.FromRgb(0x4C, 0xA6, 0xFF);
    public static readonly Color[] Tones = { Color.FromRgb(196, 88, 78), Color.FromRgb(200, 130, 50), Color.FromRgb(96, 150, 72), Color.FromRgb(50, 146, 150), Color.FromRgb(70, 118, 200), Color.FromRgb(124, 92, 196), Color.FromRgb(186, 80, 140), Color.FromRgb(110, 118, 132) };
    static readonly Dictionary<Color, SolidColorBrush> brushes = new Dictionary<Color, SolidColorBrush>();
    static readonly Dictionary<string, BitmapSource> images = new Dictionary<string, BitmapSource>();
    public static SolidColorBrush Brush(Color c) { SolidColorBrush b; if (!brushes.TryGetValue(c, out b)) { b = new SolidColorBrush(c); b.Freeze(); brushes[c] = b; } return b; }
    public static Color Hex(string s) { return (Color)ColorConverter.ConvertFromString(s); }
    public static TextBlock Text(string t, double size, FontWeight w, Color c) { return new TextBlock { Text = t, FontSize = size, FontWeight = w, Foreground = Brush(c), FontFamily = Font, IsHitTestVisible = false }; }
    public static void Put(Canvas on, UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); if (!on.Children.Contains(e)) on.Children.Add(e); }
    public static UIElement Cap(string t, bool sign = false) { var x = Text(t, sign ? 10.5 : 11, FontWeights.SemiBold, Colors.White); if (sign) x.FontFamily = Glyphs; x.VerticalAlignment = VerticalAlignment.Center; return new Border { Height = 18, Background = Brush(Color.FromArgb(0x2A, 255, 255, 255)), CornerRadius = new CornerRadius(5), Padding = new Thickness(5.5, 1, 5.5, 2), Margin = new Thickness(9, 0, 5, 0), Child = x }; }
    public static UIElement Label(string t) { var x = Text(t, 12, FontWeights.Normal, Color.FromArgb(0xC8, 255, 255, 255)); x.VerticalAlignment = VerticalAlignment.Center; return x; }
    public static BitmapSource Image(string path) {
        if (string.IsNullOrEmpty(path)) return null;
        BitmapSource b;
        if (images.TryGetValue(path, out b)) return b;
        try {
            var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.DecodePixelWidth = 72; i.UriSource = new Uri(path); i.EndInit(); i.Freeze(); b = i;
        } catch { b = null; }
        if (images.Count > 300) images.Clear();
        return images[path] = b;
    }
    public static double Width(string t, double size, FontWeight w) {
        var f = new FormattedText(t, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(Big, FontStyles.Normal, w, FontStretches.Normal), size, Brushes.White);
        return f.WidthIncludingTrailingWhitespace;
    }
}

// A text box without a frame, with a glowing cursor that glides.
sealed class Field {
    public readonly TextBox Box;
    public readonly TextBlock Ghost;
    public readonly Canvas Root = new Canvas { ClipToBounds = false };
    readonly Canvas caret = new Canvas { IsHitTestVisible = false };
    readonly Spring cx = new Spring(0, 0.11, 1);
    double still;
    public Field(double size, FontWeight weight, Color color, string ghost) {
        Box = new TextBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), FontSize = size, FontWeight = weight, FontFamily = UI.Big, Foreground = UI.Brush(color),
            CaretBrush = Brushes.Transparent, SelectionBrush = UI.Brush(UI.Blue), SelectionOpacity = 0.45, MaxLines = 1, VerticalContentAlignment = VerticalAlignment.Center, FocusVisualStyle = null, UndoLimit = 50 };
        Box.ContextMenu = null;
        Ghost = UI.Text(ghost, size, weight, Color.FromArgb(0x80, 255, 255, 255)); Ghost.FontFamily = UI.Big;
        double h = size * 1.28;
        Action<double, double, double, Color> glow = (x, w, hh, c) => {
            var e = new Ellipse { Width = w, Height = hh, Fill = new RadialGradientBrush(c, Color.FromArgb(0, c.R, c.G, c.B)) };
            UI.Put(caret, e, x - w / 2, h / 2 - hh / 2);
        };
        glow(4, 22, h * 1.5, Color.FromArgb(0x78, 0x5A, 0xA8, 0xFF));
        glow(-2.5, 18, h * 1.35, Color.FromArgb(0x70, 0xFF, 0xC4, 0x6A));
        UI.Put(caret, new Rectangle { Width = 2, Height = h, RadiusX = 1, RadiusY = 1, Fill = Brushes.White }, 0, 0);
        UI.Put(Root, Ghost, 0, 0); UI.Put(Root, Box, -2, 0); UI.Put(Root, caret, 0, 0);
        Box.TextChanged += (s, e) => { Ghost.Visibility = Box.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden; still = 0; };
        Box.SelectionChanged += (s, e) => still = 0;
    }
    public void Width(double w) { Box.Width = w + 4; }
    /// True while the cursor moves or fades.
    public void Step(double dt) {
        bool on = Box.IsKeyboardFocused && Box.SelectionLength == 0;
        still += dt;
        Rect r = Rect.Empty;
        try { r = Box.GetRectFromCharacterIndex(Box.CaretIndex); } catch { }
        if (!r.IsEmpty && !double.IsInfinity(r.X)) {
            double x = r.X - 2;
            if (caret.Opacity == 0) cx.Jump(x); else cx.To = x;
            cx.Step(dt);
            Canvas.SetLeft(caret, cx.X - 1);
            Canvas.SetTop(caret, r.Y + (r.Height - Box.FontSize * 1.28) / 2);
        }
        double beat = still < 0.55 ? 1 : 0.5 + 0.5 * Math.Cos((still - 0.55) * Math.PI * 2 / 1.15);
        caret.Opacity = on ? Math.Max(0.02, Math.Pow(beat, 0.6)) : 0;
    }
}

// Small pictures for each app, drawn here: a colour and a simple sign.
static class Icons {
    static readonly Dictionary<string, string[]> all = new Dictionary<string, string[]> {
        { "WhatsApp", new[] { "#2BD46A", "#12A84A", "\uE717" } }, { "Telegram", new[] { "#4FB8F0", "#2292D6", "\uE724" } }, { "Instagram", new[] { "#F2598B", "#A23BC4", "\uE722" } },
        { "Discord", new[] { "#7C86F8", "#5560E8", "\uE7FC" } }, { "Snapchat", new[] { "#F7E233", "#E8C800", "\uE76E" } }, { "Messenger", new[] { "#5AA7FF", "#7A4BFF", "\uE945" } },
        { "Signal", new[] { "#5B8CFA", "#2F62E8", "\uE8BD" } }, { "Slack", new[] { "#8A4B8F", "#4A154B", "\uE8EC" } }, { "Beeper", new[] { "#6B7BFF", "#3D4BE0", "\uE8BD" } } };
    public static FrameworkElement Badge(string net, double size) {
        string[] d;
        if (!all.TryGetValue(net ?? "", out d)) d = new[] { "#8E939C", "#62666E", "\uE8BD" };
        var g = new Grid { Width = size, Height = size };
        g.Children.Add(new Rectangle { RadiusX = size * 0.3, RadiusY = size * 0.3, Fill = new LinearGradientBrush(UI.Hex(d[0]), UI.Hex(d[1]), 90), Stroke = UI.Brush(Color.FromArgb(0x55, 0, 0, 0)), StrokeThickness = 0.6 });
        g.Children.Add(new TextBlock { Text = d[2], FontFamily = UI.Glyphs, FontSize = size * 0.56, Foreground = UI.Brush(net == "Snapchat" ? Color.FromRgb(40, 36, 0) : Colors.White), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        return g;
    }
}

// ---- What Windows knows: pictures of apps and files, the list of apps, files, and the clipboard's history.

// Pictures come from Windows itself, on threads of their own; the bar never waits for one.
static class Pictures {
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr bitmap); }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, Width, Height, WidthBytes; public ushort Planes, Bits; public IntPtr Data; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)] static extern int SHCreateItemFromParsingName(string name, IntPtr bind, ref Guid id, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);
    [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out BITMAP b);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] struct HEAD { public int Size, Width, Height; public short Planes, Bits; public int Packing, Bytes, X, Y, Used, Needed; }
    [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr h, uint from, uint lines, byte[] to, ref HEAD head, uint use);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);

    static readonly Dictionary<string, BitmapSource> have = new Dictionary<string, BitmapSource>();
    static readonly Dictionary<string, List<Action<BitmapSource>>> waiting = new Dictionary<string, List<Action<BitmapSource>>>();
    static readonly LinkedList<string> todo = new LinkedList<string>();
    static readonly AutoResetEvent more = new AutoResetEvent(false);
    static bool running;
    public static System.Windows.Threading.Dispatcher Ui;
    public static readonly Dictionary<string, BitmapSource> Clips = new Dictionary<string, BitmapSource>();     // pictures in the clipboard's history

    /// spec: app:<id>, file:<path>, face:<path of a picture>, clip:<id>. `got` is called at once or, on the bar's thread, later.
    public static void Get(string spec, int px, Action<BitmapSource> got) {
        BitmapSource b; string key = px + "|" + spec;
        if (spec.StartsWith("clip:")) { Clips.TryGetValue(spec.Substring(5), out b); got(b); return; }
        lock (have) {
            if (have.TryGetValue(key, out b)) { got(b); return; }
            List<Action<BitmapSource>> l;
            if (waiting.TryGetValue(key, out l)) { l.Add(got); return; }
            waiting[key] = new List<Action<BitmapSource>> { got };
            todo.AddFirst(key);         // what is on the screen now comes first
            if (!running) { running = true; for (int i = 0; i < 3; i++) { var t = new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; t.SetApartmentState(ApartmentState.STA); t.Start(); } }
        }
        more.Set();
    }
    public static void Forget() { lock (have) { have.Clear(); todo.Clear(); waiting.Clear(); } Clips.Clear(); }
    static void Work() {
        while (true) {
            string key = null;
            lock (have) { if (todo.Count > 0) { key = todo.First.Value; todo.RemoveFirst(); if (todo.Count > 0) more.Set(); } }
            if (key == null) { more.WaitOne(); continue; }
            BitmapSource b = null; int cut = key.IndexOf('|');
            try { b = Load(key.Substring(cut + 1), int.Parse(key.Substring(0, cut))); } catch { }
            List<Action<BitmapSource>> l;
            lock (have) { if (have.Count > 700) have.Clear(); have[key] = b; waiting.TryGetValue(key, out l); waiting.Remove(key); }
            if (l != null) Ui.BeginInvoke(new Action(() => { foreach (var a in l) a(b); }), System.Windows.Threading.DispatcherPriority.Background);
        }
    }
    static BitmapSource Load(string spec, int px) {
        string what = spec.Substring(spec.IndexOf(':') + 1);
        if (spec.StartsWith("face:")) {
            if (!File.Exists(what)) return null;
            var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.DecodePixelWidth = px; i.UriSource = new Uri(what); i.EndInit(); i.Freeze(); return i;
        }
        Guid id = typeof(IShellItemImageFactory).GUID; IShellItemImageFactory f; IntPtr h;
        if (SHCreateItemFromParsingName(spec.StartsWith("app:") ? "shell:AppsFolder\\" + what : what, IntPtr.Zero, ref id, out f) != 0 || f == null) return null;
        try {
            // A thumbnail if it has one, else its icon; bigger ones are allowed and scaled by us, which looks better.
            BitmapSource b = null; bool app = spec.StartsWith("app:");
            // Old programs only have a small icon; asked for a big one, Windows puts it into a frame. Then the small one it is.
            foreach (int n in app ? new[] { px, 48, 32 } : new[] { px }) { if (f.GetImage(new SIZE { W = n, H = n }, app ? 0x4 : 0x1, out h) != 0) continue; try { b = Read(h); } finally { DeleteObject(h); } if (!app || !Framed(b)) break; }
            return b;
        } finally { Marshal.ReleaseComObject(f); }
    }
    /// A thin line all around and nothing right inside of it.
    static bool Framed(BitmapSource b) {
        int w = b.PixelWidth, h = b.PixelHeight; if (w < 40 || b.Format != PixelFormats.Pbgra32) return false; var p = new byte[w * h * 4]; b.CopyPixels(p, w * 4, 0);
        Func<int, int, int> a = (x, y) => p[(y * w + x) * 4 + 3]; int line = 0, gap = 0, n = 0;
        for (int i = w / 5; i < w * 4 / 5; i += 3) { n += 4; line += (a(i, 0) > 20 || a(i, 1) > 20 ? 1 : 0) + (a(i, h - 1) > 20 || a(i, h - 2) > 20 ? 1 : 0) + (a(0, i) > 20 || a(1, i) > 20 ? 1 : 0) + (a(w - 1, i) > 20 || a(w - 2, i) > 20 ? 1 : 0); gap += (a(i, 5) < 20 ? 1 : 0) + (a(i, h - 6) < 20 ? 1 : 0) + (a(5, i) < 20 ? 1 : 0) + (a(w - 6, i) < 20 ? 1 : 0); }
        return line == n && gap > n * 0.9;
    }
    static BitmapSource Read(IntPtr h) {
        BITMAP b; GetObject(h, Marshal.SizeOf(typeof(BITMAP)), out b);
        if (b.Bits != 32) { var s = Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); s.Freeze(); return s; }
        int row = b.Width * 4; var px = new byte[row * b.Height];
        // Some pictures lie in memory bottom line first (icons), others top line first (thumbnails), and nothing says which.
        // Windows knows: asked with a negative height it always gives the top line first.
        var head = new HEAD { Size = 40, Width = b.Width, Height = -b.Height, Planes = 1, Bits = 32 }; IntPtr dc = CreateCompatibleDC(IntPtr.Zero);
        try { if (GetDIBits(dc, h, 0, (uint)b.Height, px, ref head, 0) == 0) return null; } finally { DeleteDC(dc); }
        bool clear = true; for (int i = 3; i < px.Length && clear; i += 4) clear = px[i] == 0;
        var r = BitmapSource.Create(b.Width, b.Height, 96, 96, clear ? PixelFormats.Bgr32 : PixelFormats.Pbgra32, null, px, row); r.Freeze(); return r;
    }
}

// The island itself, as it is right now: Fenn's lower window is a clean cut-out of its shape. So the bar can come out of exactly
// that, however it is set in Fenn (place, monitor, size, length, notch or pill, tucked away) and whatever it shows (music makes it longer).
static class Island {
    public sealed class Shape { public double L, T, R, B; public bool Notch; }      // pixels on the screen; in a notch without its ears
    // What is set in Fenn (from its config.toml), for when the island can't be seen.
    public static string Side = "center", Monitor = "primary"; public static bool Notch, Hides; static double margin, size = 1, length = 1;
    public const double Ear = 11;       // how far the notch flares out into the edge of the screen
    /// place|left/center/right|primary/secondary/cursor|margin|pill/notch|hides itself 0/1|size %|length %
    public static void Set(string[] f) {
        Func<int, double, double> n = (i, no) => { double v; return f.Length > i && double.TryParse(f[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : no; };
        if (f.Length > 3) { Side = f[1]; Monitor = f[2]; margin = n(3, 0); } Notch = f.Length > 4 && f[4] == "notch"; Hides = n(5, 0) == 1; size = n(6, 100) / 100; length = n(7, 100) / 100;
    }
    public static System.Windows.Forms.Screen Screen() {
        var s = System.Windows.Forms.Screen.PrimaryScreen;
        return Monitor == "cursor" ? System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position) : Monitor == "secondary" ? System.Windows.Forms.Screen.AllScreens.FirstOrDefault(x => !x.Primary) ?? s : s;
    }
    /// Where it rests by its settings: a pill of 140 x 34 points, in the work area of its monitor.
    public static Shape Rest(System.Windows.Forms.Screen s, double scale) {
        var a = s.WorkingArea; double w = 140 * size * length * scale, m = margin * scale, lo = a.Left + m, hi = Math.Max(lo, a.Right - m - w), x = lo + (hi - lo) * (Side == "left" ? 0 : Side == "right" ? 1 : 0.5), y = a.Top + (Notch ? 0 : m);
        return new Shape { L = x, T = y, R = x + w, B = y + 34 * size * scale, Notch = Notch };
    }
    /// Is this the island at rest on that monitor? Open it is much bigger, and tucked away only a thin line or nothing.
    public static bool Resting(Shape s, System.Windows.Forms.Screen on, double scale) { return s != null && s.B - s.T > 14 * scale && s.B - s.T < 80 * scale && on.Bounds.Contains((int)((s.L + s.R) / 2), (int)((s.T + s.B) / 2)); }
    public static bool Tucked(Shape s, double scale) { return s != null && s.B - s.T <= 14 * scale; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    public static IntPtr Window { get { return FindWindow("FennBackdrop", null); } }
    public static bool Where(out RECT r) { r = new RECT(); IntPtr h = Window; return h != IntPtr.Zero && IsWindowVisible(h) && GetWindowRect(h, out r); }

    /// Looks on another thread and then calls `got` there: null when there is nothing to see.
    public static void Look(Action<Shape> got) { ThreadPool.QueueUserWorkItem(x => { Shape s = null; try { s = Read(400); } catch { } got(s); }); }

    static Shape Read(int wait) {
        RECT at; IntPtr h = Window; if (!Glass.Works || !Where(out at) || Environment.GetEnvironmentVariable("FENN_TEST_BLIND") != null) return null;
        using (var news = new AutoResetEvent(false)) {
            Layer l = new Layer(h, () => { try { news.Set(); } catch { } }); IntPtr copy = IntPtr.Zero;
            try {
                if (!news.WaitOne(wait)) return null;
                lock (Gpu.Lock) {
                    if (l.Tex == IntPtr.Zero) return null;
                    int w = l.W, hh = Math.Min(l.H, 260); copy = Gpu.Texture(w, hh, 3, 0, 0x20000); Gpu.Copy(copy, 0, 0, l.Tex, 0, 0, w, hh);
                    var m = Gpu.Map(copy); var a = new byte[w * hh];
                    try { var row = new byte[w * 4]; for (int y = 0; y < hh; y++) { Marshal.Copy(new IntPtr(m.Data.ToInt64() + (long)y * m.RowPitch), row, 0, row.Length); for (int x = 0; x < w; x++) a[y * w + x] = row[x * 4 + 3]; } } finally { Gpu.Unmap(copy); }
                    var o = Outline(a, w, hh, new RECT()); double k = (at.R - at.L) / (double)w;      // (another monitor may have another scale)
                    return new Shape { L = at.L + o.L * k, R = at.L + o.R * k, T = at.T + o.T * k, B = at.T + o.B * k, Notch = o.Notch };
                }
            } finally { l.Dispose(); lock (Gpu.Lock) Gpu.Free(ref copy); }
        }
    }
    static Shape Outline(byte[] a, int w, int h, RECT at) {
        int most = 0; foreach (byte b in a) if (b > most) most = b; if (most < 8) return new Shape { L = at.L, R = at.L, T = at.T, B = at.T };      // nothing there: tucked away
        int cut = Math.Max(4, most / 2), l = w, r = -1, t = -1, bot = -1; var wide = new int[h];
        for (int y = 0; y < h; y++) {
            int x0 = -1, x1 = -1; for (int x = 0; x < w; x++) if (a[y * w + x] >= cut) { if (x0 < 0) x0 = x; x1 = x; }
            if (x0 < 0) { if (t >= 0) break; continue; }
            if (t < 0) t = y; bot = y; wide[y] = x1 - x0 + 1; l = Math.Min(l, x0); r = Math.Max(r, x1);
        }
                // A notch hangs from the edge, and its ears make it widest right there; a pill is widest in the middle.
        int mid = wide[(t + bot) / 2]; bool notch = t == 0 && bot > 8 && wide[0] > mid + 3; int ears = notch ? (r - l + 1 - mid) / 2 : 0;
        return new Shape { L = at.L + l + ears, R = at.L + r + 1 - ears, T = at.T + t, B = at.T + bot + 1, Notch = notch };
    }
}

// Fenn puts its own windows back in front once a second, and the bar would sit under the island. Going back above it takes a few
// milliseconds, and now and then the screen is drawn in between. So while the bar is open, its two windows belong to Fenn's: Windows
// then moves them together, in one step. Fenn is watched as well, as the message bubbles do it, should that ever not be enough: the bar
// goes back to right above it, under whatever else lies there, such as a bubble.
static class Above {
    delegate void Proc(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, Proc proc, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
    static IntPtr isle, had, glass;
    static readonly Proc proc = (k, e, h, o, c, t, m) => Check();       // kept here: Windows calls it as long as the hook is there
    static Process fenn; static uint pid; static IntPtr hook, me; static double looked = -1e9;

    /// On the bar's thread: the news come through its messages.
    public static void Watch(IntPtr bar) {
        Stop(); me = bar;
        try {
            if (fenn == null || fenn.HasExited) {
                pid = 0; fenn = null; var all = Process.GetProcessesByName(Environment.GetEnvironmentVariable("FENN_ISLAND_TEST") ?? "fenn");
                if (all.Length > 0) { fenn = all[0]; pid = (uint)fenn.Id; }
            }
            if (pid != 0) hook = SetWinEventHook(0x8004, 0x8004, IntPtr.Zero, proc, pid, 0, 2);     // the order of its windows changed
        } catch { }
        Check(); Join();
    }
    /// Fenn's upper window becomes the owner of both. Never of a hidden bar: with its owner Windows would hand Fenn the keyboard.
    static void Join() {
        if (pid == 0) return;
        for (IntPtr h = GetWindow(me, 0); h != IntPtr.Zero; h = GetWindow(h, 2)) {
            uint p; GetWindowThreadProcessId(h, out p); if (p != pid || !IsWindowVisible(h)) continue;
            isle = h; had = SetWindowLongPtr(me, -8, isle); glass = Glass.Window; if (glass != IntPtr.Zero) SetWindowLongPtr(glass, -8, isle); return;
        }
    }
    static void Part() {
        if (isle == IntPtr.Zero) return;
        SetWindowLongPtr(me, -8, had); if (glass != IntPtr.Zero) SetWindowLongPtr(glass, -8, IntPtr.Zero); isle = glass = IntPtr.Zero;
    }
    public static void Stop() { Part(); me = IntPtr.Zero; if (hook != IntPtr.Zero) { UnhookWinEvent(hook); hook = IntPtr.Zero; } }
    /// With every picture, should some news not come: a handful of windows, no work.
    public static void Again() { if (Glass.Now - looked > 5) Check(); }
    static void Check() {
        looked = Glass.Now; if (me == IntPtr.Zero || pid == 0) return;
        IntPtr over = IntPtr.Zero; int n = 0;
        for (IntPtr h = GetWindow(me, 0); h != IntPtr.Zero && h != me && n++ < 500; h = GetWindow(h, 2)) {
            uint p; GetWindowThreadProcessId(h, out p);
            if (p != pid || !IsWindowVisible(h)) { over = h; continue; }
            SetWindowPos(me, over == IntPtr.Zero ? new IntPtr(-1) : over, 0, 0, 0, 0, 0x0613); Glass.Follow(); return;      // no move, no size, no focus
        }
    }
}

static class Shell {
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr ILCreateFromPath(string p);
    [DllImport("shell32.dll")] static extern void ILFree(IntPtr p);
    [DllImport("shell32.dll")] static extern int SHOpenFolderAndSelectItems(IntPtr folder, uint n, IntPtr items, uint flags);

    static void Aside(string what, Action a) { var t = new Thread(() => { try { a(); } catch (Exception e) { Bar.Say("error|" + what + ": " + e.GetType().Name); } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; t.SetApartmentState(ApartmentState.STA); t.Start(); }
    static object Call(object o, string name, bool get, params object[] a) { return o.GetType().InvokeMember(name, get ? System.Reflection.BindingFlags.GetProperty : System.Reflection.BindingFlags.InvokeMethod, null, o, a); }

    /// Every app in the Start menu: its number for Windows and its name.
    public static void Apps() {
        Aside("apps", () => {
            object sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")), items = Call(Call(sh, "NameSpace", false, "shell:AppsFolder"), "Items", false);
            var o = new List<string[]>();
            foreach (object i in (System.Collections.IEnumerable)items) o.Add(new[] { Call(i, "Path", true) as string ?? "", Call(i, "Name", true) as string ?? "" });
            Bar.Say("apps|" + Bar.Table(o));
        });
    }
    /// The files opened lately, from Windows' own list of them.
    public static void Recent() {
        Aside("recent", () => {
            dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            var o = new List<string[]>(); var had = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in new DirectoryInfo(Environment.GetFolderPath(Environment.SpecialFolder.Recent)).GetFiles("*.lnk").OrderByDescending(x => x.LastWriteTimeUtc).Take(160)) {
                string to; try { to = sh.CreateShortcut(f.FullName).TargetPath as string; } catch { continue; }
                if (string.IsNullOrEmpty(to) || to.StartsWith(@"\\") || !had.Add(to)) continue;
                bool dir = Directory.Exists(to); if (!dir && !File.Exists(to)) continue;
                o.Add(new[] { to, dir ? "1" : "0", Unix(f.LastWriteTimeUtc) }); if (o.Count >= 60) break;
            }
            Bar.Say("recent|" + Bar.Table(o));
        });
    }
    public static string Unix(DateTime utc) { return ((long)(utc - new DateTime(1970, 1, 1)).TotalSeconds).ToString(); }

    /// Shows a file in its folder, in the file manager that opens folders on this PC.
    public static void Reveal(string path) {
        Aside("reveal", () => {
            string arke = Files.Arke();
            if (arke != null && Files.ArkeOpensFolders(arke)) {
                string ask = Files.Json.Serialize(new Dictionary<string, object> { { "v", 1 }, { "cmd", "open" }, { "path", Path.GetDirectoryName(path) }, { "select", new[] { Path.GetFileName(path) } } });
                if (Files.Run(arke, ask).IndexOf("\"error\"") < 0) return;
            }
            IntPtr p = ILCreateFromPath(path); if (p != IntPtr.Zero) try { SHOpenFolderAndSelectItems(p, 0, IntPtr.Zero, 0); } finally { ILFree(p); }
        });
    }
}

// Files, from the fastest index there is: Arke's or Everything's (the whole PC), else Windows Search (its folders).
static class Files {
    public static readonly System.Web.Script.Serialization.JavaScriptSerializer Json = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 32 << 20 };
    static int newest;      // an older question that is still being answered isn't worth finishing

    public static string Arke() {
        foreach (var p in Process.GetProcessesByName("arke")) try { return p.MainModule.FileName; } catch { }
        return null;
    }
    public static bool ArkeOpensFolders(string arke) {
        var v = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Classes\Folder\shell\open\command", "", null) as string;
        return v != null && v.IndexOf(arke, StringComparison.OrdinalIgnoreCase) >= 0;
    }
    /// Arke's own interface for other programs: one question, one answer. It only reads.
    public static string Run(string arke, string ask) {
        var i = new ProcessStartInfo(arke, "--api -") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };   // through its input: nothing to escape
        using (var p = Process.Start(i)) {
            var b = Encoding.UTF8.GetBytes(ask); p.StandardInput.BaseStream.Write(b, 0, b.Length); p.StandardInput.Close();
            var t = p.StandardOutput.ReadToEndAsync();
            if (!t.Wait(4000)) { try { p.Kill(); } catch { } return "{\"error\":1}"; }
            return t.Result;
        }
    }
    static string engine; static double engineAt = -1e9;
    static string Engine(string wish) {
        if (wish != "auto") return wish;
        if (engine == null || Glass.Now - engineAt > 60000) { engineAt = Glass.Now; engine = Arke() != null ? "arke" : Everything.There ? "everything" : "windows"; }
        return engine;
    }
    public static void Find(int id, string wish, string text, string ext, string kind, int limit) {
        newest = id;
        ThreadPool.QueueUserWorkItem(x => {
            Thread.Sleep(25); if (newest != id) return;      // still typing
            string e = Engine(wish); List<string[]> r = null; var w = Stopwatch.StartNew();
            for (int tries = 0; tries < 2 && r == null; tries++) try {
                r = e == "arke" ? FromArke(text, ext, kind, limit) : e == "everything" ? Everything.Find(text, ext, kind, limit) : FromWindows(text, ext, kind, limit);
            } catch { if (e == "windows") break; e = "windows"; engine = null; }
            if (newest == id) Bar.Say("found|" + id + "|" + e + "|" + w.ElapsedMilliseconds + "|" + Bar.Table(r ?? new List<string[]>()));
        });
    }
    static List<string[]> FromArke(string text, string ext, string kind, int limit) {
        string exe = Arke(); if (exe == null) throw new InvalidOperationException();
        // Folders come first there: files are asked for on their own, at the same time.
        var asks = new List<Dictionary<string, object>>();
        Action<string, string, int> also = (q, k, n) => { var a = new Dictionary<string, object> { { "v", 1 }, { "cmd", "search" }, { "query", q }, { "limit", n } }; if (k != "") a["kind"] = k; asks.Add(a); };
        if (ext != "") foreach (var e in ext.Split(' ')) also("ext:" + e + " " + text, "file", Math.Max(20, limit / 3)); else if (kind != "") also(text, kind, limit); else { also(text, "file", limit); also(text, "folder", limit / 4); }
        var o = new List<string[]>(); bool failed = false;
        System.Threading.Tasks.Parallel.ForEach(asks, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, ask => {
            var js = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 32 << 20 }; var a = js.Deserialize<Dictionary<string, object>>(Run(exe, js.Serialize(ask))); object h;
            if (!a.TryGetValue("hits", out h)) { failed |= a.ContainsKey("error"); return; }
            lock (o) foreach (var x in ((System.Collections.ArrayList)h).OfType<Dictionary<string, object>>()) o.Add(new[] { (string)x["path"], (bool)x["is_dir"] ? "1" : "0", x["size"] == null ? "" : x["size"].ToString(), "" });
        });
        if (failed && o.Count == 0) throw new InvalidOperationException();
        return Dates(o);
    }
    static List<string[]> Dates(List<string[]> o) {
        System.Threading.Tasks.Parallel.ForEach(o, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, f => { if (f[3] == "") try { f[3] = Shell.Unix(f[1] == "1" ? Directory.GetLastWriteTimeUtc(f[0]) : File.GetLastWriteTimeUtc(f[0])); } catch { } });
        return o;
    }
    static List<string[]> FromWindows(string text, string ext, string kind, int limit) {
        var o = new List<string[]>(); var w = new StringBuilder("SCOPE='file:'");
        foreach (var t in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) { string q = new string(t.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.').ToArray()); if (q != "") w.Append(" AND (CONTAINS(System.FileName, '\"" + q + "*\"') OR System.FileName LIKE '%" + q.Replace("_", "[_]") + "%')"); }
        if (kind == "folder") w.Append(" AND System.ItemType = 'Directory'"); else if (kind == "file") w.Append(" AND System.ItemType <> 'Directory'");
        if (ext != "") w.Append(" AND (" + string.Join(" OR ", ext.Split(' ').Select(e => "System.FileExtension = '." + e + "'")) + ")");
        using (var c = new System.Data.OleDb.OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';")) {
            c.Open();
            using (var m = new System.Data.OleDb.OleDbCommand("SELECT TOP " + limit + " System.ItemUrl, System.ItemType, System.Size, System.DateModified FROM SystemIndex WHERE " + w + " ORDER BY System.DateModified DESC", c) { CommandTimeout = 4 })
            using (var r = m.ExecuteReader()) while (r.Read()) { string p = r[0] as string; if (p == null || !p.StartsWith("file:")) continue; p = p.Substring(5).TrimStart('/').Replace('/', '\\');     // (the path it shows has translated folder names in it)
                if (p.Length > 2 && p[1] == ':' && (File.Exists(p) || Directory.Exists(p))) o.Add(new[] { p, r[1] as string == "Directory" ? "1" : "0", r[2] is DBNull ? "" : r[2].ToString(), r[3] is DateTime ? Shell.Unix((DateTime)r[3]) : "" }); }
        }
        return o;
    }
}

// Everything (voidtools), when it is running: a message with the question to its window, its answer comes back as one.
static class Everything {
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, ref COPY l, uint f, uint ms, out IntPtr r);
    [StructLayout(LayoutKind.Sequential)] struct COPY { public IntPtr What; public int Size; public IntPtr Data; }
    static readonly string cls = "EVERYTHING_TASKBAR_NOTIFICATION" + (Environment.GetEnvironmentVariable("FENN_SEARCH_EVERYTHING") ?? "");
    public static bool There { get { return FindWindow(cls, null) != IntPtr.Zero; } }
    static HwndSource ear; static readonly object one = new object(); static byte[] answer; static readonly AutoResetEvent came = new AutoResetEvent(false);
    static int turn;
    /// On the bar's thread, once: the window that gets the answers.
    public static void Listen() {
        ear = new HwndSource(new HwndSourceParameters("Fenn Island Search answers") { ParentWindow = new IntPtr(-3), WindowStyle = 0 });
        ear.AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool done) => {
            if (m != 0x4A) return IntPtr.Zero;
            var c = (COPY)Marshal.PtrToStructure(l, typeof(COPY)); if (c.What.ToInt64() != turn || c.Size <= 0 || c.Size > 64 << 20) return IntPtr.Zero;
            var b = new byte[c.Size]; Marshal.Copy(c.Data, b, 0, c.Size); answer = b; came.Set(); done = true; return new IntPtr(1);
        });
    }
    public static List<string[]> Find(string text, string ext, string kind, int limit) {
        lock (one) {
            IntPtr to = FindWindow(cls, null); if (to == IntPtr.Zero || ear == null) throw new InvalidOperationException();
            var q = new MemoryStream(); var w = new BinaryWriter(q, Encoding.Unicode);
            // EVERYTHING_IPC_QUERY2: who asks, the number of the answer, flags, from, how many, what is wanted, the order (newest first), the words.
            w.Write((uint)ear.Handle.ToInt64()); w.Write(++turn); w.Write(0u); w.Write(0u); w.Write((uint)limit); w.Write(0x1u | 0x2u | 0x10u | 0x40u | 0x100u); w.Write(14u);
            w.Write(((kind == "folder" ? "folder: " : kind == "file" || ext != "" ? "file: " : "") + (ext == "" ? "" : "ext:" + ext.Replace(' ', ';') + " ") + text + "\0").ToCharArray()); w.Flush();
            var d = q.ToArray(); IntPtr p = Marshal.AllocHGlobal(d.Length), r;
            try { Marshal.Copy(d, 0, p, d.Length); answer = null; came.Reset(); var c = new COPY { What = new IntPtr(18), Size = d.Length, Data = p }; if (SendMessageTimeout(to, 0x4A, ear.Handle, ref c, 2, 2000, out r) == IntPtr.Zero || r == IntPtr.Zero) throw new InvalidOperationException(); } finally { Marshal.FreeHGlobal(p); }
            if (!came.WaitOne(2500) || answer == null) throw new TimeoutException();
            var o = new List<string[]>(); var a = answer; int n = BitConverter.ToInt32(a, 4);
            for (int i = 0; i < n; i++) {
                int flags = BitConverter.ToInt32(a, 20 + i * 8), at = BitConverter.ToInt32(a, 24 + i * 8);
                string name = Text(a, ref at), dir = Text(a, ref at); long size = BitConverter.ToInt64(a, at), when = BitConverter.ToInt64(a, at + 8);
                o.Add(new[] { dir == "" ? name : dir.TrimEnd('\\') + "\\" + name, (flags & 1) != 0 ? "1" : "0", (flags & 1) != 0 || size < 0 ? "" : size.ToString(), when > 0 && when < long.MaxValue ? Shell.Unix(DateTime.FromFileTimeUtc(when)) : "" });
            }
            return o;
        }
    }
    static string Text(byte[] a, ref int at) { int n = BitConverter.ToInt32(a, at); string s = Encoding.Unicode.GetString(a, at + 4, n * 2); at += 4 + n * 2 + 2; return s; }
}

// The clipboard's history that Windows keeps itself (Win+V). Nothing of it is stored here.
static class Clips {
    static readonly Dictionary<string, Windows.ApplicationModel.DataTransfer.ClipboardHistoryItem> items = new Dictionary<string, Windows.ApplicationModel.DataTransfer.ClipboardHistoryItem>();
    static bool busy;
    // (The usual await for these comes with Microsoft's developer kit only.)
    static System.Threading.Tasks.Task<T> Of<T>(Windows.Foundation.IAsyncOperation<T> o) {
        var t = new System.Threading.Tasks.TaskCompletionSource<T>();
        o.Completed = (x, how) => { try { if (how == Windows.Foundation.AsyncStatus.Completed) t.TrySetResult(x.GetResults()); else t.TrySetException(new InvalidOperationException()); } catch (Exception e) { t.TrySetException(e); } };
        return t.Task;
    }
    static async System.Threading.Tasks.Task<byte[]> Bytes(Windows.Storage.Streams.RandomAccessStreamReference from) {
        using (var s = await Of(from.OpenReadAsync())) using (var r = new Windows.Storage.Streams.DataReader(s)) { await Of<uint>(r.LoadAsync((uint)Math.Min(s.Size, 40u << 20))); var b = new byte[r.UnconsumedBufferLength]; r.ReadBytes(b); return b; }
    }
    public static async void Read() {
        if (busy) return; busy = true;
        try {
            if (!Windows.ApplicationModel.DataTransfer.Clipboard.IsHistoryEnabled()) { Bar.Say("clips|off"); return; }
            var r = await Of(Windows.ApplicationModel.DataTransfer.Clipboard.GetHistoryItemsAsync());
            if (r.Status != Windows.ApplicationModel.DataTransfer.ClipboardHistoryItemsResultStatus.Success) { Bar.Say("clips|no"); return; }
            var o = new List<string[]>(); items.Clear();
            foreach (var i in r.Items) {
                string kind = "", text = ""; var c = i.Content;
                try {
                    if (c.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems)) { var f = await Of(c.GetStorageItemsAsync()); kind = "files"; text = string.Join("\n", f.Select(x => x.Path)); }
                    else if (c.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.Text)) { kind = "text"; text = await Of(c.GetTextAsync()); }
                    else if (c.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.Bitmap)) {
                        kind = "picture";
                        if (!Pictures.Clips.ContainsKey(i.Id)) { var m = new MemoryStream(await Bytes(await Of(c.GetBitmapAsync()))); var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 420; b.StreamSource = m; b.EndInit(); b.Freeze(); Pictures.Clips[i.Id] = b; }
                    }
                } catch { }
                if (kind == "") continue;
                items[i.Id] = i; o.Add(new[] { i.Id, kind, text.Length > 4000 ? text.Substring(0, 4000) : text, Shell.Unix(i.Timestamp.UtcDateTime) });
            }
            Bar.Say("clips|ok|" + Bar.Table(o));
        } catch (Exception e) { Bar.Say("clips|no|" + e.GetType().Name); } finally { busy = false; }
    }
    /// Makes an older thing the newest again, ready to paste.
    public static bool Take(string id) {
        Windows.ApplicationModel.DataTransfer.ClipboardHistoryItem i;
        try { return items.TryGetValue(id, out i) && Windows.ApplicationModel.DataTransfer.Clipboard.SetHistoryItemAsContent(i) == Windows.ApplicationModel.DataTransfer.SetHistoryItemAsContentStatus.Success; } catch { return false; }
    }
    public static void Drop(string id) { Windows.ApplicationModel.DataTransfer.ClipboardHistoryItem i; try { if (items.TryGetValue(id, out i)) Windows.ApplicationModel.DataTransfer.Clipboard.DeleteItemFromHistory(i); } catch { } }
}

// One thing in the panel. Kind: head (a title), row, tile (an app), ftile (a file as a picture), card (an answer).
sealed class Entry {
    public string Key, Kind, Name, Sub, Right, Icon, Badge, Enter, Tab, Flags, Quick;
    public double X, Y, W, H;
    public bool Can { get { return Kind != "head" && !Has('x'); } }
    public bool Has(char f) { return Flags.IndexOf(f) >= 0; }      // u unread, p a person, f a file (drag and preview), k may have quick keys, x can't be chosen
}

sealed class ItemView {
    public readonly Canvas Root = new Canvas { Background = Brushes.Transparent };
    public Entry E;
    public readonly Spring X = new Spring(0, 0.30, 1), Y = new Spring(0, 0.30, 1), Op = new Spring(0, 0.22, 1);
    public bool Gone;
    readonly TextBlock name = UI.Text("", 14.5, FontWeights.SemiBold, Colors.White), sub = UI.Text("", 12.5, FontWeights.Normal, UI.Dim), right = UI.Text("", 12, FontWeights.Normal, UI.Dim), letters = UI.Text("", 14, FontWeights.SemiBold, Colors.White);
    readonly Rectangle pic = new Rectangle(), rule = new Rectangle { Height = 1, Fill = UI.Brush(Color.FromArgb(0x24, 255, 255, 255)) };
    readonly Grid badge = new Grid(); readonly Ellipse dot = new Ellipse { Width = 8, Height = 8, Fill = UI.Brush(UI.Blue) };
    readonly StackPanel hint = new StackPanel { Orientation = Orientation.Horizontal, Opacity = 0, IsHitTestVisible = false };
    readonly Border quick = new Border { Height = 20, CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 1, 7, 2), Cursor = Cursors.Hand };
    readonly LinearGradientBrush nameFade = new LinearGradientBrush(), subFade = new LinearGradientBrush();
    double hintX, nameEnd, subEnd, textX, faded = -1; string shown;

    public ItemView() {
        foreach (UIElement e in new UIElement[] { rule, pic, letters, badge, name, sub, right, dot, hint, quick }) UI.Put(Root, e, 0, 0);
        foreach (var b in new[] { nameFade, subFade }) { b.MappingMode = BrushMappingMode.Absolute; b.GradientStops.Add(new GradientStop(Colors.Black, 0)); b.GradientStops.Add(new GradientStop(Colors.Transparent, 1)); }
        name.Background = sub.Background = Brushes.Transparent;      // or the fade is measured from the letters
        quick.Child = UI.Text("", 11, FontWeights.SemiBold, UI.Dim);
        quick.MouseLeftButtonUp += (s, e) => { e.Handled = true; Bar.Self.Assign(this); };
    }
    static void On(UIElement e, bool on) { e.Visibility = on ? Visibility.Visible : Visibility.Collapsed; }

    public void Update(Entry e) {
        bool same = E != null && E.Kind == e.Kind && E.W == e.W; E = e; Root.Width = e.W; Root.Height = e.H; faded = -1;
        name.Text = e.Name; sub.Text = e.Sub; right.Text = e.Right;
        bool row = e.Kind == "row", tile = e.Kind == "tile" || e.Kind == "ftile", head = e.Kind == "head", card = e.Kind == "card";
        On(rule, head); On(pic, !head && !card); On(letters, !head && !card); On(badge, !head && !card && e.Badge != ""); On(sub, (row || card) && e.Sub != ""); On(right, row && e.Right != ""); On(dot, row && e.Has('u')); On(hint, row || card); On(quick, row && (e.Quick != "" || e.Has('k')));
        if (!same) {
            name.TextWrapping = TextWrapping.NoWrap; name.TextTrimming = TextTrimming.None; name.TextAlignment = TextAlignment.Left; name.OpacityMask = null; name.MaxHeight = double.PositiveInfinity; name.FontFamily = UI.Font; name.Foreground = UI.Brush(Colors.White); name.LineHeight = double.NaN;
            if (tile) { name.FontSize = 12.5; name.FontWeight = FontWeights.Normal; name.TextAlignment = TextAlignment.Center; name.TextTrimming = TextTrimming.CharacterEllipsis; name.Width = e.W - 10; { name.TextWrapping = TextWrapping.Wrap; name.LineHeight = 15.5; name.MaxHeight = 36; name.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; } }
            else if (head) { name.FontSize = 12.5; name.FontWeight = FontWeights.SemiBold; name.Foreground = UI.Brush(UI.Dim); name.Width = e.W; }
            else if (card) { name.FontSize = 30; name.FontWeight = FontWeights.SemiBold; name.FontFamily = UI.Big; name.Width = e.W - 32; name.TextTrimming = TextTrimming.CharacterEllipsis; sub.Width = e.W - 32; sub.OpacityMask = null; }
            else { name.FontSize = 14.5; name.FontWeight = FontWeights.SemiBold; }
        }
        if (head) { Put(name, 12, 9); Put(rule, 12, e.H - 3); rule.Width = e.W - 24; return; }
        if (tile) Put(name, 5, e.Kind == "tile" ? 78 : 82);
        else if (card) { Put(sub, 16, 12); Put(name, 16, 29); }
        else {
            textX = 58; Put(name, textX, e.Sub == "" ? 16 : 7); Put(sub, textX, 27);
            name.Width = sub.Width = e.W - textX - 14; name.OpacityMask = nameFade; sub.OpacityMask = subFade;
        }
        if (row || card) {
            hint.Children.Clear();
            if (e.Tab != "") { hint.Children.Add(UI.Cap("Tab")); hint.Children.Add(UI.Label(e.Tab)); }
            if (e.Enter != "") { hint.Children.Add(UI.Cap("\uE751", true)); hint.Children.Add(UI.Label(e.Enter)); }
            hint.Measure(new Size(400, 40)); double edge = e.W - 14, rw = e.Right == "" ? 0 : UI.Width(e.Right, 12, FontWeights.Normal);
            if (quick.Visibility == Visibility.Visible) { QuickText(e.Quick != "" ? e.Quick : "Add quick keys", e.Quick != ""); quick.Measure(new Size(300, 40)); edge -= quick.DesiredSize.Width; Put(quick, edge, (e.H - 20) / 2); edge -= 8; }
            hintX = edge - hint.DesiredSize.Width; Put(hint, hintX, (e.H - hint.DesiredSize.Height) / 2); Put(right, edge - rw, 10); Put(dot, edge - 9, 31);
            nameEnd = e.Right == "" ? edge : edge - rw - 12; subEnd = e.Has('u') ? edge - 20 : edge;
        }
        Picture(e.Icon);
    }
    static void Put(UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); }
    public void QuickText(string t, bool on) { var x = (TextBlock)quick.Child; x.Text = t; x.Foreground = UI.Brush(on ? Colors.White : Color.FromArgb(0x78, 255, 255, 255)); quick.Background = UI.Brush(Color.FromArgb((byte)(on ? 0x2A : 0x12), 255, 255, 255)); quick.BorderThickness = new Thickness(0); }
    public void Asking(string typed) { QuickText(typed == "" ? "two letters\u2026" : typed + "\u2026", true); quick.Background = UI.Brush(Color.FromArgb(0x70, 0x4C, 0xA6, 0xFF)); quick.Measure(new Size(300, 40)); Canvas.SetLeft(quick, E.W - 14 - quick.DesiredSize.Width); }

    public void Picture(string spec) {
        if (E.Kind == "head" || E.Kind == "card") return;
        E.Icon = spec; string me = E.Key + "\n" + spec + E.Kind; if (me == shown) return; shown = me;
        letters.Text = ""; pic.Fill = null; pic.Stroke = null; badge.Children.Clear();
        bool person = E.Has('p'), tile = E.Kind == "tile", ftile = E.Kind == "ftile";
        double d = tile ? 54 : ftile ? 62 : person ? 36 : 32, x = tile || ftile ? (E.W - d) / 2 : person ? 11 : 13, y = tile ? 14 : ftile ? 12 : (E.H - d) / 2;
        Frame(x, y, d, d, person ? d / 2 : 0);
        if (E.Badge != "") { UIElement b = Sign(E.Badge, tile || ftile ? 20 : 17); if (b != null) badge.Children.Add(b); }
        PutBadge(x, y, d, d);
        if (spec.StartsWith("glyph:") || spec.StartsWith("net:")) { Glyph(spec, x, y, d); return; }
        if (person) Face(x, y, d);
        if (spec == "") return;
        Pictures.Get(spec, tile ? 96 : ftile ? 160 : 64, b => {
            if (E == null || shown != me) return;
            if (b == null) { if (!person) Glyph("glyph:E8A5:#A4A9B3:#6C717C", x, y, d); return; }
            letters.Text = "";
            if (person) { pic.Fill = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; return; }
            // As it is, in its own shape; pictures get soft corners.
            double k = Math.Min((ftile ? 84 : d) / b.PixelWidth, d / b.PixelHeight), w = b.PixelWidth * k, h = b.PixelHeight * k; bool photo = b.PixelWidth != b.PixelHeight && !tile;
            pic.Fill = new ImageBrush(b); Frame(tile || ftile ? (E.W - w) / 2 : x + (d - w) / 2, y + (d - h) / 2, w, h, photo ? 5 : 0); PutBadge(x + (d - w) / 2, y + (d - h) / 2, w, h);
        });
    }
    void Frame(double x, double y, double w, double h, double r) { Put(pic, x, y); pic.Width = w; pic.Height = h; pic.RadiusX = pic.RadiusY = r; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); }
    void PutBadge(double x, double y, double w, double h) { double b = E.Kind == "row" ? 17 : 20; Put(badge, x + w - b + 5, y + h - b + 4); }
    static UIElement Sign(string s, double size) { return s.StartsWith("net:") ? Icons.Badge(s.Substring(4), size) : null; }
    void Face(double x, double y, double d) {
        var parts = E.Name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Where(w => char.IsLetterOrDigit(w[0])).Take(2).ToArray();
        letters.FontFamily = UI.Font; letters.FontSize = 14; letters.Text = parts.Length == 0 ? "#" : string.Concat(parts.Select(w => char.ToUpper(w[0])));
        int h = 7; foreach (char c in E.Name) h = h * 31 + c;
        var tone = UI.Tones[Math.Abs(h % UI.Tones.Length)]; pic.Fill = new LinearGradientBrush(Color.FromRgb((byte)Math.Min(255, tone.R + 38), (byte)Math.Min(255, tone.G + 38), (byte)Math.Min(255, tone.B + 38)), tone, 90);
        letters.Width = d; letters.TextAlignment = TextAlignment.Center; Put(letters, x, y + d / 2 - 10);
    }
    void Glyph(string spec, double x, double y, double d) {
        var f = spec.Split(':');
        if (f[0] == "net") { var b = Icons.Badge(f[1], d); badge.Children.Clear(); badge.Children.Add(b); On(badge, true); Put(badge, x, y); return; }
        pic.RadiusX = pic.RadiusY = d * 0.26; pic.Fill = new LinearGradientBrush(UI.Hex(f[2]), UI.Hex(f[3]), 90);
        letters.FontFamily = UI.Glyphs; letters.FontSize = d * 0.5; letters.Text = ((char)Convert.ToInt32(f[1], 16)).ToString(); letters.Width = d; letters.TextAlignment = TextAlignment.Center; letters.FontWeight = FontWeights.Normal;
        letters.Measure(new Size(200, 200)); Put(letters, x, y + (d - letters.DesiredSize.Height) / 2);
    }
    /// Chosen: what the keys do, in the place of the time.
    public void Chosen(double k) {
        if (k == faded || E == null) return; faded = k;
        if (E.Kind == "card") { hint.Opacity = k; return; }
        if (E.Kind != "row") return;
        hint.Opacity = k; right.Opacity = dot.Opacity = 1 - k;
        Fade(nameFade, nameEnd + (Math.Min(nameEnd, hintX - 10) - nameEnd) * k); Fade(subFade, subEnd + (Math.Min(subEnd, hintX - 10) - subEnd) * k);
    }
    void Fade(LinearGradientBrush b, double end) { b.StartPoint = new Point(end - textX - 46, 0); b.EndPoint = new Point(end - textX, 0); }
}

// What the plugin's own windows share: colours for light and dark, text, buttons, round corners.
abstract class Pane : Window {
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);
    protected readonly bool dark; protected readonly Color back, card, ink, soft, line, blue = UI.Hex("#2E7BF6");
    protected Pane(bool dark, string title, double w, double h) {
        this.dark = dark;
        back = dark ? UI.Hex("#1C1C1F") : UI.Hex("#F3F3F5"); card = dark ? UI.Hex("#2A2A2E") : Colors.White; ink = dark ? Colors.White : UI.Hex("#1B1B1F");
        soft = dark ? Color.FromArgb(0xA6, 255, 255, 255) : Color.FromArgb(0x99, 20, 20, 28); line = dark ? Color.FromArgb(0x1C, 255, 255, 255) : Color.FromArgb(0x16, 0, 0, 0);
        Title = title; Width = w; Height = h; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = UI.Brush(back); ShowInTaskbar = true; UseLayoutRounding = true; FontFamily = UI.Font;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        SourceInitialized += (s, e) => { int round = 2; DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 33, ref round, 4); };
        MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch { } };
        if (Bar.Testing) { WindowStartupLocation = WindowStartupLocation.Manual; Left = -6000; Top = 0; ShowActivated = false; ShowInTaskbar = false; }
        shown = this;
    }
    /// In front of everything, with the keyboard. It is opened from Fenn, so Windows would rather only blink in the taskbar.
    public void Forward() {
        if (Bar.Testing) return;
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Topmost = true; Activate(); Bar.Fore(new WindowInteropHelper(this).Handle); Activate();
        var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; t.Tick += (s, e) => { t.Stop(); Topmost = false; }; t.Start();
    }
    // For the tests only: presses what carries this text and fills the fields, without the real mouse and keyboard.
    static Pane shown;
    static IEnumerable<DependencyObject> Inside(DependencyObject o) { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); yield return c; foreach (var x in Inside(c)) yield return x; } }
    public static void Press(string text) {
        var t = Inside(shown).OfType<TextBlock>().LastOrDefault(x => x.Text == text && x.IsVisible && x.Opacity > 0); DependencyObject b = t;
        while (b != null && !(b is FrameworkElement && ((FrameworkElement)b).Cursor == Cursors.Hand)) b = VisualTreeHelper.GetParent(b);
        var e = b as UIElement; if (e == null) { Bar.Say("nothing to press|" + Bar.E64(text)); return; }
        e.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
    }
    public static void Fill(int n, string text) { var c = Inside(shown).OfType<System.Windows.Controls.Control>().Where(x => x.IsHitTestVisible && (x is TextBox || x is PasswordBox)).ElementAt(n); if (c is TextBox) ((TextBox)c).Text = text; else ((PasswordBox)c).Password = text; }
    protected TextBlock Say(string t, double size, FontWeight w, Color c, double width, TextAlignment a) { var x = UI.Text(t, size, w, c); x.TextWrapping = TextWrapping.Wrap; x.Width = width; x.TextAlignment = a; if (size > 17) x.FontFamily = UI.Big; x.LineHeight = size * 1.36; return x; }
    protected Border Button(string t, bool main, Action a) {
        var x = UI.Text(t, 13.5, FontWeights.SemiBold, main ? Colors.White : ink); x.HorizontalAlignment = HorizontalAlignment.Center; x.VerticalAlignment = VerticalAlignment.Center;
        var b = new Border { MinWidth = 104, Height = 36, CornerRadius = new CornerRadius(18), Padding = new Thickness(18, 0, 18, 1), Background = UI.Brush(main ? blue : dark ? Color.FromArgb(0x1F, 255, 255, 255) : Color.FromArgb(0x12, 0, 0, 0)), Cursor = Cursors.Hand, Child = x };
        b.MouseEnter += (s, e) => b.Opacity = 0.86; b.MouseLeave += (s, e) => b.Opacity = 1;
        b.MouseLeftButtonDown += (s, e) => e.Handled = true; b.MouseLeftButtonUp += (s, e) => { e.Handled = true; a(); };
        return b;
    }
    protected TextBlock Link(string t, Action a) { var x = UI.Text(t, 13, FontWeights.Normal, blue); x.IsHitTestVisible = true; x.Background = Brushes.Transparent; x.Cursor = Cursors.Hand; x.MouseLeftButtonDown += (s, e) => e.Handled = true; x.MouseLeftButtonUp += (s, e) => { e.Handled = true; a(); }; return x; }
    protected static double Ease(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }
    /// 0 to 1 between two moments, softly; for things that arrive, a little past 1 and back.
    protected static double Pop(double t, double from, double time) { double x = Math.Max(0, Math.Min(1, (t - from) / time)); return x >= 1 ? 1 : 1 - Math.Exp(-6.2 * x) * Math.Cos(5.2 * x); }
}

// The welcome window, shown once after the plugin is installed (and again from its page): what the bar can do, on small moving
// pictures, and the choices worth making first. Everything is drawn here.
// in:  welcome|dark 0/1|look|shortcut|b64 shortcuts|taken 0/1|b64 ways to find files|which|b64 web searches|which|clipboard 0/1|paste 0/1|remember 0/1|messages 0/1|Notifications: on/old/no|its shortcut
//      wkey|shortcut|taken 0/1     wnotes|on/old/no|its shortcut
// out: w|look|x  w|key|x  w|files|n  w|web|n  w|clipboard|0/1  w|paste|0/1  w|history|0/1  w|chats|0/1  w|getnotes  w|try  w|done
sealed class Welcome : Pane {
    const double W = 880, H = 660, Foot = 74, StageW = 700, StageH = 268;
    static Welcome open;
    public static void Open(string[] f) {
        if (open != null) { open.Forward(); return; }
        open = new Welcome(f); open.Closed += (s, e) => { open = null; };
        open.Show(); open.Forward();
    }
    public static void Key(string key, bool taken) { if (open == null) return; open.key = key; open.taken = taken; open.paintKeys(); }
    public static void Notes(string state, string key) { if (open != null) open.Linked(state, key); }

    string style, key, notes, notesKey; bool taken, clipboard, paste, history, chats; readonly string[] keys, files, webs; int file, web; Action paintKeys = () => { };
    readonly Canvas root = new Canvas(), hero = new Canvas(); readonly Border foot = new Border();
    readonly List<Page> pages = new List<Page>(); int at; readonly Spring slide = new Spring(0, 0.46, 1), heroOut = new Spring(0, 0.5, 1);
    readonly StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal };
    Border next, prev; TextBlock nextText, skip; readonly Stopwatch clock = Stopwatch.StartNew(); double last;
    sealed class Page { public Canvas Root; public Action<double> Move; public double Since; public string Next = "Continue"; }

    Welcome(string[] f) : base(f[1] == "1", "Welcome to Island Search", W, H) {
        style = f[2]; key = f[3]; keys = Bar.D64(f[4]).Split('\x1e'); taken = f[5] == "1"; files = Bar.D64(f[6]).Split('\x1e'); file = int.Parse(f[7]); webs = Bar.D64(f[8]).Split('\x1e'); web = int.Parse(f[9]);
        clipboard = f[10] == "1"; paste = f[11] == "1"; history = f[12] == "1"; chats = f[13] == "1"; notes = f[14]; notesKey = f[15];
        Content = root;
        PreviewKeyDown += (s, e) => {
            if (e.Key == System.Windows.Input.Key.Escape) { Finish(); e.Handled = true; }
            else if (e.Key == System.Windows.Input.Key.Right || e.Key == System.Windows.Input.Key.Enter) { Go(at + 1); e.Handled = true; }
            else if (e.Key == System.Windows.Input.Key.Left) { Go(at - 1); e.Handled = true; }
        };
        Hero(); Type(); Buttons(); Looks(); Actions(); Messages(); Yours(); Last();
        Bottom(); Draw(0);
        EventHandler frame = (s, e) => { double t = clock.Elapsed.TotalSeconds; Draw(Math.Min(0.05, t - last)); last = t; };
        CompositionTarget.Rendering += frame;
        Closed += (s, e) => { CompositionTarget.Rendering -= frame; if (!told) Bar.Say("w|done"); };
    }
    bool told;
    void Finish() { if (!told) { told = true; Bar.Say("w|done"); } Close(); }

    // ---- moving between the pages ----------------------------------------------
    public void Go(int i) {
        if (i < 0) return;
        if (i >= pages.Count) { Finish(); return; }
        at = i; slide.To = i; heroOut.To = i == 0 ? 0 : 1; pages[i].Since = clock.Elapsed.TotalSeconds;
        nextText.Text = pages[i].Next;
        for (int k = 0; k < dots.Children.Count; k++) ((Ellipse)dots.Children[k]).Fill = UI.Brush(k == i - 1 ? ink : Color.FromArgb(0x33, ink.R, ink.G, ink.B));
        prev.Visibility = i > 1 ? Visibility.Visible : Visibility.Hidden; skip.Visibility = i < pages.Count - 1 ? Visibility.Visible : Visibility.Hidden;
    }
    void Draw(double dt) {
        slide.Step(dt); heroOut.Step(dt);
        double t = clock.Elapsed.TotalSeconds;
        for (int i = 0; i < pages.Count; i++) {
            double d = i - slide.X, o = Math.Max(0, 1 - Math.Abs(d) * 1.9);
            var p = pages[i]; p.Root.Visibility = o > 0.004 ? Visibility.Visible : Visibility.Collapsed;
            if (o <= 0.004) continue;
            p.Root.Opacity = o; Canvas.SetLeft(p.Root, i == 0 ? 0 : d * 130);
            if (p.Move != null) p.Move(t - p.Since);
        }
        double h = Math.Max(0, Math.Min(1, heroOut.X));
        hero.Opacity = 1 - h; hero.Visibility = h > 0.996 ? Visibility.Collapsed : Visibility.Visible;
        foot.Opacity = h; foot.IsHitTestVisible = h > 0.5;
        if (hero.Visibility == Visibility.Visible) Drift(hero, t);
    }
    /// A still picture of a page at a moment, for the tests: nothing appears on the screen.
    public static void Pictures(string[] f, string dir) {
        var w = new Welcome(f); w.root.Width = W; w.root.Height = H; w.root.Background = w.Background;
        for (int i = 0; i < w.pages.Count; i++) foreach (double t in new[] { 1.5, 3.6 }) {
            w.Go(i); w.slide.Jump(i); w.heroOut.Jump(i == 0 ? 0 : 1); w.Draw(0); if (w.pages[i].Move != null) w.pages[i].Move(t); if (i == 0) w.Drift(w.hero, t);
            w.root.Measure(new Size(W, H)); w.root.Arrange(new Rect(0, 0, W, H)); w.root.UpdateLayout(); if (w.pages[i].Move != null) w.pages[i].Move(t); w.root.UpdateLayout();
            var b = new RenderTargetBitmap((int)W, (int)H, 96, 96, PixelFormats.Pbgra32); b.Render(w.root);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var s = File.Create(System.IO.Path.Combine(dir, (w.dark ? "dark" : "light") + i + (t < 2 ? "a" : "b") + ".png"))) e.Save(s);
        }
        Bar.Say("pictures|" + w.pages.Count);
    }

    // ---- small things -------------------------------------------------------------
    Page NewPage(string title, string words) {
        var p = new Page { Root = new Canvas { Width = W, Height = H - Foot } };
        if (title != null) {
            UI.Put(p.Root, Say(title, 28, FontWeights.Bold, ink, W, TextAlignment.Center), 0, 44);
            UI.Put(p.Root, Say(words, 14.5, FontWeights.Normal, soft, 600, TextAlignment.Center), (W - 600) / 2, 90);
        }
        pages.Add(p); root.Children.Add(p.Root); return p;
    }
    void Bottom() {
        foot.Width = W; foot.Height = Foot; foot.BorderBrush = UI.Brush(line); foot.BorderThickness = new Thickness(0, 1, 0, 0); foot.Background = UI.Brush(back);
        var c = new Canvas(); foot.Child = c; UI.Put(root, foot, 0, H - Foot);
        skip = Link("Skip", Finish); UI.Put(c, skip, 30, 27);
        next = Button("Continue", true, () => Go(at + 1)); nextText = (TextBlock)next.Child; Canvas.SetRight(next, 26); Canvas.SetTop(next, 18); c.Children.Add(next);
        prev = Button("Back", false, () => Go(at - 1)); Canvas.SetRight(prev, 142); Canvas.SetTop(prev, 18); c.Children.Add(prev); c.Width = W;
        for (int i = 1; i < pages.Count; i++) dots.Children.Add(new Ellipse { Width = 7, Height = 7, Margin = new Thickness(4, 0, 4, 0) });
        UI.Put(c, dots, W / 2 - (pages.Count - 1) * 7.5, 33);
        Go(0);
    }

    // Soft clouds of colour that drift. Ours, in the colours of a morning sky.
    static readonly string[] sky = { "#FF8A5C", "#FFC46B", "#5B7CFA", "#8E5BEF", "#36B6E8", "#F2689A", "#3E57D8" };
    void Clouds(Canvas on, double w, double h, string ground, double size) {
        on.Width = w; on.Height = h; on.ClipToBounds = true; on.Background = UI.Brush(UI.Hex(ground));
        for (int i = 0; i < sky.Length; i++) {
            var c = UI.Hex(sky[i]); double d = size * (0.8 + 0.12 * i);
            on.Children.Add(new Ellipse { Width = d, Height = d * 0.8, Tag = i, IsHitTestVisible = false, Fill = new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0xE6, c.R, c.G, c.B), 0), new GradientStop(Color.FromArgb(0x80, c.R, c.G, c.B), 0.45), new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1) }) });
        }
    }
    void Drift(Canvas on, double t) {
        foreach (var e in on.Children.OfType<Ellipse>()) if (e.Tag is int) {
            int i = (int)e.Tag; double a = i * 2.4;
            Canvas.SetLeft(e, on.Width * (0.5 + 0.46 * Math.Cos(a + t * (0.05 + 0.011 * i))) - e.Width / 2); Canvas.SetTop(e, on.Height * (0.5 + 0.48 * Math.Sin(a * 1.7 + t * (0.06 + 0.009 * i))) - e.Height / 2);
        }
    }
    /// The little screen the previews play on.
    Canvas Stage(Page p, double y, double w, double h) {
        var s = new Canvas(); Clouds(s, w, h, "#2B3C8F", h * 2.1); s.ClipToBounds = false; s.Clip = new RectangleGeometry(new Rect(0, 0, w, h), 24, 24); Drift(s, 20);
        UI.Put(p.Root, s, (W - w) / 2, y); return s;
    }
    static Border Glass(double w, double h, double r, string look) {
        Brush b = look == "solid" ? (Brush)UI.Brush(Colors.Black) : look == "tinted" ? (Brush)UI.Brush(Color.FromArgb(0xC4, 0x16, 0x17, 0x20)) :
            new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0xD8, 8, 8, 14), 0), new GradientStop(Color.FromArgb(0x66, 14, 14, 24), 1) }, 90);
        return new Border { Width = w, Height = h, CornerRadius = new CornerRadius(r), Background = b, BorderThickness = new Thickness(look == "solid" ? 0 : 1),
            BorderBrush = new LinearGradientBrush(Color.FromArgb(look == "glass" ? (byte)0x50 : (byte)0x22, 255, 255, 255), Color.FromArgb(look == "glass" ? (byte)0xC0 : (byte)0x3A, 255, 255, 255), 90) };
    }
    static FrameworkElement Face(string letters, int tone, double d, string net) {
        var g = new Canvas { Width = d, Height = d }; var c = UI.Tones[tone];
        g.Children.Add(new Ellipse { Width = d, Height = d, Fill = new LinearGradientBrush(Color.FromRgb((byte)Math.Min(255, c.R + 40), (byte)Math.Min(255, c.G + 40), (byte)Math.Min(255, c.B + 40)), c, 90) });
        var t = UI.Text(letters, d * 0.38, FontWeights.SemiBold, Colors.White); t.Width = d; t.TextAlignment = TextAlignment.Center; UI.Put(g, t, 0, d * 0.23);
        if (net != null) UI.Put(g, Icons.Badge(net, d * 0.44), d * 0.62, d * 0.62);
        return g;
    }

    /// A small sign on a coloured tile, like the ones in the list.
    static FrameworkElement Sign(string glyph, string from, string to, double d) {
        var b = new Border { Width = d, Height = d, CornerRadius = new CornerRadius(d * 0.29), Background = new LinearGradientBrush(UI.Hex(from), UI.Hex(to), 90) };
        var g = UI.Text(glyph, d * 0.5, FontWeights.Normal, Colors.White); g.FontFamily = UI.Glyphs; g.HorizontalAlignment = HorizontalAlignment.Center; g.VerticalAlignment = VerticalAlignment.Center; b.Child = g; return b;
    }
    static Canvas Row(FrameworkElement sign, string name, string sub) { var c = new Canvas { Width = 414, Height = 40 }; UI.Put(c, sign, 10, 6); UI.Put(c, UI.Text(name, 13.5, FontWeights.SemiBold, Colors.White), 50, 4); UI.Put(c, UI.Text(sub, 11.5, FontWeights.Normal, UI.Dim), 50, 21); return c; }
    static Border Plate(double w, double h) { return new Border { Width = w, Height = h, CornerRadius = new CornerRadius(13), Background = UI.Brush(Color.FromArgb(0x2C, 255, 255, 255)) }; }
    /// Small buttons next to each other, one of them chosen.
    Action Chips(Page p, double y, string label, string[] all, Func<int> which, Action<int> pick) {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; var caps = new List<Border>();
        Action paint = () => { for (int i = 0; i < caps.Count; i++) { bool on = i == which(); caps[i].Background = UI.Brush(on ? blue : dark ? Color.FromArgb(0x1F, 255, 255, 255) : Color.FromArgb(0x10, 0, 0, 0)); ((TextBlock)caps[i].Child).Foreground = UI.Brush(on ? Colors.White : ink); } };
        var l = UI.Text(label, 14, FontWeights.Normal, ink); l.Margin = new Thickness(0, 5, 12, 0); row.Children.Add(l);
        for (int i = 0; i < all.Length; i++) {
            int k = i; var c = new Border { Height = 30, CornerRadius = new CornerRadius(9), Padding = new Thickness(12, 5, 12, 0), Margin = new Thickness(3, 0, 3, 0), Cursor = Cursors.Hand, Child = UI.Text(all[i], 13, FontWeights.SemiBold, ink) };
            c.MouseLeftButtonDown += (o, e) => e.Handled = true; c.MouseLeftButtonUp += (o, e) => { e.Handled = true; pick(k); paint(); }; caps.Add(c); row.Children.Add(c);
        }
        paint(); var g = new Grid { Width = W }; g.Children.Add(row); UI.Put(p.Root, g, 0, y); return paint;
    }

    // ---- the pages ----------------------------------------------------------------
    void Hero() {
        var p = NewPage(null, null); p.Root.Height = H;
        root.Children.Insert(0, hero); Clouds(hero, W, H, "#1E2E86", 620);
        var g = new LinearGradientBrush(new GradientStopCollection { new GradientStop(UI.Hex("#D9F1FF"), 0), new GradientStop(UI.Hex("#FFFFFF"), 0.45), new GradientStop(UI.Hex("#FFE9C9"), 1) }, 0);
        var a = Say("Everything,", 50, FontWeights.Bold, Colors.White, W, TextAlignment.Center); a.Foreground = g; var b = Say("one shortcut away.", 50, FontWeights.Bold, Colors.White, W, TextAlignment.Center); b.Foreground = g;
        var c = Say("Welcome to Island Search for Fenn", 17, FontWeights.Normal, Color.FromArgb(0xD0, 255, 255, 255), W, TextAlignment.Center);
        UI.Put(p.Root, a, 0, 218); UI.Put(p.Root, b, 0, 282); UI.Put(p.Root, c, 0, 366);
        var go = new Grid { Width = 52, Height = 52, Cursor = Cursors.Hand, Background = Brushes.Transparent }; go.Children.Add(new Ellipse { Fill = UI.Brush(Color.FromArgb(0x3A, 255, 255, 255)), Stroke = UI.Brush(Color.FromArgb(0x70, 255, 255, 255)), StrokeThickness = 1 });
        var arrow = UI.Text("\uE72A", 19, FontWeights.Normal, Colors.White); arrow.FontFamily = UI.Glyphs; arrow.HorizontalAlignment = HorizontalAlignment.Center; arrow.VerticalAlignment = VerticalAlignment.Center; go.Children.Add(arrow);
        go.MouseLeftButtonDown += (s, e) => e.Handled = true; go.MouseLeftButtonUp += (s, e) => { e.Handled = true; Go(1); };
        var word = Say("Get started", 13, FontWeights.SemiBold, Colors.White, 140, TextAlignment.Center); UI.Put(p.Root, go, W / 2 - 26, 520); UI.Put(p.Root, word, W / 2 - 70, 582);
        word.IsHitTestVisible = true; word.Background = Brushes.Transparent; word.Cursor = Cursors.Hand; word.MouseLeftButtonDown += (s, e) => e.Handled = true; word.MouseLeftButtonUp += (s, e) => { e.Handled = true; Go(1); };
        p.Move = t => { double x = Ease(t / 0.9), y = Ease((t - 0.25) / 0.9), z = Ease((t - 0.6) / 0.9); a.Opacity = x; b.Opacity = y; c.Opacity = z; go.Opacity = word.Opacity = Ease((t - 1.0) / 0.8); Canvas.SetTop(a, 230 - 12 * x); Canvas.SetTop(b, 294 - 12 * y); };
    }

    // The bar drops out of the island, and three questions get their answers.
    void Type() {
        var p = NewPage("Just start typing", "Apps, files, settings, sums and the web in one list, the best match first.");
        var s = Stage(p, 160, StageW, StageH);
        var bar = Glass(430, 46, 23, "glass"); var bc = new Canvas(); bar.Child = bc; var mag = UI.Text("\uE721", 15, FontWeights.Normal, UI.Dim); mag.FontFamily = UI.Glyphs; UI.Put(bc, mag, 18, 15); var q = UI.Text("", 17, FontWeights.Normal, Colors.White); UI.Put(bc, q, 46, 11);
        var after = UI.Text("", 15, FontWeights.Normal, UI.Dim); UI.Put(bc, after, 46, 13); var caret = new Rectangle { Width = 2, Height = 21, RadiusX = 1, RadiusY = 1, Fill = Brushes.White }; UI.Put(bc, caret, 46, 12);
        var list = Glass(430, 136, 22, "tinted"); var lc = new Canvas(); list.Child = lc; var plate = Plate(414, 40); UI.Put(lc, plate, 7, 7);
        string[] words = { "pho", "15% of 85", "blue" }, best = { "Photos", "", "Bluetooth" };
        var sets = new[] { new Canvas(), new Canvas(), new Canvas() }; foreach (var c in sets) UI.Put(lc, c, 7, 7);
        UI.Put(sets[0], Row(Sign("\uE8B9", "#5B9BFF", "#2E6BF0", 28), "Photos", "App"), 0, 0); UI.Put(sets[0], Row(Sign("\uE8B7", "#FFD75E", "#F2B01E", 28), "Photos from the lake", "Folder  \u00B7  Pictures"), 0, 40.5); UI.Put(sets[0], Row(Sign("\uE91B", "#5FD98A", "#25A857", 28), "Photo of the team.jpg", "Documents"), 0, 81);
        UI.Put(sets[1], UI.Text("15% of 85", 12, FontWeights.Normal, UI.Dim), 10, 5); var sum = UI.Text("12.75", 25, FontWeights.SemiBold, Colors.White); sum.FontFamily = UI.Big; UI.Put(sets[1], sum, 10, 20);
        UI.Put(sets[2], Row(Sign("\uE702", "#5B9BFF", "#2E6BF0", 28), "Bluetooth", "Windows settings"), 0, 0); UI.Put(sets[2], Row(Sign("\uE8D6", "#B08CFF", "#7A4DE8", 28), "Blue in green.mp3", "Music"), 0, 40.5);
        double[] tall = { 136, 70, 95 };
        UI.Put(s, list, (StageW - 430) / 2, 74); UI.Put(s, bar, (StageW - 430) / 2, 0);
        p.Move = t0 => {
            double t = t0 % 12.6; Drift(s, 60 + t0 * 3); double a = Pop(t, 0.35, 0.9), away = Ease((t - 11.8) / 0.4), li = Ease((t - 0.75) / 0.4) * (1 - away), w = 140 + 290 * a - 290 * away, h = 34 + 12 * Math.Min(1, a) - 12 * away;
            bar.Width = Math.Max(20, w); bar.Height = h; bar.CornerRadius = new CornerRadius(h / 2); Canvas.SetLeft(bar, (StageW - bar.Width) / 2); bar.Opacity = Ease(t / 0.2) * (1 - Ease((t - 12.2) / 0.3)); bc.Opacity = li;
            int n = Math.Max(0, Math.Min(2, (int)((t - 1.2) / 3.5))); double u = t - 1.2 - n * 3.5; string word = words[n]; int k = (int)Math.Max(0, Math.Min(word.Length, (u - 0.3) * 9)); if (u > 3.15 && n < 2) k = (int)Math.Max(0, word.Length - (u - 3.15) * 40);
            q.Text = k == 0 ? "Search" : word.Substring(0, k); q.Opacity = k == 0 ? 0.5 : 1; double x = 46 + (k == 0 ? 0 : UI.Width(q.Text, 17, FontWeights.Normal) + 1); Canvas.SetLeft(caret, x); caret.Opacity = k > 0 && k < word.Length || Math.Sin(t * 5.5) > 0 ? 1 : 0;
            double typed = 0.3 + word.Length / 9.0, show = Ease((u - typed + 0.1) / 0.3) * (1 - Ease((u - 3.1) / 0.25) * (n < 2 ? 1 : 0)); after.Text = best[n] == "" ? "" : "\u2013  " + best[n]; Canvas.SetLeft(after, x + 9); after.Opacity = show;
            for (int i = 0; i < 3; i++) sets[i].Opacity = i == n ? show : 0; plate.Opacity = n == 1 ? 0 : show;
            list.Height = tall[n]; list.Opacity = show * (1 - away); Canvas.SetTop(list, 48 + 8 * show);
        };
        paintKeys = Chips(p, 458, "Shortcut", keys, () => Array.IndexOf(keys, key), i => { key = keys[i]; taken = false; keyNote.Text = ""; Bar.Say("w|key|" + key); });
        keyNote = Say("", 12, FontWeights.Normal, soft, W, TextAlignment.Center); UI.Put(p.Root, keyNote, 0, 498); var again = paintKeys; paintKeys = () => { again(); keyNote.Text = taken ? key + " is already used by another program. Pick another one." : ""; }; paintKeys();
    }
    TextBlock keyNote;

    // The round buttons flow out of the bar, and the keys worth knowing.
    void Buttons() {
        var p = NewPage("Five round buttons", "They flow out of the empty bar, each for one kind of thing. Or press Ctrl+1 to Ctrl+5.");
        var s = Stage(p, 150, StageW, 128); string[] name = { "Applications", "Files", "Actions", "Clipboard", "Messages" }, sign = { "\uECA5", "\uE8B7", "\uE945", "\uE77F", "\uE8BD" };
        var bar = Glass(270, 48, 24, "glass"); var bc = new Canvas(); bar.Child = bc; var mag = UI.Text("\uE721", 15, FontWeights.Normal, UI.Dim); mag.FontFamily = UI.Glyphs; UI.Put(bc, mag, 18, 16); var q = UI.Text("Search", 17, FontWeights.Normal, Color.FromArgb(0x90, 255, 255, 255)); UI.Put(bc, q, 46, 12); var cap = UI.Text("", 12, FontWeights.Normal, UI.Dim); UI.Put(bc, cap, 212, 16);
        var discs = new List<Border>(); for (int i = 0; i < 5; i++) { var d = Glass(48, 48, 24, "glass"); var g = UI.Text(sign[i], 17, FontWeights.Normal, Colors.White); g.FontFamily = UI.Glyphs; g.HorizontalAlignment = HorizontalAlignment.Center; g.VerticalAlignment = VerticalAlignment.Center; d.Child = g; d.RenderTransform = new ScaleTransform(1, 1, 24, 24); discs.Add(d); s.Children.Add(d); }
        s.Children.Add(bar); double x0 = (StageW - 270 - 5 * 57) / 2;
        p.Move = t0 => {
            double t = t0 % 9.4; Drift(s, 30 + t0 * 3); double a = Pop(t, 0.2, 0.9), away = Ease((t - 8.7) / 0.4), i5 = (t - 2) / 1.25; int on = i5 >= 0 && i5 < 5 ? (int)i5 : -1;
            double w = 140 + 130 * Math.Max(0, a) * (1 - away); bar.Width = w; Canvas.SetLeft(bar, x0 + (270 - w) / 2 * (1 - 0) ); Canvas.SetTop(bar, 40); bar.Opacity = Ease(t / 0.2) * (1 - Ease((t - 9.05) / 0.3)); bc.Opacity = Ease((t - 0.6) / 0.4) * (1 - away);
            for (int i = 0; i < 5; i++) { double f = Pop(t, 0.75 + i * 0.05, 0.85) * (1 - away); if (t < 0.75 + i * 0.05) f = 0; Canvas.SetLeft(discs[i], x0 + 222 - (1 - f) * 40 + (57 + i * 57) * f); Canvas.SetTop(discs[i], 40); discs[i].Opacity = Ease(f * 2) * bar.Opacity; var z = (ScaleTransform)discs[i].RenderTransform; double k = on == i ? 1 + 0.09 * Math.Sin(Math.PI * Math.Min(1, (i5 - i) * 1.02)) : 1; z.ScaleX = z.ScaleY = k; ((TextBlock)discs[i].Child).Opacity = Ease(f * 2 - 0.9) * (on < 0 || on == i ? 1 : 0.55); }
            q.Text = on < 0 ? "Search" : name[on]; q.Opacity = on < 0 ? 0.65 : 1; cap.Text = on < 0 ? "" : "Ctrl  " + (on + 1);
        };
        string[][] all = { new[] { "Tab", "More for the chosen one: open its folder, copy, run as admin" }, new[] { "Space", "Looks into a file you chose with the arrows" }, new[] { "Ctrl  Enter", "Shows the file in its folder" }, new[] { "Ctrl  B", "Searches the web for what you typed" }, new[] { "/pdf", "Only this kind of file. Also /\u2060images, /\u2060folders and more" }, new[] { "\u2191", "In the empty bar: what you searched before" } };
        for (int i = 0; i < 6; i++) {
            var c = new Canvas(); var b = new Border { Width = 344, Height = 76, CornerRadius = new CornerRadius(18), Background = UI.Brush(card), BorderBrush = UI.Brush(line), BorderThickness = new Thickness(1), Child = c }; UI.Put(p.Root, b, 90 + i % 2 * 356, 296 + i / 2 * 88);
            var k = UI.Text(all[i][0], 12, FontWeights.SemiBold, ink); k.HorizontalAlignment = HorizontalAlignment.Center; k.VerticalAlignment = VerticalAlignment.Center; UI.Put(c, new Border { Width = 82, Height = 28, CornerRadius = new CornerRadius(8), Background = UI.Brush(dark ? Color.FromArgb(0x22, 255, 255, 255) : Color.FromArgb(0x10, 0, 0, 0)), Child = k }, 14, 23);
            var t = Say(all[i][1], 12.5, FontWeights.Normal, ink, 226, TextAlignment.Left); t.Measure(new Size(226, 100)); UI.Put(c, t, 108, 37 - t.DesiredSize.Height / 2);
        }
    }

    void Looks() {
        var p = NewPage("Choose your look", "It comes out of Fenn\u2019s island, wherever yours is, as a pill or as a notch.");
        string[] ids = { "glass", "tinted", "solid" }, names = { "Glass", "Tinted", "Solid" }, words = { "Clear, bends what\u2019s behind it", "Soft, dark and frosted", "True black, calm and simple" };
        var frames = new List<Border>(); var labels = new List<TextBlock>(); Action paint = () => { for (int i = 0; i < 3; i++) { bool on = ids[i] == style; frames[i].BorderBrush = UI.Brush(on ? blue : Colors.Transparent); labels[i].Foreground = UI.Brush(on ? blue : ink); } };
        for (int i = 0; i < 3; i++) {
            int k = i; double x = 70 + i * 252; var c = new Canvas(); Clouds(c, 224, 196, "#2B3C8F", 420); c.ClipToBounds = false; c.Clip = new RectangleGeometry(new Rect(0, 0, 224, 196), 18, 18); Drift(c, 11);
            for (int j = 0; j < 7; j++) UI.Put(c, new Rectangle { Width = 60 + (j * 37) % 90, Height = 7, RadiusX = 3.5, RadiusY = 3.5, Fill = UI.Brush(Color.FromArgb(0x70, 255, 255, 255)) }, 18 + (j % 2) * 8, 30 + j * 20);
            var b = Glass(196, 38, 19, ids[i]); var l = Glass(196, 82, 18, ids[i] == "glass" ? "glass" : ids[i]); if (ids[i] == "tinted") b.Background = l.Background = UI.Brush(Color.FromArgb(0xEA, 0x2A, 0x2B, 0x44)); if (ids[i] == "glass") l.Background = UI.Brush(Color.FromArgb(0x80, 14, 14, 24));
            var inside = new Canvas(); var mag = UI.Text("\uE721", 13, FontWeights.Normal, UI.Dim); mag.FontFamily = UI.Glyphs; UI.Put(inside, mag, 14, 12); UI.Put(inside, UI.Text("music", 13.5, FontWeights.Normal, Colors.White), 36, 9); b.Child = inside;
            var rows = new Canvas(); l.Child = rows; var pl = Plate(184, 34); pl.CornerRadius = new CornerRadius(11); UI.Put(rows, pl, 5, 5); UI.Put(rows, Sign("\uE8D6", "#FF7A73", "#E5403A", 22), 12, 11); UI.Put(rows, UI.Text("Music", 12.5, FontWeights.SemiBold, Colors.White), 43, 13); UI.Put(rows, Sign("\uE8B7", "#FFD75E", "#F2B01E", 22), 12, 48); UI.Put(rows, UI.Text("Music for the trip", 12.5, FontWeights.SemiBold, Colors.White), 43, 50);
            UI.Put(c, b, 14, 30); UI.Put(c, l, 14, 76);
            var f = new Border { Width = 236, Height = 208, CornerRadius = new CornerRadius(24), BorderThickness = new Thickness(3), Padding = new Thickness(3), Child = c, Cursor = Cursors.Hand, Background = Brushes.Transparent };
            f.MouseLeftButtonDown += (s, e) => e.Handled = true; f.MouseLeftButtonUp += (s, e) => { e.Handled = true; style = ids[k]; paint(); Bar.Say("w|look|" + style); };
            frames.Add(f); UI.Put(p.Root, f, x, 178);
            var n = Say(names[i], 15, FontWeights.SemiBold, ink, 236, TextAlignment.Center); labels.Add(n); n.IsHitTestVisible = true; n.Background = Brushes.Transparent; n.Cursor = Cursors.Hand; n.MouseLeftButtonDown += (s, e) => e.Handled = true; n.MouseLeftButtonUp += (s, e) => { e.Handled = true; style = ids[k]; paint(); Bar.Say("w|look|" + style); }; UI.Put(p.Root, n, x, 398); UI.Put(p.Root, Say(words[i], 12.5, FontWeights.Normal, soft, 236, TextAlignment.Center), x, 422);
        }
        paint();
        UI.Put(p.Root, Say("Glass needs Windows 11 and uses a little more of the graphics card. Solid saves the most power.", 12, FontWeights.Normal, soft, W, TextAlignment.Center), 0, 494);
    }

    // What it can do besides finding things.
    void Actions() {
        var p = NewPage("It does things, too", "Two letters find one at once, and you can choose your own. Ctrl+3 shows them all.");
        string[][] all = { new[] { "\uE916", "#FFB35C", "#F08A24", "Start Timer", "st", "Rings from the island when the time is up." }, new[] { "\uE8BD", "#5FD98A", "#25A857", "Send Message", "sm", "To any of your chats, with our Notifications plugin." }, new[] { "\uE70B", "#FFD75E", "#F2B01E", "Write a Note", "wn", "Goes into \u201CQuick notes\u201D in your documents." },
            new[] { "\uE8C1", "#5B9BFF", "#2E6BF0", "Translate", "tr", "Opens Google Translate, already filled in." }, new[] { "\uE8F2", "#FFB35C", "#F08A24", "Ask Claude", "ac", "Or ChatGPT: your question is already typed." }, new[] { "\uE707", "#5FD98A", "#25A857", "Directions", "gd", "From here to anywhere, in Google Maps." },
            new[] { "\uE793", "#4A4D57", "#24262C", "Dark or Light Mode", "dm", "And 69 pages of Windows\u2019 settings by name." }, new[] { "\uE768", "#B08CFF", "#7A4DE8", "Play or Pause", "pp", "Next track and mute are there as well." }, new[] { "\uE72E", "#A4A9B3", "#6C717C", "Lock Screen", "ls", "Restart and shut down ask you first." } };
        var tiles = new List<Border>();
        for (int i = 0; i < all.Length; i++) {
            var c = new Canvas(); var b = new Border { Width = 240, Height = 112, CornerRadius = new CornerRadius(20), Background = UI.Brush(card), BorderBrush = UI.Brush(line), BorderThickness = new Thickness(1), Child = c }; tiles.Add(b);
            UI.Put(c, Sign(all[i][0], all[i][1], all[i][2], 28), 15, 13); UI.Put(c, UI.Text(all[i][3], 13.5, FontWeights.SemiBold, ink), 52, 17); UI.Put(c, Say(all[i][5], 12.5, FontWeights.Normal, soft, 206, TextAlignment.Left), 17, 52);
            var k = UI.Text(all[i][4], 11, FontWeights.SemiBold, soft); k.HorizontalAlignment = HorizontalAlignment.Center; k.VerticalAlignment = VerticalAlignment.Center; UI.Put(c, new Border { Width = 28, Height = 20, CornerRadius = new CornerRadius(6), Background = UI.Brush(dark ? Color.FromArgb(0x22, 255, 255, 255) : Color.FromArgb(0x10, 0, 0, 0)), Child = k }, 197, 17);
            UI.Put(p.Root, b, 62 + i % 3 * 258, 150 + i / 3 * 128);
        }
        p.Move = t => { for (int i = 0; i < tiles.Count; i++) { double a = Ease((t - 0.06 * i) / 0.45); tiles[i].Opacity = a; Canvas.SetTop(tiles[i], 150 + i / 3 * 128 + 14 * (1 - a)); } };
    }

    // Together with the Notifications plugin: a message, written in the bar.
    void Messages() {
        var p = NewPage("Better with Notifications", "Our other plugin shows your messages in the island. With both, this bar finds your chats too and writes to them.");
        var s = Stage(p, 160, StageW, 214);
        var bar = Glass(470, 46, 23, "glass"); var bc = new Canvas { ClipToBounds = false }; bar.Child = bc;
        Func<string, double, Color, TextBlock> put = (t, x, c) => { var b = UI.Text(t, 16, FontWeights.Normal, c); UI.Put(bc, b, x, 12); return b; };
        UI.Put(bc, Sign("\uE8BD", "#5FD98A", "#25A857", 26), 12, 9); put("Send", 50, Colors.White); var cap = Plate(210, 30); cap.CornerRadius = new CornerRadius(9); UI.Put(bc, cap, 96, 7); var msg = put("", 107, Colors.White); put("to", 318, Colors.White); var cap2 = Plate(98, 30); cap2.CornerRadius = new CornerRadius(9); UI.Put(bc, cap2, 344, 7); var who = put("", 355, Colors.White);
        var list = Glass(470, 95, 22, "tinted"); var lc = new Canvas(); list.Child = lc; var plate = Plate(454, 40); UI.Put(lc, plate, 7, 7);
        var r1 = Row(Face("AK", 6, 28, "WhatsApp"), "Anna", "WhatsApp"); var r2 = Row(Face("AM", 3, 28, "Discord"), "Andrew Moore", "Discord"); UI.Put(lc, r1, 7, 7); UI.Put(lc, r2, 7, 47.5);
        var done = UI.Text("\u2713  Sent to Anna", 17, FontWeights.SemiBold, Colors.White); done.Width = 470; done.TextAlignment = TextAlignment.Center; UI.Put(bc, done, 0, 11);
        UI.Put(s, list, (StageW - 470) / 2, 76); UI.Put(s, bar, (StageW - 470) / 2, 18); const string text = "On my way, 10 minutes";
        p.Move = t0 => {
            double t = t0 % 8.4; Drift(s, 90 + t0 * 3); double a = Pop(t, 0.3, 0.9), away = Ease((t - 7.6) / 0.4), w = 140 + 330 * a * (1 - away); bar.Width = Math.Max(20, w); Canvas.SetLeft(bar, (StageW - bar.Width) / 2); bar.Opacity = Ease(t / 0.2) * (1 - Ease((t - 7.95) / 0.3));
            double sent = Ease((t - 5.6) / 0.3), inn = Ease((t - 0.8) / 0.4) * (1 - away); foreach (UIElement e in bc.Children) e.Opacity = e == done ? sent * inn : (1 - sent) * inn;
            int k = (int)Math.Max(0, Math.Min(text.Length, (t - 1.3) * 12)); msg.Text = k == 0 ? "message" : text.Substring(0, k); if (k == 0) msg.Opacity *= 0.5; int j = (int)Math.Max(0, Math.Min(4, (t - 3.5) * 7)); who.Text = j == 0 ? "name" : "Anna".Substring(0, j); if (j == 0) who.Opacity *= 0.5;
            double li = Ease((t - 3.7) / 0.35) * (1 - Ease((t - 5.4) / 0.25)); list.Opacity = li; Canvas.SetTop(list, 66 + 10 * li);
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; row.Children.Add(Switch(chats, v => { chats = v; Bar.Say("w|chats|" + (v ? 1 : 0)); }));
        var q = UI.Text("Messages in this bar", 14, FontWeights.Normal, ink); q.Margin = new Thickness(12, 1, 0, 0); row.Children.Add(q); var g = new Grid { Width = W }; g.Children.Add(row); UI.Put(p.Root, g, 0, 400);
        linked = Say("", 13.5, FontWeights.SemiBold, soft, W, TextAlignment.Center); UI.Put(p.Root, linked, 0, 444); linkWords = Say("", 12.5, FontWeights.Normal, soft, 640, TextAlignment.Center); UI.Put(p.Root, linkWords, (W - 640) / 2, 470);
        var bg = new Grid { Width = W }; get = Button("Get Notifications", true, () => Bar.Say("w|getnotes")); get.HorizontalAlignment = HorizontalAlignment.Center; bg.Children.Add(get); UI.Put(p.Root, bg, 0, 520); Linked(notes, notesKey);
    }
    TextBlock linked, linkWords; Border get;
    void Linked(string state, string k) {
        notes = state; notesKey = k; bool on = state == "on"; linked.Foreground = UI.Brush(on ? UI.Hex("#2FB45C") : soft); get.Visibility = state == "no" ? Visibility.Visible : Visibility.Collapsed;
        linked.Text = on ? "\u2713  Notifications is connected" : state == "old" ? "Notifications is there, but not connected yet" : "Notifications isn\u2019t installed";
        linkWords.Text = on ? (k == "" ? "Its chats are in this bar now, and Ctrl+5 shows only them." : k + ", its own shortcut, opens this bar now, right at the messages. Messages go out the way you chose there.") : state == "old" ? "It needs version 1.7 or newer. As soon as it runs, the two find each other on their own." : "It\u2019s free too. Everything else in this bar works without it.";
    }

    void Yours() {
        var p = NewPage("Yours, and only yours", "Nothing you type leaves this PC until you choose something on the web. What you open is remembered here only, to show it first.");
        Chips(p, 168, "Find files with", files, () => file, i => { file = i; Bar.Say("w|files|" + i); });
        UI.Put(p.Root, Say("Arke and Everything know every file on the PC while they run. Windows Search knows the folders it indexes.\nFolders open in your own file manager.", 12, FontWeights.Normal, soft, W, TextAlignment.Center), 0, 208);
        Chips(p, 266, "Search the web with", webs, () => web, i => { web = i; Bar.Say("w|web|" + i); });
        string[] words = { "Clipboard history: what you copied, one shortcut away", "Enter pastes it right into the window you were in", "Remember what I open, to show it first" }, ids = { "clipboard", "paste", "history" }; bool[] on = { clipboard, paste, history };
        var b = new Border { Width = 520, Height = 146, CornerRadius = new CornerRadius(20), Background = UI.Brush(card), BorderBrush = UI.Brush(line), BorderThickness = new Thickness(1) }; var c = new Canvas(); b.Child = c; UI.Put(p.Root, b, (W - 520) / 2, 326);
        for (int i = 0; i < 3; i++) { string id = ids[i]; UI.Put(c, Switch(on[i], v => Bar.Say("w|" + id + "|" + (v ? 1 : 0))), 22, 18 + i * 42); UI.Put(c, UI.Text(words[i], 14, FontWeights.Normal, ink), 78, 20 + i * 42); }
        UI.Put(p.Root, Say("Windows keeps the clipboard history, this bar only shows it. It has to be on in Windows: press Win+V once to see.", 12, FontWeights.Normal, soft, W, TextAlignment.Center), 0, 494);
    }
    Border Switch(bool on, Action<bool> set) { Action<bool> no; return Switch(on, set, out no); }
    Border Switch(bool on, Action<bool> set, out Action<bool> show) {
        var knob = new Ellipse { Width = 18, Height = 18, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(on ? 19 : 3, 0, 0, 0) };
        var b = new Border { Width = 40, Height = 24, CornerRadius = new CornerRadius(12), Cursor = Cursors.Hand, Child = knob }; bool v = on;
        Action paint = () => { b.Background = UI.Brush(v ? UI.Hex("#34C267") : dark ? Color.FromArgb(0x40, 255, 255, 255) : Color.FromArgb(0x30, 0, 0, 0)); knob.Margin = new Thickness(v ? 19 : 3, 0, 0, 0); }; paint();
        b.MouseLeftButtonDown += (s, e) => e.Handled = true; b.MouseLeftButtonUp += (s, e) => { e.Handled = true; v = !v; paint(); set(v); };
        show = x => { v = x; paint(); };
        return b;
    }


    void Last() {
        var p = NewPage(null, null); p.Next = "Done";
        var ring = new Canvas { Width = 104, Height = 104 }; ring.Children.Add(new Ellipse { Width = 104, Height = 104, Fill = new LinearGradientBrush(UI.Hex("#5FD98A"), UI.Hex("#25A857"), 90) });
        var tick = new Polyline { Points = new PointCollection { new Point(31, 54), new Point(46, 69), new Point(74, 38) }, Stroke = Brushes.White, StrokeThickness = 7, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, StrokeDashArray = new DoubleCollection { 20, 20 } }; ring.Children.Add(tick);
        var grow = new ScaleTransform(1, 1, 52, 52); ring.RenderTransform = grow; UI.Put(p.Root, ring, W / 2 - 52, 96);
        UI.Put(p.Root, Say("You\u2019re all set", 30, FontWeights.Bold, ink, W, TextAlignment.Center), 0, 226);
        var hint = Say("", 15, FontWeights.Normal, soft, W, TextAlignment.Center); UI.Put(p.Root, hint, 0, 274);
        string[][] facts = { new[] { "\uE72E", "Stays on your PC", "What you type goes nowhere until you choose the web." }, new[] { "\uE713", "Change anything", "Everything is on the plugin\u2019s page in Fenn." }, new[] { "\uE82D", "See this again", "\u201CWelcome tour\u201D is on the plugin\u2019s page." } };
        for (int i = 0; i < 3; i++) { var b = new Border { Width = 236, Height = 118, CornerRadius = new CornerRadius(20), Background = UI.Brush(card), BorderBrush = UI.Brush(line), BorderThickness = new Thickness(1) }; var c = new Canvas(); b.Child = c; var g = UI.Text(facts[i][0], 20, FontWeights.Normal, blue); g.FontFamily = UI.Glyphs; UI.Put(c, g, 18, 16); UI.Put(c, UI.Text(facts[i][1], 14.5, FontWeights.SemiBold, ink), 50, 16); UI.Put(c, Say(facts[i][2], 12.5, FontWeights.Normal, soft, 200, TextAlignment.Left), 18, 52); UI.Put(p.Root, b, 70 + i * 252, 330); }
        var tryIt = new Grid { Width = W }; var tb = Button("Try it now", false, () => Bar.Say("w|try")); tb.HorizontalAlignment = HorizontalAlignment.Center; tryIt.Children.Add(tb); UI.Put(p.Root, tryIt, 0, 480);
        p.Move = t => { hint.Text = "Press " + key + " anywhere and start typing."; double a = Pop(t, 0.1, 0.9); grow.ScaleX = grow.ScaleY = Math.Max(0.01, a); tick.StrokeDashOffset = 20 * (1 - Ease((t - 0.45) / 0.45)); };
    }
}

sealed class Mode { public string Id, Name; public string Glyph; }

// The bar. In (from main.py):
//   look|glass/tinted/solid   place|left/center/right|primary/secondary/cursor|margin   hotkey|number|mods|key   modes|table(id, name, glyph)
//   rows|n|b64 what follows the text|b64 what to say when there is nothing|table of entries   chips|table(key, name)   history|table(text)   img|b64 key|b64 picture
//   form|id|b64 picture|table(w, words / f, hint, kind, text, key)   note|ok/no/wait|b64 text|ms   alarm|b64 text   open|mode   close   quit
//   files|n|engine|b64 text|b64 endings|kind|limit   apps   recent   clips   start|b64 what|b64 with|b64 where   reveal|b64 path   copy|b64 text   clip|b64 id|paste 0/1   dropclip|b64 id   press|keys
// Out: ready   hotkey|number|ok/taken   open|mode   closed   q|n|mode|b64 chip|b64 text   go|b64 key|enter/shift/ctrl/copy|b64 text   tab|b64 key   web|b64 text
//   fq|n|form|which|b64 texts|b64 keys   run|form|b64 texts|b64 keys   quick|b64 key|letters   apps/recent/clips/found   error|text
sealed class Bar : Window {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr pid);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool on);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr p);
    [StructLayout(LayoutKind.Sequential)] struct KEY { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Explicit, Size = 40)] struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public KEY key; }
    [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] a, int size);
    static void Keys(params ushort[] k) { var l = k.Select(v => new INPUT { type = 1, key = new KEY { vk = v } }).Concat(k.Reverse().Select(v => new INPUT { type = 1, key = new KEY { vk = v, flags = 2 } })).ToArray(); SendInput((uint)l.Length, l, Marshal.SizeOf(typeof(INPUT))); }

    const double WinW = 980, WinH = 720, BarW = 640, Gap = 10, ChipsH = 46, DiscR = 28, DiscGap = 10, Wide = 840, Pad = 8;
    public static StreamWriter Out; public static Bar Self;
    public static void Say(string s) { try { lock (Out) { Out.WriteLine(s); Out.Flush(); } } catch { } }
    public static string E64(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s ?? "")); }
    public static string D64(string s) { try { return Encoding.UTF8.GetString(Convert.FromBase64String(s)); } catch { return ""; } }
    public static string Table(IEnumerable<string[]> rows) { return E64(string.Join("\x1e", rows.Select(r => string.Join("\x1f", r.Select(x => (x ?? "").Replace('\x1f', ' ').Replace('\x1e', ' ')))))); }
    static List<string[]> Untable(string s) { return D64(s).Split(new[] { '\x1e' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('\x1f')).ToList(); }

    readonly Canvas root = new Canvas(), bar = new Canvas(), panel = new Canvas(), items = new Canvas(), chips = new Canvas(), find = new Canvas(), form = new Canvas(), look = new Canvas { IsHitTestVisible = false }, discs = new Canvas();
    readonly RectangleGeometry barClip = new RectangleGeometry(), panelClip = new RectangleGeometry(), itemsClip = new RectangleGeometry(), chipsClip = new RectangleGeometry();
    readonly Border barFill = new Border(), panelFill = new Border(), plate = new Border { Background = UI.Brush(Color.FromArgb(0x26, 255, 255, 255)), CornerRadius = new CornerRadius(15), IsHitTestVisible = false };
    readonly TextBlock none = UI.Text("", 13.5, FontWeights.Normal, UI.Dim), note = UI.Text("", 15, FontWeights.SemiBold, Colors.White), after = UI.Text("", 17, FontWeights.Normal, Color.FromArgb(0x78, 255, 255, 255)), sign = UI.Text("\uE721", 18, FontWeights.Normal, Color.FromArgb(0xC0, 255, 255, 255)), corner = UI.Text("", 12, FontWeights.SemiBold, Color.FromArgb(0x80, 255, 255, 255));
    readonly Field search = new Field(21, FontWeights.Normal, Colors.White, "Search");
    // Looking into a file without opening it.
    readonly Rectangle lookPic = new Rectangle(); readonly TextBlock lookText = UI.Text("", 12, FontWeights.Normal, Color.FromArgb(0xE4, 255, 255, 255)), lookName = UI.Text("", 13.5, FontWeights.SemiBold, Colors.White), lookSub = UI.Text("", 12, FontWeights.Normal, UI.Dim);
    // The words and fields of an action: "Send [message] to [name]".
    sealed class Part { public string Kind, Hint, Key = ""; public TextBlock Word; public Field Box; public Border Cap; public Spring W; public Action<string> Take; }
    readonly List<Part> parts = new List<Part>(); string formId = ""; readonly Grid formSign = new Grid { Width = 28, Height = 28 };

    // Shapes: left/right as the distance from the middle, so both sides move alike.
    readonly Spring bw = new Spring(60, 0.46, 0.68), bt = new Spring(0, 0.46, 0.72), bh = new Spring(30, 0.42, 0.74), lh = new Spring(0, 0.40, 1), lt = new Spring(0, 0.42, 0.8), lw = new Spring(200, 0.42, 0.82),
        ink = new Spring(0, 0.26, 1), inkList = new Spring(0, 0.26, 1), show = new Spring(0, 0.16, 1), showList = new Spring(0, 0.2, 1), mode = new Spring(0, 0.30, 1),
        px = new Spring(0, 0.20, 1), py = new Spring(0, 0.20, 1), pw = new Spring(0, 0.20, 1), ph = new Spring(0, 0.20, 1), plateOn = new Spring(0, 0.2, 1),
        scroll = new Spring(0, 0.26, 1), noteOn = new Spring(0, 0.24, 1), shake = new Spring(0, 0.16, 0.35), center = new Spring(WinW / 2, 0.44, 0.9), lookOn = new Spring(0, 0.26, 1), chipX = new Spring(0, 0.3, 1), sideW = new Spring(320, 0.42, 1);
    readonly Spring[] all; readonly Spring[] fan = Enumerable.Range(0, 5).Select(i => new Spring(0, 0.44 + i * 0.03, 0.72)).ToArray();
    readonly Canvas[] discView = new Canvas[5]; int discOver = -1;

    readonly Dictionary<string, ItemView> views = new Dictionary<string, ItemView>();
    List<Entry> now = new List<Entry>(); double fullH;
    readonly List<Border> chipViews = new List<Border>(); readonly List<string> chipKeys = new List<string>(); double chipsW;
    List<Mode> modes = new List<Mode>(); List<string> past = new List<string>(); int pastAt = -1;
    string filter = "", current = "";
    int chosen, asked, answered;
    bool isOpen, closing, composing, sending, mouseMoved, moved, alarm, looking; string goWhenAnswered;
    string style = "glass";
    double scale = 1, last, closeAt = -1, birth;
    HwndSource src; IntPtr hwnd, before; RECT place; Point mouseAt; readonly Dictionary<int, bool> hot = new Dictionary<int, bool>();
    ItemView assigning; string letters = "";

    public Bar() {
        all = new[] { bw, bt, bh, lh, lt, lw, ink, inkList, show, showList, mode, px, py, pw, ph, plateOn, scroll, noteOn, shake, center, lookOn, chipX, sideW }.Concat(fan).ToArray();
        Self = this; Title = "Fenn Island Search"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
        Width = WinW; Height = WinH; Left = -20000; Top = -20000; ShowActivated = false; UseLayoutRounding = false; Pictures.Ui = Dispatcher;
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale); TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        Content = root;
        UI.Put(root, panelFill, 0, 0); UI.Put(root, barFill, 0, 0); UI.Put(root, notchFill, 0, 0); UI.Put(root, panel, 0, 0); UI.Put(root, discs, 0, 0); UI.Put(root, bar, 0, 0);
        panel.Width = bar.Width = WinW; panel.Height = bar.Height = WinH; panel.Clip = panelClip; bar.Clip = barClip; panel.Background = bar.Background = Brushes.Transparent;
        UI.Put(panel, items, 0, 0); items.Clip = itemsClip; items.Background = Brushes.Transparent; items.Children.Add(plate);
        UI.Put(panel, chips, 0, 0); chips.Clip = chipsClip; chips.Height = 28; chips.Background = Brushes.Transparent; UI.Put(panel, none, 0, 0); none.Width = BarW; none.TextAlignment = TextAlignment.Center;
        UI.Put(panel, look, 0, 0); foreach (UIElement e in new UIElement[] { lookPic, lookText, lookName, lookSub }) UI.Put(look, e, 0, 0); lookText.FontFamily = new FontFamily("Cascadia Mono, Consolas"); lookName.TextAlignment = lookSub.TextAlignment = TextAlignment.Center;
        sign.FontFamily = UI.Glyphs; after.FontFamily = UI.Big;
        UI.Put(bar, find, 0, 0); UI.Put(bar, form, 0, 0); UI.Put(bar, note, 0, 0); UI.Put(find, sign, 23, 20); UI.Put(find, search.Root, 56, 14.5); UI.Put(find, after, 0, 18); UI.Put(find, corner, 0, 21); search.Box.Height = 28;
        UI.Put(form, formSign, 19, 15); note.Width = BarW; note.TextAlignment = TextAlignment.Center;
        for (int i = 0; i < 5; i++) {
            int k = i; var c = discView[i] = new Canvas { Width = DiscR * 2, Height = DiscR * 2, Cursor = Cursors.Hand, Visibility = Visibility.Collapsed };
            c.Children.Add(new Ellipse { Width = DiscR * 2, Height = DiscR * 2, Fill = UI.Brush(Color.FromArgb(2, 0, 0, 0)) }); var t = UI.Text("", 19, FontWeights.Normal, Color.FromArgb(0xE0, 255, 255, 255)); t.FontFamily = UI.Glyphs; t.Width = DiscR * 2; t.TextAlignment = TextAlignment.Center; UI.Put(c, t, 0, 18.5);
            c.MouseEnter += (s, e) => { discOver = k; Hints(); }; c.MouseLeave += (s, e) => { if (discOver == k) discOver = -1; Hints(); }; c.MouseLeftButtonUp += (s, e) => { e.Handled = true; Into(modes[k].Id); }; discs.Children.Add(c);
        }
        search.Box.TextChanged += (s, e) => { moved = false; pastAt = search.Box.Text == "" ? -1 : pastAt; After(""); Shape(); Ask(); };
        PreviewKeyDown += OnKey; PreviewTextInput += OnText;
        MouseWheel += (s, e) => { if (chips.IsMouseOver && chipsW > lw.To * 2 - 32) ChipScroll(chipX.To - e.Delta * 0.9); else Scroll(scroll.To - e.Delta * 0.9); };
        items.MouseMove += (s, e) => { var p = e.GetPosition(this); if (!mouseMoved) { mouseMoved = p != mouseAt; mouseAt = p; if (!mouseMoved) return; } mouseAt = p; var q = e.GetPosition(items); if (e.LeftButton == MouseButtonState.Pressed) Drag(q); else { int i = At(q); if (i >= 0 && i != chosen && now[i].Can) Choose(i, false); } };
        items.MouseLeftButtonDown += (s, e) => { press = e.GetPosition(items); };
        items.MouseLeftButtonUp += (s, e) => { int i = At(e.GetPosition(items)); if (i >= 0 && now[i].Can && !dragging) { Choose(i, false); Go("enter"); } };
        MouseLeftButtonDown += (s, e) => { if (e.OriginalSource == root) Hide(); };
        bar.MouseLeftButtonUp += (s, e) => { if (alarm) Hide(); };
        Deactivated += (s, e) => Dispatcher.BeginInvoke(new Action(() => { if (!isOpen || closing || sending || alarm || dragging) return; if (GetForegroundWindow() != hwnd) Hide(); }), System.Windows.Threading.DispatcherPriority.Send);
        SourceInitialized += (s, e) => {
            hwnd = new WindowInteropHelper(this).Handle; src = HwndSource.FromHwnd(hwnd); SetWindowLong(hwnd, -20, GetWindowLong(hwnd, -20) | 0x80);
            src.AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool done) => { if (m == 0x0312) { done = true; Shortcut(w.ToInt32()); } return IntPtr.Zero; });
            Everything.Listen();
        };
    }
    void Shortcut(int n) {
        string to = n == 2 ? "chats" : "";
        if (isOpen && !closing && !alarm && (current == to || to == "")) { Hide(); return; }
        if (isOpen && !closing && !alarm) { Into(to); return; }
        Open(to, null);
    }

    // ---- messages from the plugin -------------------------------------------
    public void Got(string line) {
        var f = line.Split('|');
        switch (f[0]) {
            case "look": style = f[1]; break;
            case "place": Island.Set(f); break;
            case "hotkey": {
                int n = int.Parse(f[1]); if (hot.ContainsKey(n) && hot[n]) UnregisterHotKey(hwnd, n); hot[n] = false; uint key = uint.Parse(f[3]);
                if (key != 0) { hot[n] = RegisterHotKey(hwnd, n, uint.Parse(f[2]) | 0x4000, key); Say("hotkey|" + n + "|" + (hot[n] ? "ok" : "taken")); }
                break; }
            case "modes": modes = Untable(f[1]).Select(x => new Mode { Id = x[0], Name = x[1], Glyph = ((char)Convert.ToInt32(x[2], 16)).ToString() }).Take(5).ToList(); for (int i = 0; i < 5; i++) ((TextBlock)discView[i].Children[1]).Text = i < modes.Count ? modes[i].Glyph : ""; Shape(); break;
            case "rows": if (int.Parse(f[1]) >= answered) { answered = int.Parse(f[1]); After(D64(f[2])); none.Text = D64(f[3]); Rows(Untable(f[4])); if (goWhenAnswered != null && answered >= asked) { string g = goWhenAnswered; goWhenAnswered = null; Go(g); } } break;
            case "chips": Chips(Untable(f[1])); break;
            case "history": past = Untable(f[1]).Select(x => x[0]).ToList(); pastAt = -1; break;
            case "img": { ItemView v; if (views.TryGetValue(D64(f[1]), out v) && !v.Gone) v.Picture(D64(f[2])); break; }
            case "form": Form(f[1], D64(f[2]), Untable(f[3])); break;
            case "note": Note(f[1], D64(f[2]), int.Parse(f[3])); break;
            case "alarm": if (!isOpen) Open("", D64(f[1])); break;
            case "open": if (!isOpen || closing) Open(f[1], null); else Into(f[1]); break;
            case "toggle": if (isOpen && !closing) Hide(); else Open("", null); break;
            case "close": Hide(); break;
            case "text": search.Box.Text = D64(f[1]); search.Box.CaretIndex = search.Box.Text.Length; break;
            case "files": Files.Find(int.Parse(f[1]), f[2], D64(f[3]), D64(f[4]), f[5], int.Parse(f[6])); break;
            case "apps": Shell.Apps(); break;
            case "recent": Shell.Recent(); break;
            case "clips": Clips.Read(); break;
            case "start": Start(D64(f[1]), D64(f[2]), D64(f[3])); break;
            case "reveal": if (!testing) Shell.Reveal(D64(f[1])); else Say("would|reveal|" + f[1]); break;
            case "copy": try { Clipboard.SetDataObject(D64(f[1]), true); } catch { } break;
            case "copyfile": try { var l = new System.Collections.Specialized.StringCollection(); l.Add(D64(f[1])); Clipboard.SetFileDropList(l); } catch { } break;
            case "clip": if (Clips.Take(D64(f[1])) && f[2] == "1") Paste(); break;
            case "dropclip": Clips.Drop(D64(f[1])); break;
            case "welcome": if (f.Length > 15) Welcome.Open(f); break;
            case "wkey": Welcome.Key(f[1], f[2] == "1"); break;
            case "wnotes": Welcome.Notes(f[1], f[2]); break;
            case "pictures": if (testing) Welcome.Pictures(f, D64(f[16])); break;
            case "wpress": if (testing) Pane.Press(D64(f[1])); break;
            case "press": Keys(f[1].Split(',').Select(x => Convert.ToUInt16(x, 16)).ToArray()); break;
            case "quit": Environment.Exit(0); break;
            default: if (testing) Test(f); break;
        }
    }
    // Started from here: this program has the front, so Windows lets what it starts come to the front as well.
    void Start(string what, string with, string where) {
        if (testing) { Say("would|start|" + E64(what) + "|" + E64(with)); return; }
        ThreadPool.QueueUserWorkItem(x => { try { Process.Start(new ProcessStartInfo(what, with) { UseShellExecute = true, WorkingDirectory = where }); } catch (Exception e) { Say("error|start: " + e.GetType().Name); Dispatcher.BeginInvoke(new Action(() => { if (isOpen) Note("no", "Windows couldn\u2019t open that", 2200); })); } });
    }
    /// Into the window you were in before.
    void Paste() {
        IntPtr to = before; Hide(); if (to == IntPtr.Zero || !IsWindow(to) || testing) return;
        var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; t.Tick += (s, e) => { t.Stop(); if (Fore(to)) Keys(0x11, 0x56); }; t.Start();
    }

    byte[] pixels; double began; bool plain, held, listOut; int frames;
    void Open(string into, string rings) {
        began = Glass.Now; var f = GetForegroundWindow(); if (f != hwnd) before = f;
        var s = on = Island.Screen(); var area = s.WorkingArea;
        scale = src.CompositionTarget.TransformToDevice.M11;
        var rest = Island.Rest(s, scale); int w = (int)Math.Round(WinW * scale), h = (int)Math.Round(Math.Min(WinH * scale, s.Bounds.Bottom - area.Top)), x0 = Island.Side == "left" ? area.Left : Island.Side == "right" ? area.Right - w : (int)Math.Round((rest.L + rest.R - w) / 2), y0 = area.Top; if (testing) { y0 += testY; }
        place = new RECT { L = x0, T = y0, R = x0 + w, B = y0 + h }; if (testing) { rest.T += testY; rest.B += testY; }
        Take(rest); notch = Island.Notch; if (!closing) { tucked = Island.Hides; known = false; } BarY = pt; BarH = notch ? 62 : 58; Drop = notch ? 2 : 0; fadeAt = 0;
        bool live = Glass.Works && style != "solid" && !SystemParameters.HighContrast; byte[] shot = null;
        if (live && !isOpen) try {
            using (var bmp = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppRgb)) {
                using (var g = System.Drawing.Graphics.FromImage(bmp)) g.CopyFromScreen(x0, y0, 0, 0, bmp.Size);
                var d = bmp.LockBits(new System.Drawing.Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                if (pixels == null || pixels.Length != w * h * 4) pixels = new byte[w * h * 4]; shot = pixels;
                for (int y = 0; y < h; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), shot, y * w * 4, w * 4);
                bmp.UnlockBits(d);
            }
        } catch { live = false; }
        // The plain look: black, with a thin line. With glass it is all but clear, not clear: the mouse falls through a window where there is nothing at all.
        var thin = live ? null : UI.Brush(Color.FromArgb(0x30, 255, 255, 255)); var trace = UI.Brush(Color.FromArgb(2, 0, 0, 0));
        barFill.Background = live ? trace : UI.Brush(Colors.Black); panelFill.Background = live ? trace : UI.Brush(style == "solid" ? Colors.Black : Color.FromRgb(0x16, 0x16, 0x19));
        barFill.BorderBrush = panelFill.BorderBrush = thin; barFill.BorderThickness = panelFill.BorderThickness = new Thickness(live ? 0 : 0.8); plain = !live;
        foreach (var c in discView) { var e = (Ellipse)c.Children[0]; e.Fill = live ? trace : UI.Brush(Colors.Black); e.Stroke = thin; e.StrokeThickness = live ? 0 : 0.8; }
        if (!closing) {     // from Fenn's pill at the edge of the screen
            Born(); lw.Jump(BarW / 2 * 0.82); lh.Jump(BarH * 0.6); lt.Jump(BarY + 8);
            foreach (var q in new[] { ink, inkList, show, showList, plateOn, noteOn, shake, lookOn, chipX }.Concat(fan)) q.Jump(0);
            show.Jump(1);
        }
        bw.Set(0.46, 0.66); bt.Set(0.46, 0.68); bh.Set(0.42, 0.72); lt.Set(0.42, 0.8); show.Set(0.12, 1); ink.Set(0.30, 1);
        bt.To = BarY; bh.To = BarH; ink.To = 1; show.To = 1; noteOn.To = 0; closing = listOut = sending = moved = false; closeAt = -1; mouseMoved = false; goWhenAnswered = null; assigning = null; alarm = rings != null; looking = false; lookOn.To = 0;
        birth = Glass.Now; mouseAt = Mouse.GetPosition(this); discOver = -1; pastAt = -1; filter = ""; formId = ""; composing = false; mode.Jump(0); current = into; Fill(new List<Entry>());
        isOpen = true; held = true; frames = 0; LookAtIsland(); search.Box.Text = ""; Hints(); Shape();
        if (live) Glass.Open(hwnd, place, scale, style == "tinted", shot); else Glass.Close();
        Tick(); if (!IsVisible) Show();
        SetWindowPos(hwnd, new IntPtr(-1), place.L, place.T, place.R - place.L, place.B - place.T, alarm || testing ? 0x0050u : 0x0040u); Above.Watch(hwnd);
        if (alarm) { note.Text = rings; noteOn.Jump(1); double b = birth; Later(12000, () => { if (birth == b && alarm) Hide(); }); } else { Front(); Keyboard.Focus(search.Box); }
        CompositionTarget.Rendering -= OnFrame; last = Glass.Now; CompositionTarget.Rendering += OnFrame;
        if (!alarm) Say("open|" + current + "|" + hwnd.ToInt64());
        if (testing) { Say("state|open took " + (Glass.Now - began).ToString("0")); Glass.First = () => Say("state|glass after " + (Glass.Now - began).ToString("0")); }
    }
    static void Later(double ms, Action a) { var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => { t.Stop(); a(); }; t.Start(); }

    void Front() { if (testing) return; Activate(); if (GetForegroundWindow() == hwnd) return; Fore(hwnd); Activate(); }
    /// Puts a window in front. Windows only lets the program with the latest input do that, so the front window's
    /// input queue is borrowed for the moment; if that isn't enough, a tap on Alt counts as input of ours.
    public static bool Fore(IntPtr h) {
        for (int i = 0; i < 3; i++) {
            IntPtr front = GetForegroundWindow(); if (front == h) return true; if (i == 2) Keys(0x12);
            uint me = GetCurrentThreadId(), other = GetWindowThreadProcessId(front, IntPtr.Zero); bool tied = other != 0 && other != me && AttachThreadInput(me, other, true);
            BringWindowToTop(h); SetForegroundWindow(h); if (tied) AttachThreadInput(me, other, false);
            for (int k = 0; k < 6 && GetForegroundWindow() != h; k++) Thread.Sleep(10);
        }
        return GetForegroundWindow() == h;
    }
    void Hide() {
        if (!isOpen || closing) return;
        closing = true; closeAt = Glass.Now; assigning = null;
        foreach (var q in new[] { bw, bt, bh }) q.Set(0.30, 1);
        lt.Set(0.26, 1); lh.Set(0.26, 1); ink.Set(0.12, 1); inkList.Set(0.10, 1);
        fadeAt = 0; Home(); LookAtIsland(); ink.To = inkList.To = 0; noteOn.To = 0; lookOn.To = 0; foreach (var q in fan) q.To = 0;
        lt.To = BarY; lh.To = BarH * 0.6; lw.To = BarW / 2 * 0.7; showList.Set(0.14, 1); showList.To = 0; plateOn.To = 0; if (!alarm) Say("closed");
    }
    System.Windows.Threading.DispatcherTimer idle;
    void Gone() {
        Above.Stop(); CompositionTarget.Rendering -= OnFrame; isOpen = closing = listOut = alarm = false; Glass.Close(); base.Hide();
        foreach (var v in views.Values.ToArray()) PutAway(v); now = new List<Entry>();
        // Memory goes back after a good while: right away would make the next opening slow.
        if (idle == null) { idle = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(10) }; idle.Tick += (s, e) => { idle.Stop(); if (!isOpen) { pixels = null; Pictures.Forget(); Glass.Trim(); GC.Collect(); GC.WaitForPendingFinalizers(); try { EmptyWorkingSet(Process.GetCurrentProcess().Handle); } catch { } } }; }
        idle.Stop(); idle.Start();
    }
    /// Once after the start, far outside of the screen: everything is loaded when the shortcut comes.
    public void Rehearse() {
        if (isOpen) return;
        var e = new List<Entry>(); for (int i = 0; i < 12; i++) e.Add(new Entry { Key = "x" + i, Kind = i == 0 ? "card" : i == 1 || i == 5 ? "head" : i == 11 ? "ftile" : i < 8 ? "row" : "tile", Name = "Warm up", Sub = "text", Right = "12:00", Icon = i == 4 ? "app:Microsoft.WindowsCalculator_8wekyb3d8bbwe!App" : "glyph:E721:#5B9BFF:#2E6BF0", Badge = i == 3 ? "net:WhatsApp" : "", Enter = "Open", Tab = "More", Flags = i == 3 ? "pu" : "k", Quick = i == 6 ? "ab" : "" });
        search.Box.Text = "warm"; After("Warm up"); Chips(new List<string[]> { new[] { "a", "Apps" }, new[] { "b", "Files" } }); listOut = true; foreach (var q in new[] { showList, inkList, show, ink, plateOn }) q.Jump(1);
        Fill(e); last = Glass.Now; Tick(); Show(); Later(250, () => {
            if (isOpen) return;     // empty again before it goes, or the window would come back with this picture
            search.Box.Text = ""; After(""); Chips(new List<string[]>()); Fill(new List<Entry>()); foreach (var q in new[] { showList, inkList, show, ink, plateOn }) q.Jump(0); Tick(); Later(80, () => { if (!isOpen) Gone(); });
        });
    }

    /// The outline of a notch, `x` to `r` without its ears.
    static Geometry NotchLine(double x, double r, double b, double rad) {
        var g = new StreamGeometry(); double e = Island.Ear;
        using (var c = g.Open()) {
            c.BeginFigure(new Point(x - e, 0), true, false); c.ArcTo(new Point(x, e), new Size(e, e), 0, false, SweepDirection.Clockwise, true, true); c.LineTo(new Point(x, b - rad), true, true);
            c.ArcTo(new Point(x + rad, b), new Size(rad, rad), 0, false, SweepDirection.Counterclockwise, true, true); c.LineTo(new Point(r - rad, b), true, true); c.ArcTo(new Point(r, b - rad), new Size(rad, rad), 0, false, SweepDirection.Counterclockwise, true, true);
            c.LineTo(new Point(r, e), true, true); c.ArcTo(new Point(r + e, 0), new Size(e, e), 0, false, SweepDirection.Clockwise, true, true);
        }
        g.Freeze(); return g;
    }
    readonly System.Windows.Shapes.Path notchFill = new System.Windows.Shapes.Path { Fill = Brushes.Black, Stroke = UI.Brush(Color.FromArgb(0x30, 255, 255, 255)), StrokeThickness = 0.8, Visibility = Visibility.Collapsed };

    // ---- out of the island and back into it
    static double BarY = 0, BarH = 58, Drop = 0;       // it rests right on the island, like the message bubbles; in a notch the words sit a little lower
    double pl, pt, pr, pb; bool notch, tucked, known; System.Windows.Forms.Screen on; double fadeAt;
    /// The middle of something `half` as wide as it is long, on the island's side of the screen.
    double MidFor(double half) { return Island.Side == "left" ? pl + half : Island.Side == "right" ? pr - half : (pl + pr) / 2; }
    void Take(Island.Shape s) { pl = (s.L - place.L) / scale; pr = (s.R - place.L) / scale; pt = (s.T - place.T) / scale; pb = (s.B - place.T) / scale; }
    void Born() { center.Jump((pl + pr) / 2); bw.Jump((pr - pl) / 2); bh.Jump(pb - pt); bt.Jump(tucked ? -(pb - pt) - 6 : pt); }
    /// The real outline comes a moment later (15 to 40 ms), before anything moves.
    void LookAtIsland() {
        double b = began; Island.Look(x => Dispatcher.BeginInvoke(new Action(() => {
            if (b != began || !isOpen) return; if (closing) { if (Island.Resting(x, on, scale) && !tucked) { Take(x); Home(); } return; }
            if (known || !held) { if (Island.Resting(x, on, scale)) Take(x); return; }
            known = true; if (Island.Tucked(x, scale)) tucked = true; else if (Island.Resting(x, on, scale)) { Take(x); tucked = false; }
            Born(); Settle();
        }), System.Windows.Threading.DispatcherPriority.Send));
    }
    /// To where the island is.
    void Home() { center.To = (pl + pr) / 2; bw.To = (pr - pl) / 2; bh.To = pb - pt; if (!tucked) bt.To = pt; }

    // ---- shapes and motion ------------------------------------------------------
    bool Small { get { return !alarm && !composing && current == "" && search.Box.Text == "" && modes.Count > 0; } }
    void Settle() { bt.To = BarY; bh.To = BarH; Shape(); }
    /// The empty bar: long enough that the island stays covered, also when music makes it longer.
    double SmallW { get { int n = modes.Count; return Island.Side == "center" ? Math.Max(440, Math.Min(BarW, n * (DiscR * 2 + DiscGap) + (pr - pl) + (notch ? 44 : 10))) : Math.Max(440, Math.Min(BarW, pr - pl)); } }
    void Shape() {
        if (closing || !isOpen) return;
        bool s = Small; int n = modes.Count; double full = n * (DiscR * 2 + DiscGap);
        bw.To = s ? SmallW / 2 : alarm ? 210 : BarW / 2; full += notch ? Island.Ear : 0;
        center.To = !s ? MidFor(alarm ? 210 : BarW / 2) : Island.Side == "left" ? pl + SmallW / 2 : Island.Side == "right" ? pr - SmallW / 2 : (pl + pr) / 2 - full / 2;
        for (int i = 0; i < 5; i++) { bool on = s && i < n; fan[i].Set(on ? 0.42 + i * 0.05 : 0.26, on ? 0.70 : 1); fan[i].To = on ? 1 : 0; }
    }
    void Hints() {
        var m = discOver >= 0 && discOver < modes.Count ? modes[discOver] : modes.FirstOrDefault(x => x.Id == current);
        search.Ghost.Text = m == null ? "Search" : m.Name; sign.Text = m == null || discOver >= 0 ? "\uE721" : m.Glyph; corner.Text = discOver >= 0 ? "Ctrl  " + (discOver + 1) : "";
    }
    void After(string t) { after.Text = t == "" ? "" : t.StartsWith("=") ? t : "\u2013  " + t; }
    readonly List<double> beats = new List<double>();
    void OnFrame(object s, EventArgs e) { if (testing) beats.Add(Glass.Now); Above.Again(); Tick(); }
    public static bool Testing { get { return testing; } }
    static readonly bool testing = Environment.GetEnvironmentVariable("FENN_SEARCH_TEST") != null; static int testY;
    static double Clamp(double x) { return x < 0 ? 0 : x > 1 ? 1 : x; }
    static void Move(UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); }
    static void Box(Border b, double x, double y, double w, double h, double r, double o) { Move(b, x, y); b.Width = Math.Max(0, w); b.Height = Math.Max(0, h); b.CornerRadius = new CornerRadius(r); b.Opacity = o; }

    void Tick() {
        double t = Glass.Now, dt = Math.Min(0.034, Math.Max(0, (t - last) / 1000)); last = t;
        // Getting ready (loading, the first picture, the window) takes a moment. The motion starts after it, not during it.
        if (held) { frames++; if (frames < 3 || (!plain && !Glass.Ready && t - began < 400) || (!known && Glass.Works && t - began < 130)) dt = 0; else { held = false; birth = t; dt = 0.008; if (!alarm) Ask(); } }
        bool wait = t - birth < 130 && !closing;     // the round buttons leave the bar once it has landed
        bool fly = tucked && !closing && t - birth < 110;       // the island was tucked away: a pill comes down from the edge and grows on the way, like the bubbles
        foreach (var q in all) if ((!wait || Array.IndexOf(fan, q) < 0) && !(fly && (q == bw || q == bh || q == center)) && !(q == ink && !closing && t - birth < (tucked ? 220 : 110) && search.Box.Text == "" && !alarm)) q.Step(dt);     // the words come once there is room for them
        // Closing: all the way back into the shape of the island, and only there it melts away.
        if (closing && fadeAt == 0) {
            bool there = Math.Abs(bw.X - bw.To) < 1.5 && Math.Abs(bh.X - bh.To) < 0.8 && Math.Abs(center.X - center.To) < 1.5;
            if (there || t - closeAt > 360) { fadeAt = t; if (tucked) { bt.Set(0.30, 1); bt.To = -(pb - pt) - 8; } else { show.Set(0.12, 1); show.To = 0; } }
        }
        if (closing && fadeAt > 0 && (tucked ? bt.X < -(pb - pt) || t - fadeAt > 420 : show.X < 0.03 || t - fadeAt > 220)) { Gone(); return; }
        // The panel follows the bar a moment later, when there is something in it.
        bool some = !closing && !alarm && t - birth > 90 && (now.Count > 0 || none.Text != "");
        if (some != listOut && !closing) { listOut = some; showList.Set(some ? 0.16 : 0.12, 1); showList.To = some ? 1 : 0; inkList.Set(some ? 0.3 : 0.1, 1); inkList.To = some ? 1 : 0; if (some && showList.X < 0.05) { lt.Jump(BarY + 10); lh.Jump(BarH * 0.7); lw.Jump(BarW / 2 * 0.9); } lt.To = some ? BarY + BarH + Gap : BarY + 6; if (!some) lh.To = BarH * 0.7; Heights(); }
        if (closing) listOut = false;

        double mid = center.X + shake.X, bl = mid - bw.X, br = mid + bw.X, top = notch ? Math.Min(0, bt.X) : tucked ? bt.X : Math.Max(0, bt.X), bot = top + Math.Max(8, bh.X), rad = notch ? Math.Max(4, Math.Min((bot - top - Island.Ear) / 2 + 4, 26)) : Math.Min((bot - top) / 2, 29), pm = MidFor(lw.X);
        double ll = pm - lw.X, lr = pm + lw.X, ltop = lt.X, lbot = ltop + Math.Max(10, lh.X), lrad = Math.Min(26, (lbot - ltop) / 2), lshow = Clamp(showList.X), bshow = Clamp(show.X);
        barClip.Rect = new Rect(bl, top, Math.Max(1, br - bl), bot - top); barClip.RadiusX = barClip.RadiusY = rad; panelClip.Rect = new Rect(ll, ltop, Math.Max(1, lr - ll), lbot - ltop); panelClip.RadiusX = panelClip.RadiusY = lrad;
        if (notch) { barClip.Rect = new Rect(bl, top - 40, Math.Max(1, br - bl), bot - top + 40); notchFill.Visibility = plain ? Visibility.Visible : Visibility.Collapsed; if (plain) { notchFill.Data = NotchLine(bl, br, bot, rad); notchFill.Opacity = bshow; } } else notchFill.Visibility = Visibility.Collapsed;
        Box(barFill, bl, top, br - bl, bot - top, rad, notch && plain ? 0.01 : plain ? bshow : 1); if (notch) barFill.CornerRadius = new CornerRadius(0, 0, rad, rad); Box(panelFill, ll, ltop, lr - ll, lbot - ltop, lrad, plain ? lshow : listOut ? 1 : 0);
        var drops = new Sheet[5]; bool onRight = Island.Side == "right";     // the island in the right corner: the buttons go the other way
        for (int i = 0; i < 5; i++) {
            double f = fan[i].X, seen = Clamp(f * 5), way = (DiscR * 2 + DiscGap + (onRight ? modes.Count - 1 - i : i) * (DiscR * 2 + DiscGap) + (notch ? Island.Ear : 0)) * f, x = onRight ? bl + DiscR - way : br - DiscR + way, y = (top + bot) / 2 + Drop, r = DiscR * Math.Min(1, (bot - top) / BarH) * (0.9 + 0.1 * Clamp(f));
            drops[i] = new Sheet { L = x * scale, T = y * scale, Rad = r * scale, Show = f > 0.02 ? bshow : 0 };
            discView[i].Visibility = f > 0.02 && i < modes.Count ? Visibility.Visible : Visibility.Collapsed; Move(discView[i], x - DiscR, y - DiscR);
            discView[i].Children[1].Opacity = Clamp(f * 2 - 0.9) * Clamp(ink.X) * (discOver < 0 || discOver == i ? 1 : 0.6); discView[i].Children[0].Opacity = plain ? seen * bshow : 1;
        }
        if (!plain) Glass.Set(new Sheet { L = bl * scale, T = top * scale, R = br * scale, B = bot * scale, Rad = rad, Show = bshow, Ear = notch ? Island.Ear : 0 }, new Sheet { L = ll * scale, T = ltop * scale, R = lr * scale, B = lbot * scale, Rad = lrad, Show = lshow }, drops);

        // Words don't bounce: they stay where they belong and only fade.
        double m = Clamp(mode.X), n = Clamp(noteOn.X), ik = Clamp(ink.X) * (1 - n), up = (1 - Clamp(ink.X)) * -5 + BarY + Drop, side = MidFor(BarW / 2) - BarW / 2, left = Small || bw.X < BarW / 2 - 1 ? mid - Math.Max(bw.X, 200) : side + shake.X;
        find.Opacity = ik * Clamp(1 - m * 1.8); form.Opacity = ik * Clamp(m * 1.8 - 0.8); find.IsHitTestVisible = m < 0.5; form.IsHitTestVisible = m >= 0.5;
        Move(find, left - m * 14, up); Move(form, side + shake.X + (1 - m) * 14, up); Move(note, mid - BarW / 2, BarY + 19 + Drop); note.Opacity = n * Clamp(ink.X);
        double room = br - left - 56 - 28; search.Width(Math.Max(60, room)); double tw = search.Box.Text == "" ? 0 : UI.Width(search.Box.Text, 21, FontWeights.Normal);
        Canvas.SetLeft(after, 56 + tw + 12); after.Opacity = search.Box.Text == "" || tw + 40 > room ? 0 : 1; after.MaxWidth = Math.Max(0, room - tw - 16); after.TextTrimming = TextTrimming.CharacterEllipsis;
        corner.Opacity = Clamp(corner.Text == "" ? 0 : 1); Canvas.SetLeft(corner, br - left - 76);
        search.Step(dt); if (parts.Count > 0) FormStep(dt);

        double li = Clamp(inkList.X), lk = Clamp(lookOn.X), cy = BarY + BarH + Gap, w0 = PanelW, sx = MidFor(w0 / 2) - w0 / 2;
        chips.Opacity = li * (1 - lk); items.Opacity = li * (1 - lk); none.Opacity = li * (now.Count == 0 ? 1 : 0); items.IsHitTestVisible = lk < 0.5 && listOut;
        chips.Visibility = HasChips ? Visibility.Visible : Visibility.Collapsed; Move(chips, sx + 16, cy + 10); chips.Width = w0 - 32; chipsClip.Rect = new Rect(-4, 0, w0 - 24, 28); foreach (var b in chipViews) Canvas.SetLeft(b, (double)b.Tag - chipX.X);
        double ry = cy + (HasChips ? ChipsH : Pad); Move(items, sx + Pad, ry); items.Width = w0 - Pad * 2; items.Height = Math.Max(0, viewH); Move(none, side, ry + 16);
        itemsClip.Rect = new Rect(0, 0, w0 - Pad * 2, Math.Max(0, viewH));
        Realize(false);
        foreach (var v in views.Values.ToArray()) {
            v.X.Step(dt); v.Y.Step(dt); v.Op.Step(dt); Move(v.Root, v.X.X, v.Y.X - scroll.X); v.Root.Opacity = Clamp(v.Op.X);
            if (v.Gone && v.Op.X < 0.03) PutAway(v); else v.Chosen(!v.Gone && chosen < now.Count && chosen >= 0 && now[chosen] == v.E ? Clamp(plateOn.X) : 0);
        }
        Move(plate, px.X, py.X - scroll.X); plate.Width = Math.Max(0, pw.X); plate.Height = Math.Max(0, ph.X); plate.Opacity = Clamp(plateOn.X);
        look.Opacity = li * lk; Move(look, sx, cy);
    }

    // ---- the panel --------------------------------------------------------------
    bool HasChips { get { return chipViews.Count > 0 && !composing; } }
    double PanelW { get { return now.Count > 0 && now.Any(e => e.Kind == "tile") ? Wide : BarW; } }
    double viewH;
    void Flow() {
        double w = PanelW - Pad * 2, x = 0, y = 0, line = 0;
        foreach (var e in now) {
            int cols = e.Kind == "tile" ? 7 : e.Kind == "ftile" ? 5 : 1; e.W = Math.Floor(w / cols); e.H = e.Kind == "head" ? 34 : e.Kind == "tile" ? 118 : e.Kind == "ftile" ? 122 : e.Kind == "card" ? 84 : 52;
            if (cols == 1 || x + e.W > w + 1) { if (x > 0) { y += line; x = 0; } }
            e.X = x + (cols > 1 ? (w - cols * e.W) / 2 : 0); e.Y = y; line = e.H;
            if (cols == 1) { y += e.H; x = 0; } else x += e.W;
        }
        fullH = y + (x > 0 ? line : 0);
    }
    void Heights() {
        double most = Math.Min(PanelW > BarW ? 470 : 432, (place.B - place.T) / scale - BarY - BarH - Gap - ChipsH - 40); if (most < 160) most = 160;
        viewH = Math.Min(most, fullH); double inner = now.Count == 0 ? 54 : viewH;
        if (looking) { lh.To = lookH; lw.To = BarW / 2; return; }
        if (listOut) { lh.To = (HasChips ? ChipsH : Pad) + inner + Pad; lw.To = PanelW / 2; }
        Scroll(scroll.To);
    }
    void Scroll(double y) { scroll.To = Math.Max(0, Math.Min(y, fullH - viewH)); }
    int At(Point p) { double y = p.Y + scroll.X; for (int i = 0; i < now.Count; i++) { var e = now[i]; if (y >= e.Y && y < e.Y + e.H && p.X >= e.X && p.X < e.X + e.W) return i; } return -1; }
    void Choose(int i, bool follow) {
        if (now.Count == 0 || i < 0 || i >= now.Count || !now[i].Can) { if (now.All(e => !e.Can)) { plateOn.To = 0; chosen = -1; } return; }
        chosen = i; var c = now[i]; bool tile = c.Kind == "tile" || c.Kind == "ftile"; double inset = tile ? 2 : 0;
        double[] to = { c.X + inset, c.Y + inset, c.W - inset * 2, c.H - inset * 2 }; var s = new[] { px, py, pw, ph };
        for (int k = 0; k < 4; k++) if (plateOn.X < 0.05) s[k].Jump(to[k]); else s[k].To = to[k];
        plate.CornerRadius = new CornerRadius(tile ? 18 : 15); plateOn.To = 1;
        if (follow) { double y0 = i == 0 || now.Take(i).All(e => !e.Can) ? 0 : c.Y; if (y0 < scroll.To) Scroll(y0); else if (c.Y + c.H > scroll.To + viewH) Scroll(c.Y + c.H - viewH); }
        if (looking) Look(true);
    }
    /// The next one in a direction: in a grid the nearest one there, in a list the next line.
    void Step(int dx, int dy) {
        if (now.Count == 0) return; if (chosen < 0) { Choose(now.FindIndex(e => e.Can), true); return; }
        var c = now[chosen]; int best = -1; double far = 1e9;
        if (dx != 0) { for (int i = chosen + dx; i >= 0 && i < now.Count; i += dx) if (now[i].Can) { best = i; break; } }
        else for (int i = 0; i < now.Count; i++) { var e = now[i]; if (!e.Can || (dy > 0 ? e.Y <= c.Y + 1 : e.Y >= c.Y - 1)) continue; double d = Math.Abs(e.Y - c.Y) * 10 + Math.Abs(e.X + e.W / 2 - c.X - c.W / 2); if (d < far) { far = d; best = i; } }
        moved = true; if (best >= 0) Choose(best, true); else if (dy < 0) Scroll(0);
    }
    /// To the first thing below the next title, or the one before.
    void Jump(int d) { int i = chosen; for (i += d; i > 0 && i < now.Count; i += d) if (now[i].Kind == "head" && (d > 0 || i < chosen - 1)) break; i = Math.Max(0, Math.Min(now.Count - 1, i)); while (i < now.Count && !now[i].Can) i++; moved = true; if (i < now.Count) Choose(i, true); }

    void Ask() {
        if (!isOpen || closing || held || alarm) return;
        if (composing) { FormAsk(); return; }
        Say("q|" + ++asked + "|" + current + "|" + E64(filter) + "|" + E64(search.Box.Text));
    }
    void Rows(List<string[]> t) {
        var e = new List<Entry>();
        foreach (var f in t) if (f.Length >= 11) e.Add(new Entry { Key = f[0], Kind = f[1], Name = f[2], Sub = f[3], Right = f[4], Icon = f[5], Badge = f[6], Enter = f[7], Tab = f[8], Flags = f[9], Quick = f[10] });
        Fill(e);
    }
    void Fill(List<Entry> e) {
        // The same question answered further (files come a moment later): what you chose stays chosen.
        string keep = moved && chosen >= 0 && chosen < now.Count ? now[chosen].Key : null; double oldW = PanelW;
        var keys = new HashSet<string>(e.Select(x => x.Key)); foreach (var v in views.Values) if (!v.Gone && !keys.Contains(v.E.Key)) { v.Gone = true; v.Op.To = 0; v.Op.Set(0.12, 1); }
        now = e; Flow(); if (keep == null) scroll.To = 0; if (looking && (keep == null || !keys.Contains(keep))) Look(false);
        Heights(); Realize(true); int i = keep == null ? -1 : e.FindIndex(x => x.Key == keep); if (i < 0) i = e.FindIndex(x => x.Can);
        chosen = i; if (i >= 0) Choose(i, keep != null); else plateOn.To = 0;
    }
    /// Makes what is in sight (and a little more on each side); the rest comes when you scroll to it.
    void Realize(bool changed) {
        double y0 = Math.Min(scroll.X, scroll.To) - 60, y1 = Math.Max(scroll.X, scroll.To) + Math.Max(viewH, 60) + 60;
        if (!changed && y0 == seen0 && y1 == seen1) return; seen0 = y0; seen1 = y1;
        var sight = new HashSet<Entry>();
        foreach (var e in now) {
            if (e.Y + e.H < y0) continue; if (e.Y > y1) break; sight.Add(e);
            ItemView v; bool fresh = !views.TryGetValue(e.Key, out v); if (!fresh && v.E == e && !v.Gone) continue;
            if (fresh) { v = spare.Count > 0 ? spare.Pop() : new ItemView(); views[e.Key] = v; if (v.Root.Parent == null) items.Children.Add(v.Root); v.Root.Visibility = Visibility.Visible; }
            bool back = v.Gone, turned = !fresh && v.E.Kind != e.Kind; v.Gone = false; v.Update(e);
            if (fresh || turned || back && v.Op.X < 0.2 || Math.Abs(v.Y.X - e.Y) > viewH + 120) { v.X.Jump(e.X); v.Y.Jump(e.Y + (changed ? 7 : 0)); v.Op.Jump(changed ? 0 : 1); }
            v.X.To = e.X; v.Y.To = e.Y; v.Op.Set(0.22, 1); v.Op.To = 1;
        }
        foreach (var v in views.Values.ToArray()) if (!v.Gone && !sight.Contains(v.E)) PutAway(v);
    }
    double seen0 = -1, seen1 = -1; readonly Stack<ItemView> spare = new Stack<ItemView>();
    void PutAway(ItemView v) { if (v == assigning) assigning = null; views.Remove(v.E.Key); v.Root.Visibility = Visibility.Collapsed; v.Gone = false; if (spare.Count < 60) spare.Push(v); else items.Children.Remove(v.Root); }

    void Chips(List<string[]> t) {
        string was = string.Join("\x1e", chipKeys), next = string.Join("\x1e", t.Select(f => f[0])); if (was == next) { Paint(); return; }
        chips.Children.Clear(); chipViews.Clear(); chipKeys.Clear(); double x = 0; chipX.Jump(0);
        foreach (var f in t) {
            string key = f[0]; var b = new Border { CornerRadius = new CornerRadius(14), Height = 28, Padding = new Thickness(13, 0, 13, 0), Cursor = Cursors.Hand, Child = UI.Text(f[1], 12.5, FontWeights.SemiBold, Colors.White) };
            ((TextBlock)b.Child).VerticalAlignment = VerticalAlignment.Center; b.Measure(new Size(300, 40)); b.MouseLeftButtonUp += (o, e) => { e.Handled = true; Pick(filter == key ? "" : key); };
            b.Tag = x; UI.Put(chips, b, x, 0); x += b.DesiredSize.Width + 7; chipViews.Add(b); chipKeys.Add(key);
        }
        chipsW = x; Paint(); Heights();
    }
    void ChipScroll(double x) { chipX.To = Math.Max(0, Math.Min(x, chipsW - (PanelW - 32))); }
    void Paint() { for (int i = 0; i < chipViews.Count; i++) { bool on = chipKeys[i] == filter; chipViews[i].Background = UI.Brush(Color.FromArgb((byte)(on ? 0xE6 : 0x24), 255, 255, 255)); ((TextBlock)chipViews[i].Child).Foreground = UI.Brush(on ? Color.FromRgb(20, 20, 24) : Colors.White); } }
    void Pick(string key) { filter = key; moved = false; Paint(); int i = chipKeys.IndexOf(key); if (i >= 0) { double x = (double)chipViews[i].Tag; if (x < chipX.To || x + chipViews[i].DesiredSize.Width > chipX.To + PanelW - 32) ChipScroll(x - 40); } Ask(); Keyboard.Focus(search.Box); }

    void Into(string id) {
        if (composing) Leave(); if (looking) Look(false);
        current = id; filter = ""; moved = false; none.Text = ""; discOver = -1; search.Box.Text = ""; Hints(); Shape(); Ask(); Keyboard.Focus(search.Box);
    }

    // ---- a look into a file -------------------------------------------------------
    double lookH = 300; string lookAt;
    static readonly HashSet<string> plainText = new HashSet<string>((".txt .md .log .csv .json .xml .yml .yaml .toml .ini .cfg .py .js .ts .tsx .jsx .css .html .htm .c .h .cpp .hpp .cs .java .go .rs .rb .php .sh .ps1 .bat .cmd .sql .lua .kt .swift .hlsl .glsl .srt .tex .gitignore .env .conf .reg .vbs").Split(' '));
    static readonly HashSet<string> shown = new HashSet<string>(".jpg .jpeg .png .gif .webp .heic .bmp .svg .psd .mp4 .mkv .mov .avi .webm .pdf".Split(' '));     // the others only have an icon
    void Look(bool on) {
        looking = on; lookOn.To = on ? 1 : 0; if (!on) { Heights(); return; }
        var e = now[chosen]; string path = e.Key.Substring(e.Key.IndexOf(':') + 1); lookAt = path; lookName.Text = e.Name; lookSub.Text = e.Sub; lookPic.Fill = null; lookText.Text = "";
        Action<double, double> fit = (w, h) => { lookH = h + 78; Move(lookPic, (BarW - w) / 2, 18); lookPic.Width = w; lookPic.Height = h; lookPic.RadiusX = lookPic.RadiusY = 10; lookName.Width = lookSub.Width = BarW - 40; Move(lookName, 20, h + 28); Move(lookSub, 20, h + 48); if (looking) Heights(); };
        if (plainText.Contains(Path.GetExtension(path).ToLowerInvariant())) try {
            using (var r = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))) { var c = new char[6000]; int k = r.ReadBlock(c, 0, c.Length); string t = new string(c, 0, k); if (t.IndexOf('\0') < 0) { lookText.Text = string.Join("\n", t.Replace("\r", "").Replace("\t", "    ").Split('\n').Take(24)); lookText.Width = BarW - 48; lookText.Height = 380; lookText.LineHeight = 15.8; lookText.ClipToBounds = true; Move(lookText, 24, 20); fit(BarW - 48, 380); return; } }
        } catch { }
        fit(200, 200);
        Pictures.Get("file:" + path, 1024, b => { if (b == null || lookAt != path) return; double k = Math.Min(1, Math.Min((BarW - 48) / b.PixelWidth, 380.0 / b.PixelHeight)); if (b.PixelWidth == b.PixelHeight && !shown.Contains(Path.GetExtension(path).ToLowerInvariant())) k = 150.0 / b.PixelWidth; lookPic.Fill = new ImageBrush(b); RenderOptions.SetBitmapScalingMode(lookPic, BitmapScalingMode.HighQuality); fit(b.PixelWidth * k, b.PixelHeight * k); });
    }
    Point press; bool dragging;
    void Drag(Point p) {
        if (dragging || Math.Abs(p.X - press.X) + Math.Abs(p.Y - press.Y) < 9) return; int i = At(press); if (i < 0 || !now[i].Has('f')) return;
        string path = now[i].Key.Substring(now[i].Key.IndexOf(':') + 1); dragging = true;
        try { var d = new DataObject(); var l = new System.Collections.Specialized.StringCollection(); l.Add(path); d.SetFileDropList(l); if (DragDrop.DoDragDrop(this, d, DragDropEffects.Copy | DragDropEffects.Link) != DragDropEffects.None) Hide(); } catch { } finally { dragging = false; }
    }

    // ---- an action with things to fill in ------------------------------------------
    void Form(string id, string icon, List<string[]> spec) {
        if (!isOpen || closing) return; if (looking) Look(false);
        formId = id; composing = true; mode.To = 1; foreach (var p in parts) { form.Children.Remove(p.Word); if (p.Box != null) { form.Children.Remove(p.Cap); form.Children.Remove(p.Box.Root); } } parts.Clear();
        formSign.Children.Clear(); formSign.Children.Add(Small28(icon));
        foreach (var f in spec) {
            var p = new Part { Kind = f[0] == "w" ? "" : f[2], Hint = f[1] };
            if (f[0] == "w") { p.Word = UI.Text(f[1], 20, FontWeights.Normal, Colors.White); p.Word.FontFamily = UI.Big; form.Children.Add(p.Word); }
            else {
                p.Box = new Field(20, FontWeights.Normal, f[2] == "who" ? Colors.White : UI.Hex("#6DB8FF"), f[1]); p.Box.Box.Height = 28; p.Cap = new Border { CornerRadius = new CornerRadius(10), Height = 34, Background = UI.Brush(f[2] == "who" ? Color.FromArgb(0x22, 255, 255, 255) : Color.FromArgb(0x24, 0x6D, 0xB8, 0xFF)) };
                form.Children.Add(p.Cap); form.Children.Add(p.Box.Root); p.Box.Box.Text = f[3]; p.Key = f[4]; p.W = new Spring(80, 0.2, 1); var me = p; string mine = f[3];
                p.Box.Box.TextChanged += (s, e) => { if (me.Key != "" && me.Box.Box.Text != mine) me.Key = ""; mine = me.Box.Box.Text; Fit(); moved = false; Ask(); };
                p.Box.Box.GotKeyboardFocus += (s, e) => Ask(); p.Take = v => mine = v;
            }
            parts.Add(p);
        }
        Fit(); foreach (var p in parts) if (p.W != null) p.W.Jump(p.W.To); chipX.Jump(0); Shape(); Fill(new List<Entry>()); none.Text = ""; Next(-1);
    }
    static UIElement Small28(string icon) {
        if (icon.StartsWith("net:")) return Icons.Badge(icon.Substring(4), 28);
        var f = icon.Split(':'); var g = new Grid(); if (f.Length < 4) return g;
        g.Children.Add(new Rectangle { RadiusX = 7.5, RadiusY = 7.5, Fill = new LinearGradientBrush(UI.Hex(f[2]), UI.Hex(f[3]), 90) }); var t = UI.Text(((char)Convert.ToInt32(f[1], 16)).ToString(), 14.5, FontWeights.Normal, Colors.White); t.FontFamily = UI.Glyphs; t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(t); return g;
    }
    void Fit() {
        double words = 0, wide = 0; var boxes = parts.Where(p => p.Box != null).ToList(); foreach (var p in parts) words += p.Word != null ? UI.Width(p.Hint, 20, FontWeights.Normal) + 9 : 9;
        double room = BarW - 58 - 22 - words; var w = boxes.Select(p => Math.Max(UI.Width(p.Hint, 20, FontWeights.Normal), UI.Width(p.Box.Box.Text, 20, FontWeights.Normal)) + 26).ToArray(); wide = w.Sum();
        // Too much for one line: the longest gives way first.
        while (wide > room) { int i = Array.IndexOf(w, w.Max()); double less = Math.Min(wide - room, Math.Max(4, w[i] - 90)); if (w[i] <= 92) break; w[i] -= less; wide = w.Sum(); }
        for (int i = 0; i < w.Length; i++) { boxes[i].W.To = w[i]; boxes[i].Box.Width(w[i] - 22); }
    }
    void FormStep(double dt) {
        double x = 58;
        foreach (var p in parts) {
            if (p.Word != null) { Move(p.Word, x, 15); x += UI.Width(p.Hint, 20, FontWeights.Normal) + 9; }
            else { p.W.Step(dt); Move(p.Cap, x, 12); p.Cap.Width = Math.Max(0, p.W.X); Move(p.Box.Root, x + 11, 15); p.Box.Step(dt); x += p.W.X + 9; }
        }
    }
    List<Part> Boxes { get { return parts.Where(p => p.Box != null).ToList(); } }
    int Which { get { return Boxes.FindIndex(p => p.Box.Box.IsKeyboardFocused); } }
    /// To the next field that is still empty (or, with none empty, the last one).
    void Next(int from) { var b = Boxes; int i = b.FindIndex(from + 1, p => p.Box.Box.Text.Trim() == ""); if (i < 0) i = b.FindIndex(p => p.Box.Box.Text.Trim() == "" || p.Kind == "who" && p.Key == ""); if (i < 0) i = from < 0 ? 0 : b.Count - 1; Keyboard.Focus(b[i].Box.Box); b[i].Box.Box.CaretIndex = b[i].Box.Box.Text.Length; testWhich = i; Ask(); }
    int testWhich;
    void FormAsk() { int i = testing && Which < 0 ? testWhich : Which; if (i < 0) return; Say("fq|" + ++asked + "|" + formId + "|" + i + "|" + E64(string.Join("\x1f", Boxes.Select(p => p.Box.Box.Text))) + "|" + E64(string.Join("\x1f", Boxes.Select(p => p.Key)))); }
    void Leave() { composing = false; formId = ""; mode.To = 0; Fill(new List<Entry>()); Shape(); Keyboard.Focus(search.Box); search.Box.CaretIndex = search.Box.Text.Length; }
    void Run() { sending = true; Say("run|" + formId + "|" + E64(string.Join("\x1f", Boxes.Select(p => p.Box.Box.Text))) + "|" + E64(string.Join("\x1f", Boxes.Select(p => p.Key)))); double b = birth; Later(400, () => { if (birth == b && sending && noteOn.To == 0) Note("wait", "One moment\u2026", 0); }); }
    void Note(string how, string text, int ms) {
        if (!isOpen || alarm) return; note.Text = text; noteOn.To = 1; sending = how != "no" || sending; double b = birth; if (how == "wait") return;
        Later(ms, () => { if (birth != b || !isOpen || note.Text != text) return; sending = false; if (how == "ok") Hide(); else { noteOn.To = 0; Front(); if (composing) Next(-1); else Keyboard.Focus(search.Box); } });     // what you wrote stays
    }
    void Nudge() { shake.V = 420; }

    // ---- quick keys ---------------------------------------------------------------
    public void Assign(ItemView v) { assigning = v; letters = ""; v.Asking(""); }
    void OnText(object s, TextCompositionEventArgs e) {
        if (assigning == null) return; e.Handled = true; letters += new string(e.Text.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        if (letters.Length < 2) { assigning.Asking(letters); return; }
        Say("quick|" + E64(assigning.E.Key) + "|" + letters.Substring(0, 2)); assigning = null;
    }

    // ---- keys -----------------------------------------------------------------------
    void Go(string how) {
        if (!composing && how != "copy" && answered < asked && search.Box.Text != "") { goWhenAnswered = how; return; }     // you were faster than the search
        if (chosen < 0 || chosen >= now.Count) { if (composing) { GoForm(null); return; } Nudge(); return; }
        if (composing) { GoForm(now[chosen]); return; }
        Say("go|" + E64(now[chosen].Key) + "|" + how + "|" + E64(search.Box.Text));
    }
    void GoForm(Entry e) {
        var b = Boxes; int i = testing && Which < 0 ? testWhich : Which; if (i < 0) i = 0;
        if (e != null && e.Key.StartsWith("take:")) { var p = b[i]; p.Take(e.Name); p.Box.Box.Text = e.Name; p.Key = e.Key.Substring(5); if (e.Badge.StartsWith("net:") && formId == "message") { formSign.Children.Clear(); formSign.Children.Add(Icons.Badge(e.Badge.Substring(4), 28)); } moved = false; Next(i); return; }
        if (e != null && e.Key.StartsWith("fill:")) { b[i].Box.Box.Text = e.Name; b[i].Box.Box.CaretIndex = e.Name.Length; return; }
        if (b.Any(p => p.Kind != "maybe" && (p.Box.Box.Text.Trim() == "" || p.Kind == "who" && p.Key == ""))) { if (b[i].Box.Box.Text.Trim() == "") Nudge(); Next(i); return; }
        Run();
    }
    void OnKey(object s, KeyEventArgs e) {
        var k = e.Key == Key.System ? e.SystemKey : e.Key; if (e.Key == Key.ImeProcessed) return;
        if (alarm) { Hide(); e.Handled = true; return; }
        if (assigning != null) { if (k == Key.Escape || k == Key.Back) { if (k == Key.Back) Say("quick|" + E64(assigning.E.Key) + "|"); assigning.QuickText(assigning.E.Quick != "" ? assigning.E.Quick : "Add quick keys", assigning.E.Quick != ""); assigning = null; e.Handled = true; } return; }
        if (sending && k == Key.Escape) { Hide(); e.Handled = true; return; }       // it goes on without the bar
        if (closing || sending) { e.Handled = true; return; }
        e.Handled = Press(k, (Keyboard.Modifiers & ModifierKeys.Control) != 0, (Keyboard.Modifiers & ModifierKeys.Shift) != 0);
    }
    bool Press(Key k, bool ctrl, bool shift) {
        bool grid = moved && chosen >= 0 && chosen < now.Count && (now[chosen].Kind == "tile" || now[chosen].Kind == "ftile"), end = search.Box.CaretIndex == search.Box.Text.Length && search.Box.SelectionLength == 0;
        switch (k) {
            case Key.Escape: if (looking) Look(false); else if (composing) { Leave(); Ask(); } else if (search.Box.Text != "") search.Box.Text = ""; else if (current != "") Into(""); else Hide(); return true;
            case Key.Down: if (ctrl) Jump(1); else if (!moved && chosen >= 0 && chosen < now.Count && (now[chosen].Kind == "tile" || now[chosen].Kind == "ftile")) { moved = true; Choose(chosen, true); } else Step(0, 1); return true;
            case Key.Up:
                if (ctrl) { Jump(-1); return true; }
                if (!composing && !looking && past.Count > 0 && (search.Box.Text == "" && now.Count == 0 || pastAt >= 0 && !moved)) { if (pastAt < past.Count - 1) { int at = pastAt + 1; search.Box.Text = past[at]; pastAt = at; search.Box.SelectAll(); } return true; }
                Step(0, -1); return true;
            case Key.PageDown: for (int i = 0; i < 5; i++) Step(0, 1); return true;
            case Key.PageUp: for (int i = 0; i < 5; i++) Step(0, -1); return true;
            case Key.Right: if (grid) { Step(1, 0); return true; } if (!composing && end && !shift && HasChips) { int i = chipKeys.IndexOf(filter); if (i < chipKeys.Count - 1) Pick(chipKeys[i + 1]); return true; } return false;
            case Key.Left: if (grid) { Step(-1, 0); return true; } if (!composing && end && filter != "" && !shift) { int i = chipKeys.IndexOf(filter); Pick(i > 0 ? chipKeys[i - 1] : ""); return true; } return false;
            case Key.Space: if (looking) { Look(false); return true; } if (moved && !composing && chosen >= 0 && chosen < now.Count && now[chosen].Has('f')) { Look(true); return true; } return false;
            case Key.Enter: Go(ctrl ? "ctrl" : shift ? "shift" : "enter"); return true;
            case Key.Tab:
                if (composing) { var b = Boxes; int i = (Which + (shift ? b.Count - 1 : 1)) % b.Count; Keyboard.Focus(b[i].Box.Box); b[i].Box.Box.SelectAll(); }
                else if (chosen >= 0 && chosen < now.Count && now[chosen].Tab != "") Say("tab|" + E64(now[chosen].Key)); else Nudge();
                return true;
            case Key.Back:
                if (composing) { int i = Which; if (i >= 0 && Boxes[i].Box.Box.Text == "") { if (i == 0) { Leave(); Ask(); } else Keyboard.Focus(Boxes[i - 1].Box.Box); return true; } return false; }
                if (search.Box.Text == "") { if (filter != "") Pick(""); else if (current != "") Into(""); return true; }
                return false;
            case Key.C: if (ctrl && !composing && search.Box.SelectionLength == 0 && chosen >= 0) { Go("copy"); return true; } return false;
            case Key.B: if (ctrl && !composing && search.Box.Text.Trim() != "") { Say("web|" + E64(search.Box.Text)); return true; } return false;
            case Key.Delete: if (moved && !composing && chosen >= 0 && end) { Go("delete"); return true; } return false;
        }
        if (ctrl && k >= Key.D1 && k <= Key.D5) { int i = k - Key.D1; if (i < modes.Count) Into(current == modes[i].Id ? "" : modes[i].Id); return true; }
        if (ctrl && k == Key.D0) { Into(""); return true; }
        return false;
    }

    // ---- used by the tests only: keys, and pictures of the window without anything on the screen
    void Test(string[] f) {
        switch (f[0]) {
            case "keys": foreach (var k in f[1].Split(',')) { if (k.StartsWith("text:")) { var b = composing ? Boxes[testing && Which < 0 ? testWhich : Which].Box.Box : search.Box; b.Text = D64(k.Substring(5)); b.CaretIndex = b.Text.Length; } else { bool c = k.StartsWith("ctrl+"), sh = k.StartsWith("shift+"); Press((Key)Enum.Parse(typeof(Key), k.Substring(k.IndexOf('+') + 1)), c, sh); } } break;
            case "at": testY = int.Parse(f[1]); break;
            case "state": Say("state|" + string.Join("|", new[] { isOpen + "", current, search.Box.Text, now.Count + "", chosen < 0 || chosen >= now.Count ? "" : now[chosen].Name, composing + "", formId, filter, looking + "", after.Text, lh.X.ToString("0"), views.Count + "", viewH.ToString("0"), fullH.ToString("0"), Process.GetCurrentProcess().PrivateMemorySize64 / 1048576 + "", noteOn.To > 0 ? note.Text : "", (GetForegroundWindow() == hwnd) + "" }.Select(E64))); break;
            case "beats": Say("beats|" + string.Join(",", beats.Select(b => (b - began).ToString("0")))); beats.Clear(); break;
            case "over": discOver = int.Parse(f[1]); Hints(); break;
            case "assign": { ItemView v; if (views.TryGetValue(D64(f[1]), out v)) { Assign(v); letters = f[2]; Say("quick|" + f[1] + "|" + letters); assigning = null; } break; }
            case "overlap": Say("overlap|" + views.Values.Where(v => v.Op.X > 0.05).GroupBy(v => Math.Round(v.X.X / 20) + ":" + Math.Round(v.Y.X / 20)).Count(g => g.Count() > 1)); break;
        }
    }
}

static class Program {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread]
    static void Main(string[] args) {
        SetProcessDPIAware();
        Bar.Out = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
        Glass.Failed = m => Bar.Say("error|" + m);
        AppDomain.CurrentDomain.UnhandledException += (s, e) => Bar.Say("error|" + e.ExceptionObject.ToString().Replace('\n', ' ').Replace('\r', ' '));
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (s, e) => { Bar.Say("error|" + e.Exception.ToString().Replace('\n', ' ').Replace('\r', ' ')); e.Handled = true; };
        Glass.Init(args.Length > 0 ? args[0] : AppDomain.CurrentDomain.BaseDirectory);
        var w = new Bar(); new WindowInteropHelper(w).EnsureHandle();
        app.Dispatcher.BeginInvoke(new Action(w.Rehearse), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        new Thread(() => {
            var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false)); string line;
            while ((line = input.ReadLine()) != null) { string l = line.Trim(); if (l != "") app.Dispatcher.BeginInvoke(new Action(() => w.Got(l))); }
            Environment.Exit(0);
        }) { IsBackground = true }.Start();
        Bar.Say("ready");
        app.Run();
    }
}
}

