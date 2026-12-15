INSERT INTO WCWC.EP_PERMISSION
  (PERMISSION_CODE, NAME_EN, NAME_MR, IS_ACTIVE)
SELECT code, name_en, name_mr, 1
FROM (
  SELECT 'users:manage' code, 'Manage users' name_en, N'वापरकर्ता व्यवस्थापन' name_mr FROM dual
  UNION ALL
  SELECT 'settings:manage', 'Manage settings', N'सेटिंग्ज व्यवस्थापन' FROM dual
  UNION ALL
  SELECT 'reports:export', 'Export reports', N'अहवाल निर्यात' FROM dual
) s
WHERE NOT EXISTS (
  SELECT 1 FROM WCWC.EP_PERMISSION p WHERE p.PERMISSION_CODE = s.code
);

INSERT INTO WCWC.EP_ROLE_PERMISSION (ROLE_ID, PERMISSION_ID)
SELECT r.ROLE_ID, p.PERMISSION_ID
FROM WCWC.EP_ROLE r
CROSS JOIN WCWC.EP_PERMISSION p
WHERE r.ROLE_CODE = 'DEPARTMENT_ADMIN'
  AND p.PERMISSION_CODE IN ('users:manage','settings:manage','reports:export')
  AND NOT EXISTS (
    SELECT 1 FROM WCWC.EP_ROLE_PERMISSION rp
    WHERE rp.ROLE_ID = r.ROLE_ID AND rp.PERMISSION_ID = p.PERMISSION_ID
  );

COMMIT;
