using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Accessibility;
using System.Windows.Automation;
using System.Diagnostics;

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
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, string lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
    [DllImport("user32.dll")] static extern IntPtr SetFocus(IntPtr hWnd);
    [DllImport("user32.dll")] static extern IntPtr GetFocus();
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool IsChild(IntPtr hWndParent, IntPtr hWnd);
    [DllImport("user32.dll")] static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int nIndex);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SetCursorPos(int X, int Y);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT lpPoint);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll", SetLastError = true)] static extern bool BlockInput(bool fBlockIt);
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr hwnd, uint id, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object ppvObject);
    static readonly Guid IID_IAccessible = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
    [DllImport("user32.dll")] static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);
    const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    const uint MOUSEEVENTF_LEFTUP = 0x0004;
    const int VK_F2 = 0x71;
    const uint SWP_SHOWWINDOW = 0x0040;
    const uint SWP_NOACTIVATE = 0x0010;

    [DllImport("kernel32.dll", EntryPoint = "OpenProcess", SetLastError = true)] static extern IntPtr OpenProcessX(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", EntryPoint = "VirtualAllocEx", SetLastError = true)] static extern IntPtr VirtualAllocExX(IntPtr h, IntPtr addr, uint size, uint type, uint protect);
    [DllImport("kernel32.dll", EntryPoint = "WriteProcessMemory", SetLastError = true)] static extern bool WriteProcessMemoryX(IntPtr h, IntPtr addr, byte[] buf, uint size, out IntPtr written);
    [DllImport("kernel32.dll", EntryPoint = "CreateRemoteThread", SetLastError = true)] static extern IntPtr CreateRemoteThreadX(IntPtr h, IntPtr attr, uint stack, IntPtr start, IntPtr param, uint flags, out uint tid);
    [DllImport("kernel32.dll", EntryPoint = "WaitForSingleObject", SetLastError = true)] static extern uint WaitForSingleObjectX(IntPtr h, uint ms);
    [DllImport("kernel32.dll", EntryPoint = "CloseHandle", SetLastError = true)] static extern bool CloseHandleX(IntPtr h);
    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleX(string name);
    [DllImport("kernel32.dll", EntryPoint = "GetProcAddress", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddressX(IntPtr mod, string name);
    [DllImport("kernel32.dll", EntryPoint = "GetExitCodeThread", SetLastError = true)] static extern bool GetExitCodeThreadX(IntPtr h, out uint code);
    [DllImport("kernel32.dll", EntryPoint = "LoadLibraryW", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibraryX(string name);

    // 进程内同步：把修改写入 %TEMP%\XdpMemTask.txt，向 XDPPro 注入原生引导 DLL，
    // 由引导 DLL 在 XDPPro 的 CLR2 默认 AppDomain 里运行 XdpMemAgent.exe，直接调用 RegResourceManager/注释控制器的写入方法。
    static bool TrySaveXdpProject(IntPtr main, out string error)
    {
        error = "";
        try
        {
            uint pid; GetWindowThreadProcessId(main, out pid);
            if (pid == 0) { error = "NO_XDPPRO_PID"; return false; }
            string result = Path.Combine(Path.GetTempPath(), "XdpSaveResult.txt");
            try { File.Delete(result); } catch { }
            string dll = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "XdpMemSaveBootstrap2.dll");
            if (!File.Exists(dll)) { error = "NO_SAVE_BOOTSTRAP"; return false; }
            IntPtr hp = OpenProcessX(0x1F0FFF, false, (int)pid);
            if (hp == IntPtr.Zero) { error = "OpenProcess:" + Marshal.GetLastWin32Error(); return false; }
            byte[] pathBytes = Encoding.Unicode.GetBytes(dll + "\0");
            IntPtr mem = VirtualAllocExX(hp, IntPtr.Zero, (uint)pathBytes.Length, 0x3000, 0x04);
            if (mem == IntPtr.Zero) { error = "VirtualAllocEx:" + Marshal.GetLastWin32Error(); CloseHandleX(hp); return false; }
            IntPtr written;
            if (!WriteProcessMemoryX(hp, mem, pathBytes, (uint)pathBytes.Length, out written)) { error = "WriteProcessMemory:" + Marshal.GetLastWin32Error(); CloseHandleX(hp); return false; }
            IntPtr load = GetProcAddressX(GetModuleHandleX("kernel32.dll"), "LoadLibraryW");
            uint tid; IntPtr th = CreateRemoteThreadX(hp, IntPtr.Zero, 0, load, mem, 0, out tid);
            if (th == IntPtr.Zero) { error = "CreateRemoteThread:" + Marshal.GetLastWin32Error(); CloseHandleX(hp); return false; }
            WaitForSingleObjectX(th, 3000);
            uint remoteBase; GetExitCodeThreadX(th, out remoteBase); CloseHandleX(th);
            IntPtr localBase = LoadLibraryX(dll);
            IntPtr localRun = GetProcAddressX(localBase, "RunWorker");
            if (remoteBase == 0 || localBase == IntPtr.Zero || localRun == IntPtr.Zero) { error = "BOOTSTRAP_EXPORT_FAIL"; CloseHandleX(hp); return false; }
            IntPtr remoteRun = (IntPtr)((long)(uint)remoteBase + ((long)localRun - (long)localBase));
            uint tid2; IntPtr th2 = CreateRemoteThreadX(hp, IntPtr.Zero, 0, remoteRun, IntPtr.Zero, 0, out tid2);
            if (th2 == IntPtr.Zero) { error = "CreateRemoteThreadWorker:" + Marshal.GetLastWin32Error(); CloseHandleX(hp); return false; }
            WaitForSingleObjectX(th2, 3000); CloseHandleX(th2); CloseHandleX(hp);
            for (int i = 0; i < 100; i++)
            {
                if (File.Exists(result))
                {
                    string r = File.ReadAllText(result, Encoding.UTF8).Trim();
                    try { File.Delete(result); } catch { }
                    if (r.StartsWith("OK")) { LogSync("SAVE OK " + r); return true; }
                    error = r; LogSync("SAVE FAIL " + r); return false;
                }
                Thread.Sleep(80);
            }
            error = "SAVE_TIMEOUT";
            return false;
        }
        catch (Exception ex) { error = ex.Message; return false; }
    }

    static bool TryMemorySync(IntPtr main, IEnumerable<KeyValuePair<string, string>> changes, out string error)
    {
        error = "";
        try
        {
            uint pid; GetWindowThreadProcessId(main, out pid);
            if (pid == 0) { error = "NO_XDPPRO_PID"; return false; }
            string tmp = Path.GetTempPath();
            string task = Path.Combine(tmp, "XdpMemTask.txt"), result = Path.Combine(tmp, "XdpMemResult.txt");
            try { File.Delete(result); } catch { }
            var lines = new List<string>();
            foreach (var kv in changes) lines.Add(kv.Key + "\t" + Convert.ToBase64String(Encoding.UTF8.GetBytes(kv.Value ?? "")));
            if (lines.Count == 0) { error = "EMPTY_CHANGES"; return false; }
            File.WriteAllLines(task, lines.ToArray(), new UTF8Encoding(false));
            string dll = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "XdpMemBootstrap3.dll");
            if (!File.Exists(dll)) { error = "NO_MEM_BOOTSTRAP"; return false; }
            IntPtr hp = OpenProcessX(0x1F0FFF, false, (int)pid);
            if (hp == IntPtr.Zero) { error = "OpenProcess:" + Marshal.GetLastWin32Error(); return false; }
            byte[] pathBytes = Encoding.Unicode.GetBytes(dll + "\0");
            IntPtr mem = VirtualAllocExX(hp, IntPtr.Zero, (uint)pathBytes.Length, 0x3000, 0x04);
            if (mem == IntPtr.Zero) { error = "VirtualAllocEx:" + Marshal.GetLastWin32Error(); CloseHandleX(hp); return false; }
            IntPtr written;
            if (!WriteProcessMemoryX(hp, mem, pathBytes, (uint)pathBytes.Length, out written)) { error = "WriteProcessMemory:" + Marshal.GetLastWin32Error(); CloseHandleX(hp); return false; }
            IntPtr k32 = GetModuleHandleX("kernel32.dll");
            IntPtr load = GetProcAddressX(k32, "LoadLibraryW");
            uint tid; IntPtr th = CreateRemoteThreadX(hp, IntPtr.Zero, 0, load, mem, 0, out tid);
            if (th == IntPtr.Zero) { error = "CreateRemoteThread:" + Marshal.GetLastWin32Error(); CloseHandleX(hp); return false; }
            WaitForSingleObjectX(th, 3000);
            uint remoteBase; GetExitCodeThreadX(th, out remoteBase); CloseHandleX(th);
            IntPtr localBase = LoadLibraryX(dll);
            IntPtr localRun = GetProcAddressX(localBase, "RunWorker");
            if (remoteBase == 0 || localBase == IntPtr.Zero || localRun == IntPtr.Zero) { error = "BOOTSTRAP_EXPORT_FAIL"; CloseHandleX(hp); return false; }
            long rva = (long)localRun - (long)localBase;
            IntPtr remoteRun = (IntPtr)((long)(uint)remoteBase + rva);
            uint tid2; IntPtr th2 = CreateRemoteThreadX(hp, IntPtr.Zero, 0, remoteRun, IntPtr.Zero, 0, out tid2);
            if (th2 == IntPtr.Zero) { error = "CreateRemoteThreadWorker:" + Marshal.GetLastWin32Error(); CloseHandleX(hp); return false; }
            WaitForSingleObjectX(th2, 3000); CloseHandleX(th2); CloseHandleX(hp);
            for (int i = 0; i < 100; i++)
            {
                if (File.Exists(result))
                {
                    string r = File.ReadAllText(result, Encoding.UTF8).Trim();
                    if (r.StartsWith("OK")) { try { File.Delete(task); File.Delete(result); } catch { } LogSync("MEMORY OK " + r); return true; }
                    error = r; LogSync("MEMORY FAIL " + r); return false;
                }
                Thread.Sleep(80);
            }
            error = "MEM_TIMEOUT";
            return false;
        }
        catch (Exception ex) { error = ex.Message; return false; }
    }

    static int Main(string[] args)
    {
        try { SetProcessDPIAware(); } catch { }
        string project = null, address = null, valueFile = null, batchFile = null; bool saveProject = false;
        IntPtr main = IntPtr.Zero;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--project" && i + 1 < args.Length) project = args[++i];
            else if (args[i] == "--address" && i + 1 < args.Length) address = args[++i];
            else if (args[i] == "--value-file" && i + 1 < args.Length) valueFile = args[++i];
            else if (args[i] == "--batch-file" && i + 1 < args.Length) batchFile = args[++i];
            else if (args[i] == "--save-project") saveProject = true;
            else if (args[i] == "--main" && i + 1 < args.Length) { long h; long.TryParse(args[++i], out h); main = new IntPtr(h); }
        }
        if (main == IntPtr.Zero) main = FindMainWindow(project);
        if (main == IntPtr.Zero)
        {
            Console.WriteLine("NO_XDPPRO");
            return 2;
        }
        if (saveProject)
        {
            string saveErr;
            if (TrySaveXdpProject(main, out saveErr)) { Console.WriteLine("OK"); return 0; }
            Console.WriteLine("SAVE_FAILED: " + saveErr);
            return 5;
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
        string memErr;
        var memChanges = new List<KeyValuePair<string, string>>();
        memChanges.Add(new KeyValuePair<string, string>(address, value));
        if (TryMemorySync(main, memChanges, out memErr)) { Console.WriteLine("OK"); return 0; }
        Console.WriteLine("MEM_SYNC_FAILED: " + memErr);
        return 5;
        IntPtr comment = FindCommentWindow(main, project);
        LogSync("START " + address + " comment=" + comment + " visible=" + (comment != IntPtr.Zero && IsWindowVisible(comment)) + " onscreen=" + (comment != IntPtr.Zero && IsOnScreen(comment)));
        // 安全模式：绝不再移动/最小化/重排 XDPPro 的 MDI 子窗口（那会破坏梯形图文档的布局尺寸）。
        // 只有注释窗口当前确实打开可见时才做 MSAA 编辑；否则什么都不碰，直接返回让用户知道要先打开注释页。
        if (comment == IntPtr.Zero || !IsWindowVisible(comment) || IsIconic(comment))
        {
            Console.WriteLine("COMMENT_NOT_OPEN");
            return 4;
        }
        string safeErr;
        if (TrySetCommentByMsaa(main, comment, address, value, out safeErr))
        {
            Console.WriteLine("OK");
            return 0;
        }
        Console.WriteLine("SYNC_FAILED: " + safeErr);
        return 5;
        // 后台实时：只要注释窗口还存在于 XDPPro 内部（哪怕已最小化到 MDI 子窗口），就直接对它的 DataGridView 走 MSAA。
        // 若注释窗口当前展开在前台，先自动最小化并露出梯形图；窗口不销毁，后续每次编辑都能后台即时写入。
        if (comment != IntPtr.Zero)
        {
            if (IsIconic(comment)) { ShowWindow(comment, 4); Thread.Sleep(100); } // SW_SHOWNOACTIVATE 恢复但不激活
            IntPtr behindDoc = IntPtr.Zero; RECT behindRect = new RECT();
            bool behind = ShowCommentBehind(main, comment, out behindDoc, out behindRect);
            LogSync("covered attempt behind=" + behind + " iconic=" + IsIconic(comment) + " visible=" + IsWindowVisible(comment));
            string hiddenError;
            bool ok = TrySetCommentByMsaa(main, comment, address, value, out hiddenError);
            LogSync("covered MSAA result=" + ok + (ok ? "" : " err=" + hiddenError));
            if (ok)
            {
                MinimizeCommentKeepAlive(main, comment);
                Console.WriteLine("OK");
                return 0;
            }
            if (!IsIconic(comment)) MinimizeCommentKeepAlive(main, comment);
        }
        bool wasVisible = comment != IntPtr.Zero && IsOnScreen(comment);
        RECT prevDocRect = new RECT();
        IntPtr prevDoc = wasVisible ? IntPtr.Zero : FindVisibleEditor(main, comment, out prevDocRect);
        string uiaPrevTab = "", uiaOpenedTab = "";
        if (false && !wasVisible)
        {
            // 注释窗口被 XDPPro 销毁时，用 UIA 按名称选中“软元件注释”页签把窗口创建出来（不再靠截屏找页签像素/鼠标点）。
            if (UiaOpenCommentTab(main, out uiaPrevTab, out uiaOpenedTab))
            {
                LogSync("UIA opened tab=" + uiaOpenedTab + " prev=" + uiaPrevTab);
                for (int i = 0; i < 20; i++) { Thread.Sleep(100); comment = FindCommentWindow(main, project); if (comment != IntPtr.Zero && IsOnScreen(comment)) break; }
            }
            else LogSync("UIA open comment tab failed");
        }
        string visError;
        if (comment != IntPtr.Zero && IsIconic(comment)) { ShowWindow(comment, 9); Thread.Sleep(200); }
        if (!EnsureCommentVisible(main, ref comment, out visError))
        {
            LogSync("EnsureCommentVisible failed: " + visError);
            Console.WriteLine(string.IsNullOrEmpty(visError) ? "NO_COMMENT_WINDOW" : visError);
            return comment == IntPtr.Zero ? 3 : 4;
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
            if (false && comment != IntPtr.Zero)
            {
                string uiaError;
                if (TrySetCommentByUia(main, comment, address, value, out uiaError))
                {
                    LogSync("UIA edit OK");
                    Console.WriteLine("OK");
                    return 0;
                }
                LogSync("UIA edit failed: " + uiaError);
            }
            if (!TrySetComment(main, comment, address, value, out error))
            {
                LogSync("fallback sync failed: " + error);
                Console.WriteLine(error);
                return 5;
            }
            Console.WriteLine("OK");
            return 0;
        }
        finally
        {
            if (uiaOpenedTab.Length > 0) { UiaReturnToTab(main, uiaPrevTab); Thread.Sleep(200); }
            // 如果注释窗口是助手临时摆出来的，同步完切回原来的梯形图文档，不要求用户一直盯着注释页签。
            if (!wasVisible && prevDoc != IntPtr.Zero && IsWindow(prevDoc))
            {
                SetWindowPos(prevDoc, IntPtr.Zero, prevDocRect.Left, prevDocRect.Top, prevDocRect.Right - prevDocRect.Left, prevDocRect.Bottom - prevDocRect.Top, SWP_SHOWWINDOW);
                Thread.Sleep(150);
            }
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
        string memErr;
        if (TryMemorySync(main, entries, out memErr)) { Console.WriteLine("OK " + entries.Count); return 0; }
        Console.WriteLine("MEM_SYNC_FAILED: " + memErr);
        return 5;
        IntPtr comment = FindCommentWindow(main, project);
        LogSync("BATCH START n=" + entries.Count + " comment=" + comment + " iconic=" + (comment != IntPtr.Zero && IsIconic(comment)));
        if (comment == IntPtr.Zero || !IsWindowVisible(comment) || IsIconic(comment))
        {
            Console.WriteLine("COMMENT_NOT_OPEN");
            return 4;
        }
        {
            var safeErrors = new List<string>();
            foreach (var kv in entries)
            {
                string safeErr;
                if (!TrySetCommentByMsaa(main, comment, kv.Key, kv.Value, out safeErr)) safeErrors.Add(kv.Key + ":" + safeErr);
            }
            if (safeErrors.Count == 0) { Console.WriteLine("OK " + entries.Count); return 0; }
            Console.WriteLine("SYNC_FAILED: " + string.Join("; ", safeErrors.ToArray()));
            return 5;
        }
        if (comment != IntPtr.Zero)
        {
            if (IsIconic(comment)) { ShowWindow(comment, 4); Thread.Sleep(100); }
            IntPtr behindDoc = IntPtr.Zero; RECT behindRect = new RECT();
            bool behind = ShowCommentBehind(main, comment, out behindDoc, out behindRect);
            LogSync("BATCH covered attempt behind=" + behind + " iconic=" + IsIconic(comment));
            var remain = new List<KeyValuePair<string, string>>();
            foreach (var kv in entries)
            {
                string hiddenError;
                if (!TrySetCommentByMsaa(main, comment, kv.Key, kv.Value, out hiddenError)) { LogSync("BATCH MSAA fail " + kv.Key + ": " + hiddenError); remain.Add(kv); }
            }
            if (remain.Count == 0) { MinimizeCommentKeepAlive(main, comment); Console.WriteLine("OK " + entries.Count); return 0; }
            if (!IsIconic(comment)) MinimizeCommentKeepAlive(main, comment);
            entries = remain;
        }
        bool wasVisible = comment != IntPtr.Zero && IsOnScreen(comment);
        RECT prevDocRect = new RECT();
        IntPtr prevDoc = wasVisible ? IntPtr.Zero : FindVisibleEditor(main, comment, out prevDocRect);
        string uiaPrevTab = "", uiaOpenedTab = "";
        if (false && !wasVisible)
        {
            if (UiaOpenCommentTab(main, out uiaPrevTab, out uiaOpenedTab))
            {
                LogSync("BATCH UIA opened tab=" + uiaOpenedTab + " prev=" + uiaPrevTab);
                for (int i = 0; i < 20; i++) { Thread.Sleep(100); comment = FindCommentWindow(main, project); if (comment != IntPtr.Zero && IsOnScreen(comment)) break; }
            }
            else LogSync("BATCH UIA open comment tab failed");
        }
        string visError;
        if (comment != IntPtr.Zero && IsIconic(comment)) { ShowWindow(comment, 9); Thread.Sleep(200); }
        if (!EnsureCommentVisible(main, ref comment, out visError))
        {
            Console.WriteLine(string.IsNullOrEmpty(visError) ? "NO_COMMENT_WINDOW" : visError);
            return comment == IntPtr.Zero ? 3 : 4;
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
            var errors = new List<string>();
            foreach (var kv in entries)
            {
                string error;
                string uiaError;
                if (false && TrySetCommentByUia(main, comment, kv.Key, kv.Value, out uiaError)) continue;
                if (!TrySetComment(main, comment, kv.Key, kv.Value, out error)) errors.Add(kv.Key + ":" + error);
            }
            if (errors.Count == 0) { Console.WriteLine("OK " + entries.Count); return 0; }
            Console.WriteLine("PARTIAL " + (entries.Count - errors.Count) + "/" + entries.Count + " " + string.Join("; ", errors.ToArray()));
            return 5;
        }
        catch (Exception ex) { Console.WriteLine("BATCH_FAILED: " + ex.Message); return 5; }
        finally
        {
            if (uiaOpenedTab.Length > 0) { UiaReturnToTab(main, uiaPrevTab); Thread.Sleep(200); }
            if (!wasVisible && prevDoc != IntPtr.Zero && IsWindow(prevDoc))
            {
                SetWindowPos(prevDoc, IntPtr.Zero, prevDocRect.Left, prevDocRect.Top, prevDocRect.Right - prevDocRect.Left, prevDocRect.Bottom - prevDocRect.Top, SWP_SHOWWINDOW);
                Thread.Sleep(150);
            }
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

    static void LogSync(string s)
    {
        try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "XdpCommentSync.log"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + "\r\n", Encoding.UTF8); }
        catch { }
    }
    // 跨进程 SendMessage 没有超时：目标窗口最小化/挂起时会把助手永久卡住（App 端表现为“实时同步超时”）。
    // 全部改成带超时的 SendMessageTimeout(SMTO_ABORTIFHUNG)，目标不响应就快速失败走回退路径。
    static bool SendTextSafe(IntPtr h, string text)
    {
        if (h == IntPtr.Zero) return false;
        IntPtr res;
        IntPtr ok = SendMessageTimeout(h, WM_SETTEXT, IntPtr.Zero, text ?? "", 0x0002, 1500, out res);
        return ok != IntPtr.Zero;
    }
    static void SendClickSafe(IntPtr h, int x, int y)
    {
        if (h == IntPtr.Zero) return;
        IntPtr lp = (IntPtr)((y << 16) | (x & 0xFFFF)); IntPtr res;
        SendMessageTimeout(h, WM_LBUTTONDOWN, new IntPtr(1), lp, 0x0002, 900, out res);
        SendMessageTimeout(h, WM_LBUTTONUP, IntPtr.Zero, lp, 0x0002, 900, out res);
    }

    // 不激活顶层窗口，只把键盘焦点设到目标控件（例如被梯形图盖住的注释 DataGridView）。
    // DataGridView.BeginEdit / 默认“编辑”动作要求控件拥有焦点；没有焦点时它可能什么都不做或提交失败。
    static bool FocusControl(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return false;
        uint pid; uint target = GetWindowThreadProcessId(hwnd, out pid); uint cur = GetCurrentThreadId();
        bool attached = false;
        try
        {
            if (target != 0 && target != cur) attached = AttachThreadInput(cur, target, true);
            SetFocus(hwnd);
            Thread.Sleep(80);
            return GetFocus() == hwnd;
        }
        catch { return false; }
        finally { if (attached) { try { AttachThreadInput(cur, target, false); } catch { } } }
    }

    // 把已经打开的“软元件注释”窗口最小化到 XDPPro 内部的 MDI 子窗口状态并保持存活；
    // 梯形图窗口仍在前面，用户看不到注释页面，但这个窗口/DataGridView 没有被销毁，后台 MSAA 可以继续实时写入。
    static bool MinimizeCommentKeepAlive(IntPtr main, IntPtr comment)
    {
        if (comment == IntPtr.Zero || !IsWindow(comment)) return false;
        if (IsIconic(comment)) return true;
        IntPtr prevDoc; RECT rect;
        prevDoc = FindVisibleEditor(main, comment, out rect);
        ShowWindow(comment, 7); // SW_SHOWMINNOACTIVE：最小化但不激活，不抢用户焦点
        Thread.Sleep(120);
        if (prevDoc != IntPtr.Zero && IsWindow(prevDoc))
        {
            SetWindowPos(prevDoc, IntPtr.Zero, rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top, SWP_SHOWWINDOW | SWP_NOACTIVATE);
        }
        for (int i = 0; i < 10; i++) { Thread.Sleep(50); if (IsIconic(comment)) break; }
        LogSync("MinimizeCommentKeepAlive iconic=" + IsIconic(comment));
        return IsIconic(comment);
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

    static bool IsOnScreen(IntPtr h)
    {
        if (!IsWindow(h) || !IsWindowVisible(h)) return false;
        RECT r = RectOf(h);
        if (r.Right - r.Left < 80 || r.Bottom - r.Top < 80) return false;
        int vl = GetSystemMetrics(76), vt = GetSystemMetrics(77), vw = GetSystemMetrics(78), vh = GetSystemMetrics(79);
        return r.Right > vl + 20 && r.Left < vl + vw - 20 && r.Bottom > vt + 20 && r.Top < vt + vh - 20;
    }

    // 软元件注释窗口的标题是“PLC名-软元件注释”（如 PLC1-软元件注释），并不包含工程文件名；
    // 旧实现用工程文件名去匹配窗口标题，导致非 PLC1.xdp 的项目永远找不到注释窗口。
    // 工程归属已由 FindMainWindow 的主窗口标题（含完整工程路径）确认，这里只按“软元件注释”匹配。
    static IntPtr FindCommentWindow(IntPtr main, string project)
    {
        IntPtr fallback = IntPtr.Zero;
        IntPtr hiddenFallback = IntPtr.Zero;
        foreach (var h in Descendants(main))
        {
            string t = TextOf(h);
            if (t.IndexOf("软元件注释", StringComparison.OrdinalIgnoreCase) < 0) continue;
            RECT rr = RectOf(h);
            bool big = rr.Right - rr.Left >= 300 && rr.Bottom - rr.Top >= 200;
            if (IsWindowVisible(h) && IsOnScreen(h)) return h;
            if (IsWindowVisible(h) && big && fallback == IntPtr.Zero) fallback = h;
            // 注释页签不是当前激活页时，XDPPro 会把注释 MDI 子窗口隐藏（IsWindowVisible=false）。
            // 旧代码直接跳过隐藏窗口，导致后台 MSAA 根本找不到注释表；这里记录隐藏的大窗口供后台静默同步使用。
            if (hiddenFallback == IntPtr.Zero && (big || ClassOf(h).StartsWith("WindowsForms10.Window", StringComparison.OrdinalIgnoreCase))) hiddenFallback = h;
        }
        // 浮动停靠的注释窗口是同进程的顶层窗口，也要查找。
        uint pid;
        GetWindowThreadProcessId(main, out pid);
        IntPtr floating = IntPtr.Zero;
        EnumWindows((h, l) =>
        {
            if (!IsWindowVisible(h)) return true;
            uint wpid;
            GetWindowThreadProcessId(h, out wpid);
            if (wpid != pid) return true;
            string t = TextOf(h);
            if (t.IndexOf("软元件注释", StringComparison.OrdinalIgnoreCase) < 0) return true;
            if (IsOnScreen(h)) { floating = h; return false; }
            if (fallback == IntPtr.Zero) fallback = h;
            return true;
        }, IntPtr.Zero);
        return floating != IntPtr.Zero ? floating : (fallback != IntPtr.Zero ? fallback : hiddenFallback);
    }

    // 文档页签条：位于当前激活的梯形图文档子窗口正上方，左右边界与文档窗口一致。
    static IntPtr FindTabStrip(IntPtr main)
    {
        var all = Descendants(main);
        foreach (var h in all)
        {
            if (!IsWindowVisible(h)) continue;
            string t = TextOf(h);
            if (t.IndexOf("梯形图", StringComparison.OrdinalIgnoreCase) < 0) continue;
            RECT er = RectOf(h);
            if (er.Right - er.Left < 300 || er.Bottom - er.Top < 200) continue;
            foreach (var s in all)
            {
                if (!IsWindowVisible(s)) continue;
                RECT sr = RectOf(s);
                int sw = sr.Right - sr.Left, sh = sr.Bottom - sr.Top;
                if (sw < 300 || sh < 10 || sh > 90) continue;
                if (Math.Abs(sr.Left - er.Left) > 8 || Math.Abs(sr.Right - er.Right) > 8) continue;
                if (sr.Bottom < er.Top - 24 || sr.Bottom > er.Top + 12) continue;
                return s;
            }
        }
        return IntPtr.Zero;
    }

    // 在页签条上按像素找出“未激活页签”（XDPPro 未激活文档页签底色约 RGB 227，激活为 255，页签条底色约 240）。
    static List<Point> InactiveTabCenters(IntPtr strip)
    {
        var points = new List<Point>();
        RECT r = RectOf(strip);
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        if (w < 60 || h < 10 || w > 8000) return points;
        try
        {
            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(r.Left, r.Top, 0, 0, new Size(w, h));
                int y = Math.Max(0, h - 5);
                int runStart = -1;
                for (int x = 0; x <= w; x++)
                {
                    bool inactive = false;
                    if (x < w)
                    {
                        Color c = bmp.GetPixel(x, y);
                        inactive = c.R >= 218 && c.R <= 236 && Math.Abs(c.G - c.R) <= 2 && Math.Abs(c.B - c.R) <= 2;
                    }
                    if (inactive) { if (runStart < 0) runStart = x; }
                    else if (runStart >= 0)
                    {
                        int len = x - runStart;
                        if (len >= 40) points.Add(new Point(r.Left + runStart + len / 2, r.Top + h / 2));
                        runStart = -1;
                    }
                }
            }
        }
        catch { }
        return points;
    }

    static bool ClickScreen(int x, int y)
    {
        if (!SetCursorPos(x, y)) return false;
        Thread.Sleep(90);
        mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(60);
        mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(180);
        return true;
    }

    // 不移动系统鼠标的点击方式：直接给页签条窗口投递鼠标按下/抬起消息（部分环境不允许 SetCursorPos 时使用）。
    static void MessageClickScreen(IntPtr h, int screenX, int screenY)
    {
        POINT p = new POINT { X = screenX, Y = screenY };
        ScreenToClient(h, ref p);
        IntPtr lp = MakeLParam(p.X, p.Y);
        SendMessage(h, WM_LBUTTONDOWN, new IntPtr(1), lp);
        Thread.Sleep(50);
        SendMessage(h, WM_LBUTTONUP, IntPtr.Zero, lp);
    }

    static bool WaitCommentVisible(IntPtr main, ref IntPtr comment, int tries)
    {
        for (int i = 0; i < tries; i++)
        {
            Thread.Sleep(100);
            IntPtr again = FindCommentWindow(main, "");
            if (again != IntPtr.Zero && IsOnScreen(again)) { comment = again; return true; }
        }
        return false;
    }

    // 注释页签未激活时，XDPPro 的注释窗口是停在屏幕左侧外面的 MDI 子窗口。
    // 直接把该子窗口 SetWindowPos 到当前梯形图文档所在区域并置顶（XDPPro 会同步切换页签高亮），
    // 成功后注释窗口就真正显示在屏幕上，可以直接“所见即所得”地同步。
    // 后台静默显示：把隐藏/最小化的注释窗口放到当前梯形图窗口正下方（同一位置、不激活），
    // 这样注释 DataGridView 的窗口树和句柄对 MSAA 来说处于可见状态，可以正常编辑；
    // 但梯形图窗口始终盖在它上面，用户看到的页面不会切换，鼠标也不会被抢。
    static bool ShowCommentBehind(IntPtr main, IntPtr comment, out IntPtr prevDoc, out RECT prevRect)
    {
        prevDoc = FindVisibleEditor(main, comment, out prevRect);
        if (prevDoc == IntPtr.Zero || !IsWindow(comment)) return false;
        int w = prevRect.Right - prevRect.Left, h = prevRect.Bottom - prevRect.Top;
        if (w < 300 || h < 200) return false;
        SetWindowPos(comment, prevDoc, prevRect.Left, prevRect.Top, w, h, SWP_SHOWWINDOW | SWP_NOACTIVATE);
        SetWindowPos(prevDoc, IntPtr.Zero, prevRect.Left, prevRect.Top, w, h, SWP_SHOWWINDOW | SWP_NOACTIVATE);
        for (int i = 0; i < 12; i++) { Thread.Sleep(60); if (IsWindowVisible(comment)) break; }
        return IsWindowVisible(comment);
    }
    static void RestoreAfterBehind(IntPtr comment, IntPtr prevDoc, RECT prevRect)
    {
        try { if (IsWindowVisible(comment)) ShowWindow(comment, 0); } catch { }
        try
        {
            if (prevDoc != IntPtr.Zero && IsWindow(prevDoc))
            {
                SetWindowPos(prevDoc, IntPtr.Zero, prevRect.Left, prevRect.Top, prevRect.Right - prevRect.Left, prevRect.Bottom - prevRect.Top, SWP_SHOWWINDOW | SWP_NOACTIVATE);
                FocusControl(prevDoc);
            }
        }
        catch { }
    }
    static bool EnsureCommentVisible(IntPtr main, ref IntPtr comment, out string error)
    {
        error = "";
        if (comment != IntPtr.Zero && IsOnScreen(comment)) return true;
        IntPtr previous = GetForegroundWindow();
        bool changed = false;
        try
        {
            if (GetForegroundWindow() != main)
            {
                ForceForeground(main);
                changed = GetForegroundWindow() == main;
            }
            if (comment != IntPtr.Zero && IsWindow(comment))
            {
                // 以当前激活的梯形图文档子窗口作为目标区域。
                bool hasRect = false;
                RECT er = new RECT();
                foreach (var h in Descendants(main))
                {
                    if (!IsWindowVisible(h)) continue;
                    if (TextOf(h).IndexOf("梯形图", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    RECT rr = RectOf(h);
                    if (rr.Right - rr.Left < 300 || rr.Bottom - rr.Top < 200) continue;
                    er = rr; hasRect = true; break;
                }
                if (!hasRect)
                {
                    RECT mr = RectOf(main);
                    int l = mr.Left + (mr.Right - mr.Left) / 6, tp = mr.Top + Math.Max(80, (mr.Bottom - mr.Top) / 8);
                    er = new RECT { Left = l, Top = tp, Right = mr.Right - 60, Bottom = mr.Bottom - 80 };
                }
                SetWindowPos(comment, IntPtr.Zero, er.Left, er.Top, er.Right - er.Left, er.Bottom - er.Top, SWP_SHOWWINDOW);
                for (int i = 0; i < 20; i++)
                {
                    Thread.Sleep(100);
                    if (IsOnScreen(comment)) return true;
                }
            }
            // 兜底：注释窗口为空白/被关闭时，尝试点击未激活页签把它打开。
            for (int attempt = 0; attempt < 5; attempt++)
            {
                IntPtr strip = FindTabStrip(main);
                if (strip == IntPtr.Zero) { error = "NO_DOC_TABSTRIP"; return false; }
                var centers = InactiveTabCenters(strip);
                if (centers.Count == 0)
                {
                    IntPtr again = FindCommentWindow(main, "");
                    if (again != IntPtr.Zero && IsOnScreen(again)) { comment = again; return true; }
                    error = "NO_INACTIVE_DOC_TAB";
                    return false;
                }
                Point pt = centers[0];
                MessageClickScreen(strip, pt.X, pt.Y);
                if (WaitCommentVisible(main, ref comment, 12)) return true;
                if (!ClickScreen(pt.X, pt.Y))
                {
                    error = "SET_CURSOR_FAILED";
                    return false;
                }
                if (WaitCommentVisible(main, ref comment, 25)) return true;
            }
            error = "COMMENT_TAB_NOT_ACTIVATED";
            return false;
        }
        finally
        {
            if (changed && previous != IntPtr.Zero && IsWindow(previous))
            {
                Thread.Sleep(50);
                SetForegroundWindow(previous);
            }
        }
    }

    // 同步前正在显示的文档窗口（通常是梯形图）。同步完成后助手会把注释窗口收回去、重新把这个文档置顶。
    static IntPtr FindVisibleEditor(IntPtr main, IntPtr exclude, out RECT rect)
    {
        rect = new RECT();
        foreach (var h in Descendants(main))
        {
            if (h == exclude || !IsWindowVisible(h)) continue;
            string t = TextOf(h);
            if (t.IndexOf("梯形图", StringComparison.OrdinalIgnoreCase) < 0 && t.IndexOf("功能块", StringComparison.OrdinalIgnoreCase) < 0) continue;
            RECT rr = RectOf(h);
            if (rr.Right - rr.Left < 300 || rr.Bottom - rr.Top < 200) continue;
            rect = rr;
            return h;
        }
        return IntPtr.Zero;
    }

    static bool IsTopStrip(IntPtr h, RECT comment)
    {
        RECT r = RectOf(h);
        int w = comment.Right - comment.Left, ht = comment.Bottom - comment.Top;
        return r.Top >= comment.Top - 8 && r.Top <= comment.Top + Math.Max(90, ht / 5) && r.Left >= comment.Left - 8 && r.Left <= comment.Left + Math.Max(320, w / 3);
    }

    static IntPtr FindSearchCombo(IntPtr comment)
    {
        RECT cr = RectOf(comment);
        IntPtr best = IntPtr.Zero;
        int bestTop = int.MaxValue;
        foreach (var h in Descendants(comment))
        {
            if (!IsWindowVisible(h) && !IsIconic(comment)) continue;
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
        SendClickSafe(h, p.X, p.Y);
    }

    // ===== UI Automation（不依赖屏幕坐标）=====
    static AutomationElement UiaFromHandle(IntPtr h)
    {
        try { return h == IntPtr.Zero ? null : AutomationElement.FromHandle(h); }
        catch { return null; }
    }
    static List<AutomationElement> UiaTabCandidates(IntPtr main)
    {
        var list = new List<AutomationElement>();
        try
        {
            AutomationElement mainEl = UiaFromHandle(main);
            if (mainEl == null) return list;
            Condition cond = new OrCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.DataItem),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TreeItem));
            AutomationElementCollection all = mainEl.FindAll(TreeScope.Descendants, cond);
            foreach (AutomationElement el in all) list.Add(el);
        }
        catch { }
        return list;
    }
    static bool UiaActivateTab(AutomationElement el)
    {
        if (el == null) return false;
        object p;
        try { if (el.TryGetCurrentPattern(SelectionItemPattern.Pattern, out p)) { ((SelectionItemPattern)p).Select(); return true; } } catch { }
        try { if (el.TryGetCurrentPattern(InvokePattern.Pattern, out p)) { ((InvokePattern)p).Invoke(); return true; } } catch { }
        return false;
    }
    static string UiaFindSelectedTab(IntPtr main)
    {
        foreach (AutomationElement el in UiaTabCandidates(main))
        {
            try
            {
                object p;
                if (el.TryGetCurrentPattern(SelectionItemPattern.Pattern, out p) && ((SelectionItemPattern)p).Current.IsSelected) return el.Current.Name ?? "";
            }
            catch { }
        }
        return "";
    }
    static string UiaSelectTab(IntPtr main, string nameContains, bool exact)
    {
        foreach (AutomationElement el in UiaTabCandidates(main))
        {
            try
            {
                string n = el.Current.Name ?? "";
                if (n.Length == 0) continue;
                bool match = exact ? string.Equals(n, nameContains, StringComparison.OrdinalIgnoreCase) : n.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!match) continue;
                if (UiaActivateTab(el)) return n;
            }
            catch { }
        }
        return "";
    }
    // 用 UIA 按名称找到并切换文档页签，不再用屏幕像素/鼠标点页签，窗口大小/分辨率/是否满屏都不影响。
    static bool UiaOpenCommentTab(IntPtr main, out string prevTab, out string openedTab)
    {
        prevTab = ""; openedTab = "";
        try
        {
            prevTab = UiaFindSelectedTab(main);
            openedTab = UiaSelectTab(main, "软元件注释", false);
            return openedTab.Length > 0;
        }
        catch { return false; }
    }
    static void UiaReturnToTab(IntPtr main, string prevTab)
    {
        if (string.IsNullOrEmpty(prevTab)) return;
        string got = UiaSelectTab(main, prevTab, true);
        if (got.Length == 0) UiaSelectTab(main, "梯形图", false);
    }

    // 首选 UIA：SetFocus + GridPattern/SelectionItemPattern 选行 + 单元格默认动作进入编辑，然后消息写入并读回校验。
    // 若当前 XDPPro/WinForms 版本没有暴露对应 UIA Pattern，会自动尝试下面的 MSAA 路径。
    static bool TrySetCommentByUia(IntPtr main, IntPtr comment, string address, string value, out string error)
    {
        error = "";
        IntPtr gridHwnd = FindCommentGrid(comment);
        if (gridHwnd == IntPtr.Zero) { error = "UIA_NO_GRID"; return false; }
        AutomationElement gridEl = UiaFromHandle(gridHwnd);
        if (gridEl == null) { error = "UIA_NO_GRID_EL"; return false; }
        try { gridEl.SetFocus(); Thread.Sleep(100); } catch { }
        int row = -1;
        var dm = Regex.Match(address ?? "", @"^D(\d+)$", RegexOptions.IgnoreCase);
        if (dm.Success) { int n; if (int.TryParse(dm.Groups[1].Value, out n)) row = n; }
        else { TrySearchAddress(comment, address); IAccessible gacc = GetAccessible(gridHwnd); if (gacc != null) row = ReadGridSelectedRow(gacc); }
        if (row < 0) { error = "UIA_NO_ROW_INDEX"; return false; }
        AutomationElement rowEl = null;
        object pat;
        if (gridEl.TryGetCurrentPattern(GridPattern.Pattern, out pat))
        {
            try { rowEl = ((GridPattern)pat).GetItem(row, 0); } catch { }
        }
        if (rowEl == null)
        {
            try
            {
                var rows = gridEl.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.DataItem));
                if (row < rows.Count) rowEl = rows[row];
                if (rowEl == null) { rows = gridEl.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.DataItem)); if (row < rows.Count) rowEl = rows[row]; }
            }
            catch { }
        }
        if (rowEl == null) { error = "UIA_NO_ROW_EL"; return false; }
        object sp;
        if (!rowEl.TryGetCurrentPattern(SelectionItemPattern.Pattern, out sp)) { error = "UIA_ROW_NO_SELECTION_PATTERN"; return false; }
        try { ((SelectionItemPattern)sp).Select(); } catch (Exception ex) { error = "UIA_ROW_SELECT:" + ex.Message; return false; }
        Thread.Sleep(120);
        AutomationElement cellEl = null;
        try
        {
            var kids = rowEl.FindAll(TreeScope.Children, Condition.TrueCondition);
            foreach (AutomationElement k in kids) { try { if ((k.Current.Name ?? "").IndexOf("注释", StringComparison.OrdinalIgnoreCase) >= 0) { cellEl = k; break; } } catch { } }
            if (cellEl == null && gridEl.TryGetCurrentPattern(GridPattern.Pattern, out pat)) { try { cellEl = ((GridPattern)pat).GetItem(row, 1); } catch { } }
        }
        catch { }
        if (cellEl == null) { error = "UIA_NO_CELL_EL"; return false; }
        bool acted = false;
        object cp;
        try { if (cellEl.TryGetCurrentPattern(InvokePattern.Pattern, out cp)) { ((InvokePattern)cp).Invoke(); acted = true; } } catch { }
        if (!acted) { error = "UIA_NO_CELL_ACTION"; return false; }
        IntPtr editor = IntPtr.Zero;
        for (int i = 0; i < 14; i++) { Thread.Sleep(55); editor = FindAnyCellEditor(main, comment); if (editor != IntPtr.Zero) break; }
        if (editor == IntPtr.Zero) { error = "UIA_NO_EDITOR"; return false; }
        SendTextSafe(editor, value);
        Thread.Sleep(120);
        PostMessage(editor, WM_KEYDOWN, new IntPtr(VK_RETURN), new IntPtr(1));
        Thread.Sleep(40);
        PostMessage(editor, WM_KEYUP, new IntPtr(VK_RETURN), new IntPtr(unchecked((int)0xC0000001)));
        IAccessible gacc2 = GetAccessible(gridHwnd); IAccessible rowAcc = null;
        try { rowAcc = gacc2 == null ? null : gacc2.get_accChild((object)(row + 2)) as IAccessible; } catch { }
        for (int i = 0; i < 10; i++)
        {
            Thread.Sleep(60);
            try { if (rowAcc != null && ((rowAcc.get_accValue(0) ?? "").Trim() == (value ?? "").Trim())) return true; } catch { }
        }
        error = "UIA_VERIFY_NOT_COMMITTED";
        return false;
    }

    static IAccessible GetAccessible(IntPtr h)
    {
        try { object o; Guid iid = IID_IAccessible; int hr = AccessibleObjectFromWindow(h, 0xFFFFFFFC, ref iid, out o); return hr == 0 ? o as IAccessible : null; }
        catch { return null; }
    }

    static IntPtr FindCommentGrid(IntPtr comment)
    {
        foreach (var h in Descendants(comment))
        {
            if (!IsWindowVisible(h)) continue;
            IAccessible a = GetAccessible(h);
            if (a == null) continue;
            try { string n = a.get_accName(0) ?? ""; if (n.IndexOf("DataGridView", StringComparison.OrdinalIgnoreCase) >= 0) return h; }
            catch { }
        }
        return IntPtr.Zero;
    }

    static int RowIndexFromAccessible(object obj)
    {
        if (obj == null) return -1;
        if (obj is int) return ((int)obj >= 2) ? (int)obj - 2 : -1;
        if (obj is short) return ((short)obj >= 2) ? (short)obj - 2 : -1;
        IAccessible a = obj as IAccessible;
        if (a != null)
        {
            try
            {
                string n = a.get_accName(0) ?? "";
                var m = Regex.Match(n, @"行\s*(\d+)");
                if (m.Success) { int v; if (int.TryParse(m.Groups[1].Value, out v)) return v; }
            }
            catch { }
            return -1;
        }
        object[] arr = obj as object[];
        if (arr != null) { foreach (object x in arr) { int v = RowIndexFromAccessible(x); if (v >= 0) return v; } }
        return -1;
    }

    static int ReadGridSelectedRow(IAccessible grid)
    {
        try { int v = RowIndexFromAccessible(grid.accFocus); if (v >= 0) return v; } catch { }
        try { return RowIndexFromAccessible(grid.accSelection); } catch { return -1; }
    }

    static void TrySearchAddress(IntPtr comment, string address)
    {
        try
        {
            IntPtr combo = FindSearchCombo(comment);
            if (combo == IntPtr.Zero) return;
            Click(combo); Thread.Sleep(120);
            IntPtr edit = FindSearchEdit(comment);
            if (edit == IntPtr.Zero) return;
            SendTextSafe(edit, address);
            Thread.Sleep(90);
            PostMessage(edit, WM_KEYDOWN, new IntPtr(VK_RETURN), new IntPtr(0x001C0001));
            Thread.Sleep(40);
            PostMessage(edit, WM_KEYUP, new IntPtr(VK_RETURN), new IntPtr(unchecked((int)0xC01C0001)));
            Thread.Sleep(650);
        }
        catch { }
    }

    static IntPtr FindAnyCellEditor(IntPtr main, IntPtr comment)
    {
        foreach (var h in Descendants(comment))
        {
            if (!IsChild(comment, h)) continue;
            if (ClassOf(h).IndexOf("EDIT", StringComparison.OrdinalIgnoreCase) < 0) continue;
            RECT r = RectOf(h);
            if (r.Right - r.Left < 200) continue;
            return h;
        }
        return IntPtr.Zero;
    }

    // 优先走 MSAA：DataGridView 的可访问性树把每一行/注释单元格暴露为 IAccessible，
    // 用 accSelect 选中目标行、accDoDefaultAction("编辑") 打开单元格编辑器，全程不移动系统鼠标、不抢物理键盘。
    static bool TrySetCommentByMsaa(IntPtr main, IntPtr comment, string address, string value, out string error)
    {
        error = "";
        IntPtr gridHwnd = FindCommentGrid(comment);
        LogSync("MSAA step grid=" + gridHwnd + " iconic=" + IsIconic(comment));
        if (gridHwnd == IntPtr.Zero) { error = "MSAA_NO_GRID"; return false; }
        IAccessible grid = GetAccessible(gridHwnd);
        if (grid == null) { error = "MSAA_NO_GRID_ACC"; return false; }
        FocusControl(gridHwnd);
        LogSync("MSAA step focused grid");
        int row = -1;
        // D 区行号与地址号一致（D0 是行0），直接用 MSAA 行对象；绝对不要去点搜索框：
        // 搜索框聚焦会触发 XDPPro 的 DataGridView.Validate/EndEdit，注释窗口未真正激活时它的 DG_CellEndEdit 会抛 NullReferenceException。
        var dm = Regex.Match(address ?? "", @"^D(\d+)$", RegexOptions.IgnoreCase);
        if (dm.Success)
        {
            int n; if (int.TryParse(dm.Groups[1].Value, out n)) row = n;
        }
        else
        {
            TrySearchAddress(comment, address);
            LogSync("MSAA step search done");
            row = ReadGridSelectedRow(grid);
        }
        if (row < 0) { error = "MSAA_NO_ROW"; return false; }
        IAccessible rowAcc = null;
        try { rowAcc = grid.get_accChild((object)(row + 2)) as IAccessible; } catch { }
        if (rowAcc == null) { error = "MSAA_ROW_NULL"; return false; }
        try { rowAcc.accSelect(3, (object)1); } catch (Exception ex) { error = "MSAA_SELECT:" + ex.Message; return false; }
        Thread.Sleep(120);
        LogSync("MSAA step selected row=" + row);
        try { rowAcc.accDoDefaultAction((object)2); } catch (Exception ex) { error = "MSAA_EDIT:" + ex.Message; return false; }
        LogSync("MSAA step default action done");
        IntPtr editor = IntPtr.Zero;
        for (int i = 0; i < 30; i++) { Thread.Sleep(80); editor = FindAnyCellEditor(main, comment); if (editor != IntPtr.Zero) break; }
        if (editor == IntPtr.Zero) { error = "MSAA_NO_EDITOR"; return false; }
        LogSync("MSAA step editor=" + editor);
        SendTextSafe(editor, value);
        Thread.Sleep(120);
        PostMessage(editor, WM_KEYDOWN, new IntPtr(VK_RETURN), new IntPtr(1));
        Thread.Sleep(40);
        PostMessage(editor, WM_KEYUP, new IntPtr(VK_RETURN), new IntPtr(unchecked((int)0xC0000001)));
        // 关键：必须读回该行注释值确认已经提交。窗口在后台/隐藏时 BeginEdit 可能只打开了编辑器但回车没有写回，
        // 旧代码直接 return true，导致“看起来同步成功、XDPPro 里其实没变”，只能等用户切到注释页面手动操作。
        for (int i = 0; i < 14; i++)
        {
            Thread.Sleep(90);
            try
            {
                string cur = rowAcc.get_accValue(0) ?? "";
                if (cur.Trim() == (value ?? "").Trim()) return true;
            }
            catch { }
        }
        error = "MSAA_VERIFY_NOT_COMMITTED";
        try
        {
            PostMessage(editor, WM_KEYDOWN, new IntPtr(0x1B), new IntPtr(1));
            Thread.Sleep(30);
            PostMessage(editor, WM_KEYUP, new IntPtr(0x1B), new IntPtr(unchecked((int)0xC0000001)));
            Thread.Sleep(150);
        }
        catch { }
        return false;
    }

    static bool TrySetComment(IntPtr main, IntPtr comment, string address, string value, out string error)
    {
        if (TrySetCommentByMsaa(main, comment, address, value, out error)) return true;
        string mouseError;
        if (TrySetCommentByMouse(main, comment, address, value, out mouseError)) { error = ""; return true; }
        error = error + " / " + mouseError;
        return false;
    }

    static void KeyTap(byte vk)
    {
        keybd_event(vk, 0, 0, UIntPtr.Zero);
        Thread.Sleep(45);
        keybd_event(vk, 0, 2, UIntPtr.Zero);
        Thread.Sleep(150);
    }

    // 完全按人手动操作的流程同步：
    // 真实点击搜索框 → 写入地址 → 真回车定位 → 截屏找高亮行 → 真实双击注释单元格 → F2 打开单元格编辑器 → 写入注释 → 回车提交。
    // 旧实现用 SendMessage 模拟单击后直接找 EDIT 控件，但 XDPPro 注释表是自绘控件，单击只获得焦点不进入编辑，必然 NO_CELL_EDITOR。
    static bool TrySetCommentByMouse(IntPtr main, IntPtr comment, string address, string value, out string error)
    {
        error = "";
        POINT oldCursor;
        bool hadCursor = GetCursorPos(out oldCursor);
        bool blocked = false;
        try
        {
            blocked = BlockInput(true);
            IntPtr combo = FindSearchCombo(comment);
            if (combo == IntPtr.Zero) { error = "NO_SEARCH_BOX"; return false; }
            RECT cbr = RectOf(combo);
            if (!ClickScreen((cbr.Left + cbr.Right) / 2, (cbr.Top + cbr.Bottom) / 2)) { error = "SET_CURSOR_FAILED"; return false; }
            Thread.Sleep(220);
            IntPtr edit = IntPtr.Zero;
            for (int i = 0; i < 30; i++)
            {
                edit = FindSearchEdit(comment);
                if (edit != IntPtr.Zero) break;
                Thread.Sleep(50);
            }
            if (edit == IntPtr.Zero) { error = "NO_SEARCH_EDITOR"; return false; }
            SendTextSafe(edit, address);
            Thread.Sleep(150);
            KeyTap(VK_RETURN);
            Thread.Sleep(800);
            RECT cr = RectOf(comment);
            int bandTop, bandBottom;
            if (!FindSelectionBand(cr, out bandTop, out bandBottom))
            {
                error = "ADDRESS_NOT_FOUND";
                return false;
            }
            int screenX = cr.Left + (cr.Right - cr.Left) * 3 / 4;
            int screenY = (bandTop + bandBottom) / 2;
            if (!SetCursorPos(screenX, screenY)) { error = "SET_CURSOR_FAILED"; return false; }
            Thread.Sleep(130);
            // 真实双击：按下/抬起/按下/抬起，让系统生成双击消息并把注释单元格切到选中态。
            mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(35);
            mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(80);
            mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(35);
            mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(380);
            KeyTap(VK_F2);
            IntPtr cellEditor = IntPtr.Zero;
            for (int i = 0; i < 30; i++)
            {
                Thread.Sleep(80);
                cellEditor = FindCellEditor(main, cr, bandTop, bandBottom);
                if (cellEditor != IntPtr.Zero) break;
            }
            if (cellEditor == IntPtr.Zero) { error = "NO_CELL_EDITOR"; return false; }
            SendTextSafe(cellEditor, value);
            Thread.Sleep(150);
            KeyTap(VK_RETURN);
            Thread.Sleep(350);
            return true;
        }
        finally
        {
            if (blocked) BlockInput(false);
            if (hadCursor)
            {
                Thread.Sleep(80);
                SetCursorPos(oldCursor.X, oldCursor.Y);
            }
        }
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

    static bool IsBandEditor(IntPtr h, RECT r, RECT comment, int bandTop, int bandBottom)
    {
        if (ClassOf(h).IndexOf("EDIT", StringComparison.OrdinalIgnoreCase) < 0) return false;
        if (r.Right - r.Left < 200) return false; // 排除宽度很小的搜索框
        if (r.Left < comment.Left - 20 || r.Right > comment.Right + 20) return false;
        return r.Top >= bandTop - 40 && r.Bottom <= bandBottom + 40;
    }

    // 单元格编辑器是 F2 后动态创建的 WindowsForms10.EDIT 窗口，位置覆盖在选中的注释单元格上方。
    static IntPtr FindCellEditor(IntPtr main, RECT comment, int bandTop, int bandBottom)
    {
        uint pid;
        uint tid = GetWindowThreadProcessId(main, out pid);
        var info = new GUITHREADINFO { cbSize = Marshal.SizeOf(typeof(GUITHREADINFO)) };
        if (GetGUIThreadInfo(tid, ref info) && info.hwndFocus != IntPtr.Zero)
        {
            RECT fr = RectOf(info.hwndFocus);
            if (IsBandEditor(info.hwndFocus, fr, comment, bandTop, bandBottom)) return info.hwndFocus;
        }
        foreach (var h in Descendants(main))
        {
            if (!IsWindowVisible(h)) continue;
            RECT r = RectOf(h);
            if (IsBandEditor(h, r, comment, bandTop, bandBottom)) return h;
        }
        return IntPtr.Zero;
    }
}
