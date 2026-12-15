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

An existing SQL Server database created by older Terminals versions works without changes. "Create schema" registers it as version 1 and upgrades it to the latest version.

Schema versions:

* **1** - tables of Terminals 3.x and 4.0.
* **2** - audit: `Favorites` remembers who changed the connection last time, when and from which workstation (`ModifiedBy`, `ModifiedAt`, `ModifiedFrom`), `History` stores also the user name and workstation of each connection (`UserName`, `MachineName`).
* **3** - private items and permissions: `Favorites`, `Groups` and `Credentials` remember their owner (`OwnerSid`, security identifier of the Windows account) and if they are private (`IsPrivate`). The `GroupPermissions` table assigns permissions of folders to Windows accounts and groups. See [Private items and permissions](#private-items-and-permissions).

Terminals works also with the older schema version, only without the newer features. Older Terminals versions can still use the upgraded database, the new columns are optional.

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
* **Set password** > **Change database password**: Configure the database with new database password. You will be prompted to provide old and new password like in other password resets. If old password doesn't match, you will be not able to apply new password. Depending on content of your database this procedure can take a while, because it requires to update all already stored passwords.
* **Set password** > **Use authenticated password format**: Converts all passwords protected by the database password to the authenticated format (AES-256-CBC with HMAC-SHA256), which detects modified or forged values. Terminals older than version 5.0 can't read the converted passwords, so convert them only when all users of the database use version 5.0 or newer. The conversion uses the database password typed above, runs in one transaction and keeps the database key, so other running Terminals 5 clients continue to work; they start to write the new format after restart. Until the conversion, new databases keep the format readable by all versions. The conversion can't be undone from Terminals.
* **Test connection**: Tries to connect to the database using the current values. Not only the connection string is checked, but also the database password. If the database is empty, the test fails, use "Create schema" first.
* **Create schema**: Creates or upgrades the Terminals tables in the selected database.

The connection string and the database password are stored as a part of application configuration in encrypted form. If the database isn't available during application startup, you are asked, if you want to switch back to the file store.

![Sql Persistence](Store-data-in-SQL-database_Terminals_SqlPersistence.PNG)

## SQL store behavior

* **Concurrent changes:** If you save a connection, which was changed by someone else since you opened it, Terminals tells you who changed it, when and from which workstation, and lists the values different from yours. You decide, if your changes overwrite the stored connection, or if your changes are discarded and the stored connection is loaded. Groups and stored credentials are saved without this check, the last change wins.
* **Refresh:** Terminals checks the database each 30 seconds and loads only new and changed connections. So wait few seconds after your colleague saves favorite changes.
* **Private items and permissions:** with schema version 3, see below. With older schema all team members share complete database content.
* Database password updates are done in transaction. It should be secure to update all your stored passwords, if you already have them stored by clients.
* If you forget the database password, clear the value of the "MasterPasswordKey" row in the Options table. In this case, there is no restore. All your passwords protected by this database password are lost.

## Private items and permissions

Requires schema version 3 ("Create schema" upgrades the database, SQLite is upgraded automatically). Users are identified by their Windows account, permissions can be assigned also to Windows and Active Directory groups. Membership of the current user in groups is read from its Windows logon, no LDAP query is needed.

**Private items.** A connection, folder (group) or stored credential marked as "**Private (only me)**" is visible only to the account, which created it. Use the check box in connection properties, in the credential editor, or "Private folder" in folder permissions. Subfolders of a private folder are private too. Only the owner can make an item private or shared again. Items created before the upgrade have no owner; the first user, who makes such item private, becomes its owner.

User name, domain and password of a private connection or credential are encrypted by the Windows account of the owner (DPAPI), not by the database password. Nobody else can read them, not even directly from the database. DPAPI keys are part of the Windows user profile: on another computer without roaming profile the owner has to enter the passwords again. The same applies to the RD Gateway credentials of a private connection.

**Permissions.** Without any permission the database is open and everybody may do everything, like before. Right click the empty space in the favorites tree and select "**Database permissions...**" to restrict it, or right click a folder and select "**Permissions...**". Each entry assigns one of the levels to an account or group:

| Level | Allows |
| --- | --- |
| Read | see the folder and connect to its connections |
| Edit | also add, change, delete connections in the folder and move them between folders |
| Manage | also create, rename and delete subfolders and change permissions of the folder |

* Database permissions apply to connections and credentials outside of folders and to folders without own permissions. Whoever has Manage on the whole database is an administrator and manages all shared folders.
* A folder without own permissions inherits the permissions of its parent. Own permissions replace the inherited ones, so a folder can be hidden also from people, who see its parent. A folder hidden for the user is not shown, its visible subfolders are shown under its nearest visible parent.
* A connection in more folders gets the highest permission of them. The author of a connection, which isn't in any folder yet, can still change it.
* Shared credentials are visible to everybody, because connections in any folder may use them; changing them needs Edit on the whole database.
* Terminals doesn't let you remove your own Manage permission, so the database can't lose its last administrator by mistake.
* To add an account, type `DOMAIN\user`, `DOMAIN\group` or a security identifier and click "Add". Any other text searches users and groups in Active Directory of your domain (by account name, display name, first or last name); if more of them match, select them in the list.
* Changes of permissions apply to other users at the next refresh (within 30 seconds).

**Limits.** All clients connect to the database with the same login from the connection string, so the permissions are enforced by Terminals, not by the database. Anybody who knows the database login can read and change the rows directly with other tools; only the values of private items stay confidential. Older Terminals versions ignore owners and permissions, so don't let them use a database with permissions. Copying data to another store copies only the items visible to you.

## How to copy the data between stores

Changing the data store in options doesn't copy, change or remove any data. If you use more stores, their data are isolated, but they share the application configuration. To switch between data store types you have to restart the application.

To copy the data use "**File > Copy data between stores...**":

1. Select the direction: from the current store to the other store, or back.
2. Select the other store: the favorites file (only if the current store is a database) or a database of any supported type with its connection string and database password. "Test connection" checks it.
3. Select, if the stored credentials should be copied, and what to do with a connection, which already exists in the target store by name: skip it, overwrite it, or add the copy with new name.
4. Click "**Copy**".

The connections are copied with all properties, groups (including their hierarchy), stored credentials and custom icons. Passwords are decrypted and encrypted again by the target store, because the file uses the application master password and each database its database password. Groups and credential sets with the same name in the target store are reused. History isn't copied. An empty target database gets the tables created; the user needs rights to create tables.

Typical use: start with the favorites file, configure a database, copy the data into it and switch the data store to the database. Or move the team database from SQL Server to PostgreSQL.

## For developers

The database layer uses Dapper with one SQL dialect per database (`Source/Terminals/Data/Sql`). SQL commands are written once with `[bracket]` quoted identifiers and translated by the dialect. Schema scripts are in `Data/Sql/Migrations/<dialect>`, numbered `NNN_Description.sql`.

The shared persistence contract tests run against all databases. SQL Server tests need LocalDB, SQLite needs nothing. PostgreSQL, MySQL and MariaDB tests run only, when these environment variables contain a connection string of a user, who can create databases (the tests create the `terminals_contract_tests` database):

* `TERMINALS_TEST_POSTGRESQL`, e.g. `Host=localhost;Port=5432;Username=postgres;Password=...`
* `TERMINALS_TEST_MYSQL`, e.g. `Server=localhost;Port=3306;User ID=root;Password=...`
* `TERMINALS_TEST_MARIADB`, the same format as MySQL

Without them the tests are skipped. The CI build tests PostgreSQL and MySQL.

Optimistic locking: each favorite keeps the row version loaded from the database (`Version` column, PostgreSQL `xmin`). Update of the favorite contains the version in its condition; if no row is updated and the favorite still exists, `ConcurrentUpdateException` rolls back the transaction and `DataDispatcher.UpdateConflict` asks the user. Without event handler the last update wins. Every update of a favorite or its details changes the row version, so the other clients find the change by the periodical refresh, which loads only identifiers and versions of all favorites.
