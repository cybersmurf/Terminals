using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Terminals;
using Terminals.Data;
using Terminals.Forms;
using Terminals.Forms.EditFavorite;
using Tests.Connections;
using Tests.Helpers;

namespace Tests.UserInterface
{
    /// <summary>
    /// Every page of the favorite dialog and of the options has to show all its controls. The pages of the plugins are scaled
    /// by their own font, so on .NET 10 with Segoe UI they grow and the controls placed near the border
    /// of the page were cut off and unreachable.
    /// </summary>
    [STATestClass]
    public class DialogLayoutTests
    {
        /// <summary>
        /// Folder for screenshots of all pages, used to check the layout by eyes. No screenshots if not defined.
        /// </summary>
        private const string IMAGES_VARIABLE = "TERMINALS_LAYOUT_IMAGES";

        [TestMethod]
        public void AllPages_OfAllProtocols_ShowAllControls()
        {
            var problems = new List<string>();
            using (NewTerminalForm form = CreateForm())
            {
                form.Show();
                Application.DoEvents();
                var properties = (FavoritePropertiesControl)form.Controls.Find("favoritePropertiesControl1", true).Single();
                var treeView = (TreeView)properties.Controls["treeView"];
                Control container = properties.Controls["panelContainer"];
                foreach (string protocol in TestConnectionManager.Instance.GetAvailableProtocols())
                {
                    PrivateAccess.Invoke(properties, "GenearalPanel1ProtocolChanged", protocol);
                    foreach (TreeNode node in AllNodes(treeView.Nodes))
                    {
                        PrivateAccess.Invoke(properties, "TreeViewAfterSelect", treeView, new TreeViewEventArgs(node));
                        Application.DoEvents();
                        string page = protocol + " - " + properties.Controls["titleLabel"].Text;
                        CollectCutOffControls(container, page, problems);
                        SaveScreenshot(form, page);
                    }
                }
            }

            Assert.AreEqual(0, problems.Count, "Controls are cut off:" + Environment.NewLine + String.Join(Environment.NewLine, problems));
        }

        [TestMethod]
        public void AllPanels_OfOptionDialog_ShowAllControls()
        {
            var problems = new List<string>();
            Mock<IPersistence> persistence = TestMocksFactory.CreatePersistence();
            Terminals.Configuration.Settings settings = Terminals.Configuration.Settings.Instance;
            PersistenceSecurity originalSecurity = settings.PersistenceSecurity;
            // the default password panel decrypts the stored default credentials
            settings.PersistenceSecurity = new PersistenceSecurity();
            try
            {
                this.CollectOptionDialogProblems(persistence.Object, problems);
            }
            finally
            {
                settings.PersistenceSecurity = originalSecurity;
            }

            Assert.AreEqual(0, problems.Count, "Controls are cut off:" + Environment.NewLine + String.Join(Environment.NewLine, problems));
        }

        private void CollectOptionDialogProblems(IPersistence persistence, List<string> problems)
        {
            using (var form = new OptionDialog(null, persistence))
            {
                form.ShowInTaskbar = false;
                form.Show();
                Application.DoEvents();
                var treeView = (TreeView)form.Controls["OptionsTreeView"];
                foreach (TreeNode node in AllNodes(treeView.Nodes))
                {
                    treeView.SelectedNode = node;
                    Application.DoEvents();
                    string page = "Options - " + node.Name;
                    var panel = (Control)PrivateAccess.GetField(form, "currentPanel");
                    CollectContentOutsideDialog(form, panel, page, problems);
                    CollectCutOffControls(panel, page, problems);
                    SaveScreenshot(form, page);
                }

                form.Close();
            }
        }

        /// <summary>
        /// The option panels aren't docked, their empty border may be hidden, but not their content.
        /// Filled inner panels are only the border, so their content is checked.
        /// </summary>
        private static void CollectContentOutsideDialog(Form form, Control parent, string page, List<string> problems)
        {
            foreach (Control child in parent.Controls.Cast<Control>().Where(control => control.Visible))
            {
                if (child is Panel && child.Dock == DockStyle.Fill)
                {
                    CollectContentOutsideDialog(form, child, page, problems);
                    continue;
                }

                Rectangle inDialog = form.RectangleToClient(parent.RectangleToScreen(child.Bounds));
                if (!form.ClientRectangle.Contains(inDialog))
                    problems.Add(String.Format("{0}: {1} {2} is outside of the dialog {3}", page, child.Name, inDialog, form.ClientSize));
            }
        }

        private static NewTerminalForm CreateForm()
        {
            Mock<IPersistence> persistence = TestMocksFactory.CreatePersistence();
            persistence.SetupGet(p => p.Factory).Returns(new Mock<IFactory>().Object);
            FavoriteIcons icons = TestConnectionManager.CreateTestFavoriteIcons();
            var form = new NewTerminalForm(persistence.Object, TestConnectionManager.Instance, icons, string.Empty);
            form.ShowInTaskbar = false;
            return form;
        }

        private static IEnumerable<TreeNode> AllNodes(TreeNodeCollection nodes)
        {
            foreach (TreeNode node in nodes.Cast<TreeNode>().ToList())
            {
                yield return node;
                foreach (TreeNode child in AllNodes(node.Nodes))
                {
                    yield return child;
                }
            }
        }

        /// <summary>
        /// Visible control has to lie inside the visible area of its parent.
        /// A scrollable parent shows the rest by scrolling, so its controls are reachable.
        /// </summary>
        private static void CollectCutOffControls(Control parent, string page, List<string> problems)
        {
            var scrollable = parent as ScrollableControl;
            bool scrolls = scrollable != null && scrollable.AutoScroll;
            foreach (Control child in parent.Controls.Cast<Control>().Where(control => control.Visible))
            {
                Rectangle visibleArea = parent.ClientRectangle;
                if (!scrolls && !visibleArea.Contains(child.Bounds) && !(child is Splitter))
                {
                    problems.Add(String.Format("{0}: {1} {2} is outside of {3} {4}", page, child.Name, child.Bounds,
                        parent.Name, visibleArea.Size));
                }

                CollectCutOffControls(child, page, problems);
            }
        }

        private static void SaveScreenshot(Form form, string page)
        {
            string folder = Environment.GetEnvironmentVariable(IMAGES_VARIABLE);
            if (String.IsNullOrEmpty(folder))
                return;

            Directory.CreateDirectory(folder);
            string name = String.Concat(page.Select(c => Char.IsLetterOrDigit(c) ? c : '_')) + ".png";
            using (var bitmap = new Bitmap(form.Width, form.Height))
            {
                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    IntPtr hdc = graphics.GetHdc();
                    try
                    {
                        const uint PW_RENDERFULLCONTENT = 2;
                        PrintWindow(form.Handle, hdc, PW_RENDERFULLCONTENT);
                    }
                    finally
                    {
                        graphics.ReleaseHdc(hdc);
                    }
                }

                bitmap.Save(Path.Combine(folder, name), ImageFormat.Png);
            }
        }

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
    }
}
