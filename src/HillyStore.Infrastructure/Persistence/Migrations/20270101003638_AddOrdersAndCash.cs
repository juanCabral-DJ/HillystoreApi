using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace HillyStore.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOrdersAndCash : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cash_closings",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    request_id = table.Column<Guid>(type: "uuid", nullable: true),
                    opened_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    opening_amount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    payments = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    refunds = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    expenses = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    deposits = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    withdrawals = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    expected_amount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    counted_amount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    taken_amount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    voided_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    void_reason = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cash_closings", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "cash_movements",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    request_id = table.Column<Guid>(type: "uuid", nullable: true),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    reason = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    voided_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cash_movements", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "shein_purchases",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    supplier_order_number = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    purchased_on = table.Column<DateOnly>(type: "date", nullable: false),
                    extra_cost = table.Column<decimal>(type: "numeric(10,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_shein_purchases", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "web_orders",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    request_id = table.Column<Guid>(type: "uuid", nullable: true),
                    customer_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    customer_phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    resolved_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    reject_reason = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    sale_id = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_web_orders", x => x.id);
                    table.ForeignKey(
                        name: "FK_web_orders_sales_sale_id",
                        column: x => x.sale_id,
                        principalTable: "sales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "shein_orders",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    sale_item_id = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    link = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    purchase_id = table.Column<int>(type: "integer", nullable: true),
                    tracking_number = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    purchased_on = table.Column<DateOnly>(type: "date", nullable: true),
                    purchased_quantity = table.Column<int>(type: "integer", nullable: false),
                    refunded_quantity = table.Column<int>(type: "integer", nullable: false),
                    expected_on = table.Column<DateOnly>(type: "date", nullable: true),
                    arrived_on = table.Column<DateOnly>(type: "date", nullable: true),
                    delivered_on = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_shein_orders", x => x.id);
                    table.ForeignKey(
                        name: "FK_shein_orders_sale_items_sale_item_id",
                        column: x => x.sale_item_id,
                        principalTable: "sale_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_shein_orders_shein_purchases_purchase_id",
                        column: x => x.purchase_id,
                        principalTable: "shein_purchases",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "web_order_items",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    web_order_id = table.Column<int>(type: "integer", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    product_id = table.Column<int>(type: "integer", nullable: true),
                    description = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    size_label = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    quoted_price = table.Column<decimal>(type: "numeric(10,2)", nullable: true),
                    link = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    notes = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_web_order_items", x => x.id);
                    table.ForeignKey(
                        name: "FK_web_order_items_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_web_order_items_web_orders_web_order_id",
                        column: x => x.web_order_id,
                        principalTable: "web_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_cash_closings_opened_at",
                table: "cash_closings",
                column: "opened_at",
                unique: true,
                filter: "voided_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_cash_closings_request_id",
                table: "cash_closings",
                column: "request_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cash_movements_created_at",
                table: "cash_movements",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "IX_cash_movements_request_id",
                table: "cash_movements",
                column: "request_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_shein_orders_purchase_id",
                table: "shein_orders",
                column: "purchase_id");

            migrationBuilder.CreateIndex(
                name: "IX_shein_orders_purchased_on",
                table: "shein_orders",
                column: "purchased_on");

            migrationBuilder.CreateIndex(
                name: "IX_shein_orders_sale_item_id",
                table: "shein_orders",
                column: "sale_item_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_shein_orders_status",
                table: "shein_orders",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_web_order_items_product_id",
                table: "web_order_items",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "IX_web_order_items_web_order_id",
                table: "web_order_items",
                column: "web_order_id");

            migrationBuilder.CreateIndex(
                name: "IX_web_orders_request_id",
                table: "web_orders",
                column: "request_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_web_orders_sale_id",
                table: "web_orders",
                column: "sale_id");

            migrationBuilder.CreateIndex(
                name: "IX_web_orders_status_created_at",
                table: "web_orders",
                columns: new[] { "status", "created_at" });

            // Los encargos ya vendidos empiezan "por comprar": no se sabe en qué paso van
            migrationBuilder.Sql("""
                INSERT INTO shein_orders (sale_item_id, status, purchased_quantity, refunded_quantity)
                SELECT i.id, 'PorComprar', 0, 0
                FROM sale_items i JOIN sales s ON s.id = i.sale_id
                WHERE i.kind = 'Shein' AND s.cancelled_at IS NULL AND i.quantity > i.returned_quantity;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cash_closings");

            migrationBuilder.DropTable(
                name: "cash_movements");

            migrationBuilder.DropTable(
                name: "shein_orders");

            migrationBuilder.DropTable(
                name: "web_order_items");

            migrationBuilder.DropTable(
                name: "shein_purchases");

            migrationBuilder.DropTable(
                name: "web_orders");
        }
    }
}
