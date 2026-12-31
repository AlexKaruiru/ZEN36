---
title: ZEN36 - Industry plan
subtitle: Eight sectors, what they share, and the order in which we build
prepared_for: The ZEN36 team
classification: Internal
version: 1.0
date: 30 December 2026
output_name: ZEN36_Industry_Plan
---

# 1. The idea in short

Eight sectors look like eight products. They are not. Most of what they miss today is the same short list: batches with expiry, units and packs, barcodes, landed cost, a project or grant on every ledger line, recipes, and price rules. We build that list once, in the modules everyone shares. Each sector then needs only a small part of its own.

- Shared parts go in Inventory, Procurement, Sales, Ledger and Point of sale.
- A sector gets a new module only when it has records nobody else has (rooms, grants, building contracts, flocks).
- Industry modules never write to the ledger and never call each other. What two of them need moves down into a shared module.
- Everything is built in .NET, Java and the screens together, contract first, with tests and a trial in the browser.

> The sector list came from the owner on 30 December 2026. The needs in section 4 are our working list, checked against our own code. They are not yet checked with a real company in each sector: every pack starts with that check (section 6).

# 2. How close we are today

| Sector | Fit today | What works already | What stops a sale |
|---|---|---|---|
| Professional services | Good | Projects, hours with approval, billing rates, milestones, invoices, contracts in Legal | Retainers and billing by contract, weekly timesheet |
| Wholesale, import, distribution | Partly | Warehouses, transfers, orders, price lists, returns, currencies | Landed cost, foreign orders into stock, batches, credit check, van sales |
| Hospitals and clinics | Partly | Patients, visits, laboratory, wards, billing per payer | Batches and expiry, electronic claims, drug charts |
| Pharmacies (chemists) | Partly | Till, stock, dispensing inside a hospital | Batches and expiry, barcodes, selling by tablet and by box |
| Retail and hardware shops | Partly | Tills, blind cash-up, split payment, stock per branch store | Barcodes, promotions, refunds after cash-up, offline, live eTIMS |
| Construction and engineering | Partly | Project budget, costs, milestones, assets | Retention, subcontractors, bills of quantities, site stock to project |
| NGOs | Little | Ledger, budgets, approvals, documents | Funds and grants, donor reports |
| Manufacturing, agro-processing | Little | Raw material and finished stock, purchasing | Bills of materials, production orders, wastage, traceability |
| Hotels, restaurants, lodges | Little | Till, stock, purchasing | Rooms, tables, kitchen orders, recipes |
| Farms and poultry | Little | Stock, purchasing, payroll | Flocks and fields, input cost, traceability |

# 3. The shared foundations (build first)

| ID | Foundation | Closes | Used by | Size |
|---|---|---|---|---|
| FD-01 | **Item groups, units and packs, barcodes.** Done 2026-12-30, except buying in packs (IN-03). Buy a carton, stock pieces, sell either; several barcodes per item | IN-02, IN-03, PS-01 (part), PS-11 | All that hold stock | M |
| FD-02 | **Batches, expiry and serial numbers.** Batches and expiry done 2026-12-30; serial numbers are open (IN-13). First expired goes out first; recall: where did this batch go? | IN-04, HM-19 (part) | Distribution, retail, pharmacy, hospital, factory, farm, hotel | L |
| FD-03 | **Landed cost and foreign orders into stock.** Done 2026-12-30. Freight, duty and clearing shared over the goods by value, weight or quantity | IN-05, PR-05 | Distribution, retail, factory | M |
| FD-04 | **Analysis codes on ledger lines.** Department, project, fund or branch on every line, filled by the modules, in every report and budget | GL-06, PJ-09, BU-02 (part) | NGO, construction, services, hotel, farm, everyone's management | L |
| FD-05 | **Credit control and reserved stock.** Done 2026-12-30. Limit and overdue check on orders, with an approved exception | SA-03, SA-06 | Distribution, hardware, factory | S |
| FD-06 | **Price rules.** Done at the till 2026-12-31; quotes and sales orders are open. Promotions with dates, buy-X-get-Y, prices with tax included, one engine for Sales and the till | SA-01, PS-01 (part) | Retail, distribution, hotel, pharmacy | M |
| FD-07 | **Withholding and retention.** Tax kept from supplier payments; part of a bill held back and released later | AP-02, TX-03, PJ-15 (part) | Construction, NGO, services, all larger firms | M |
| FD-08 | **Recipes and production** (new shared module `mfg`): bill of materials, production order, output, wastage, cost | new | Factory, hotel kitchen, bakery and butchery in a supermarket, feed mixing | L |
| FD-09 | **Costs flow into projects.** Purchases, stock issues and pay reach the project by themselves | PJ-08, PJ-14 | Construction, NGO, services, farm | S |
| FD-10 | **Start by sector.** Choosing a sector at onboarding switches on its modules, loads its accounts, roles and words | plan.md section 6 | All | M |

