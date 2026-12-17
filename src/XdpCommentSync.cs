using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// 将注释实时同步到正在运行的 XDPPro “软元件注释/使用情况”窗口。
// 只做界面级同步；工程文件本身由主程序写入。
static class Program
{
    const uint WM_SETTEXT = 0x000C;
    const uint WM_KEYDOWN = 0x0100;
    const uint WM_KEYUP = 0x0101;
    const uint WM_LBUTTONDOWN = 0x0201;
    const uint WM_LBUTTONUP = 0x0202;
    const int VK_RETURN = 0x0D;
    const uint CWP_SKIPINVISIBLE = 0x0001;
    const uint CWP_SKIPDISABLED = 0x0002;
    const uint CWP_SKIPTRANSPARENT = 0x0004;
    const int SW_RESTORE = 9;

    delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    struct GUITHREADINFO
    {
        public int cbSize;
        public uint flags;
        public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret;
        public RECT rcCaret;
    }

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT Point);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr hWnd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, string lParam);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
    [DllImport("user32.dll")] static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    static int Main(string[] args)
    {
        try { SetProcessDPIAware(); } catch { }
        string project = null, address = null, valueFile = null, batchFile = null;
        IntPtr main = IntPtr.Zero;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--project" && i + 1 < args.Length) project = args[++i];
            else if (args[i] == "--address" && i + 1 < args.Length) address = args[++i];
            else if (args[i] == "--value-file" && i + 1 < args.Length) valueFile = args[++i];
            else if (args[i] == "--batch-file" && i + 1 < args.Length) batchFile = args[++i];
            else if (args[i] == "--main" && i + 1 < args.Length) { long h; long.TryParse(args[++i], out h); main = new IntPtr(h); }
        }
        if (main == IntPtr.Zero) main = FindMainWindow(project);
        if (main == IntPtr.Zero)
        {
            Console.WriteLine("NO_XDPPRO");
            return 2;
        }
        if (!string.IsNullOrEmpty(batchFile)) return RunBatch(main, project, batchFile);
        if (string.IsNullOrEmpty(address) || string.IsNullOrEmpty(valueFile))
        {
            Console.WriteLine("BAD_ARGS");
            return 6;
        }
        string value;
        try { value = File.Exists(valueFile) ? File.ReadAllText(valueFile, Encoding.UTF8) : ""; }
        catch (Exception ex) { Console.WriteLine("READ_VALUE_FAILED: " + ex.Message); return 6; }
        IntPtr comment = FindCommentWindow(main, project);
        if (comment == IntPtr.Zero)
        {
            Console.WriteLine("NO_COMMENT_WINDOW");
            return 3;
        }
        IntPtr previous = GetForegroundWindow();
        bool changedForeground = false;
        try
        {
            if (GetForegroundWindow() != main)
            {
                ForceForeground(main);
                changedForeground = GetForegroundWindow() == main;
            }
            string error;
            if (!TrySetComment(main, comment, address, value, out error))
            {
                Console.WriteLine(error);
                return 5;
            }
            Console.WriteLine("OK");
            return 0;
        }
        finally
        {
            if (changedForeground && previous != IntPtr.Zero && IsWindow(previous))
            {
                Thread.Sleep(50);
                SetForegroundWindow(previous);
            }
        }
    }

    static int RunBatch(IntPtr main, string project, string batchFile)
    {
        var entries = new List<KeyValuePair<string, string>>();
        try
        {
            if (!File.Exists(batchFile)) { Console.WriteLine("MISSING_BATCH_FILE"); return 6; }
            foreach (string raw in File.ReadAllLines(batchFile, Encoding.UTF8))
            {
                if (raw.Length == 0) continue;
                int tab = raw.IndexOf('\t');
                if (tab <= 0) continue;
                string addr = raw.Substring(0, tab).Trim();
                string encoded = raw.Substring(tab + 1).Trim();
                if (addr.Length == 0) continue;
                string val = Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
                entries.Add(new KeyValuePair<string, string>(addr, val));
            }
        }
        catch (Exception ex) { Console.WriteLine("READ_BATCH_FAILED: " + ex.Message); return 6; }
        if (entries.Count == 0) { Console.WriteLine("EMPTY_BATCH"); return 6; }
        IntPtr comment = FindCommentWindow(main, project);
        if (comment == IntPtr.Zero) { Console.WriteLine("NO_COMMENT_WINDOW"); return 3; }
        IntPtr previous = GetForegroundWindow();
        bool changedForeground = false;
        try
        {
            if (GetForegroundWindow() != main)
            {
                ForceForeground(main);
                changedForeground = GetForegroundWindow() == main;
            }
            var errors = new List<string>();
            foreach (var kv in entries)
            {
                string error;
                if (!TrySetComment(main, comment, kv.Key, kv.Value, out error)) errors.Add(kv.Key + ":" + error);
            }
            if (errors.Count == 0) { Console.WriteLine("OK " + entries.Count); return 0; }
            Console.WriteLine("PARTIAL " + (entries.Count - errors.Count) + "/" + entries.Count + " " + string.Join("; ", errors.ToArray()));
            return 5;
        }
        catch (Exception ex) { Console.WriteLine("BATCH_FAILED: " + ex.Message); return 5; }
        finally
        {
            if (changedForeground && previous != IntPtr.Zero && IsWindow(previous))
            {
                Thread.Sleep(50);
                SetForegroundWindow(previous);
            }
        }
    }

    static void ForceForeground(IntPtr hwnd)
    {
        ShowWindow(hwnd, SW_RESTORE);
        // Allow SetForegroundWindow across the foreground lock.
        keybd_event(0x12, 0, 0, UIntPtr.Zero);
        keybd_event(0x12, 0, 2, UIntPtr.Zero);
        if (SetForegroundWindow(hwnd)) { Thread.Sleep(120); return; }
        IntPtr fg = GetForegroundWindow();
        uint unused;
        uint cur = GetCurrentThreadId();
        uint fgThread = fg != IntPtr.Zero ? GetWindowThreadProcessId(fg, out unused) : 0;
        uint targetThread = GetWindowThreadProcessId(hwnd, out unused);
        if (fgThread != 0) AttachThreadInput(cur, fgThread, true);
        if (targetThread != 0) AttachThreadInput(cur, targetThread, true);
        BringWindowToTop(hwnd);
        SetForegroundWindow(hwnd);
        if (targetThread != 0) AttachThreadInput(cur, targetThread, false);
        if (fgThread != 0) AttachThreadInput(cur, fgThread, false);
        Thread.Sleep(150);
    }

    static string TextOf(IntPtr h)
    {
        int n = GetWindowTextLength(h);
        var b = new StringBuilder(n + 2);
        GetWindowText(h, b, b.Capacity);
        return b.ToString();
    }

    static string ClassOf(IntPtr h)
    {
        var b = new StringBuilder(256);
        GetClassName(h, b, b.Capacity);
        return b.ToString();
    }

    static RECT RectOf(IntPtr h) { RECT r; GetWindowRect(h, out r); return r; }

    static Rectangle ToRectangle(RECT r) { return new Rectangle(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top); }

    static List<IntPtr> Descendants(IntPtr parent)
    {
        var list = new List<IntPtr>();
        EnumChildWindows(parent, (h, l) => { list.Add(h); return true; }, IntPtr.Zero);
        return list;
    }

    static IntPtr FindMainWindow(string project)
    {
        IntPtr found = IntPtr.Zero;
        string wanted = string.IsNullOrEmpty(project) ? "" : project.Replace('/', '\\');
        EnumWindows((h, l) =>
        {
            if (!IsWindowVisible(h)) return true;
            string t = TextOf(h);
            if (t.IndexOf("信捷PLC编程工具软件", StringComparison.OrdinalIgnoreCase) < 0) return true;
            if (wanted.Length == 0 || t.IndexOf(wanted, StringComparison.OrdinalIgnoreCase) >= 0) { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    static IntPtr FindCommentWindow(IntPtr main, string project)
    {
        string baseName = string.IsNullOrEmpty(project) ? "" : Path.GetFileNameWithoutExtension(project);
        foreach (var h in Descendants(main))
        {
            if (!IsWindowVisible(h)) continue;
            string t = TextOf(h);
            if (t.IndexOf("软元件注释", StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (baseName.Length > 0 && t.IndexOf(baseName, StringComparison.OrdinalIgnoreCase) < 0) continue;
            return h;
        }
        return IntPtr.Zero;
    }

    static bool IsTopStrip(IntPtr h, RECT comment)
    {
        RECT r = RectOf(h);
        return r.Top >= comment.Top - 4 && r.Top <= comment.Top + 90 && r.Left >= comment.Left - 4 && r.Left <= comment.Left + 320;
    }

    static IntPtr FindSearchCombo(IntPtr comment)
    {
        RECT cr = RectOf(comment);
        IntPtr best = IntPtr.Zero;
        int bestTop = int.MaxValue;
        foreach (var h in Descendants(comment))
        {
            if (!IsWindowVisible(h)) continue;
            if (ClassOf(h).IndexOf("COMBOBOX", StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (!IsTopStrip(h, cr)) continue;
            RECT r = RectOf(h);
            if (r.Top < bestTop) { best = h; bestTop = r.Top; }
        }
        return best;
    }

    static IntPtr FindSearchEdit(IntPtr comment)
    {
        RECT cr = RectOf(comment);
        foreach (var h in Descendants(comment))
        {
            if (!IsWindowVisible(h)) continue;
            if (ClassOf(h).IndexOf("EDIT", StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (!IsTopStrip(h, cr)) continue;
            return h;
        }
        return IntPtr.Zero;
    }

    static IntPtr MakeLParam(int x, int y) { return new IntPtr((y << 16) | (x & 0xFFFF)); }

    static void Click(IntPtr h)
    {
        RECT r = RectOf(h);
        POINT p = new POINT { X = (r.Left + r.Right) / 2, Y = (r.Top + r.Bottom) / 2 };
        ScreenToClient(h, ref p);
        IntPtr lp = MakeLParam(p.X, p.Y);
        SendMessage(h, WM_LBUTTONDOWN, new IntPtr(1), lp);
        SendMessage(h, WM_LBUTTONUP, IntPtr.Zero, lp);
    }

    static bool TrySetComment(IntPtr main, IntPtr comment, string address, string value, out string error)
    {
        error = "";
        IntPtr combo = FindSearchCombo(comment);
        if (combo == IntPtr.Zero) { error = "NO_SEARCH_BOX"; return false; }
        Click(combo);
        IntPtr edit = IntPtr.Zero;
        for (int i = 0; i < 60; i++)
        {
            edit = FindSearchEdit(comment);
            if (edit != IntPtr.Zero) break;
            Thread.Sleep(50);
        }
        if (edit == IntPtr.Zero) { error = "NO_SEARCH_EDITOR"; return false; }
        SendMessage(edit, WM_SETTEXT, IntPtr.Zero, address);
        PostMessage(edit, WM_KEYDOWN, new IntPtr(VK_RETURN), IntPtr.Zero);
        PostMessage(edit, WM_KEYUP, new IntPtr(VK_RETURN), IntPtr.Zero);
        Thread.Sleep(700);
        RECT cr = RectOf(comment);
        int bandTop, bandBottom;
        if (!FindSelectionBand(cr, out bandTop, out bandBottom))
        {
            error = "ADDRESS_NOT_FOUND";
            return false;
        }
        int screenX = cr.Left + (cr.Right - cr.Left) * 3 / 4;
        int screenY = (bandTop + bandBottom) / 2;
        IntPtr grid = WindowFromPoint(new POINT { X = screenX, Y = screenY });
        if (grid == IntPtr.Zero) { error = "NO_GRID"; return false; }
        POINT client = new POINT { X = screenX, Y = screenY };
        ScreenToClient(grid, ref client);
        IntPtr lp = MakeLParam(client.X, client.Y);
        SendMessage(grid, WM_LBUTTONDOWN, new IntPtr(1), lp);
        SendMessage(grid, WM_LBUTTONUP, IntPtr.Zero, lp);
        Thread.Sleep(300);
        IntPtr cellEditor = FindCellEditor(main, cr, bandTop, bandBottom);
        if (cellEditor == IntPtr.Zero)
        {
            error = "NO_CELL_EDITOR";
            return false;
        }
        SendMessage(cellEditor, WM_SETTEXT, IntPtr.Zero, value);
        PostMessage(cellEditor, WM_KEYDOWN, new IntPtr(VK_RETURN), IntPtr.Zero);
        PostMessage(cellEditor, WM_KEYUP, new IntPtr(VK_RETURN), IntPtr.Zero);
        Thread.Sleep(300);
        return true;
    }

    static bool FindSelectionBand(RECT commentRect, out int top, out int bottom)
    {
        top = bottom = 0;
        Rectangle rc = ToRectangle(commentRect);
        using (var bmp = new Bitmap(rc.Width, rc.Height, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(rc.Location, Point.Empty, rc.Size);
            int x0 = Math.Max(100, rc.Width / 10);
            int x1 = rc.Width - 100;
            if (x1 <= x0) return false;
            int threshold = Math.Max(40, (x1 - x0) / 6);
            var runs = new List<Tuple<int, int, int>>();
            int runStart = -1, runCount = 0;
            for (int y = 50; y < rc.Height - 2; y++)
            {
                int count = 0;
                for (int x = x0; x < x1; x += 4)
                {
                    Color c = bmp.GetPixel(x, y);
                    if (c.B > c.R + 15 && c.G > c.R + 8 && c.B > 185 && c.R < 240) count++;
                }
                if (count >= threshold)
                {
                    if (runStart < 0) { runStart = y; runCount = 0; }
                    runCount += count;
                }
                else if (runStart >= 0) { runs.Add(Tuple.Create(runStart, y - 1, runCount)); runStart = -1; }
            }
            if (runStart >= 0) runs.Add(Tuple.Create(runStart, rc.Height - 1, runCount));
            var best = runs.OrderByDescending(r => r.Item3).FirstOrDefault();
            if (best == null || best.Item2 - best.Item1 < 3) return false;
            top = rc.Top + best.Item1;
            bottom = rc.Top + best.Item2;
            return true;
        }
    }

    static IntPtr FindCellEditor(IntPtr main, RECT comment, int bandTop, int bandBottom)
    {
        uint pid;
        uint tid = GetWindowThreadProcessId(main, out pid);
        var info = new GUITHREADINFO { cbSize = Marshal.SizeOf(typeof(GUITHREADINFO)) };
        if (GetGUIThreadInfo(tid, ref info) && info.hwndFocus != IntPtr.Zero)
        {
            RECT fr = RectOf(info.hwndFocus);
            if (ClassOf(info.hwndFocus).IndexOf("EDIT", StringComparison.OrdinalIgnoreCase) >= 0 && fr.Top >= bandTop - 8 && fr.Bottom <= bandBottom + 10)
                return info.hwndFocus;
        }
        foreach (var h in Descendants(main))
        {
            if (!IsWindowVisible(h)) continue;
            if (ClassOf(h).IndexOf("EDIT", StringComparison.OrdinalIgnoreCase) < 0) continue;
            RECT r = RectOf(h);
            if (r.Top >= bandTop - 8 && r.Bottom <= bandBottom + 10) return h;
        }
        return IntPtr.Zero;
    }
}
