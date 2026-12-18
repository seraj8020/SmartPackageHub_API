"""Generate shareable PDF for prod-deploy-checklist.md. Run from docs/ or any cwd."""
from __future__ import annotations

from pathlib import Path

from fpdf import FPDF

OUT = Path(__file__).resolve().parent / "SmartPackageHub-Production-Deploy-Checklist.pdf"


def ascii(text: str) -> str:
    return (
        text.replace("\u2014", "-")
        .replace("\u2013", "-")
        .replace("\u2018", "'")
        .replace("\u2019", "'")
        .replace("\u201c", '"')
        .replace("\u201d", '"')
        .replace("\u2026", "...")
        .replace("\u2192", "->")
        .replace("\u00a0", " ")
    )


class ChecklistPDF(FPDF):
    def header(self) -> None:
        self.set_font("Helvetica", "B", 9)
        self.set_text_color(80, 90, 100)
        self.cell(0, 6, "Smart Package Hub  |  Production Deploy Checklist", align="L")
        self.ln(8)
        self.set_draw_color(200, 205, 210)
        self.line(10, self.get_y(), 200, self.get_y())
        self.ln(4)

    def footer(self) -> None:
        self.set_y(-12)
        self.set_font("Helvetica", "", 8)
        self.set_text_color(120, 120, 120)
        self.cell(0, 8, f"Page {self.page_no()}/{{nb}}  |  Confidential  |  Do not put real secrets in shared copies", align="C")


def h1(pdf: ChecklistPDF, text: str) -> None:
    pdf.set_font("Helvetica", "B", 16)
    pdf.set_text_color(20, 41, 61)
    pdf.multi_cell(0, 8, ascii(text))
    pdf.ln(2)


def h2(pdf: ChecklistPDF, text: str) -> None:
    pdf.ln(2)
    pdf.set_font("Helvetica", "B", 12)
    pdf.set_text_color(20, 41, 61)
    pdf.multi_cell(0, 7, ascii(text))
    pdf.ln(1)


def h3(pdf: ChecklistPDF, text: str) -> None:
    pdf.ln(1)
    pdf.set_font("Helvetica", "B", 10)
    pdf.set_text_color(40, 60, 80)
    pdf.multi_cell(0, 6, ascii(text))
    pdf.ln(0.5)


def body(pdf: ChecklistPDF, text: str) -> None:
    pdf.set_font("Helvetica", "", 9)
    pdf.set_text_color(50, 55, 60)
    pdf.multi_cell(0, 5, ascii(text))
    pdf.ln(1)


def note(pdf: ChecklistPDF, text: str) -> None:
    pdf.set_font("Helvetica", "I", 8)
    pdf.set_text_color(90, 95, 100)
    pdf.multi_cell(0, 4.5, ascii(text))
    pdf.ln(1)


def checkbox(pdf: ChecklistPDF, text: str) -> None:
    pdf.set_x(pdf.l_margin)
    pdf.set_font("Helvetica", "", 9)
    pdf.set_text_color(30, 35, 40)
    pdf.multi_cell(0, 5, ascii(f"[ ]  {text}"))
    pdf.set_x(pdf.l_margin)


def table_header(pdf: ChecklistPDF, cols: list[tuple[str, float]]) -> None:
    pdf.set_font("Helvetica", "B", 8)
    pdf.set_fill_color(230, 236, 242)
    pdf.set_text_color(20, 41, 61)
    row_h = 6
    for label, w in cols:
        pdf.cell(w, row_h, ascii(label), border=1, fill=True)
    pdf.ln(row_h)


def table_row(pdf: ChecklistPDF, cells: list[tuple[str, float]]) -> None:
    pdf.set_font("Helvetica", "", 7.5)
    pdf.set_text_color(35, 40, 45)
    line_h = 4.2
    heights = []
    normalized = [(ascii(text), w) for text, w in cells]
    for text, w in normalized:
        lines = pdf.multi_cell(w, line_h, text, dry_run=True, output="LINES")
        heights.append(max(1, len(lines)) * line_h)
    row_h = max(heights)
    if pdf.get_y() + row_h > pdf.page_break_trigger:
        pdf.add_page()
    x_start = pdf.l_margin
    y_start = pdf.get_y()
    x = x_start
    for (text, w), _ in zip(normalized, heights):
        pdf.set_xy(x, y_start)
        pdf.multi_cell(w, line_h, text, border=0)
        x += w
    x = x_start
    for _, w in normalized:
        pdf.rect(x, y_start, w, row_h)
        x += w
    pdf.set_xy(x_start, y_start + row_h)


