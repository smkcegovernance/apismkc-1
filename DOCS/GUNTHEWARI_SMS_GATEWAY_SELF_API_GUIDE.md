# Gunthewari Portal: SMS Gateway Self-API Guide

Target portal: https://smkcgunthewari.in/

This guide is for building **their own OTP API** directly with SMS gateway provider endpoints.
It does **not** use SMKC ERP/API endpoints.
It is configured to reuse the **same SMKC approved DLT OTP template** to avoid fresh DLT template registration.

---

## 1) What to share with Gunthewari team (securely)

Share these values through secure channel only (password manager / encrypted mail / secret vault):

- `SMS_OTP_API_URL` (provider send endpoint)
- `SMS_OTP_DELIVERY_API_URL` (provider delivery endpoint)
- `SMS_USER`
- `SMS_PASSWORD`
- `SMS_SENDER_ID`
- `SMS_CHANNEL` (example: `Trans`)
- `SMS_DCS` (example: `0` for English)
- `SMS_ROUTE`
- `SMS_DLT_TEMPLATE_ID`
- `SMS_PEID`
- `SMS_APPROVED_OTP_TEMPLATE_TEXT` (exact approved template text)

Do **not** put real credentials in public docs, frontend code, or browser network calls.

DLT compliance rule:
- Use **exact** approved template text and same template id/PEID/sender id combo.
- Do not change wording, punctuation, spacing, or token structure in template text.

---

## 2) Required API design in Gunthewari backend

They should create these two backend endpoints in their own app:

1. `POST /api/otp/send`
2. `POST /api/otp/verify`

### Request model

```json
{
  "mobile": "9876543210"
}
```

and

```json
{
  "mobile": "9876543210",
  "otp": "123456"
}
```

---

## 3) OTP rules (recommended)

- OTP length: 6 digits
- OTP expiry: 5 minutes
- Max verify attempts: 5
- Resend cooldown: 30-60 seconds
- Per-IP and per-mobile rate limit

---

## 4) Provider send call format

Most gateway setups use this style (query params):

```text
{SMS_OTP_API_URL}?
user={SMS_USER}
&password={SMS_PASSWORD}
&senderid={SMS_SENDER_ID}
&channel={SMS_CHANNEL}
&DCS={SMS_DCS}
&flashsms=0
&number={MOBILE}
&text={MESSAGE}
&route={SMS_ROUTE}
&DLTTemplateId={SMS_DLT_TEMPLATE_ID}
&PEID={SMS_PEID}
```

Message rule:

- Build OTP message from `SMS_APPROVED_OTP_TEMPLATE_TEXT` only.
- Insert OTP only in allowed variable position from approved template.
- If text differs from approved template, gateway/DLT may reject delivery.

---

## 5) Node.js sample (their own API)

```js
const express = require("express");
const axios = require("axios");
const crypto = require("crypto");

const app = express();
app.use(express.json());

const otpStore = new Map(); // Replace with Redis/DB in production

const cfg = {
  sendUrl: process.env.SMS_OTP_API_URL,
  user: process.env.SMS_USER,
  password: process.env.SMS_PASSWORD,
  senderId: process.env.SMS_SENDER_ID,
  channel: process.env.SMS_CHANNEL || "Trans",
  dcs: process.env.SMS_DCS || "0",
  route: process.env.SMS_ROUTE || "",
  dltTemplateId: process.env.SMS_DLT_TEMPLATE_ID || "",
  peid: process.env.SMS_PEID || "",
  approvedTemplate: process.env.SMS_APPROVED_OTP_TEMPLATE_TEXT || ""
};

function normalizeMobile(raw) {
  const digits = (raw || "").replace(/\D/g, "");
  if (digits.length === 12 && digits.startsWith("91")) return digits.slice(2);
  return digits.length === 10 ? digits : null;
}

function generateOtp() {
  const n = crypto.randomInt(100000, 1000000);
  return String(n);
}

app.post("/api/otp/send", async (req, res) => {
  const mobile = normalizeMobile(req.body.mobile);
  if (!mobile) return res.status(400).json({ success: false, message: "Invalid mobile" });

  const otp = generateOtp();
  // Use exact SMKC-approved DLT template text.
  // Example approved template may contain token placeholder like {OTP}.
  const message = cfg.approvedTemplate.replace("{OTP}", otp);

  const key = mobile;
  otpStore.set(key, {
    otp,
    expiresAt: Date.now() + 5 * 60 * 1000,
    attempts: 0
  });

  try {
    const url = `${cfg.sendUrl}?user=${encodeURIComponent(cfg.user)}&password=${encodeURIComponent(cfg.password)}&senderid=${encodeURIComponent(cfg.senderId)}&channel=${encodeURIComponent(cfg.channel)}&DCS=${encodeURIComponent(cfg.dcs)}&flashsms=0&number=${encodeURIComponent(mobile)}&text=${encodeURIComponent(message)}&route=${encodeURIComponent(cfg.route)}&DLTTemplateId=${encodeURIComponent(cfg.dltTemplateId)}&PEID=${encodeURIComponent(cfg.peid)}`;
    const r = await axios.get(url, { timeout: 15000 });
    return res.json({ success: true, message: "OTP sent", providerResponse: r.data });
  } catch (e) {
    return res.status(502).json({ success: false, message: "Gateway send failed" });
  }
});

app.post("/api/otp/verify", (req, res) => {
  const mobile = normalizeMobile(req.body.mobile);
  const otp = (req.body.otp || "").trim();
  if (!mobile || !otp) return res.status(400).json({ success: false, message: "Invalid request" });

  const record = otpStore.get(mobile);
  if (!record) return res.status(400).json({ success: false, message: "OTP not found" });
  if (Date.now() > record.expiresAt) {
    otpStore.delete(mobile);
    return res.status(400).json({ success: false, message: "OTP expired" });
  }

  record.attempts += 1;
  if (record.attempts > 5) {
    otpStore.delete(mobile);
    return res.status(429).json({ success: false, message: "Too many attempts" });
  }

  if (record.otp !== otp) {
    return res.status(400).json({ success: false, message: "Invalid OTP" });
  }

  otpStore.delete(mobile);
  return res.json({ success: true, message: "Mobile verified" });
});
```

---

## 6) Frontend integration (Gunthewari site)

- Frontend calls only their own endpoints:
  - `POST /api/otp/send`
  - `POST /api/otp/verify`
- Never call SMS provider directly from browser.

---

## 7) Security checklist

- Keep all SMS credentials in server env vars only
- Rotate credentials periodically
- Add CAPTCHA before send OTP
- Add WAF/rate limits
- Log masked mobile number only (`98xxxx3210`)
- Use Redis/DB instead of in-memory store in production

---

## 8) Final note

If needed, SMKC can provide credential values separately through secure admin channel.
This document intentionally keeps secrets out of source control and chat.
Gunthewari can avoid new DLT template registration only while using SMKC's same approved sender/template/PEID combination exactly.
