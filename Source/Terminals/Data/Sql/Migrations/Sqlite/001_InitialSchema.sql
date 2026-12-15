-- Schema of Terminals database version 1 for SQLite, equivalent to the SQL Server schema.
-- Lengths of texts aren't enforced by SQLite, they are validated by the application.
-- Booleans are stored as INTEGER 0/1, dates as TEXT.
-- [Version] replaces SQL Server timestamp, it is increased by trigger on each update of the row.

CREATE TABLE [CredentialBase] (
    [Id] INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    [EncryptedUserName] TEXT NULL,
    [EncryptedDomain] TEXT NULL,
    [EncryptedPassword] TEXT NULL
);

CREATE TABLE [Credentials] (
    [Id] INTEGER NOT NULL PRIMARY KEY,
    [Name] TEXT NOT NULL,
    CONSTRAINT [FK_Credentials_CredentialBase] FOREIGN KEY ([Id])
        REFERENCES [CredentialBase] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE
);

CREATE TABLE [Favorites] (
    [Id] INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    [Name] TEXT NOT NULL,
    [Protocol] TEXT NOT NULL,
    [Port] INTEGER NOT NULL,
    [ServerName] TEXT NOT NULL,
    [NewWindow] INTEGER NOT NULL,
    [DesktopShare] TEXT NULL,
    [Notes] TEXT NULL,
    [ProtocolProperties] TEXT NULL,
    [IconData] BLOB NULL,
    [Version] INTEGER NOT NULL DEFAULT 1
);

CREATE TRIGGER [TR_Favorites_Version] AFTER UPDATE ON [Favorites]
FOR EACH ROW WHEN NEW.[Version] = OLD.[Version]
BEGIN
    UPDATE [Favorites] SET [Version] = OLD.[Version] + 1 WHERE [Id] = OLD.[Id];
END;

CREATE TABLE [Groups] (
    [Id] INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    [ParentId] INTEGER NULL,
    [Name] TEXT NOT NULL,
    [Version] INTEGER NOT NULL DEFAULT 1,
    CONSTRAINT [FK_Groups_Groups] FOREIGN KEY ([ParentId]) REFERENCES [Groups] ([Id])
);

CREATE TRIGGER [TR_Groups_Version] AFTER UPDATE ON [Groups]
FOR EACH ROW WHEN NEW.[Version] = OLD.[Version]
BEGIN
    UPDATE [Groups] SET [Version] = OLD.[Version] + 1 WHERE [Id] = OLD.[Id];
END;

CREATE TABLE [FavoritesInGroup] (
    [FavoriteId] INTEGER NOT NULL,
    [GroupId] INTEGER NOT NULL,
    CONSTRAINT [PK_FavoritesInGroup] PRIMARY KEY ([FavoriteId], [GroupId]),
    CONSTRAINT [FK_FavoritesInGroup_Favorites] FOREIGN KEY ([FavoriteId])
        REFERENCES [Favorites] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE,
    CONSTRAINT [FK_FavoritesInGroup_Groups] FOREIGN KEY ([GroupId])
        REFERENCES [Groups] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE
);

CREATE TABLE [BeforeConnectExecute] (
    [FavoriteId] INTEGER NOT NULL PRIMARY KEY,
    [Enabled] INTEGER NOT NULL,
    [Command] TEXT NULL,
    [CommandArguments] TEXT NULL,
    [InitialDirectory] TEXT NULL,
    [WaitForExit] INTEGER NOT NULL,
    CONSTRAINT [FK_BeforeConnectExecute_Favorites] FOREIGN KEY ([FavoriteId])
        REFERENCES [Favorites] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE
);

CREATE TABLE [DisplayOptions] (
    [FavoriteId] INTEGER NOT NULL PRIMARY KEY,
    [Height] INTEGER NULL,
    [Width] INTEGER NULL,
    [Size] INTEGER NULL,
    [Colors] INTEGER NULL,
    CONSTRAINT [FK_DisplayOptions_Favorites] FOREIGN KEY ([FavoriteId])
        REFERENCES [Favorites] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE
);

CREATE TABLE [Security] (
    [FavoriteId] INTEGER NOT NULL PRIMARY KEY,
    [CredentialId] INTEGER NULL,
    [CredentialBaseId] INTEGER NULL,
    CONSTRAINT [FK_Security_Favorites] FOREIGN KEY ([FavoriteId])
        REFERENCES [Favorites] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE,
    CONSTRAINT [FK_Security_CredentialBase] FOREIGN KEY ([CredentialBaseId]) REFERENCES [CredentialBase] ([Id])
);

CREATE TABLE [History] (
    [FavoriteId] INTEGER NOT NULL,
    [Date] TEXT NOT NULL,
    [UserSid] TEXT NOT NULL,
    CONSTRAINT [PK_History] PRIMARY KEY ([FavoriteId], [Date], [UserSid]),
    CONSTRAINT [FK_History_Favorites] FOREIGN KEY ([FavoriteId])
        REFERENCES [Favorites] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE
);

CREATE TABLE [Options] (
    [PropertyName] TEXT NOT NULL PRIMARY KEY,
    [Value] TEXT NULL
);

INSERT INTO [Options] ([PropertyName], [Value]) VALUES ('MasterPasswordKey', NULL);
