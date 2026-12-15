using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Security.Principal;
using System.Windows.Forms;
using Terminals.Data;
using Terminals.Data.DB;
using Terminals.Data.DB.Access;
using Terminals.Network;

namespace Terminals.Forms
{
    /// <summary>
    /// Permissions of Windows accounts and groups to a folder (group of connections) or to the whole shared database.
    /// </summary>
    internal class FolderPermissionsForm : Form
    {
        private const int ACCOUNT_COLUMN = 0;

        private const int PERMISSION_COLUMN = 1;

        private static readonly string[] levelNames = { "Read", "Edit", "Manage" };

        private readonly AccessControl access;

        private readonly IGroups groups;

        private readonly DbGroup group;

        private readonly CheckBox privateCheckBox = new CheckBox();

        private readonly CheckBox restrictCheckBox = new CheckBox();

        private readonly DataGridView grid = new DataGridView();

        private readonly TextBox accountTextBox = new TextBox();

        private readonly Button addButton = new Button();

        private readonly Button removeButton = new Button();

        private readonly Button okButton = new Button();

        private readonly Button cancelButton = new Button();

        /// <summary>
        /// Creates editor of the folder permissions, or of the whole database permissions, if the group is null.
        /// </summary>
        internal FolderPermissionsForm(AccessControl access, IGroups groups, DbGroup group)
        {
            this.access = access;
            this.groups = groups;
            this.group = group;
            this.InitializeControls();
            this.LoadPermissions();
        }

