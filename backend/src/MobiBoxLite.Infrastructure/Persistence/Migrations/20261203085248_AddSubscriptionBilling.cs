using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MobiBoxLite.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSubscriptionBilling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE subscriptions
                    ADD COLUMN cancellation_request_id CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    ADD COLUMN cancelled_with_refund_of_charge_id INT NULL,
                    ADD COLUMN counted_in_catalog TINYINT(1) NOT NULL DEFAULT 0,
                    ADD INDEX ix_subscriptions_billing_due (status, next_renewal_at);
                """, suppressTransaction: true);

            migrationBuilder.Sql("""
                ALTER TABLE charges
                    ADD COLUMN billing_operation_key VARCHAR(80) CHARACTER SET utf8mb4 NULL,
                    ADD COLUMN billing_period_at DATETIME(6) NULL,
                    ADD UNIQUE INDEX ux_charges_billing_operation (billing_operation_key);
                """, suppressTransaction: true);

            // Existing verified checkouts from before this migration also contribute to the catalog count.
            migrationBuilder.Sql("""
                UPDATE services AS catalog
                JOIN (
                    SELECT service_id, COUNT(*) AS enrollment_count
                    FROM subscriptions
                    WHERE status = 'Active' AND consented_at IS NOT NULL
                        AND starter_enrollment_id IS NULL AND counted_in_catalog = FALSE
                    GROUP BY service_id
                ) AS available ON available.service_id = catalog.service_id
                JOIN subscriptions AS enrollment ON enrollment.service_id = catalog.service_id
                SET catalog.subscriber_count = catalog.subscriber_count + available.enrollment_count,
                    enrollment.counted_in_catalog = TRUE
                WHERE enrollment.status = 'Active' AND enrollment.consented_at IS NOT NULL
                    AND enrollment.starter_enrollment_id IS NULL AND enrollment.counted_in_catalog = FALSE;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE services AS catalog
                JOIN (
                    SELECT service_id, COUNT(*) AS enrollment_count
                    FROM subscriptions WHERE counted_in_catalog = TRUE GROUP BY service_id
                ) AS counted ON counted.service_id = catalog.service_id
                JOIN subscriptions AS enrollment ON enrollment.service_id = catalog.service_id
                SET catalog.subscriber_count = GREATEST(0, catalog.subscriber_count - counted.enrollment_count),
                    enrollment.counted_in_catalog = FALSE
                WHERE enrollment.counted_in_catalog = TRUE;
                """);

            migrationBuilder.Sql("""
                ALTER TABLE charges
                    DROP INDEX ux_charges_billing_operation,
                    DROP COLUMN billing_operation_key,
                    DROP COLUMN billing_period_at;
                """, suppressTransaction: true);

            migrationBuilder.Sql("""
                ALTER TABLE subscriptions
                    DROP INDEX ix_subscriptions_billing_due,
                    DROP COLUMN cancellation_request_id,
                    DROP COLUMN cancelled_with_refund_of_charge_id,
                    DROP COLUMN counted_in_catalog;
                """, suppressTransaction: true);
        }
    }
}
