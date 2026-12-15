-- Verify SMKC e-Participation EP_* setup in WCWC
-- Run as WCWC or with access to ALL_* views.

SET PAGESIZE 200
SET LINESIZE 220

PROMPT === 1) EP_* tables present ===
SELECT table_name
FROM all_tables
WHERE owner = 'WCWC'
  AND table_name LIKE 'EP_%'
ORDER BY table_name;

PROMPT === 2) Missing expected EP tables (should return no rows) ===
WITH expected(table_name) AS (
  SELECT 'EP_DEPARTMENT' FROM dual UNION ALL
  SELECT 'EP_PROGRAMME' FROM dual UNION ALL
  SELECT 'EP_COURSE' FROM dual UNION ALL
  SELECT 'EP_COURSE_CAPACITY' FROM dual UNION ALL
  SELECT 'EP_ELIGIBILITY_CRITERION' FROM dual UNION ALL
  SELECT 'EP_DOCUMENT_REQUIREMENT' FROM dual UNION ALL
  SELECT 'EP_POLICY_CONFIG' FROM dual UNION ALL
  SELECT 'EP_APPLICATION' FROM dual UNION ALL
  SELECT 'EP_APPLICANT' FROM dual UNION ALL
  SELECT 'EP_ELIGIBILITY_RESPONSE' FROM dual UNION ALL
  SELECT 'EP_APPLICATION_DOCUMENT' FROM dual UNION ALL
  SELECT 'EP_DECLARATION' FROM dual UNION ALL
  SELECT 'EP_STATUS_HISTORY' FROM dual UNION ALL
  SELECT 'EP_IDEMPOTENCY' FROM dual UNION ALL
  SELECT 'EP_SCRUTINY' FROM dual UNION ALL
  SELECT 'EP_ELIGIBILITY_VERIFICATION' FROM dual UNION ALL
  SELECT 'EP_DOCUMENT_VERIFICATION' FROM dual UNION ALL
  SELECT 'EP_APPLICATION_DECISION' FROM dual UNION ALL
  SELECT 'EP_ADMIN_USER' FROM dual UNION ALL
  SELECT 'EP_ROLE' FROM dual UNION ALL
  SELECT 'EP_PERMISSION' FROM dual UNION ALL
  SELECT 'EP_ROLE_PERMISSION' FROM dual UNION ALL
  SELECT 'EP_USER_ROLE' FROM dual UNION ALL
  SELECT 'EP_PROGRAMME_ACCESS' FROM dual UNION ALL
  SELECT 'EP_SESSION' FROM dual UNION ALL
  SELECT 'EP_LOGIN_ATTEMPT' FROM dual UNION ALL
  SELECT 'EP_VERIFICATION_CHALLENGE' FROM dual UNION ALL
  SELECT 'EP_APPLICATION_AUDIT' FROM dual UNION ALL
  SELECT 'EP_SECURITY_AUDIT' FROM dual
)
SELECT e.table_name
FROM expected e
LEFT JOIN all_tables t
  ON t.owner = 'WCWC'
 AND t.table_name = e.table_name
WHERE t.table_name IS NULL
ORDER BY e.table_name;

PROMPT === 3) EP views ===
SELECT view_name
FROM all_views
WHERE owner = 'WCWC'
  AND view_name IN ('EP_V_APPLICATION_REPORT', 'EP_V_COURSE_REPORT')
ORDER BY view_name;

PROMPT === 4) EP indexes ===
SELECT index_name, table_name, status
FROM all_indexes
WHERE owner = 'WCWC'
  AND index_name LIKE 'EP_IX_%'
ORDER BY index_name;

PROMPT === 5) Invalid EP objects (should return no rows) ===
SELECT object_type, object_name, status
FROM all_objects
WHERE owner = 'WCWC'
  AND object_name LIKE 'EP_%'
  AND status <> 'VALID'
ORDER BY object_type, object_name;

PROMPT === 6) Seed programme row ===
SELECT programme_code, name_en, status, registration_enabled, is_active
FROM WCWC.EP_PROGRAMME
WHERE programme_code = 'SMKC-WCD-SKILL-2026';

