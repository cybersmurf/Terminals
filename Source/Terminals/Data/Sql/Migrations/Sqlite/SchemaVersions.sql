-- Registry of applied schema migrations, created before any other migration.
CREATE TABLE [SchemaVersions] (
    [Version] INTEGER NOT NULL PRIMARY KEY,
    [Description] TEXT NOT NULL,
    [AppliedOn] TEXT NOT NULL
);
