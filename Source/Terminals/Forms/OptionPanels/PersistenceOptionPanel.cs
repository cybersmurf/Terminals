using System;
#if NETFRAMEWORK
using System.Data.SqlClient;
#else
using Microsoft.Data.SqlClient;
#endif
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Terminals.Configuration;
using Terminals.Data;
using Terminals.Data.DB;
using Terminals.Data.Sql;
using System.Collections.Generic;
using Terminals.Forms.Controls;

namespace Terminals.Forms
{
    internal partial class PersistenceOptionPanel : UserControl, IOptionPanel
    {
        /// <summary>
        /// don't depend only on the user control properties.
        /// Using this instance we are able to update all connections string properties,
        /// because some of them are edited only in "advanced properties" window.
        /// </summary>
        private SqlConnectionStringBuilder connectionStringBuilder;

        private readonly Settings settings = Settings.Instance;

        private readonly DbDialects dialects = new DbDialects();

        private const string PASSWORD_FORMAT_HEADER = "Authenticated password format";

        private ContextMenuStrip passwordMenu;

        /// <summary>
        /// Gets the dialect selected by the user. SQL Server has its own editor,
        /// other databases are configured by connection string.
        /// </summary>
        private IDbDialect dialect = new SqlServerDialect();

        private bool IsSqlServer
        {
            get { return this.dialect is SqlServerDialect; }
        }

        private string ConnectionString
        {
            get
            {
                if (!this.IsSqlServer)
                    return this.txtConnectionString.Text.Trim();

                this.FillSqlConnectionStringBuilder();
                return this.connectionStringBuilder.ToString();
            }
            set
            {
                if (!this.IsSqlServer)
                {
                    this.txtConnectionString.Text = value;
                    return;
                }

                var newConnectionStringBuilder = new SqlConnectionStringBuilder(value);
                this.FillSqlControlsFromConnecitonBuilder(newConnectionStringBuilder);
            }
        }

        private bool IsSqlServerAuth
        {
            get
            {
                return this.sqlServerAuthenticationComboBox.Text == "SQL Server Authentication";
            }
            set
            {
                if (value)
                    this.sqlServerAuthenticationComboBox.SelectedIndex = 1;
                else
                    this.sqlServerAuthenticationComboBox.SelectedIndex = 0;
            }
        }

        private const string MESSAGE_HEADER = "Terminals - Sql connection test";

        public PersistenceOptionPanel()
        {
            InitializeComponent();
            this.providerComboBox.DisplayMember = "DisplayName";
            this.providerComboBox.Items.AddRange(this.dialects.All.Cast<object>().ToArray());
        }

        public void LoadSettings()
        {
            this.ActivateCheckBoxes();
            IDbDialect configured = this.dialects.Find(settings.DatabaseProvider) ?? this.dialects.Default;
            this.SelectDialect(configured);
            this.FillSqlUserControls();
        }

        private void SelectDialect(IDbDialect toSelect)
        {
            this.dialect = this.dialects.All.First(candidate => candidate.Id == toSelect.Id);
            this.providerComboBox.SelectedItem = this.dialect;
            this.UpdateProviderControls();
        }

        private void OnProviderComboBoxSelectedIndexChanged(object sender, EventArgs e)
        {
            var selected = this.providerComboBox.SelectedItem as IDbDialect;
            if (selected == null || selected == this.dialect)
                return;

            this.dialect = selected;
            this.UpdateProviderControls();
            // the configured connection string belongs to another database type, offer an example
            this.ConnectionString = this.GetConnectionStringToEdit();
        }

        private string GetConnectionStringToEdit()
        {
            bool configuredDialect = this.dialect == (this.dialects.Find(settings.DatabaseProvider) ?? this.dialects.Default);
            if (configuredDialect && !String.IsNullOrEmpty(settings.ConnectionString))
                return settings.ConnectionString;

            return this.dialect.DefaultConnectionString;
        }

