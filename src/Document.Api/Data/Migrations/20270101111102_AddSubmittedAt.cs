using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Document.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSubmittedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedAt",
                table: "Documents",
                type: "timestamp with time zone",
                nullable: true);
            
            migrationBuilder.Sql(@"
                UPDATE ""Documents""
                SET ""SubmittedAt"" = ""UpdatedAt""
                WHERE ""Status"" = 'Submitted'
                AND ""SubmittedAt"" IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SubmittedAt",
                table: "Documents");
        }
    }
}
