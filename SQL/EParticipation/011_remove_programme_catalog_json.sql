-- Remove the superseded JSON snapshot columns after row-per-programme migration.
-- These columns were added only for the earlier approach and are not referenced.

BEGIN
  FOR c IN (
    SELECT 'COURSE_CATALOG_JSON' column_name FROM dual UNION ALL
    SELECT 'COURSE_CATALOG_VERSION' FROM dual UNION ALL
    SELECT 'COURSE_CATALOG_UPDATED_AT' FROM dual
  ) LOOP
    DECLARE
      v_exists NUMBER;
    BEGIN
      SELECT COUNT(*) INTO v_exists
      FROM all_tab_columns
      WHERE owner = 'WCWC'
        AND table_name = 'EP_PROGRAMME'
        AND column_name = c.column_name;

      IF v_exists = 1 THEN
        EXECUTE IMMEDIATE
          'ALTER TABLE WCWC.EP_PROGRAMME DROP COLUMN ' || c.column_name;
      END IF;
    END;
  END LOOP;
END;
/
