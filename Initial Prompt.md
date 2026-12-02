Install openspec and initialize it in the current folder.

## Phase 1:

Model: GLM 5.3 high

---

I want to build a desktop invoicing app. It should be written in C#, because I know that best. AvaloniaUI is preferred, because it's nice and portable as well.  I am a freelance developer, so I should be able to set my business information, rates (per customer) and of course billing details for multiple customers.  I want to be able to import a spreadsheet with job information and it can be used as detail lines for an invoice for that customer. I also use solidtime as a time tracker, and I have a sql script that extracts time entries from its postgresql database that are not tagged as invoiced already so I could integrate that.  I would like the database architecture to be switchable so I can have adapters to use sqlite, postgres, ms-sql or mysql. The app should be a proper MVVM application and be testable. The output should be on screen, but also have the ability to export to Excel and PDF. I would like to use QuestPDF as the PDF generation application for those reports.

Help me design a detailed specification for this application

---

Are there any design questions outstanding before starting?

---

apply it

---

## Phase 2:

I want to be able to export additional reports in either PDF, Excel or CSV. Create an extensible way to add and edit these - it does not need to be user-editable, as long as it uses a single class per report.  e.g. I want one that lists all invoices (optionally for a particular customer) at year end, taxes collected, etc. The ones I want to be most configurable are the invoices, his should be a single questpdf class I can edit

---

## Phase 3:

(some UI refinements)

---

Taxes should be a list of taxes with tax type IDs.  Customers can have one or many of the taxes selected applied to their invoices.  Each tax type needs its own rate and registration ID.  Canadian taxes are typically GST - one percentage rate, PST/QST another percentage, OR HST which is Harmonized sales tax which includes both as a single percentage.  The GST rate applies also to HST.  Each province has its own tax setup (GST + its own provincial sales tax, OR HST).  PST is Provincial Sales Tax for every province except Quebec, which is QST (different in name only).  Each tax is applied only on the invoice subtotals, and do not compound.  For each customer add payment rate, default is Due on receipt, but allow a few NET amounts.  The tax rules can be another spec, but include the UI changes to allow the flexibility


----

