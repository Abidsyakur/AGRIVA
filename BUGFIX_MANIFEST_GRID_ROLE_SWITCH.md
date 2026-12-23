# Bug Fix: Manifest Grid Role Switch

## Symptom
After a Supir successfully creates a shipment, logging out and signing in as Admin can show:
`Column named colMuatanCheck cannot be found`.

## Root cause
`DashboardForm_Load` initialized the shared `dgvMuatanBarang` as a Report grid via `SetupMuatanGrid()`, then eagerly called `LoadMuatanBarangData()` for both Admin and Supir. The Manifest loader and selection summary expected `colMuatanCheck`, but that column only exists after `SetupMuatanBarangGrid()`.

Supir did not reproduce the same startup failure because the default navigation switches to the Manifest page and creates its checkbox grid before loading rows. Admin starts on the Petani page and only needs manifest data after explicitly opening Muatan Barang.

## Changes
- Manifest data is no longer preloaded during general Dashboard startup.
- Supir still opens the Manifest page by default; Admin can still open Muatan Barang and create surat jalan through the existing menu.
- Manifest and Report grid mode is synchronized inside each grid setup method.
- A shared `MuatanGridContract` defines required columns and the default page policy.
- Data-loading, painting, layout, selection, and create-shipment handlers validate the active grid contract before accessing named columns.
- Added regression tests for role default navigation and both grid-column contracts.

## Database and business rules
No database schema, stored data, password, role, permission, or shipment business rule was changed.
