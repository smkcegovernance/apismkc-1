-- Add-only EP_PROGRAMME catalogue snapshot for the verified 19-course master.
-- Existing columns, constraints, and application tables remain unchanged.

SET DEFINE OFF;

BEGIN
  FOR c IN (
    SELECT 'COURSE_CATALOG_JSON' column_name, 'CLOB' data_type FROM dual UNION ALL
    SELECT 'COURSE_CATALOG_VERSION', 'VARCHAR2(32)' FROM dual UNION ALL
    SELECT 'COURSE_CATALOG_UPDATED_AT', 'TIMESTAMP' FROM dual
  ) LOOP
    DECLARE
      v_exists NUMBER;
    BEGIN
      SELECT COUNT(*) INTO v_exists
      FROM all_tab_columns
      WHERE owner = 'WCWC'
        AND table_name = 'EP_PROGRAMME'
        AND column_name = c.column_name;

      IF v_exists = 0 THEN
        EXECUTE IMMEDIATE
          'ALTER TABLE WCWC.EP_PROGRAMME ADD ' ||
          c.column_name || ' ' || c.data_type;
      END IF;
    END;
  END LOOP;
END;
/
