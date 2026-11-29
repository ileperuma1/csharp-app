# Tea Estate – C# Windows Desktop (WinForms, .NET 8)

The Flask + SQLite Tea Estate web application converted to a native Windows desktop program.
Same database file format, same formulas, same 17 pages, same Excel export.

## Run it (Windows 10 / 11)
The data lives in **MySQL**, so two PCs can use the program at the same time - see **SETUP_TWO_PCS.md** (read this first).
1. Install the **.NET 8 SDK** (free): https://dotnet.microsoft.com/download/dotnet/8.0  (Visual Studio 2022 with the
   ".NET desktop development" workload also works - open `TeaEstate.csproj` and press F5).
2. Double-click **run.bat** (first run downloads NuGet packages, so it needs internet once).
3. For the other PC (which has nothing installed), double-click **publish.bat** on this PC and copy the `publish` folder across: it holds a stand-alone `TeaEstate.exe`.
4. On first start the **connection screen** asks for the MySQL server (this PC: `localhost`; other PC: the server PC's address).

## Your data
* Stored in a MySQL database `estatedb` on the server PC. The same tables as the Flask version.
* On a brand-new empty database the program offers to load the bundled `tea_estate.db` (your October 2026 data).
* **Backup** writes everything to a single `.db` file (the original Flask/SQLite layout); **Restore** loads one back.
* The connection details are saved per Windows user in `%LOCALAPPDATA%\TeaEstate\connection.json` (password encrypted).

## Pages (left list) – same as the web app
Dashboard · Attendance · Distribution (of field work) · Plucking Kgs · Running Expenditure · Factory Weigh · Weekly Advance ·
Festival Advance · Loans · Payroll · Ledger · Ledger Entries · **Owner Expenditure** · Coconut · Other Crops · Valuable Trees ·
Employees · Settings.

The program opens on the **current month** (the *This month* button in the top bar jumps back to it).

* **Dashboard** - banner with the month's progress, 18 number tiles (workforce, plucking & factory, money) and 8 charts, including
  Running Expenditure, the Distribution of field work and Owner Expenditure.
* **Owner Expenditure** - the owner's personal costs (bungalow staff, garden, kitchen, bills, painting, roads ...). Type them here or on
  Ledger Entries using an *Owner* category: they show here (month + year to date) and never in the estate Ledger, which only
  shows the owner total underneath as a separate line.
The month selector (top right) works for every page; **Export Excel** writes the selected month to a workbook with one
sheet per page (the Attendance sheet also has the Total Work Days column).

## Display scaling
The whole window (top bar, page title cards, tiles, tables, charts, menus and dialogs) scales with the Windows *Display scale*
setting (100% / 125% / 150% / 200%), so text is never cut off or overlapping. The top bar is as tall as its text needs; on a
narrow window *This month* and *Go to page* move into the **More** menu.

## Changing the database name
**More > Connection / database settings** - type the new *Database name* (MySQL creates it if the user has the right to), press
*Connect*, and answer **Yes** to copy all current data into the new database. The program switches over at once; the old
database is left untouched. On the other PC do the same and type the same name. (Default name: `estatedb`.)

## Moving around (every page)
* **Page title card** on every page: icon, page name, where it sits in the menu, the **month with ◀ ▶ arrows** (click the month name to
  jump to the current month) and an **ℹ Tips** switch that hides / shows the explanation text (remembered).
* **Go to page** (Ctrl+K): type a few letters of any page name and press Enter.
* **Back** button (Alt+Left) returns to the previous page; **Ctrl+PgUp / PgDn** step through the menu.
* **Ctrl+Left / Right** = previous / next month, **Ctrl+T** = this month, **Ctrl+E** = Excel export, **F5** = refresh, **F1** = help.
* **☰** (top left) collapses the left menu to icons so tables get more room.
* **Dashboard**: click any number tile, or the link above any chart, to open the page behind it.
* The bottom-right of the window shows **✔ Saved hh:mm:ss** after every change.
* Buttons work with the keyboard too (Tab to move, Space / Enter to press).

## Look and feel
* The estate photo (`bg.jpg`) now fills the window behind every page. **Settings -> Background photo** has a clarity slider
  (left = photo at full strength, right = faint) and *Choose my own photo...* / *Use the estate photo*. The choice is kept per PC.
* Left menu: grouped (Overview / Daily work / Money / Estate / Setup) with icons, a highlighted current page, mouse-wheel and
  Up/Down-arrow navigation. Top bar: rounded buttons, the page name, month selector, *This month*, *Export Excel*.
* Dashboard: charts run across the full width of the page (3 per row on a normal screen, fewer on a narrow window).

## What is different from the web version
* Yellow cells **save immediately** when you leave the cell (Factory, Weekly Advance, Festival Advance, Loans, Payroll,
  Ledger Entries, Coconut, Crops, Trees, Employees) – there are no Save buttons to forget. Totals refresh at once.
* Attendance: a thick black line after every date; a day turns red when its work adds up to more than 1.
* Charts are drawn with GDI+ (hover a bar or point for its value).
* Several PCs can work at once; a screen refreshes by itself a few seconds after another PC saves.
* Not ported: `import_excel.py` (one-time Excel importer) and `verify_against_excel.py`.

## If something goes wrong
A page that cannot open or load now shows the real error message and keeps the full details in
`%LOCALAPPDATA%\\TeaEstate\\error.log` - send me that text and I can fix it quickly.

## Checking the numbers
`reference_figures.txt` holds the Dashboard, Payroll, Ledger, Festival/Loan and Coconut figures that the original Python
code produces for October 2026. Open the same month in this program and compare – they should match to the cent.

## Project layout
* `Data/Db.cs` – MySQL access, schema and change tracking; `Data/SqliteTransfer.cs` – backup / restore / first import
* `Core/Calc.*.cs` – every formula (a line-by-line port of `calc.py`)
* `Core/Exporter.cs` – Excel export (port of `exports.py`, using ClosedXML)
* `UI/` – main window, charts (`ChartControl.cs`) and one class per page in `UI/Pages/`

NuGet packages: MySqlConnector 2.3.7, Microsoft.Data.Sqlite 8.0.11 (backup files only), ClosedXML 0.104.2, System.Security.Cryptography.ProtectedData 8.0.0.
