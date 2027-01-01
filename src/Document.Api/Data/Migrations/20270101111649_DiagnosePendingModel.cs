using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Document.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class DiagnosePendingModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Documents_ApproverId_Status_SubmittedAt_Id",
                table: "Documents",
                columns: new[] { "ApproverId", "Status", "SubmittedAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Documents_ApproverId_Status_SubmittedAt_Id",
                table: "Documents");
        }
    }
}
