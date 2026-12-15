using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Terminals.Configuration;
using Terminals.Connections;
using Terminals.Data;
using Terminals.Data.DB;
using Terminals.Data.Sql;

namespace Terminals.Forms
{
    /// <summary>
    /// Copies favorites, groups and stored credentials between the store used by the application
    /// and another store (favorites file or any supported database), in both directions.
    /// </summary>
    internal partial class CopyDataForm : Form
    {
        private readonly IPersistence persistence;

        private readonly ConnectionManager connectionManager;

        private readonly FavoriteIcons favoriteIcons;

        private readonly DbDialects dialects = new DbDialects();

        private IDbDialect SelectedDialect
        {
            get { return this.providerComboBox.SelectedItem as IDbDialect; }
        }

        private bool CurrentIsFile
        {
            get { return this.persistence.TypeId == FilePersistence.TYPE_ID; }
        }

        internal CopyDataForm(IPersistence persistence, ConnectionManager connectionManager, FavoriteIcons favoriteIcons)
        {
            this.persistence = persistence;
            this.connectionManager = connectionManager;
            this.favoriteIcons = favoriteIcons;
            this.InitializeComponent();
            this.FillControls();
        }

        private void FillControls()
        {
            this.lblCurrentStore.Text = "Current store: " + this.DescribeCurrentStore();

            this.providerComboBox.DisplayMember = "DisplayName";
            this.providerComboBox.Items.AddRange(this.dialects.All.Cast<object>().ToArray());
            this.providerComboBox.SelectedItem = this.dialects.Find(SqliteDialect.ID) ?? this.dialects.Default;

            this.duplicatesComboBox.Items.AddRange(new object[]
            {
                "Skip it, keep the existing connection",
                "Overwrite the existing connection",
                "Add the copy with new name"
            });
            this.duplicatesComboBox.SelectedIndex = 0;

            // the file is the current store, so the other one has to be a database
            this.rbtnOtherFile.Enabled = !this.CurrentIsFile;
            this.rbtnOtherFile.Checked = !this.CurrentIsFile;
            this.rbtnOtherDatabase.Checked = this.CurrentIsFile;
            this.UpdateDatabaseControls();
        }

        private string DescribeCurrentStore()
        {
            if (this.CurrentIsFile)
                return "Favorites file";

            IDbDialect configured = this.dialects.Find(Settings.Instance.DatabaseProvider) ?? this.dialects.Default;
            return configured.DisplayName + " database";
        }

        private void OnOtherStoreTypeChanged(object sender, EventArgs e)
        {
            this.UpdateDatabaseControls();
        }

        private void OnProviderSelectedIndexChanged(object sender, EventArgs e)
        {
            IDbDialect dialect = this.SelectedDialect;
            if (dialect != null)
                this.txtConnectionString.Text = dialect.DefaultConnectionString;

            this.UpdateDatabaseControls();
        }

        private void UpdateDatabaseControls()
        {
            bool database = this.rbtnOtherDatabase.Checked;
            this.providerComboBox.Enabled = database;
            this.txtConnectionString.Enabled = database;
            this.txtDatabasePassword.Enabled = database;
            this.btnTest.Enabled = database;
            IDbDialect dialect = this.SelectedDialect;
            this.btnBrowseDatabaseFile.Visible = dialect != null && dialect.Id == SqliteDialect.ID;
            this.btnBrowseDatabaseFile.Enabled = database;
        }

        private void OnBtnBrowseDatabaseFileClick(object sender, EventArgs e)
        {
            var builder = this.SelectedDialect.CreateConnectionStringBuilder(this.txtConnectionString.Text);
            object currentFile;
            builder.TryGetValue("Data Source", out currentFile);

            using (var dialog = new SaveFileDialog())
            {
                dialog.Title = "Select SQLite database file";
                dialog.Filter = "SQLite database (*.db;*.sqlite)|*.db;*.sqlite|All files (*.*)|*.*";
                dialog.OverwritePrompt = false;
                dialog.FileName = currentFile as string ?? SqliteDialect.DEFAULT_FILE_NAME;
                if (!string.IsNullOrEmpty(dialog.FileName) && Path.IsPathRooted(dialog.FileName))
                    dialog.InitialDirectory = Path.GetDirectoryName(dialog.FileName);

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                builder["Data Source"] = dialog.FileName;
                this.txtConnectionString.Text = builder.ToString();
            }
        }

        private void OnBtnTestClick(object sender, EventArgs e)
        {
            string message = this.TestDatabase();
            MessageBox.Show(this, message, this.Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private string TestDatabase()
        {
            try
            {
                SqlDatabase database = DatabaseConnections.CreateDatabase(this.SelectedDialect, this.txtConnectionString.Text);
                int version = new SchemaMigrator(database).GetCurrentVersion();
                if (version == 0)
                    return "Connected. The database is empty, the tables will be created when the data are copied into it.";

                TestConnectionResult result = DatabaseConnections.TestConnection(database, this.txtDatabasePassword.Text);
                return result.Successful ? "Connected." : "Connection failed: " + result.ErroMessage;
            }
            catch (Exception exception)
            {
                return "Connection failed: " + exception.Message;
            }
        }

        private void OnBtnCopyClick(object sender, EventArgs e)
        {
            bool toOther = this.rbtnToOther.Checked;
            string otherName = this.rbtnOtherFile.Checked ? "favorites file" : this.SelectedDialect.DisplayName + " database";
            string question = toOther
                ? string.Format("Copy all connections from the current store to the {0}?", otherName)
                : string.Format("Copy all connections from the {0} to the current store?", otherName);

            if (MessageBox.Show(this, question, this.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            this.Copy(toOther);
        }

        private void Copy(bool toOther)
        {
            Cursor previous = this.Cursor;
            this.Cursor = Cursors.WaitCursor;
            this.lblResult.Text = "Copying...";
            this.Refresh();

            try
            {
                IPersistence other = this.CreateOtherStore().Open(this.persistence, toOther, this.favoriteIcons, this.connectionManager);
                IPersistence source = toOther ? this.persistence : other;
                IPersistence target = toOther ? other : this.persistence;
                var copy = new PersistenceCopy(source, target, this.favoriteIcons, this.CreateOptions());
                PersistenceCopyResult result = copy.Run();
                this.lblResult.Text = result.ToString();
            }
            catch (Exception exception)
            {
                Logging.Error("Unable to copy data between stores", exception);
                this.lblResult.Text = string.Empty;
                MessageBox.Show(this, "Unable to copy the data:\r\n" + exception.Message, this.Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                this.Cursor = previous;
            }
        }

        private OtherStore CreateOtherStore()
        {
            if (this.rbtnOtherFile.Checked)
                return OtherStore.File();

            return OtherStore.Database(this.SelectedDialect, this.txtConnectionString.Text, this.txtDatabasePassword.Text);
        }

        private PersistenceCopyOptions CreateOptions()
        {
            return new PersistenceCopyOptions
            {
                CopyCredentials = this.chkCopyCredentials.Checked,
                Duplicates = (DuplicateFavorites)this.duplicatesComboBox.SelectedIndex
            };
        }
    }
}
