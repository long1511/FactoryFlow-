using System;
using FactoryFlow.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FactoryFlow.Api.Data.Migrations;

/// <summary>
/// PostgreSQL schema. CI applies it to an empty database and compares the result with the schema
/// EF Core builds from the model (MigrationSchemaTests), so the two cannot drift apart.
/// </summary>
[DbContext(typeof(AppDbContext))]
[Migration("20261222000000_InitialCreate")]
public partial class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable(
            name: "Materials",
            columns: t => new
            {
                Id = t.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Code = t.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Name = t.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Unit = t.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Stock = t.Column<int>(type: "integer", nullable: false),
                MinStock = t.Column<int>(type: "integer", nullable: false),
                Version = t.Column<int>(type: "integer", nullable: false),
            },
            constraints: t =>
            {
                t.PrimaryKey("PK_Materials", x => x.Id);
                t.CheckConstraint("CK_Materials_MinStock", "\"MinStock\" >= 0");
                t.CheckConstraint("CK_Materials_Stock", "\"Stock\" >= 0");
            });

        m.CreateTable(
            name: "Products",
            columns: t => new
            {
                Id = t.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Code = t.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Name = t.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
            },
            constraints: t => t.PrimaryKey("PK_Products", x => x.Id));

        m.CreateTable(
            name: "Users",
            columns: t => new
            {
                Id = t.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Email = t.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                FullName = t.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                PasswordHash = t.Column<string>(type: "text", nullable: false),
                Role = t.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
            },
            constraints: t => t.PrimaryKey("PK_Users", x => x.Id));

        m.CreateTable(
            name: "BomLines",
            columns: t => new
            {
                Id = t.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ProductId = t.Column<int>(type: "integer", nullable: false),
                MaterialId = t.Column<int>(type: "integer", nullable: false),
                QuantityPerUnit = t.Column<int>(type: "integer", nullable: false),
            },
            constraints: t =>
            {
                t.PrimaryKey("PK_BomLines", x => x.Id);
                t.CheckConstraint("CK_BomLines_Quantity", "\"QuantityPerUnit\" > 0");
                t.ForeignKey("FK_BomLines_Materials_MaterialId", x => x.MaterialId, "Materials", "Id", onDelete: ReferentialAction.Restrict);
                t.ForeignKey("FK_BomLines_Products_ProductId", x => x.ProductId, "Products", "Id", onDelete: ReferentialAction.Cascade);
            });

        m.CreateTable(
            name: "ProductionOrders",
            columns: t => new
            {
                Id = t.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Code = t.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ProductId = t.Column<int>(type: "integer", nullable: false),
                Quantity = t.Column<int>(type: "integer", nullable: false),
                ProducedQuantity = t.Column<int>(type: "integer", nullable: false),
                ScrapQuantity = t.Column<int>(type: "integer", nullable: false),
                Status = t.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                DueDate = t.Column<DateOnly>(type: "date", nullable: false),
                CreatedAt = t.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                CompletedAt = t.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedById = t.Column<int>(type: "integer", nullable: false),
            },
            constraints: t =>
            {
                t.PrimaryKey("PK_ProductionOrders", x => x.Id);
                t.CheckConstraint("CK_ProductionOrders_Quantity", "\"Quantity\" > 0");
                t.ForeignKey("FK_ProductionOrders_Products_ProductId", x => x.ProductId, "Products", "Id", onDelete: ReferentialAction.Restrict);
                t.ForeignKey("FK_ProductionOrders_Users_CreatedById", x => x.CreatedById, "Users", "Id", onDelete: ReferentialAction.Restrict);
            });

        m.CreateTable(
            name: "StockMovements",
            columns: t => new
            {
                Id = t.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                MaterialId = t.Column<int>(type: "integer", nullable: false),
                Type = t.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Quantity = t.Column<int>(type: "integer", nullable: false),
                StockAfter = t.Column<int>(type: "integer", nullable: false),
                Reference = t.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                Note = t.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                UserId = t.Column<int>(type: "integer", nullable: false),
                CreatedAt = t.Column<DateTime>(type: "timestamp with time zone", nullable: false),
            },
            constraints: t =>
            {
                t.PrimaryKey("PK_StockMovements", x => x.Id);
                t.ForeignKey("FK_StockMovements_Materials_MaterialId", x => x.MaterialId, "Materials", "Id", onDelete: ReferentialAction.Restrict);
                t.ForeignKey("FK_StockMovements_Users_UserId", x => x.UserId, "Users", "Id", onDelete: ReferentialAction.Restrict);
            });

        m.CreateIndex("IX_BomLines_MaterialId", "BomLines", "MaterialId");
        m.CreateIndex("IX_BomLines_ProductId_MaterialId", "BomLines", new[] { "ProductId", "MaterialId" }, unique: true);
        m.CreateIndex("IX_Materials_Code", "Materials", "Code", unique: true);
        m.CreateIndex("IX_ProductionOrders_Code", "ProductionOrders", "Code", unique: true);
        m.CreateIndex("IX_ProductionOrders_CreatedById", "ProductionOrders", "CreatedById");
        m.CreateIndex("IX_ProductionOrders_ProductId", "ProductionOrders", "ProductId");
        m.CreateIndex("IX_ProductionOrders_Status_DueDate", "ProductionOrders", new[] { "Status", "DueDate" });
        m.CreateIndex("IX_Products_Code", "Products", "Code", unique: true);
        m.CreateIndex("IX_StockMovements_MaterialId_CreatedAt", "StockMovements", new[] { "MaterialId", "CreatedAt" });
        m.CreateIndex("IX_StockMovements_UserId", "StockMovements", "UserId");
        m.CreateIndex("IX_Users_Email", "Users", "Email", unique: true);
    }

    protected override void Down(MigrationBuilder m)
    {
        m.DropTable("BomLines");
        m.DropTable("ProductionOrders");
        m.DropTable("StockMovements");
        m.DropTable("Products");
        m.DropTable("Materials");
        m.DropTable("Users");
    }
}
