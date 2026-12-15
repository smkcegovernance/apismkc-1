-- Approved parent-child row model for the 19 training programmes.
-- Add-only columns; existing EP_PROGRAMME rows and constraints are preserved.

SET DEFINE OFF;

BEGIN
  FOR c IN (
    SELECT 'PARENT_PROGRAMME_ID' column_name, 'NUMBER' data_type FROM dual UNION ALL
    SELECT 'SR_NO', 'NUMBER(6)' FROM dual UNION ALL
    SELECT 'COURSE_CODE', 'VARCHAR2(100)' FROM dual UNION ALL
    SELECT 'DURATION_ORIGINAL', 'NVARCHAR2(100)' FROM dual UNION ALL
    SELECT 'DURATION_DAYS', 'NUMBER(6)' FROM dual UNION ALL
    SELECT 'LISTED_CAPACITY', 'NUMBER(8)' FROM dual UNION ALL
    SELECT 'APPROVED_APPLICATION_LIMIT', 'NUMBER(8)' FROM dual UNION ALL
    SELECT 'QUALIFICATION_BLOCK', 'NCLOB' FROM dual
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

BEGIN
  EXECUTE IMMEDIATE
    'CREATE INDEX WCWC.EP_IX_PROGRAMME_PARENT ON WCWC.EP_PROGRAMME(PARENT_PROGRAMME_ID, SR_NO)';
EXCEPTION
  WHEN OTHERS THEN
    IF SQLCODE != -955 THEN RAISE; END IF;
END;
/
