using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportsEquipmentBorrowing.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBorrowExtensionFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExtensionReason",
                table: "BorrowRequests",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ExtensionStatus",
                table: "BorrowRequests",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "RequestedExtensionDate",
                table: "BorrowRequests",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExtensionReason",
                table: "BorrowRequests");

            migrationBuilder.DropColumn(
                name: "ExtensionStatus",
                table: "BorrowRequests");

            migrationBuilder.DropColumn(
                name: "RequestedExtensionDate",
                table: "BorrowRequests");
        }
    }
}