        private void UpdateProviderControls()
        {
            bool sqlServer = this.IsSqlServer;
            Control[] sqlServerControls =
            {
                this.lblServerName, this.serversComboBox, this.btnSearch, this.queryLabel, this.lblAuthentication,
                this.sqlServerAuthenticationComboBox, this.sqlServerAuthPanel, this.lblDatabase, this.databaseCombobox,
                this.btnDatabases, this.btnAdvanced
            };

            foreach (Control control in sqlServerControls)
            {
                control.Visible = sqlServer;
            }

            this.queryLabel.Visible = false;
            this.tableQueryLabel.Visible = false;
            this.genericConnectionPanel.Visible = !sqlServer;
            this.btnBrowseDatabaseFile.Visible = this.dialect is SqliteDialect;
        }

        private void ActivateCheckBoxes()
        {
            // we have to check both, because when false, the user control only uncheck
            bool filePersistence = settings.PersistenceType == FilePersistence.TYPE_ID;
            this.rbtnSqlPersistence.Checked = !filePersistence;
            this.rbtnFilePersistence.Checked = filePersistence;
        }

        private void FillSqlUserControls()
        {
            this.ConnectionString = this.GetConnectionStringToEdit();

            if (!string.IsNullOrEmpty(settings.DatabaseMasterPassword))
                this.txtDbPassword.Text = CredentialsPanel.HIDDEN_PASSWORD;
        }

        public void SaveSettings()
        {
            if (this.rbtnSqlPersistence.Checked)
            {
                settings.PersistenceType = SqlPersistence.TYPE_ID;
                settings.DatabaseProvider = this.dialect.Id;
                settings.ConnectionString = this.ConnectionString;
                if (this.txtDbPassword.Text != CredentialsPanel.HIDDEN_PASSWORD)
                    settings.DatabaseMasterPassword = this.txtDbPassword.Text;
            }
            else
            {
                settings.PersistenceType = FilePersistence.TYPE_ID;
                settings.DatabaseProvider = string.Empty;
                settings.ConnectionString = string.Empty;
                settings.DatabaseMasterPassword = string.Empty;
            }
        }

        private void OnRbtnFilePersistenceCheckedChanged(object sender, EventArgs e)
        {
            bool enableSqlControls = !this.rbtnFilePersistence.Checked;
            this.sqlServerOptionsPanel.Enabled = rbtnSqlPersistence.Checked;
            this.providerComboBox.Enabled = enableSqlControls;
            this.btnTestSqlConnection.Enabled = enableSqlControls;
            this.txtDbPassword.Enabled = enableSqlControls;
        }

