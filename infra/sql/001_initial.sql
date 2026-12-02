-- Azure SQL bootstrap for the task-list service.
-- The EF Core migration checked into src/TaskList.Infrastructure/Migrations targets SQLite
-- (local dev, tests, and CI). Do not apply that migration history to Azure SQL.
-- When the model changes, update this script in the same pull request.
-- It is idempotent so the CD job can run it more than once.

IF OBJECT_ID(N'dbo.Tasks', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Tasks
    (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Tasks PRIMARY KEY,
        Title NVARCHAR(120) NOT NULL,
        Notes NVARCHAR(2000) NOT NULL,
        Status NVARCHAR(16) NOT NULL,
        DueOn DATE NULL,
        CreatedAt DATETIMEOFFSET NOT NULL,
        UpdatedAt DATETIMEOFFSET NOT NULL
    );
END

-- Task 002: due dates. Adds the column to databases created before it existed.
IF COL_LENGTH(N'dbo.Tasks', N'DueOn') IS NULL
BEGIN
    ALTER TABLE dbo.Tasks ADD DueOn DATE NULL;
END
