# Third-Party Package Licences

This project uses the following third-party libraries for document exports:

## QuestPDF (v2026.9.2)
- **Licence**: QuestPDF Community Licence
- **Summary**: Free for individuals, non-profits, learning/educational use, and organisations with less than USD 1M in annual gross revenue. Not permitted for publicly traded companies or public-sector/government bodies (those require a commercial QuestPDF licence).
- **Configuration**: `QuestPDF.Settings.License = LicenseType.Community;` is configured at application startup in `Program.cs`.

## ClosedXML (v0.105.1)
- **Licence**: MIT Licence
- **Summary**: Permissive open-source licence allowing commercial and non-commercial use, modification, and distribution with attribution.

## PdfPig (v0.1.16, test-only)
- **Licence**: Apache-2.0 Licence
- **Summary**: Used only in `BillingApp.Tests` to extract text from generated PDF invoices for automated verification.
