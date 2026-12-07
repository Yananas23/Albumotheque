using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Albumotheque.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAppleCatalogAndCommentReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "Comments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<long>(
                name: "AppleCollectionId",
                table: "Albums",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AppleStoreUrl",
                table: "Albums",
                type: "nvarchar(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CommentReports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CommentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReporterUserId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewedBy = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommentReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommentReports_Comments_CommentId",
                        column: x => x.CommentId,
                        principalTable: "Comments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "Albums",
                keyColumn: "Id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000001"),
                columns: new[] { "AppleCollectionId", "AppleStoreUrl" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "Albums",
                keyColumn: "Id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000002"),
                columns: new[] { "AppleCollectionId", "AppleStoreUrl" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "Albums",
                keyColumn: "Id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000003"),
                columns: new[] { "AppleCollectionId", "AppleStoreUrl" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "Albums",
                keyColumn: "Id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000004"),
                columns: new[] { "AppleCollectionId", "AppleStoreUrl" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "Albums",
                keyColumn: "Id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000005"),
                columns: new[] { "AppleCollectionId", "AppleStoreUrl" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "Albums",
                keyColumn: "Id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000006"),
                columns: new[] { "AppleCollectionId", "AppleStoreUrl" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "Albums",
                keyColumn: "Id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000007"),
                columns: new[] { "AppleCollectionId", "AppleStoreUrl" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "Albums",
                keyColumn: "Id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000008"),
                columns: new[] { "AppleCollectionId", "AppleStoreUrl" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "Albums",
                keyColumn: "Id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000009"),
                columns: new[] { "AppleCollectionId", "AppleStoreUrl" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "Albums",
                keyColumn: "Id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000010"),
                columns: new[] { "AppleCollectionId", "AppleStoreUrl" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "Albums",
                keyColumn: "Id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000011"),
                columns: new[] { "AppleCollectionId", "AppleStoreUrl" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "Albums",
                keyColumn: "Id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000012"),
                columns: new[] { "AppleCollectionId", "AppleStoreUrl" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "Albums",
                keyColumn: "Id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000013"),
                columns: new[] { "AppleCollectionId", "AppleStoreUrl" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "Albums",
                keyColumn: "Id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000014"),
                columns: new[] { "AppleCollectionId", "AppleStoreUrl" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "Albums",
                keyColumn: "Id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000015"),
                columns: new[] { "AppleCollectionId", "AppleStoreUrl" },
                values: new object[] { null, null });

            migrationBuilder.CreateIndex(
                name: "IX_Albums_AppleCollectionId",
                table: "Albums",
                column: "AppleCollectionId",
                unique: true,
                filter: "[AppleCollectionId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CommentReports_CommentId_ReporterUserId",
                table: "CommentReports",
                columns: new[] { "CommentId", "ReporterUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommentReports_Status_CreatedAt",
                table: "CommentReports",
                columns: new[] { "Status", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommentReports");

            migrationBuilder.DropIndex(
                name: "IX_Albums_AppleCollectionId",
                table: "Albums");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "Comments");

            migrationBuilder.DropColumn(
                name: "AppleCollectionId",
                table: "Albums");

            migrationBuilder.DropColumn(
                name: "AppleStoreUrl",
                table: "Albums");
        }
    }
}
