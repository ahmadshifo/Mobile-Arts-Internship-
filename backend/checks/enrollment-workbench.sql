-- Double-click the seeded schema in Workbench to make it the default. Every statement is read-only.
SELECT DATABASE() AS selected_schema;

SELECT table_name FROM information_schema.tables
WHERE table_schema = DATABASE()
  AND table_name IN ('operators', 'services', 'subscribers', 'subscriptions', 'charges', 'otp_challenges')
ORDER BY table_name;

SELECT MigrationId, ProductVersion FROM __EFMigrationsHistory ORDER BY MigrationId;

WITH expected (child_table, child_column, parent_table, parent_column) AS (
    SELECT 'services', 'operator_id', 'operators', 'operator_id'
    UNION ALL SELECT 'subscriptions', 'subscriber_id', 'subscribers', 'subscriber_id'
    UNION ALL SELECT 'subscriptions', 'service_id', 'services', 'service_id'
    UNION ALL SELECT 'subscriptions', 'billing_operator_id', 'operators', 'operator_id'
    UNION ALL SELECT 'charges', 'subscription_id', 'subscriptions', 'subscription_id'
    UNION ALL SELECT 'otp_challenges', 'subscription_id', 'subscriptions', 'subscription_id'
)
SELECT e.*, IF(k.constraint_name IS NULL, 'MISSING', 'OK') AS fk_check
FROM expected AS e
LEFT JOIN information_schema.key_column_usage AS k
    ON k.table_schema = DATABASE() AND k.referenced_table_schema = DATABASE()
    AND k.table_name = e.child_table AND k.column_name = e.child_column
    AND k.referenced_table_name = e.parent_table AND k.referenced_column_name = e.parent_column
ORDER BY e.child_table, e.child_column;

-- Original fixture has 14 people, 14 enrollments, 6 distinct payment attempts and no OTP challenges.
SELECT (SELECT COUNT(*) FROM subscribers WHERE starter_subscriber_id IS NOT NULL) AS starter_people,
       COUNT(*) AS starter_enrollments, COUNT(DISTINCT starter_enrollment_id) AS unique_enrollments,
       (SELECT COUNT(*) FROM charges WHERE starter_transaction_id IS NOT NULL) AS starter_attempts,
       (SELECT COUNT(DISTINCT starter_transaction_id) FROM charges) AS unique_starter_transactions,
       (SELECT COUNT(*) FROM otp_challenges) AS all_checkout_challenges
FROM subscriptions WHERE starter_enrollment_id IS NOT NULL;

-- Each admin row has its own subscription_id. Eight original enrollments use a different billing carrier.
SELECT e.starter_enrollment_id, e.subscription_id, p.subscriber_id, p.phone_e164, p.masked_phone,
       e.service_id, e.service_name_at_enrollment, s.name AS current_service, s.deleted_at,
       owner.name AS catalog_operator, biller.name AS billing_operator, e.status,
       DATE(e.subscribed_at) AS subscribed_on, e.subscription_code
FROM subscriptions AS e
JOIN subscribers AS p ON p.subscriber_id = e.subscriber_id
JOIN services AS s ON s.service_id = e.service_id
JOIN operators AS owner ON owner.operator_id = s.operator_id
JOIN operators AS biller ON biller.operator_id = e.billing_operator_id
WHERE e.starter_enrollment_id IS NOT NULL ORDER BY e.starter_enrollment_id;

-- ROLLUP adds a total row. Original USD totals are 126.89 opening + 4.95 settled = 131.84.
WITH ledger AS (
    SELECT subscription_id, SUM(CASE WHEN result = 'Succeeded' THEN amount_usd ELSE 0 END) AS settled_usd
    FROM charges GROUP BY subscription_id
)
SELECT e.starter_enrollment_id, SUM(e.opening_paid_usd) AS opening_usd,
       SUM(COALESCE(l.settled_usd, 0)) AS settled_usd,
       SUM(e.opening_paid_usd + COALESCE(l.settled_usd, 0)) AS total_paid_usd
FROM subscriptions AS e LEFT JOIN ledger AS l ON l.subscription_id = e.subscription_id
WHERE e.starter_enrollment_id IS NOT NULL GROUP BY e.starter_enrollment_id WITH ROLLUP;

-- Enrollment 1 has five settled payments, one failed attempt and five earlier successes.
SELECT e.subscription_code, e.opening_successful_charges, e.opening_failed_charges,
       c.starter_transaction_id, c.occurred_at, c.amount_usd, c.kind, c.result, c.is_retry, c.failure_reason
FROM subscriptions AS e JOIN charges AS c ON c.subscription_id = e.subscription_id
WHERE e.starter_enrollment_id = 1 ORDER BY c.occurred_at, c.charge_id;

-- The original five Services counts add up to 48,230. Include archived and user-created rows for comparison.
SELECT service_id, name, status, subscriber_count, deleted_at FROM services ORDER BY service_id;