        private void OnBntTestSqlConnectionClick(object sender, EventArgs e)
        {
            this.testLabel.Visible = true;
            string databasePassword = this.GetFilledDatabasePassword();
            var connectionProperties = new Tuple<IDbDialect, string, string>(this.dialect, this.ConnectionString, databasePassword);
            var t = Task<TestConnectionResult>.Factory.StartNew(TryTestDatabaseConnection, connectionProperties);
            t.ContinueWith(this.ShowConnectionTestResult, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private string GetFilledDatabasePassword()
        {
            if (this.txtDbPassword.Text != CredentialsPanel.HIDDEN_PASSWORD)
                return this.txtDbPassword.Text;

            return settings.DatabaseMasterPassword;
        }

        private TestConnectionResult TryTestDatabaseConnection(object objectState)
        {
            var connectionParams = objectState as Tuple<IDbDialect, string, string>;
            return DatabaseConnections.ValidateDatabaseConnection(connectionParams.Item1, connectionParams.Item2, connectionParams.Item3);
        }

        private void ShowConnectionTestResult(Task<TestConnectionResult> antecedent)
        {
            TestConnectionResult connectionResult = antecedent.Result;

            if (connectionResult.Successful)
            {
                string message = string.Format("Test connection succeeded.");
                // todo enable database versioning, see also commented code in ShowFailedConnectionTestMessage and ButtonCreateNewDatabaseClick.
                // string message = string.Format("Test connection succeeded. (Version: {0})", connectionResult.CurrentVersion);
                MessageBox.Show(message, MESSAGE_HEADER, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                ShowFailedConnectionTestMessage(connectionResult);
            }

            this.testLabel.Visible = false;
        }

        private static void ShowFailedConnectionTestMessage(TestConnectionResult connectionResult)
        {
            string message = string.Format("Test database failed.\r\nReason: {0}\r\n\r\n" +
                "If the database is empty, use 'Create schema' to create the tables.", connectionResult.ErroMessage);
            MessageBox.Show(message, MESSAGE_HEADER, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void SqlServerAuthenticationComboBoxSelectedIndexChanged(object sender, EventArgs e)
        {
            sqlServerAuthPanel.Enabled = IsSqlServerAuth;
        }

        private void RbtnSqlPersistenceCheckedChanged(object sender, EventArgs e)
        {
            sqlServerOptionsPanel.Enabled = rbtnSqlPersistence.Checked;
        }

        private void SearchServersButtonClick(object sender, EventArgs e)
        {
            this.queryLabel.Visible = true;
            var t = this.dialect.FindServersAsync();

            t.ContinueWith((antecedent) =>
                {
                    this.FillServersComboboxItems(antecedent.Result);
                    this.queryLabel.Visible = false;
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void FillServersComboboxItems(List<string> availableServers)
        {
            this.serversComboBox.Items.Clear();
            foreach (string instance in availableServers)
            {
                this.serversComboBox.Items.Add(instance);
            }
        }

        private void ButtonFindDatabasesClick(object sender, EventArgs e)
        {
            tableQueryLabel.Visible = true;
            string connectionString = FillNewGeneralConnectionString();
            var t = Task<List<string>>.Factory.StartNew((cs) => this.dialect.TryFindDatabases(cs.ToString()), connectionString);
            t.ContinueWith(this.FinishDatabasesReload, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void FinishDatabasesReload(Task<List<string>> antecedent)
        {
            object[] databases = antecedent.Result.Cast<object>().ToArray();
            this.databaseCombobox.Items.Clear();
            this.databaseCombobox.Items.AddRange(databases);
            tableQueryLabel.Visible = false;
        }

        private void ButtonAdvancedClick(object sender, EventArgs e)
        {
            using (var advancedForm = new SqlConnectionForm())
            {
                this.FillSqlConnectionStringBuilder();
                // create copy to be able cancel the edit
                var currentConnectionCopy = new SqlConnectionStringBuilder(this.connectionStringBuilder.ToString());
                advancedForm.DataSource = currentConnectionCopy;
                if (advancedForm.ShowDialog() == DialogResult.OK)
                {
                  this.FillSqlControlsFromConnecitonBuilder(currentConnectionCopy);
                }
            }
        }

        private void FillSqlConnectionStringBuilder()
        {
            if (this.connectionStringBuilder == null)
                this.connectionStringBuilder = new SqlConnectionStringBuilder();

            this.FillConnectionStringBuilder(this.connectionStringBuilder);
            this.connectionStringBuilder.InitialCatalog = this.databaseCombobox.Text;
            if (!string.IsNullOrEmpty(this.connectionStringBuilder.InitialCatalog))
              this.connectionStringBuilder.AttachDBFilename = string.Empty;
        }

        private void FillConnectionStringBuilder(SqlConnectionStringBuilder connectionBuilder)
        {
            connectionBuilder.IntegratedSecurity = !this.IsSqlServerAuth;
            if (!connectionBuilder.IntegratedSecurity)
            {
                connectionBuilder.UserID = this.sqlServerUserNameTextBox.Text;
                connectionBuilder.Password = this.sqlServerPasswordTextBox.Text;
            }

            connectionBuilder.DataSource = this.serversComboBox.Text;
        }

        private string FillNewGeneralConnectionString()
        {
            var connectionBuilder = new SqlConnectionStringBuilder(this.connectionStringBuilder.ToString());
            // fill as much as from the current, because advanced properties may be set
            this.FillConnectionStringBuilder(connectionBuilder);
            connectionBuilder.InitialCatalog = string.Empty;
            connectionBuilder.AttachDBFilename = string.Empty;
            return connectionBuilder.ToString();
        }

        private void FillSqlControlsFromConnecitonBuilder(SqlConnectionStringBuilder connectionStringBuilder)
        {
            this.connectionStringBuilder = connectionStringBuilder;
            this.serversComboBox.Text = connectionStringBuilder.DataSource;
            
            this.IsSqlServerAuth = !connectionStringBuilder.IntegratedSecurity;
            if (!connectionStringBuilder.IntegratedSecurity)
            {
                this.sqlServerUserNameTextBox.Text = connectionStringBuilder.UserID;
                this.sqlServerPasswordTextBox.Text = connectionStringBuilder.Password;
            }

            // advanced properties override possible inconsistent values.
            if (!string.IsNullOrEmpty(connectionStringBuilder.AttachDBFilename))
                connectionStringBuilder.InitialCatalog = string.Empty;
            
            this.databaseCombobox.Text = connectionStringBuilder.InitialCatalog;
        }

        private void OnBtnSetPasswordClick(object sender, EventArgs e)
        {
            if (this.passwordMenu == null)
                this.passwordMenu = this.CreatePasswordMenu();

            this.passwordMenu.Show(this.btnSetDatabasePassword, new Point(0, this.btnSetDatabasePassword.Height));
        }

        private ContextMenuStrip CreatePasswordMenu()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Change database password...", null, this.OnChangeDatabasePasswordClick);
            menu.Items.Add("Use authenticated password format...", null, this.OnUpgradePasswordFormatClick);
            this.Disposed += (sender, args) => menu.Dispose();
            return menu;
        }

        private void OnUpgradePasswordFormatClick(object sender, EventArgs e)
        {
            const string question = "Passwords protected by the database password will be stored in authenticated format, " +
                "which detects modified or forged values.\r\n\r\n" +
                "Terminals older than version 5.0 can't read the converted passwords. " +
                "Convert them only when all users of this database use version 5.0 or newer.\r\n\r\n" +
                "Convert the passwords now?";
            if (MessageBox.Show(question, PASSWORD_FORMAT_HEADER, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            this.Cursor = Cursors.WaitCursor;
            string connectionString = this.ConnectionString;
            SqlDatabase database = DatabaseConnections.CreateDatabase(this.dialect, connectionString);
            string databasePassword = this.GetFilledDatabasePassword();
            Task<TestConnectionResult> t = Task<TestConnectionResult>.Factory.StartNew(() => TryUpgradePasswordFormat(database, databasePassword));
            t.ContinueWith(task => this.ShowPasswordFormatResult(task, connectionString), TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>
        /// Returns null, if the database already uses authenticated format.
        /// </summary>
        private static TestConnectionResult TryUpgradePasswordFormat(SqlDatabase database, string databasePassword)
        {
            try
            {
                if (DatabasePasswordUpdate.UsesAuthenticatedPasswordFormat(database))
                    return null;
            }
            catch (Exception exception)
            {
                return new TestConnectionResult(exception.Message);
            }

            return DatabasePasswordUpdate.UpgradePasswordFormat(database, databasePassword);
        }

        private void ShowPasswordFormatResult(Task<TestConnectionResult> task, string connectionString)
        {
            this.Cursor = Cursors.Default;
            TestConnectionResult result = task.Result;
            if (result == null)
            {
                MessageBox.Show("The database already uses authenticated password format.", PASSWORD_FORMAT_HEADER,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else if (result.Successful)
            {
                // the database in use writes the new format immediately, the key wasn't changed
                var currentSecurity = this.settings.PersistenceSecurity as SqlPersistenceSecurity;
                if (currentSecurity != null && connectionString == this.settings.ConnectionString)
                    currentSecurity.UseAuthenticatedEncryption();

                MessageBox.Show("Passwords were converted to authenticated format.", PASSWORD_FORMAT_HEADER,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                string message = string.Format("Unable to convert the passwords:\r\n{0}", result.ErroMessage);
                MessageBox.Show(message, PASSWORD_FORMAT_HEADER, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnChangeDatabasePasswordClick(object sender, EventArgs e)
        {
            Tuple<bool, string, string> passwordPrompt = AskForDatabasePasswords();
            if (!passwordPrompt.Item1)
                return;

            this.Cursor = Cursors.WaitCursor;
            SqlDatabase database = DatabaseConnections.CreateDatabase(this.dialect, this.ConnectionString);
            var connectionProperties = new Tuple<SqlDatabase, string, string>(database, passwordPrompt.Item2, passwordPrompt.Item3);
            Task<TestConnectionResult> t = Task<TestConnectionResult>.Factory.StartNew(TrySetNewDatabasePassword, connectionProperties);
            t.ContinueWith(this.ShowPasswordSetResult, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private TestConnectionResult TrySetNewDatabasePassword(object state)
        {
            var connectionProperties = state as Tuple<SqlDatabase, string, string>;
            return DatabasePasswordUpdate.UpdateMastrerPassord(connectionProperties.Item1,
                connectionProperties.Item2, connectionProperties.Item3);
        }

        private void ShowPasswordSetResult(Task<TestConnectionResult> task)
        {
            const string header = "Set new database password";
            var result = task.Result;
            if (result.Successful)
            {
                MessageBox.Show("Password was applied successfuly.", header, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                string messsage = string.Format("There was an error, when setting new password:\r\n{0}", result.ErroMessage);
                MessageBox.Show(messsage, header, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            this.Cursor = Cursors.Default;
        }

        private Tuple<bool, string, string> AskForDatabasePasswords()
        {
            using (var passwordPrompt = new ChangePassword())
            {
                if (passwordPrompt.ShowDialog() == DialogResult.OK)
                    return new Tuple<bool, string, string>(true, passwordPrompt.OldPassword, passwordPrompt.NewPassword);
            }

            return new Tuple<bool, string, string>(false, string.Empty, string.Empty);
        }

        private void OnBtnBrowseDatabaseFileClick(object sender, EventArgs e)
        {
            var builder = this.dialect.CreateConnectionStringBuilder(this.ConnectionString);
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
                this.ConnectionString = builder.ToString();
            }
        }

        private void ButtonCreateNewDatabaseClick(object sender, EventArgs e)
        {
            const string header = "Create database schema";
            string question = string.Format("Create or upgrade the Terminals tables in selected {0} database?\r\n" +
                "The database has to exist and the user needs rights to create tables.", this.dialect.DisplayName);
            if (MessageBox.Show(question, header, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            this.Cursor = Cursors.WaitCursor;
            SqlDatabase database = DatabaseConnections.CreateDatabase(this.dialect, this.ConnectionString);
            Task<TestConnectionResult> t = Task<TestConnectionResult>.Factory.StartNew(() => MigrateSchema(database));
            t.ContinueWith(antecedent =>
                {
                    this.Cursor = Cursors.Default;
                    TestConnectionResult result = antecedent.Result;
                    if (result.Successful)
                        MessageBox.Show("Database schema is ready.", header, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    else
                        MessageBox.Show("Unable to create or upgrade the database schema:\r\n" + result.ErroMessage,
                            header, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private static TestConnectionResult MigrateSchema(SqlDatabase database)
        {
            try
            {
                new SchemaMigrator(database).Migrate();
                return new TestConnectionResult();
            }
            catch (Exception exception)
            {
                // log only the message, the stack trace doesn't help and some provider exceptions contain connection details
                Logging.Error("Unable to create or upgrade the database schema: " + exception.GetType().Name + ": " + exception.Message);
                return new TestConnectionResult(exception.Message);
            }
        }
    }
}