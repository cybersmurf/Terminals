-- Registry of applied schema migrations, created before any other migration.
CREATE TABLE [SchemaVersions] (
    [Version] int NOT NULL,
    [Description] nvarchar(255) NOT NULL,
    [AppliedOn] datetime NOT NULL,
    CONSTRAINT [PK_SchemaVersions] PRIMARY KEY ([Version])
);
