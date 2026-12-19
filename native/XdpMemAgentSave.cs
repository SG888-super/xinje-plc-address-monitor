using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace XdpAgent
{
    public static class Agent
    {
        static ToolStripItem target = null;
        public static int Entry(string arg)
        {
            string result = Path.Combine(Path.GetTempPath(), "XdpSaveResult.txt");
            try
            {
                Form main = null;
                foreach (Form f in Application.OpenForms)
                    if ((f.Text ?? "").IndexOf("信捷PLC编程工具软件", StringComparison.Ordinal) >= 0) { main = f; break; }
                if (main == null) { File.WriteAllText(result, "FAIL: main form not found"); return 1; }
                Walk(main);
                if (target == null) { File.WriteAllText(result, "FAIL: toolBtnSave not found"); return 2; }
                main.BeginInvoke(new MethodInvoker(delegate { target.PerformClick(); }));
                Thread.Sleep(300);
                File.WriteAllText(result, "OK save requested");
                return 0;
            }
            catch (Exception ex) { try { File.WriteAllText(result, "FAIL: " + ex.GetType().Name + ": " + ex.Message); } catch { } return 3; }
        }
        static void Walk(Control c)
        {
            if (target != null) return;
            if (c is ToolStrip)
            {
                FindItems(((ToolStrip)c).Items);
                if (target != null) return;
            }
            foreach (Control ch in c.Controls) { Walk(ch); if (target != null) return; }
        }
        static void FindItems(ToolStripItemCollection items)
        {
            foreach (ToolStripItem it in items)
            {
                if (it.Name == "toolBtnSave" || (it.Text ?? "").IndexOf("保存工程", StringComparison.Ordinal) >= 0) { target = it; return; }
                if (it is ToolStripDropDownItem) { FindItems(((ToolStripDropDownItem)it).DropDownItems); if (target != null) return; }
            }
        }
    }
}