Why this order: FD-01 to FD-03 change how stock is kept. Every later module writes stock, so doing them late means doing the others twice. FD-04 does the same for the ledger.

# 4. The sectors

## 4.1 Wholesale, import and distribution (`WD`)

No new module at first: this is Sales, Procurement and Inventory at full strength.

| ID | What | Size |
|---|---|---|
| WD-01 | Import file: order, shipment, documents, clearing costs, arrival, landed cost per item | M |
| WD-02 | Goods on the way: stock in transit between branches, received with differences | M |
| WD-03 | Van sales: load a van, sell and collect on the route, return and settle at night. Works on a phone, without a signal | L |
| WD-04 | Routes and customer visits, order taking by the sales person | M |
| WD-05 | Margin per customer, item and sales person; commission | M |
| WD-06 | Reorder proposal from sales speed and delivery time, turned into orders | M |

## 4.2 Retail and supermarkets (`RT`)

Researched apart: see [Retail and supermarkets](research/RETAIL_SUPERMARKET.md). It uses FD-01, FD-02, FD-06 and FD-08, then the till itself: refunds after cash-up, cash drops, held sales, supervisor override, offline tills, printer and scale.

## 4.3 Manufacturing and agro-processing (`MF`, module `mfg`)

| ID | What | Size |
|---|---|---|
| MF-01 | Bill of materials with versions, several levels, planned loss, by-products | M |
| MF-02 | Production order: planned, released, materials issued, output received by batch, closed with differences | L |
| MF-03 | Cost: material, labour and overhead into work in progress, then into finished goods | L |
| MF-04 | Material planning: from orders and forecast to what to buy and make, and when | L |
| MF-05 | Work centres and capacity, simple schedule board | M |
| MF-06 | Quality checks on receipt and output, stock on hold | M |
| MF-07 | Trace a batch both ways: supplier to customer | S (after FD-02) |

## 4.4 Construction, engineering and real estate (`CN`, module `con`)

| ID | What | Size |
|---|---|---|
| CN-01 | Bill of quantities per project, with budget and actual per line | L |
| CN-02 | Progress certificates to the client: valuation, retention, advance recovered, tax | L |
| CN-03 | Subcontractors: contract, certificate, retention, withholding | M |
| CN-04 | Site stores: stock issued to a project line, returned, counted | M |
| CN-05 | Plant and equipment: hours, fuel, hire charged to projects | M |
| CN-06 | Variations with approval | S |
| CN-07 | Property: units for sale with instalments; units for rent with leases, rent runs and arrears. Its own module (`prop`) once a client asks | L |

## 4.5 Healthcare and pharmacies (`PH`)

The hospital module exists. Its open rows (HM) stay as they are. New for a chemist's shop:

| ID | What | Size |
|---|---|---|
| PH-01 | Dispense at the till: prescription kept, label printed, pharmacist named | M |
| PH-02 | Expiry board: what expires in 30, 60, 90 days; return to supplier | S (after FD-02) |
| PH-03 | Controlled drugs register | S |
| PH-04 | Insurance sale at the till: member, co-payment, claim list | M |
| PH-05 | Same medicine, other brand | S |

## 4.6 NGOs and non-profits (`NG`, module `grant`)

| ID | What | Size |
|---|---|---|
| NG-01 | Donors, grants and their terms, budget per grant line in the donor's currency | M |
| NG-02 | Restricted and free funds: every cost names its fund, no fund spends another's money (uses FD-04) | L |
| NG-03 | Stop or warn when a cost is not allowed, out of period or over budget | M |
| NG-04 | Donor report: budget against actual in the donor's own lines and currency | M |
| NG-05 | Sharing common costs over grants by a rule, with the proof kept | M |
| NG-06 | Pay split over grants from timesheets | M |
| NG-07 | Partners who receive part of a grant: advances, returns, open balances | M |

## 4.7 Hotels, restaurants and lodges (`HO`, module `hsp`)

