# How to store data in SQL database

Note: This feature is under active development and isn't present in any of published versions.

Terminals supports two possibilities how to store user data. If you don't change any application options the data are saved into local xml based files (for more details see [Backup and restore settings files](Backup-and-restore-settings-files.md)). Because the possibilities of sharing files are limited, the same functionality is available using a database.

## Supported databases

| Database | Versions | Typical use | Schema |
| --- | --- | --- | --- |
| Microsoft SQL Server (incl. Express and LocalDB) | 2008 and newer | team, existing installations | created by "Create schema" or from the empty database in `Resources\Database` |
| SQLite | bundled | one user on one computer | created automatically on startup |
| PostgreSQL | 12 and newer | team | created by "Create schema" |
| MySQL / MariaDB | MySQL 8, MariaDB 10.5 and newer | team | created by "Create schema" |

SQLite stores everything in one local file. Don't put the file on a network share used by more computers at once, SQLite locking doesn't work reliably over SMB. For a team use a database server.

## How to create the database

The database is used only as a simple store. It contains a few tables and relations, no stored procedures, triggers (except SQLite) or other logic. Terminals creates and upgrades the tables itself:

1. Create an empty database on the server (PostgreSQL, MySQL/MariaDB, SQL Server). SQLite needs no preparation, the file is created when Terminals starts.
2. In application options select the database type and fill the connection.
3. Click "**Create schema**". The user from the connection string needs rights to create tables. The database records applied changes in the `SchemaVersions` table, so the button can be used again after an upgrade of Terminals to upgrade the tables.

Server databases are never changed automatically on startup, because common users usually don't have rights to change the schema. Let the administrator click "Create schema" once with a privileged account; the team can then connect with a user having only read and write rights to the data.

An existing SQL Server database created by older Terminals versions works without changes. "Create schema" only registers it as version 1.

## How to configure the connection

To distribute the database connection in your environment, start Terminals on one of your machines, go to application options and under "**Data Store**" select "**Database**" and the database type.

* **Microsoft SQL Server** has its own editor:
  * **Server Name** "..." button: Use Sql browser service to locate SQL instances in your network
  * **Database** "..." button: Locate all available databases attached to the selected database server instance
  * **Advanced**: Shows all properties of the MS SQL connection string, like timeouts etc.
* **Other databases** are configured by the **connection string**. An example is offered, when you select the database type:
  * SQLite: `Data Source=C:\Users\me\AppData\Roaming\Terminals\Data\Terminals.db`, the "**Database file...**" button selects the file
  * PostgreSQL: `Host=server;Port=5432;Database=terminals;Username=terminals;Password=...` (see Npgsql connection string documentation)
  * MySQL / MariaDB: `Server=server;Port=3306;Database=terminals;User ID=terminals;Password=...` (see MySqlConnector connection string documentation)
* **Database password**: Because we have to protect the shared content stored in the database, the database is protected by this password. The password is checked when Terminals starts. Note, that this is not the application master password, nor the connection string password. Default database password is empty.
* **Set password**: Configure the database with new database password. You will be prompted to provide old and new password like in other password resets. If old password doesn't match, you will be not able to apply new password. Depending on content of your database this procedure can take a while, because it requires to update all already stored passwords.
* **Test connection**: Tries to connect to the database using the current values. Not only the connection string is checked, but also the database password. If the database is empty, the test fails, use "Create schema" first.
* **Create schema**: Creates or upgrades the Terminals tables in the selected database.

The connection string and the database password are stored as a part of application configuration in encrypted form. If the database isn't available during application startup, you are asked, if you want to switch back to the file store.

![Sql Persistence](Store-data-in-SQL-database_Terminals_SqlPersistence.PNG)

## SQL store behavior

* Only simple concurrent updates are implemented. E.g. In some cases the database request may fail. In this case restart the application
* Simple refresh is done each 30 seconds. So wait few seconds after your colleague saves favorite changes
* There are no private favorites or credentials. All team members share complete database content
* The database is shared for all users, there is no possibility to isolate favorites for each user. There is no user or groups management.
* Database password updates are done in transaction. It should be secure to update all your stored passwords, if you already have them stored by clients.
* If you forget the database password, clear the value of the "MasterPasswordKey" row in the Options table. In this case, there is no restore. All your passwords protected by this database password are lost.

## How to migrate the data from files to the database

* To switch between data store types you have to restart the application
* Changing the data store doesn't copy, change or remove any data
* If you use both data stores, their data are isolated, but they share application configuration
* There is no possibility to combine favorites between file store and database store
* To migrate the content you have to export favorites, restart the application and import the exported content

## For developers

The database layer uses Dapper with one SQL dialect per database (`Source/Terminals/Data/Sql`). SQL commands are written once with `[bracket]` quoted identifiers and translated by the dialect. Schema scripts are in `Data/Sql/Migrations/<dialect>`, numbered `NNN_Description.sql`.

The shared persistence contract tests run against all databases. SQL Server tests need LocalDB, SQLite needs nothing. PostgreSQL, MySQL and MariaDB tests run only, when these environment variables contain a connection string of a user, who can create databases (the tests create the `terminals_contract_tests` database):

* `TERMINALS_TEST_POSTGRESQL`, e.g. `Host=localhost;Port=5432;Username=postgres;Password=...`
* `TERMINALS_TEST_MYSQL`, e.g. `Server=localhost;Port=3306;User ID=root;Password=...`
* `TERMINALS_TEST_MARIADB`, the same format as MySQL

Without them the tests are skipped. The CI build tests PostgreSQL and MySQL.
