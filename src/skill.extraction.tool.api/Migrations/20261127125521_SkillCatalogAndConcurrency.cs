using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace skill.extraction.tool.api.Migrations
{
    /// <summary>
    /// Moves per-user skill strings into a shared Skills catalog and adds the Users.Version
    /// concurrency token. Existing skills are preserved: one catalog row is created per
    /// distinct UPPER(LTRIM(RTRIM(Name))), matching SkillName.Normalize in the domain.
    /// </summary>
    public partial class SkillCatalogAndConcurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Catalog table.
            migrationBuilder.CreateTable(
                name: "Skills",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    NormalizedName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Skills", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Skills_NormalizedName",
                table: "Skills",
                column: "NormalizedName",
                unique: true);

            // 2. One catalog entry per distinct normalized skill name.
            migrationBuilder.Sql("""
                INSERT INTO [Skills] ([Id], [Name], [NormalizedName])
                SELECT NEWID(), MIN(LTRIM(RTRIM([Name]))), UPPER(LTRIM(RTRIM([Name])))
                FROM [UserSkills]
                WHERE LTRIM(RTRIM([Name])) <> N''
                GROUP BY UPPER(LTRIM(RTRIM([Name])));
                """);

            // 3. Point each user skill at its catalog entry.
            migrationBuilder.AddColumn<Guid>(
                name: "SkillId",
                table: "UserSkills",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE us
                SET us.[SkillId] = s.[Id]
                FROM [UserSkills] us
                INNER JOIN [Skills] s ON s.[NormalizedName] = UPPER(LTRIM(RTRIM(us.[Name])));
                """);

            // 4. Drop rows that cannot be mapped (blank names) and rows that now duplicate
            //    another skill of the same user (e.g. "Azure" and "azure ").
            migrationBuilder.Sql("""
                DELETE FROM [UserSkills] WHERE [SkillId] IS NULL;

                WITH ranked AS (
                    SELECT ROW_NUMBER() OVER (PARTITION BY [UserId], [SkillId] ORDER BY [Name]) AS rn
                    FROM [UserSkills]
                )
                DELETE FROM ranked WHERE rn > 1;
                """);

            // 5. Swap the key from (UserId, Name) to (UserId, SkillId).
            migrationBuilder.DropPrimaryKey(
                name: "PK_UserSkills",
                table: "UserSkills");

            // The model snapshot lists this index, but the hand-written AddUserSkills migration never
            // created it, so databases built from migrations don't have it.
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_UserSkills_UserId] ON [UserSkills];");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "UserSkills");

            migrationBuilder.AlterColumn<Guid>(
                name: "SkillId",
                table: "UserSkills",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_UserSkills",
                table: "UserSkills",
                columns: new[] { "UserId", "SkillId" });

            migrationBuilder.CreateIndex(
                name: "IX_UserSkills_SkillId",
                table: "UserSkills",
                column: "SkillId");

            migrationBuilder.AddForeignKey(
                name: "FK_UserSkills_Skills_SkillId",
                table: "UserSkills",
                column: "SkillId",
                principalTable: "Skills",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // 6. Provenance columns. Existing skills were entered manually (Source = 0).
            migrationBuilder.AddColumn<byte>(
                name: "Source",
                table: "UserSkills",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)0);

            migrationBuilder.AddColumn<decimal>(
                name: "Confidence",
                table: "UserSkills",
                type: "decimal(3,2)",
                precision: 3,
                scale: 2,
                nullable: true);

            // 7. Concurrency token (a distinct value per existing row) and the keyset paging index.
            migrationBuilder.AddColumn<Guid>(
                name: "Version",
                table: "Users",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.Sql("UPDATE [Users] SET [Version] = NEWID();");

            migrationBuilder.AlterColumn<Guid>(
                name: "Version",
                table: "Users",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_CreatedAtUtc_Id",
                table: "Users",
                columns: new[] { "CreatedAtUtc", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_CreatedAtUtc_Id",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Users");

            // Copy catalog names back onto each user skill before dropping the catalog.
            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "UserSkills",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE us
                SET us.[Name] = s.[Name]
                FROM [UserSkills] us
                INNER JOIN [Skills] s ON s.[Id] = us.[SkillId];
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_UserSkills_Skills_SkillId",
                table: "UserSkills");

            migrationBuilder.DropPrimaryKey(
                name: "PK_UserSkills",
                table: "UserSkills");

            migrationBuilder.DropIndex(
                name: "IX_UserSkills_SkillId",
                table: "UserSkills");

            migrationBuilder.DropColumn(
                name: "SkillId",
                table: "UserSkills");

            migrationBuilder.DropColumn(
                name: "Confidence",
                table: "UserSkills");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "UserSkills");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "UserSkills",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(128)",
                oldMaxLength: 128,
                oldNullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_UserSkills",
                table: "UserSkills",
                columns: new[] { "UserId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_UserSkills_UserId",
                table: "UserSkills",
                column: "UserId");

            migrationBuilder.DropTable(
                name: "Skills");
        }
    }
}