| ID | What | Size |
|---|---|---|
| HO-01 | Rooms, rates by season, reservations on a calendar, check-in and check-out | L |
| HO-02 | Guest bill: room, meals and bar on one account, split, deposit, company pays | L |
| HO-03 | Tables, open orders, kitchen and bar tickets, moving and splitting a table | L |
| HO-04 | Recipe takes stock when a dish is sold; planned against counted use (uses FD-08) | M |
| HO-05 | Housekeeping: room state, tasks, faults | M |
| HO-06 | Night close: charges the rooms, closes the day | M |
| HO-07 | Events and conference packages | M |
| HO-08 | Booking sites (channel manager) | Outside partner |

## 4.8 Professional services (`SV`) and agribusiness (`AG`)

Two different businesses, so two packs.

| ID | What | Size |
|---|---|---|
| SV-01 | Contracts with a billing plan: monthly retainer, fixed price, hours, renewals | M |
| SV-02 | Weekly timesheet grid (PJ-06, PJ-12) | S |
| SV-03 | Planned against real hours per person, profit per client | M |
| AG-01 | Flock, herd or field with a season: start, inputs, losses, output, close (module `agri`) | L |
| AG-02 | Cost per bird, egg, litre or bag; compared with earlier seasons | M |
| AG-03 | Feed mixing (uses FD-08), vaccination and spraying plan with waiting days | M |
| AG-04 | Harvest into batches, traced to the customer (uses FD-02) | S |
| AG-05 | Buying from many small farmers: weighing, grade, advance, payment | L |

# 5. Order of work

| Stage | What | A client we could then serve |
|---|---|---|
| 1 | FD-01, FD-02, FD-05 | A shop or wholesaler with expiry dates; hospitals improve |
| 2 | FD-03, FD-06, WD-01, WD-02 | **Importer and distributor** |
| 3 | The till: waves 1 to 3 of the retail research, offline selling included; PH-01 to PH-03 | **Small shop, mini-market, hardware shop, chemist** (needs live eTIMS) |
| 4 | FD-04, FD-07, FD-09, SV-01, SV-02 | **Consulting and IT firm**; better books for everyone |
| 5 | FD-08, MF-01 to MF-03, MF-07 | **Small factory, bakery, packer** |
| 6 | NG-01 to NG-05 | **NGO** |
| 7 | CN-01 to CN-04, CN-06 | **Contractor** |
| 8 | HO-01 to HO-06 | **Hotel, restaurant, lodge** |
| 9 | WD-03, supermarket back office (wave 4 of the retail research) | **Supermarket with branches, van sales** |
| 10 | AG-01 to AG-04, MF-04 to MF-06, the rest | **Farm, larger factory** |

**A single shop** (baby shop, wines and spirits, hardware) is the same product with its own settings, never its own code: its name, logo and colour (BR-01, BR-02, done 2026-12-30), only the menus it needs, and a starter set (BR-03). What such a shop needs beyond that is a normal feature every client can have: sizes and colours (RT-20), age check and bottle deposits (RT-21).

FD-10 grows with each stage: a sector becomes selectable at onboarding only when its stage is finished.

A real client changes this order. Whoever signs first decides which sector moves up, but stages 1 and 4 stay in front of what needs them.

# 6. Done means

A sector is offered to clients only when all of these are true:

1. A one-page check with someone who runs such a business, and the law for that sector read from its source, with the date.
2. The contract, both backends and the screens are finished, with tests in both backends.
3. One full story walked in the browser, from first purchase to the ledger. For a distributor: import, landed cost, sale on credit, payment, margin.
4. Demo data, a guide chapter, and rows closed in the gap register.
5. A score in STATE.md by the same rules as every other area.

# 7. What depends on others

| What | Who | Sectors |
|---|---|---|
| Live eTIMS | KRA certification | All that sell |
| M-Pesa at the till and on invoices | Safaricom account per client | Retail, hotel, distribution |
| Printers, scales, scanners, card terminals | A device to test with | Retail, hotel, chemist |
| Electronic claims | Digital Health Agency, insurers | Hospital, chemist |
| Booking sites | A channel partner | Hotel |
| An accountant for each new kind of posting | Work in progress, retention, funds | Factory, construction, NGO |

# 8. Risks

- **Too wide, too thin.** Nine half-finished sectors sell worse than two finished ones. One stage at a time, finished, then the next.
- **The average score falls at first.** New modules start low. We score sectors apart from the 24 areas, so the road to 80% stays honest.
- **Stock and ledger changes touch everything.** FD-02 and FD-04 run with every existing test, and old records must read the same after them.
