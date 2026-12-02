# Database Support Instructions (MSSQL)

These steps define the expected MSSQL database support for skill.extraction.tool.api using EF Core and migrations.

## Goals
- Add EF Core with SQL Server provider.
- Provide migrations workflow.
- Implement UserRepository using EF Core.
- Implement data layer with a DbContext and proper configuration.
- Keep configuration minimal and environment-driven.

## Required Packages
Add to the project:
- Microsoft.EntityFrameworkCore
- Microsoft.EntityFrameworkCore.SqlServer
- Microsoft.EntityFrameworkCore.Design

## Required Files
Ensure these files exist under src/skill.extraction.tool.api:
- Data/DbContext.cs
- Data/DbInitializer.cs (optional seed hook)
- Data/Records/UserRecord.cs (EF Core mapping class for User)
- Repositories/Users/UserRepository.cs (EF Core implementation)
- Migrations/ (folder for EF Core migrations)

## Data Model
- Map User entity to User record.
- Configure Email as required with a reasonable max length (ex: 256).
- Configure FirstName and LastName as required with a reasonable max length (ex: 128).
- Add indexes on Email (unique) and LastName.

## Configuration
- Add connection string setting: ConnectionStrings:SkillExtractionDb.
- Use appsettings.json and appsettings.Development.json for defaults.
- Allow override via environment variables.

## DbContext Setup
1. Create DbContext deriving from DbContext.
2. Add DbSet<User> Users.
3. Configure model mapping in OnModelCreating.
4. Register DbContext in Program.cs with SQL Server provider.

## Repository Implementation
1. Implement async CRUD with cancellation tokens.
2. Use AsNoTracking for read-only queries.

## Migrations Workflow
- Use dotnet ef migrations add InitialCreate -p src/skill.extraction.tool.api -s src/skill.extraction.tool.api
- Use dotnet ef database update -p src/skill.extraction.tool.api -s src/skill.extraction.tool.api
- Ensure build succeeds after migrations.

## Notes
- Do not introduce other databases in the initial version.
- Keep the repository methods simple and consistent with IUserRepository.

Ensure the project builds successfully after implementing the above steps.