        /// <summary>
        /// Gets entries, which will be stored. Empty, if the folder inherits its parent (the database is open).
        /// </summary>
        internal List<GroupPermission> Entries
        {
            get
            {
                if (!this.restrictCheckBox.Checked)
                    return new List<GroupPermission>();

                return this.grid.Rows.Cast<DataGridViewRow>()
                    .Select(row => (GroupPermission)row.Tag)
                    .ToList();
            }
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal bool Restricted
        {
            get { return this.restrictCheckBox.Checked; }
            set { this.restrictCheckBox.Checked = value; }
        }

        internal int AccountsCount
        {
            get { return this.grid.Rows.Count; }
        }

        /// <summary>
        /// Shows the editor, if the persistence supports permissions and the user manages the target.
        /// </summary>
        internal static void ShowFor(IWin32Window owner, IPersistence persistence, IGroup group)
        {
            AccessControl access = FindAccessControl(persistence);
            if (access == null)
            {
                MessageBox.Show(owner, "Permissions are available only in shared database with schema version 3 or newer.",
                    "Terminals - permissions", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var form = new FolderPermissionsForm(access, persistence.Groups, group as DbGroup))
            {
                form.ShowDialog(owner);
            }
        }

        /// <summary>
        /// Gets the access control of the persistence, or null, if the persistence doesn't support permissions.
        /// </summary>
        internal static AccessControl FindAccessControl(IPersistence persistence)
        {
            var sqlPersistence = persistence as SqlPersistence;
            if (sqlPersistence == null || sqlPersistence.Access == null)
                return null;

            try
            {
                return sqlPersistence.Access.Enabled ? sqlPersistence.Access : null;
            }
            catch (Exception exception)
            {
                Logging.Error("Unable to detect database schema version", exception);
                return null;
            }
        }

        /// <summary>
        /// Gets flag, if the current user may make the item private or shared.
        /// </summary>
        internal static bool CanChangePrivacy(AccessControl access, IAccessControlled item)
        {
            return access != null && item != null &&
                   (string.IsNullOrEmpty(item.OwnerSid) || access.Principal.IsUser(item.OwnerSid));
        }

        /// <summary>
        /// Resolves account entered as DOMAIN\name, name or security identifier.
        /// </summary>
        internal static GroupPermission ResolveAccount(string text)
        {
            string trimmed = (text ?? string.Empty).Trim();
            if (trimmed.Length == 0)
                return null;

            try
            {
                if (trimmed.StartsWith("S-", StringComparison.OrdinalIgnoreCase))
                {
                    var sid = new SecurityIdentifier(trimmed);
                    return new GroupPermission { PrincipalSid = sid.Value, PrincipalName = TranslateToName(sid) ?? sid.Value };
                }

                var account = new NTAccount(trimmed);
                var resolved = (SecurityIdentifier)account.Translate(typeof(SecurityIdentifier));
                return new GroupPermission { PrincipalSid = resolved.Value, PrincipalName = TranslateToName(resolved) ?? trimmed };
            }
            catch (IdentityNotMappedException)
            {
                return null;
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (SystemException exception) // domain not reachable
            {
                Logging.Warn("Unable to resolve account: " + exception.Message);
                return null;
            }
        }

        private static string TranslateToName(SecurityIdentifier sid)
        {
            try
            {
                return ((NTAccount)sid.Translate(typeof(NTAccount))).Value;
            }
            catch (SystemException)
            {
                return null;
            }
        }

        internal void AddEntry(GroupPermission entry)
        {
            DataGridViewRow existing = this.grid.Rows.Cast<DataGridViewRow>()
                .FirstOrDefault(row => string.Equals(((GroupPermission)row.Tag).PrincipalSid, entry.PrincipalSid,
                    StringComparison.OrdinalIgnoreCase));

            if (existing != null)
            {
                existing.Selected = true;
                return;
            }

            if (entry.Level == PermissionLevel.None)
                entry.Permission = (int)PermissionLevel.Read;

            int index = this.grid.Rows.Add(entry.PrincipalName ?? entry.PrincipalSid, levelNames[(int)entry.Level - 1]);
            DataGridViewRow added = this.grid.Rows[index];
            added.Tag = entry;
            added.Cells[ACCOUNT_COLUMN].ToolTipText = entry.PrincipalSid;
        }

        private void InitializeControls()
        {
            this.Text = this.group != null
                ? string.Format("Permissions of folder '{0}'", this.group.Name)
                : "Permissions of the whole database";
            this.Font = SystemFonts.MessageBoxFont;
            this.AutoScaleMode = AutoScaleMode.Font;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MinimizeBox = false;
            this.MaximizeBox = false;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.ClientSize = new Size(480, 420);
            this.MinimumSize = new Size(400, 340);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(8),
                ColumnCount = 3,
                RowCount = 6
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            this.privateCheckBox.Text = "&Private folder (only I see it with its subfolders)";
            this.privateCheckBox.AutoSize = true;
            this.privateCheckBox.Visible = this.group != null;
            this.privateCheckBox.CheckedChanged += (sender, args) => this.UpdateControlsState();
            layout.Controls.Add(this.privateCheckBox, 0, 0);
            layout.SetColumnSpan(this.privateCheckBox, 3);

            this.restrictCheckBox.Text = this.group != null
                ? "&Own permissions (otherwise the folder inherits permissions of its parent)"
                : "&Restrict access (otherwise everybody may do everything)";
            this.restrictCheckBox.AutoSize = true;
            this.restrictCheckBox.CheckedChanged += (sender, args) => this.UpdateControlsState();
            layout.Controls.Add(this.restrictCheckBox, 0, 1);
            layout.SetColumnSpan(this.restrictCheckBox, 3);

            this.InitializeGrid();
            layout.Controls.Add(this.grid, 0, 2);
            layout.SetColumnSpan(this.grid, 3);

            this.accountTextBox.Dock = DockStyle.Fill;
            layout.Controls.Add(this.accountTextBox, 0, 3);
            this.addButton.Text = "&Add";
            this.addButton.AutoSize = true;
            this.addButton.Click += this.AddButton_Click;
            layout.Controls.Add(this.addButton, 1, 3);
            this.removeButton.Text = "Re&move";
            this.removeButton.AutoSize = true;
            this.removeButton.Click += this.RemoveButton_Click;
            layout.Controls.Add(this.removeButton, 2, 3);

            var hint = new Label
            {
                AutoSize = true,
                Text = "Enter DOMAIN\\user, DOMAIN\\group, a security identifier or a part of the name to search Active Directory.\r\nMembers of the group get its permission.\r\n" +
                       "Read: connect. Edit: change connections. Manage: also folders and permissions."
            };
            layout.Controls.Add(hint, 0, 4);
            layout.SetColumnSpan(hint, 3);

            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
            this.cancelButton.Text = "Cancel";
            this.cancelButton.DialogResult = DialogResult.Cancel;
            this.okButton.Text = "OK";
            this.okButton.Click += this.OkButton_Click;
            buttons.Controls.Add(this.cancelButton);
            buttons.Controls.Add(this.okButton);
            layout.Controls.Add(buttons, 0, 5);
            layout.SetColumnSpan(buttons, 3);

            this.Controls.Add(layout);
            this.AcceptButton = this.okButton;
            this.CancelButton = this.cancelButton;
        }

        private void InitializeGrid()
        {
            this.grid.Dock = DockStyle.Fill;
            this.grid.AllowUserToAddRows = false;
            this.grid.AllowUserToDeleteRows = false;
            this.grid.RowHeadersVisible = false;
            this.grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            this.grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            this.grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Account", ReadOnly = true, FillWeight = 70 });
            var permissionColumn = new DataGridViewComboBoxColumn { HeaderText = "Permission", FillWeight = 30, FlatStyle = FlatStyle.Flat };
            permissionColumn.Items.AddRange(levelNames.Cast<object>().ToArray());
            this.grid.Columns.Add(permissionColumn);
            this.grid.CellValueChanged += this.Grid_CellValueChanged;
            this.grid.CurrentCellDirtyStateChanged += (sender, args) =>
            {
                if (this.grid.IsCurrentCellDirty)
                    this.grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
        }

        private void LoadPermissions()
        {
            int? groupId = this.group != null ? this.group.Id : (int?)null;
            List<GroupPermission> entries = this.access.GetPermissions(groupId);
            foreach (GroupPermission entry in entries)
            {
                this.AddEntry(entry);
            }

            this.restrictCheckBox.Checked = entries.Count > 0;
            if (this.group != null)
            {
                this.privateCheckBox.Checked = AccessRules.IsReallyPrivate(this.group.OwnerSid, this.group.IsPrivate);
                this.privateCheckBox.Enabled = CanChangePrivacy(this.access, this.group);
            }

            if (entries.Count == 0)
            {
                // suggest the current user, otherwise the restriction locks out its author
                AccessPrincipal principal = this.access.Principal;
                this.AddEntry(new GroupPermission
                {
                    PrincipalSid = principal.UserSid,
                    PrincipalName = principal.UserName,
                    Permission = (int)PermissionLevel.Manage
                });
            }

            this.UpdateControlsState();
        }

        private void UpdateControlsState()
        {
            bool isPrivate = this.privateCheckBox.Visible && this.privateCheckBox.Checked;
            this.restrictCheckBox.Enabled = !isPrivate;
            bool editable = this.restrictCheckBox.Checked && !isPrivate;
            this.grid.Enabled = editable;
            this.accountTextBox.Enabled = editable;
            this.addButton.Enabled = editable;
            this.removeButton.Enabled = editable;
        }

        private void Grid_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != PERMISSION_COLUMN)
                return;

            DataGridViewRow row = this.grid.Rows[e.RowIndex];
            var entry = (GroupPermission)row.Tag;
            if (entry == null)
                return;

            int index = Array.IndexOf(levelNames, row.Cells[PERMISSION_COLUMN].Value as string);
            entry.Permission = index + 1;
        }

        /// <summary>
        /// Searches users and groups in Active Directory, replaceable in tests.
        /// </summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal Func<string, List<DirectoryAccount>> DirectorySearch { get; set; } = ActiveDirectoryAccounts.Search;

        /// <summary>
        /// Lets the user choose from more found accounts, replaceable in tests.
        /// </summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal Func<List<DirectoryAccount>, List<DirectoryAccount>> SelectAccounts { get; set; }

        private void AddButton_Click(object sender, EventArgs e)
        {
            Cursor previous = this.Cursor;
            this.Cursor = Cursors.WaitCursor;
            string error;
            try
            {
                error = this.AddAccount(this.accountTextBox.Text);
            }
            finally
            {
                this.Cursor = previous;
            }

            if (error != null)
                MessageBox.Show(this, error, this.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        /// <summary>
        /// Adds account entered exactly (DOMAIN\name or SID), otherwise found in Active Directory.
        /// Returns message for the user, if no account was added, otherwise null.
        /// </summary>
        internal string AddAccount(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return "Enter the account or a part of its name.";

            GroupPermission resolved = ResolveAccount(text);
            if (resolved != null)
            {
                this.AddReadEntry(resolved);
                return null;
            }

            List<DirectoryAccount> found;
            try
            {
                found = this.DirectorySearch(text);
            }
            catch (InvalidOperationException exception)
            {
                return "The account wasn't found. " + exception.Message;
            }

            if (found.Count > 1)
                found = (this.SelectAccounts ?? this.ShowAccountsSelection)(found);
            else if (found.Count == 0)
                return string.Format("No user or group matching '{0}' was found.", text.Trim());

            foreach (DirectoryAccount account in found)
            {
                this.AddReadEntry(new GroupPermission { PrincipalSid = account.Sid, PrincipalName = account.Name });
            }

            return null;
        }

        private void AddReadEntry(GroupPermission entry)
        {
            entry.Permission = (int)PermissionLevel.Read;
            this.AddEntry(entry);
            this.accountTextBox.Clear();
        }

        private List<DirectoryAccount> ShowAccountsSelection(List<DirectoryAccount> accounts)
        {
            using (var form = new Form())
            using (var list = new ListBox())
            {
                form.Text = "Select users or groups";
                form.Font = this.Font;
                form.AutoScaleMode = AutoScaleMode.Font;
                form.StartPosition = FormStartPosition.CenterParent;
                form.ShowInTaskbar = false;
                form.MinimizeBox = false;
                form.MaximizeBox = false;
                form.ClientSize = new Size(420, 300);
                list.Dock = DockStyle.Fill;
                list.SelectionMode = SelectionMode.MultiExtended;
                list.Items.AddRange(accounts.Cast<object>().ToArray());
                var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Bottom, AutoSize = true };
                var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK };
                buttons.Controls.Add(cancel);
                buttons.Controls.Add(ok);
                list.DoubleClick += (sender, args) => form.DialogResult = DialogResult.OK;
                form.Controls.Add(list);
                form.Controls.Add(buttons);
                form.AcceptButton = ok;
                form.CancelButton = cancel;

                if (form.ShowDialog(this) != DialogResult.OK)
                    return new List<DirectoryAccount>();

                return list.SelectedItems.Cast<DirectoryAccount>().ToList();
            }
        }

        private void RemoveButton_Click(object sender, EventArgs e)
        {
            foreach (DataGridViewRow row in this.grid.SelectedRows.Cast<DataGridViewRow>().ToList())
            {
                this.grid.Rows.Remove(row);
            }
        }

        private void OkButton_Click(object sender, EventArgs e)
        {
            string error = this.Save();
            if (error != null)
            {
                MessageBox.Show(this, error, this.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        /// <summary>
        /// Stores the permissions and privacy of the folder. Returns message for the user, if something has to be corrected,
        /// otherwise null.
        /// </summary>
        internal string Save()
        {
            this.grid.EndEdit();
            if (this.restrictCheckBox.Checked && this.grid.Rows.Count == 0)
                return "Add at least one account or don't restrict the access.";

            try
            {
                int? groupId = this.group != null ? this.group.Id : (int?)null;
                this.access.SetPermissions(groupId, this.Entries);
                this.SavePrivacy();
                return null;
            }
            catch (AccessDeniedException exception)
            {
                return exception.Message;
            }
        }

        private void SavePrivacy()
        {
            if (this.group == null || !this.privateCheckBox.Enabled)
                return;

            bool isPrivate = this.privateCheckBox.Checked;
            if (AccessRules.IsReallyPrivate(this.group.OwnerSid, this.group.IsPrivate) == isPrivate)
                return;

            this.group.IsPrivate = isPrivate;
            this.groups.Update(this.group);
        }
    }
}
