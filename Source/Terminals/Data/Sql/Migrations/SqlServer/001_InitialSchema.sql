-- Schema of Terminals database version 1.0.0 (the one created by Terminals 3.x and 4.0)
-- without stored procedures, which aren't used anymore.

CREATE TABLE [CredentialBase] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [EncryptedUserName] nvarchar(max) NULL,
    [EncryptedDomain] nvarchar(max) NULL,
    [EncryptedPassword] nvarchar(max) NULL,
    CONSTRAINT [PK_CredentialBase] PRIMARY KEY ([Id])
);

CREATE TABLE [Credentials] (
    [Id] int NOT NULL,
    [Name] nvarchar(255) NOT NULL,
    CONSTRAINT [PK_Credentials_1] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Credentials_CredentialBase] FOREIGN KEY ([Id])
        REFERENCES [CredentialBase] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE
);

CREATE TABLE [Favorites] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [Name] nvarchar(255) NOT NULL,
    [Protocol] nvarchar(10) NOT NULL,
    [Port] int NOT NULL,
    [ServerName] nvarchar(255) NOT NULL,
    [NewWindow] bit NOT NULL,
    [DesktopShare] nvarchar(255) NULL,
    [Notes] nvarchar(500) NULL,
    [ProtocolProperties] xml NULL,
    [IconData] varbinary(max) NULL,
    [Version] timestamp NOT NULL,
    CONSTRAINT [PK_Favorites] PRIMARY KEY ([Id])
);

CREATE TABLE [Groups] (
    [Id] int IDENTITY(1,1) NOT NULL,
    [ParentId] int NULL,
    [Name] nvarchar(255) NOT NULL,
    [Version] timestamp NOT NULL,
    CONSTRAINT [PK_Groups] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Groups_Groups] FOREIGN KEY ([ParentId]) REFERENCES [Groups] ([Id])
);

CREATE TABLE [FavoritesInGroup] (
    [FavoriteId] int NOT NULL,
    [GroupId] int NOT NULL,
    CONSTRAINT [PK_FavoritesInGroup] PRIMARY KEY ([FavoriteId], [GroupId]),
    CONSTRAINT [FK_FavoritesInGroup_Favorites] FOREIGN KEY ([FavoriteId])
        REFERENCES [Favorites] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE,
    CONSTRAINT [FK_FavoritesInGroup_Groups] FOREIGN KEY ([GroupId])
        REFERENCES [Groups] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE
);

CREATE TABLE [BeforeConnectExecute] (
    [FavoriteId] int NOT NULL,
    [Enabled] bit NOT NULL,
    [Command] nvarchar(255) NULL,
    [CommandArguments] nvarchar(255) NULL,
    [InitialDirectory] nvarchar(255) NULL,
    [WaitForExit] bit NOT NULL,
    CONSTRAINT [PK_BeforeConnectExecute] PRIMARY KEY ([FavoriteId]),
    CONSTRAINT [FK_BeforeConnectExecute_BeforeConnectExecute] FOREIGN KEY ([FavoriteId])
        REFERENCES [Favorites] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE
);

CREATE TABLE [DisplayOptions] (
    [FavoriteId] int NOT NULL,
    [Height] int NULL,
    [Width] int NULL,
    [Size] tinyint NULL,
    [Colors] tinyint NULL,
    CONSTRAINT [PK_DisplayOptions] PRIMARY KEY ([FavoriteId]),
    CONSTRAINT [FK_DisplayOptions_Favorites] FOREIGN KEY ([FavoriteId])
        REFERENCES [Favorites] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE
);

CREATE TABLE [Security] (
    [FavoriteId] int NOT NULL,
    [CredentialId] int NULL,
    [CredentialBaseId] int NULL,
    CONSTRAINT [PK_Security] PRIMARY KEY ([FavoriteId]),
    CONSTRAINT [FK_Security_Favorites] FOREIGN KEY ([FavoriteId])
        REFERENCES [Favorites] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE,
    CONSTRAINT [FK_Security_CredentialBase] FOREIGN KEY ([CredentialBaseId]) REFERENCES [CredentialBase] ([Id])
);

CREATE TABLE [History] (
    [FavoriteId] int NOT NULL,
    [Date] datetime NOT NULL,
    [UserSid] nvarchar(255) NOT NULL,
    CONSTRAINT [PK_History_1] PRIMARY KEY ([FavoriteId], [Date], [UserSid]),
    CONSTRAINT [FK_History_Favorites] FOREIGN KEY ([FavoriteId])
        REFERENCES [Favorites] ([Id]) ON DELETE CASCADE ON UPDATE CASCADE
);

CREATE TABLE [Options] (
    [PropertyName] nvarchar(20) NOT NULL,
    [Value] nvarchar(max) NULL,
    CONSTRAINT [PK_Options] PRIMARY KEY ([PropertyName])
);

INSERT INTO [Options] ([PropertyName], [Value]) VALUES ('MasterPasswordKey', NULL);