def cfg_table(pdf: ChecklistPDF, rows: list[tuple[str, str, str]]) -> None:
    cols = [("Done", 12), ("Setting", 42), ("Config key", 62), ("Prod expectation", 64)]
    table_header(pdf, cols)
    for setting, key, expect in rows:
        table_row(
            pdf,
            [
                ("[ ]", 12),
                (setting, 42),
                (key, 62),
                (expect, 64),
            ],
        )
    pdf.ln(2)


def main() -> None:
    pdf = ChecklistPDF(orientation="P", unit="mm", format="A4")
    pdf.alias_nb_pages()
    pdf.set_auto_page_break(auto=True, margin=16)
    pdf.add_page()

    h1(pdf, "Production Deploy Checklist")
    body(pdf, "Smart Package Hub — entire application (API, workers, UI, mobile, infra, compliance).")
    note(
        pdf,
        "Audience: Eng + Ops. Put secrets in appsettings.Production.Secrets.json, env vars, or vault — "
        "never commit real passwords, API keys, PE/template IDs, or SMTP credentials. "
        "Source of truth: SmartPackageHub_API/docs/prod-deploy-checklist.md",
    )

    h2(pdf, "0. Pre-flight (infra & access)")
    for item in [
        "Production host / GCP project / DNS ready (api.smartpackagehub.com, app.smartpackagehub.com)",
        "TLS / HTTPS certificates live",
        "Postgres production database created; backups scheduled",
        "Redis production instance available (required for outbound SMS queue)",
        "Seq (or log sink) reachable from API/workers",
        "Deploy SSH / CI secrets configured (GCP_VM_HOST, GCP_VM_USER, GCP_SSH_KEY, etc.)",
        "ASPNETCORE_ENVIRONMENT=Production",
        "Copy secrets from appsettings.Production.Secrets.json.example -> real secrets file / vault",
    ]:
        checkbox(pdf, item)

    h2(pdf, "1. Core API — hosting & data")
    cfg_table(
        pdf,
        [
            ("DB connection", "DbContextSettings:ConnectionString", "Prod Postgres; strong password; pooling on"),
            ("Redis", "RedisConnectionString:Redis", "Prod Redis (+ password if required)"),
            ("CORS", "CorsOrigin", "https://app.smartpackagehub.com"),
            ("Allowed hosts", "AllowedHosts", "smartpackagehub.com;*.smartpackagehub.com"),
            ("EF migrations", "-", "Applied on prod DB before traffic"),
            ("Seed / PlatformAdmin", "-", "Audit actor user exists"),
            ("Swagger", "swagger:enabled", "false"),
            ("Logging", "Logging / Serilog", "Warning+ in prod; Seq URL correct"),
            ("OTEL (if used)", "OTEL_EXPORTER_OTLP_*", "Prod collector or disable"),
        ],
    )

    h2(pdf, "2. Feature flags & auth")
    cfg_table(
        pdf,
        [
            ("Login OTP via SMS", "FeatureFlags:SmsOtp", "true"),
            ("Cash on delivery", "FeatureFlags:CashOnDelivery", "true only if COD is live"),
            ("Fixed test OTP", "Auth:FixedLoginOtp", '"" (empty — never fixed in prod)'),
            ("Login OTP TTL", "Auth:LoginOtpTtlMinutes", "10 (match DLT template)"),
        ],
    )

    h2(pdf, "3. SMS / TRAI-DLT (transactional only)")
    note(
        pdf,
        "DLT prerequisites: PE approved, header approved, three templates approved. "
        "Missing PE/header/template → fail closed (no send).",
    )
    cfg_table(
        pdf,
        [
            ("Enable provider", "Fast2Sms:Enabled", "true"),
            ("API key", "Fast2Sms:ApiKey", "Live Fast2SMS key"),
            ("Base URL", "Fast2Sms:BaseUrl", "https://www.fast2sms.com"),
            ("Route", "Fast2Sms:Route", "dlt"),
            ("Principal Entity ID", "Fast2Sms:PrincipalEntityId", "From DLT portal"),
            ("Sender / header", "Fast2Sms:SenderId", "Approved header (e.g. SHPOTP)"),
            ("Login OTP template", "Fast2Sms:DltTemplates:LoginOtp", "Approved Message ID"),
            ("Pickup OTP template", "Fast2Sms:DltTemplates:PickupOtp", "Approved Message ID"),
            ("Parcel ready template", "Fast2Sms:DltTemplates:ParcelReady", "Approved Message ID"),
            ("Legacy single ID", "Fast2Sms:DltMessageId", "Leave empty if per-template set"),
            ("Rate limit", "Fast2Sms:MaxSendsPerSecond", "1 unless provider allows more"),
            ("Outbound queue key", "OutboundMessageQueue:RedisListKey", "e.g. sph:outbound-messages"),
            ("Workers running", "—", "OutboundMessageWorker (+ intake) healthy"),
        ],
    )

    h3(pdf, "3a. SMS abuse protection")
    cfg_table(
        pdf,
        [
            ("India only", "SmsPumpingProtection:RestrictToIndia", "true"),
            ("reCAPTCHA", "SmsPumpingProtection:RecaptchaRequired", "true"),
            ("reCAPTCHA secret", "SmsPumpingProtection:RecaptchaSecretKey", "Google secret"),
            ("Rate windows", "MaxRequestsPerIp / Phone / windows", "Defaults OK unless ops changes"),
        ],
    )

    h3(pdf, "3b. WhatsApp fallback (optional)")
    cfg_table(
        pdf,
        [
            ("Enable", "WhatsAppFallback:Enabled", "true only if BSP ready; else false"),
            ("Webhook", "WhatsAppFallback:WebhookUrl", "BSP URL or empty (log-only)"),
            ("DPA / subprocessors", "—", "Update if WhatsApp is live"),
        ],
    )

    h2(pdf, "4. Email (SMTP / HTTP)")
    cfg_table(
        pdf,
        [
            ("Enable", "Email:Enabled", "true"),
            ("From", "Email:FromAddress", "noreply@smartpackagehub.com"),
            ("Display name", "Email:FromDisplayName", "Smart Package Hub"),
            ("Transport", "Email:Transport", "http, smtp, or both"),
            ("HTTP provider", "Email:HttpProvider", "e.g. zeptomail"),
            ("HTTP URL", "Email:HttpUrl", "Provider send URL"),
            ("HTTP API key", "Email:HttpApiKey", "Secret"),
            ("SMTP host", "Email:SmtpHost", "e.g. smtppro.zoho.in"),
            ("SMTP port", "Email:SmtpPort", "587"),
            ("SMTP user", "Email:SmtpUsername", "Mailbox user"),
            ("SMTP password", "Email:SmtpPassword", "Secret"),
            ("SSL", "Email:UseSsl", "true"),
            ("SPF/DKIM/DMARC", "—", "DNS records for sending domain"),
        ],
    )

    h2(pdf, "5. Data retention & purge (DPDP)")
    h3(pdf, "5a. Delivered package retention")
    cfg_table(
        pdf,
        [
            ("Enable job", "RetentionPurge:Enabled", "true when ready"),
            ("Poll interval", "RetentionPurge:PollMinutes", "60"),
            ("Default months", "RetentionPurge:DefaultRetentionMonths", "24 (or 12 per DPA)"),
            ("Post action", "RetentionPurge:DefaultPostRetentionAction", "Anonymise (or HardDelete)"),
            ("Batch size", "RetentionPurge:BatchSize", "100"),
            ("Audit actor", "RetentionPurge:AuditActorUserId", "PlatformAdmin GUID must exist in DB"),
        ],
    )
    h3(pdf, "5b. Pickup OTP retention")
    cfg_table(
        pdf,
        [
            ("Enable job", "OtpRetentionPurge:Enabled", "true"),
            ("Poll interval", "OtpRetentionPurge:PollMinutes", "60"),
            ("Grace after delivery", "OtpRetentionPurge:PostDeliveryGraceDays", "7"),
            ("Batch size", "OtpRetentionPurge:BatchSize", "500"),
            ("Audit actor", "OtpRetentionPurge:AuditActorUserId", "Same PlatformAdmin GUID"),
        ],
    )
    h3(pdf, "5c. Ops alerts for jobs")
    cfg_table(
        pdf,
        [
            ("Alert email", "OpsJobAlerts:AlertEmail", "Ops mailbox"),
            ("Alert webhook", "OpsJobAlerts:AlertWebhookUrl", "Optional Slack/Teams/etc."),
        ],
    )

    h2(pdf, "6. Consent, support, privacy")
    cfg_table(
        pdf,
        [
            ("Notice version", "ConsentNotice:NoticeVersion", "Matches live notice"),
            ("Policy version", "ConsentNotice:PolicyVersion", "Matches Privacy Policy"),
            ("Policy URL", "ConsentNotice:PrivacyPolicyUrl", "https://smartpackagehub.com/privacy-policy.html"),
            ("Support email", "ResidentSupport:SupportEmail", "Live support inbox"),
            ("Support phone", "ResidentSupport:SupportPhone", "Optional"),
        ],
    )

    h2(pdf, "7. Parcel photo storage")
    cfg_table(
        pdf,
        [
            ("Provider", "ParcelPhotoStorage:Provider", "Gcs (not Local)"),
            ("Bucket", "ParcelPhotoStorage:Bucket", "Prod GCS bucket"),
            ("Prefix", "ParcelPhotoStorage:ObjectPrefix", "e.g. prod/"),
            ("IAM", "—", "Runtime SA read/write; encryption OK"),
        ],
    )

    h2(pdf, "8. Analytics")
    cfg_table(
        pdf,
        [
            ("Enable rollup", "AnalyticsRollup:Enabled", "true if dashboards need it"),
            ("Schedule (UTC)", "RunAfterHourUtc / RunAfterMinuteUtc", "Agreed off-peak window"),
            ("Check interval", "CheckIntervalMinutes", "5"),
        ],
    )

    h2(pdf, "9. Web UI (SmartPackageHub_UI)")
    cfg_table(
        pdf,
        [
            ("Mode", "VITE_MODE / .env.production", "production"),
            ("API base URL", "VITE_API_BASE_URL", "https://api.smartpackagehub.com"),
            ("No local test OTP", "VITE_USE_LOCAL_TEST_OTP", "unset / false"),
            ("Privacy policy hosted", "public/privacy-policy.html", "Live on domain"),
            ("Build & CDN/host", "—", "Prod build deployed"),
        ],
    )

    h2(pdf, "10. Mobile (SmartPackageHub_Mobile)")
    cfg_table(
        pdf,
        [
            ("API base URL", "EXPO_PUBLIC_API_BASE_URL / EAS", "Prod API HTTPS URL"),
            ("Privacy policy URL", "EXPO_PUBLIC_PRIVACY_POLICY_URL", "Live policy URL"),
            ("Store disclosures", "—", "Match live policy"),
            ("Prod build profile", "eas.json", "Production channel; no QA host"),
        ],
    )

    h2(pdf, "11. Compliance / launch gates (non-config)")
    for item in [
        "Society DPA / processor terms (where required)",
        "Subprocessor list reviewed (docs/subprocessors.md)",
        "TRAI templates registered; no promo on transactional SMS",
        "Retention schedule disclosed in Privacy Policy",
        "Ops know erase / society-approval flow",
        "Incident / breach contact path defined",
    ]:
        checkbox(pdf, item)

    h2(pdf, "12. Registered DLT template texts (must match code)")
    body(
        pdf,
        "Login OTP: Smart Package Hub login OTP {#var#}. Valid {#var#} min. Do not share.",
    )
    body(
        pdf,
        "Pickup OTP: Smart Package Hub OTP {#var#} for AWB {#var#}. Valid {#var#}. Do not share.",
    )
    body(
        pdf,
        "Parcel ready / service alert: Smart Package Hub alert: {#var#}. Ref: {#var#}. Open the app for details.",
    )

    h2(pdf, "13. Post-deploy smoke tests")
    for item in [
        "UI loads; login/CORS OK against prod API",
        "Resident login OTP SMS delivered (India number)",
        "Pickup OTP SMS + parcel-ready SMS delivered",
        "No TRAI/DLT fail-closed errors in Seq for happy path",
        "Ops/support email sends (ticket or test mail)",
        "Package photo upload to GCS succeeds",
        "Retention / OTP purge workers start without crash",
        "Mobile app (prod build) hits prod API",
        "Swagger not publicly exposed",
        "Fixed login OTP cannot be used (FixedLoginOtp empty)",
    ]:
        checkbox(pdf, item)

    h2(pdf, "14. Owners")
    cols = [("Area", 70), ("Owner", 50), ("Done", 20)]
    table_header(pdf, cols)
    for area, owner in [
        ("Infra / DNS / TLS / DB / Redis", "Eng"),
        ("Fast2SMS + DLT PE/header/templates", "Ops + Eng"),
        ("Email (Zoho / ZeptoMail)", "Ops + Eng"),
        ("GCS photos", "Eng"),
        ("Retention / OTP purge enablement", "Eng + Legal/Ops"),
        ("UI / mobile prod builds", "Eng"),
        ("Privacy / DPA / subprocessors", "Legal + Ops"),
    ]:
        table_row(pdf, [(area, 70), (owner, 50), ("[ ]", 20)])

    pdf.ln(4)
    note(
        pdf,
        "Related docs: prod-deploy-checklist.md (source), prod-sms-dlt-deploy-checklist.md, "
        "ops-trai-dlt-sms-runbook.md, subprocessors.md, appsettings.Production.Secrets.json.example",
    )

    pdf.output(OUT)
    print(OUT)


if __name__ == "__main__":
    main()
