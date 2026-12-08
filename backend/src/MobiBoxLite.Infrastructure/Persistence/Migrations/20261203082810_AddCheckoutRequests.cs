using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MobiBoxLite.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCheckoutRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // MySQL DDL commits implicitly. Apply the complete table change as one atomic ALTER.
            migrationBuilder.Sql("""
                ALTER TABLE otp_challenges
                    ADD COLUMN cancellation_keyword VARCHAR(16) CHARACTER SET utf8mb4 NULL,
                    ADD COLUMN cancellation_shortcode VARCHAR(6) CHARACTER SET utf8mb4 NULL,
                    ADD COLUMN last_verify_request_id CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    ADD COLUMN start_request_id CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NULL,
                    ADD COLUMN sms_envelope VARBINARY(512) NULL,
                    ADD UNIQUE INDEX ux_checkout_start_request (start_request_id)
                """, suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE otp_challenges
                    DROP INDEX ux_checkout_start_request,
                    DROP COLUMN cancellation_keyword,
                    DROP COLUMN cancellation_shortcode,
                    DROP COLUMN last_verify_request_id,
                    DROP COLUMN start_request_id,
                    DROP COLUMN sms_envelope
                """, suppressTransaction: true);
        }
    }
}
