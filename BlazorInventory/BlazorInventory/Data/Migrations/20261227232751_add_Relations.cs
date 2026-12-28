using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace InventorySharp.Migrations;

/// <inheritdoc />
public partial class _20261227232751_add_Relations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_Scanners_ParentItemId",
            table: "Scanners",
            column: "ParentItemId");

        migrationBuilder.AddForeignKey(
            name: "FK_Scanners_Items_ParentItemId",
            table: "Scanners",
            column: "ParentItemId",
            principalTable: "Items",
            principalColumn: "Id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Scanners_Items_ParentItemId",
            table: "Scanners");

        migrationBuilder.DropIndex(
            name: "IX_Scanners_ParentItemId",
            table: "Scanners");
    }
}
