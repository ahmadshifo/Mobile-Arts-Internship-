using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MobiBoxLite.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEnrollmentPersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "subscribers",
                columns: table => new
                {
                    subscriber_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    phone_e164 = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    masked_phone = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    phone_verified_at = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    starter_subscriber_id = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_subscribers", x => x.subscriber_id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "subscriptions",
                columns: table => new
                {
                    subscription_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    subscriber_id = table.Column<int>(type: "int", nullable: false),
                    service_id = table.Column<int>(type: "int", nullable: false),
                    billing_operator_id = table.Column<int>(type: "int", nullable: false),
                    status = table.Column<string>(type: "enum('Active','PendingOtp','Failed','Unsubscribed')", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    subscription_code = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    service_name_at_enrollment = table.Column<string>(type: "text", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    billing_country = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    price_usd = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                    billing_cycle = table.Column<string>(type: "enum('Daily','Weekly','Monthly')", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    trial_days = table.Column<int>(type: "int", nullable: true),
                    offer_version = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    terms_version = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    channel = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    consented_at = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    subscribed_at = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    trial_ends_at = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    next_renewal_at = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    cancelled_at = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    cancelled_by = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    cancellation_reason = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    starter_enrollment_id = table.Column<int>(type: "int", nullable: true),
                    opening_paid_usd = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 0m),
                    opening_successful_charges = table.Column<int>(type: "int", nullable: true),
                    opening_failed_charges = table.Column<int>(type: "int", nullable: true),
                    legacy_days_subscribed = table.Column<int>(type: "int", nullable: true),
                    legacy_activity = table.Column<string>(type: "json", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_subscriptions", x => x.subscription_id);
                    table.CheckConstraint("ck_subscriptions_opening", "opening_paid_usd >= 0 AND opening_successful_charges >= 0 AND opening_failed_charges >= 0");
                    table.ForeignKey(
                        name: "fk_subscriptions_billing_operators",
                        column: x => x.billing_operator_id,
                        principalTable: "operators",
                        principalColumn: "operator_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_subscriptions_services",
                        column: x => x.service_id,
                        principalTable: "services",
                        principalColumn: "service_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_subscriptions_subscribers",
                        column: x => x.subscriber_id,
                        principalTable: "subscribers",
                        principalColumn: "subscriber_id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "charges",
                columns: table => new
                {
                    charge_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    subscription_id = table.Column<int>(type: "int", nullable: false),
                    original_charge_id = table.Column<int>(type: "int", nullable: true),
                    starter_transaction_id = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    provider_reference = table.Column<string>(type: "varchar(160)", maxLength: 160, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    occurred_at = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    kind = table.Column<string>(type: "enum('Payment','Refund')", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    result = table.Column<string>(type: "enum('Pending','Succeeded','Failed')", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    amount_usd = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    is_retry = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    failure_reason = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_charges", x => x.charge_id);
                    table.CheckConstraint("ck_charges_amount", "(kind = 'Payment' AND amount_usd >= 0) OR (kind = 'Refund' AND amount_usd <= 0)");
                    table.ForeignKey(
                        name: "fk_charges_original",
                        column: x => x.original_charge_id,
                        principalTable: "charges",
                        principalColumn: "charge_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_charges_subscriptions",
                        column: x => x.subscription_id,
                        principalTable: "subscriptions",
                        principalColumn: "subscription_id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "otp_challenges",
                columns: table => new
                {
                    challenge_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    session_digest = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    phone_e164 = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    service_id = table.Column<int>(type: "int", nullable: false),
                    billing_operator_id = table.Column<int>(type: "int", nullable: false),
                    price_usd = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    billing_cycle = table.Column<string>(type: "enum('Daily','Weekly','Monthly')", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    trial_days = table.Column<int>(type: "int", nullable: false),
                    offer_version = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    terms_version = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    consented_at = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    code_verifier = table.Column<byte[]>(type: "varbinary(128)", nullable: true),
                    provider_reference = table.Column<string>(type: "varchar(160)", maxLength: 160, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    created_at = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    expires_at = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    resend_after = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    send_count = table.Column<int>(type: "int", nullable: false),
                    attempt_count = table.Column<int>(type: "int", nullable: false),
                    invalidated_at = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    consumed_at = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    subscription_id = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_otp_challenges", x => x.challenge_id);
                    table.CheckConstraint("ck_otp_counts", "send_count >= 0 AND attempt_count >= 0");
                    table.ForeignKey(
                        name: "fk_otp_billing_operators",
                        column: x => x.billing_operator_id,
                        principalTable: "operators",
                        principalColumn: "operator_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_otp_services",
                        column: x => x.service_id,
                        principalTable: "services",
                        principalColumn: "service_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_otp_subscriptions",
                        column: x => x.subscription_id,
                        principalTable: "subscriptions",
                        principalColumn: "subscription_id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_charges_original_charge_id",
                table: "charges",
                column: "original_charge_id");

            migrationBuilder.CreateIndex(
                name: "IX_charges_subscription_id",
                table: "charges",
                column: "subscription_id");

            migrationBuilder.CreateIndex(
                name: "ux_charges_starter_transaction",
                table: "charges",
                column: "starter_transaction_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_otp_challenges_billing_operator_id",
                table: "otp_challenges",
                column: "billing_operator_id");

            migrationBuilder.CreateIndex(
                name: "IX_otp_challenges_service_id",
                table: "otp_challenges",
                column: "service_id");

            migrationBuilder.CreateIndex(
                name: "IX_otp_challenges_subscription_id",
                table: "otp_challenges",
                column: "subscription_id");

            migrationBuilder.CreateIndex(
                name: "ix_otp_session_digest",
                table: "otp_challenges",
                column: "session_digest");

            migrationBuilder.CreateIndex(
                name: "ux_subscribers_phone",
                table: "subscribers",
                column: "phone_e164",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_subscribers_starter",
                table: "subscribers",
                column: "starter_subscriber_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_subscriptions_billing_operator_id",
                table: "subscriptions",
                column: "billing_operator_id");

            migrationBuilder.CreateIndex(
                name: "IX_subscriptions_service_id",
                table: "subscriptions",
                column: "service_id");

            migrationBuilder.CreateIndex(
                name: "IX_subscriptions_subscriber_id",
                table: "subscriptions",
                column: "subscriber_id");

            migrationBuilder.CreateIndex(
                name: "ux_subscriptions_code",
                table: "subscriptions",
                column: "subscription_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_subscriptions_starter",
                table: "subscriptions",
                column: "starter_enrollment_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "charges");

            migrationBuilder.DropTable(
                name: "otp_challenges");

            migrationBuilder.DropTable(
                name: "subscriptions");

            migrationBuilder.DropTable(
                name: "subscribers");
        }
    }
}
