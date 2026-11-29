# Design

## Context

Finalization is a transaction in `SqliteInvoiceRepository.Finalize`: assigns number from `settings.next_invoice_number`, stores the tax snapshot into `invoice_taxes`, flips status. `MarkPaid` guards on `status = 'finalized'`. Drafts carry no `invoice_taxes` rows (snapshot written only at finalize, deleted only via invoice cascade). Tax labels on screen come from `InvoiceTax.Name`; PDF/Excel use `InvoiceDocumentData.TaxLabel`, which embeds the registration into the narrow totals label — the clipping the user reported. `InvoiceReport` has 5 themes: themes 1–4 share `FooterNotes`, theme 5 has its own inline footer.

## Goals / Non-Goals

**Goals:**
- Finalized → draft reopen, including clearing number and tax snapshot.
- Percentage in every tax-line label; registrations fully visible in PDF/Excel footers.

**Non-Goals:**
- Reopening paid invoices, reusing freed numbers, or editing finalized invoices without reopening.
- Any UI beyond a Reopen button and label text changes.

## Decisions

- **Reopen = reverse of finalize, transactional.** New repository method `Reopen(id)`: guard `status = 'finalized'` (paid refused), then `UPDATE invoices SET status='draft', number=NULL`, `DELETE FROM invoice_taxes WHERE invoice_id=$id`. Number is NOT returned to the counter — the freed number simply becomes reusable if the user points the next-number setting at it (existing collision check already guards reuse). Alternative (keep number reserved on the draft) rejected: a draft with a preassigned number breaks the "number assigned at finalize" invariant and complicates the collision check.
- **ViewModel `ReopenInvoice` command** mirrors `MarkPaid`: guard on `SelectedInvoice.Status == Finalized`, call repository, `ReloadAndReselect(invoice.Id)`. Button visible when status is finalized — bind to a `CanReopen` property alongside existing `IsDraft`-driven enable logic in `InvoiceListView.axaml`.
- **Tax label = name + percentage, no registration.** `TaxLabel` becomes `$"{tax.Name} ({tax.Rate * 100:0.##}%)`". On-screen panel needs the same string: add a computed `Label` on `InvoiceTax` and bind the totals panel's name column to it (avoids duplicating the format in XAML). `TaxesCollectedReport` uses raw `tax.Name` for columns and is intentionally untouched.
- **Registrations in footer, one line per tax.** New `InvoiceDocumentData.RegistrationLines` (e.g. "HST registration: No. 84561 9270 RT0001"). Themes 1–4: `FooterNotes` appends these after notes. Theme 5: same lines inside its existing boxed footer. Excel: one row after the grand total with the registrations joined by "; ". Alternative (span the totals label across columns with `ColumnSpan`) rejected: QuestPDF totals table spans are awkward per-theme and the footer is what the user suggested.

## Risks / Trade-offs

- [Reopen discards the number — user may expect the old number back] → Status message states "Reopened as draft; number Invoice00042 was released." Re-finalize assigns the next number.
- [Reopened draft recomputes taxes from the customer's current selection, so totals may change] → That is the point of reopening (fix-then-refinalize); snapshot semantics still hold for never-reopened invoices.
- [Deleting `invoice_taxes` on reopen loses the historical snapshot permanently] → Accepted; re-finalize writes a fresh snapshot from current taxes, matching draft behavior.
