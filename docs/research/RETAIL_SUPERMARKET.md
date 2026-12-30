# Retail and supermarkets: can our point of sale do it?
Research of 30 December 2026. Kenya first, then East Africa. "We" is ZEN36. What we have was read in the .NET code and the screens, not tested in the browser again. Numbers in [ ] point to the sources in section 6. This is not legal or tax advice.

Shared foundations (FD-xx, WD-xx) are described in [INDUSTRY_PLAN.md](../INDUSTRY_PLAN.md). Other IDs are rows of the gap register in `.claude/notes/STATE.md`. RT-xx are new and proposed here.

# 1. The short answer
**No, not for most retailers or supermarkets yet.** The money side of the till is sound. The shop side and the tax side are not finished. Retail is worth adding as an industry pack, first for small shops and mini-markets. Supermarket chains come much later.

| Shop | Today | Why |
|---|---|---|
| Canteen, school shop, counter inside a client that already uses ZEN36 | Yes, with care | One or two tills, few items, good connection. The legal KRA receipt must still come from another tool |
| Small shop, boutique, small hardware shop | Only as a trial | No live eTIMS, no fixed prices, no refund after cash-up, M-Pesa code typed by hand |
| Chemist | No | No batches or expiry dates, no packs (FD-01, FD-02) |
| Mini-market, 2 to 5 tills | No | Also needs offline selling, barcodes, promotions, held sales, direct printing |
| Supermarket, or a chain with branches | No | Also needs scales, shelf labels, central buying, fresh food production, and proof of speed with thousands of items |

Two things decide this more than any feature:

1. **The law.** Every business in Kenya must give electronic tax invoices, also when it is not registered for VAT [3][5]. Our eTIMS connection only simulates (TX-01), and it does not see till sales at all (RT-01). A shop using ZEN36 today must enter its sales a second time in a KRA tool.
2. **The connection.** Our till stops when the network stops (PS-07). Even small local products already sell offline [14].

**What is good already:** no double sale when a sale is sent twice, split payment, gap-free receipt numbers, one shift per till, voids with a reason and their own permission, one journal and one stock issue per shift, a stock count with approval.

**Five faults to fix before any shop starts** (read in the code on 30 December, not yet reproduced):

| ID | Fault | Proof |
|---|---|---|
| RT-01 | VAT from till sales is posted to the ledger but does not reach the VAT return or the eTIMS queue. A shop would declare too little VAT | `EfTaxRegister` reads customer invoices, supplier bills and notes only. `TaxServices` builds the VAT return from that register |
| RT-02 | Any cashier can sell at any price and with any tax code, and nothing is flagged | `BuildLinesAsync` in `PosService` takes price and tax code from the till. The basket row has open fields for both |
| RT-03 | If one item was sold beyond its stock, the stock issue of the whole shift is refused. Money is posted, stock is not | `PostShiftAsync` makes one issue per shift, and `StockPosting` refuses stock below zero |
| RT-05 | An unknown barcode gives no clear message, and the text stays in the search box, so the next scan is added to it. If the scanned text is part of only one item's name or code, that item is sold | `Counter` in `till.tsx`, `findItems` in `basket.ts` |
| RT-18 | Cash-up is not really blind. The page of an open shift shows the opening float and the cash taken, so a cashier can add up what should be in the drawer. The user guide says otherwise | Facts list in `shift.tsx`; `ShiftDto` sends both while open |

# 2. What shops need
How to read it: S = small shop, M = mini-market, C = supermarket chain. "Must" = needed to start. "Later" = useful, not a blocker. "-" = not needed.

What good products do comes from their own pages where a number is given. Where there is no number it is our knowledge of the trade and should be checked with a real shop.

## 2.1 At the till
| Need | How good products do it | ZEN36 today | S | M | C |
|---|---|---|---|---|---|
| Barcode scan | Several codes per item, scan straight into the basket | Partly. A scanner works if the item code is the barcode, one code per item. FD-01, IN-10, PS-11 | Must | Must | Must |
| Price from a list | Central price with a start date | No. Offers the last price sold in 90 days. Sales has price lists with dates and quantities, the till does not use them. PS-01 | Must | Must | Must |
| Price control, supervisor override | Limits per role, manager approves at the till, all logged | No. RT-02 | Must | Must | Must |
| Promotions | Mix and match, buy 3 pay 2, N for a price, start and stop dates [12][14][15] | No. FD-06 | Later | Must | Must |
| Weighed goods | Scale label with weight or price inside the barcode [9][15] | Partly. Weight can be typed (4 decimals). Labels are not read. RT-06 | Later | Must | Must |
| Packs and pieces | Carton and piece with own barcode and price [14] | No. FD-01 | Must | Must | Must |
| Hold a sale | Set aside, start another [8] | No. RT-04 | Later | Must | Must |
| Split payment | Cash, M-Pesa and card on one receipt | Yes. `PosPayment`, `settle()` | Must | Must | Must |
| M-Pesa | Request to the phone, or match the payment that came in | Partly. Code typed by hand, never checked, a used code is accepted again. RT-08 | Must | Must | Must |
| Card machine | Amount goes to the machine, answer comes back | Partly. Approval code typed. RT-16 | Later | Later | Must |
| Vouchers, gift cards | Sold as a debt, used once | Partly. A payment kind only, no register or balance. RT-10 | - | Later | Must |
| Refund, exchange | From the receipt, also days later [8] | Partly. Void while the shift is open only. PS-02 | Must | Must | Must |
| Loyalty | Points per sale, spend at the till [8][15] | No. PS-03 | - | Later | Must |
| Customer on account | Sale goes to the customer's balance | No. PS-03 | Must | Later | Later |
| Buyer's PIN on the receipt | Asked when the buyer wants to claim | No. Only a free name field. PS-08 | Must | Must | Must |
| Offline selling | Keeps selling, sends later [10][12][14] | No. The server accepts a till's own reference and time, a good start. PS-07 | Must | Must | Must |
| Receipt printer, drawer (display and wired scale later) | Prints at once, opens the drawer; devices on the network or a local box [8] | Partly. An 80 mm PDF slip through the normal print window. RT-07 | Must | Must | Must |

## 2.2 Cash and control
| Need | How good products do it | ZEN36 today | S | M | C |
|---|---|---|---|---|---|
| Blind cash-up | Count first, then see the difference | Partly. The expected sum is hidden, its two parts are not. RT-18 | Must | Must | Must |
| Safe drops and float; count per note; approval of a big difference | Entries inside the shift [11], limit per till [8] | No. PS-04, PS-05, PS-06 | Later | Must | Must |
| Count of M-Pesa and card totals | Declared per payment type | No. Only cash is compared. RT-08 | Later | Must | Must |
| Free a till, count later | Shift closed blind, counted elsewhere [11] | No. Closing and counting are one step. RT-04 | - | Later | Must |
| X and Z reports, sales per item | Any time, per till and day | Partly. Shift paper only, no sales report by item, hour or cashier. RT-14 | Must | Must | Must |

## 2.3 Back office
| Need | How good products do it | ZEN36 today | S | M | C |
|---|---|---|---|---|---|
| Item groups | Departments with tax, account and margin | No. One income account for all till sales. IN-02, FD-01 | Must | Must | Must |
| Batch and expiry | Sell first what expires first, warn early [15] | No. FD-02 | Later | Must | Must |
| Price change and shelf labels | Change list, labels printed, price goes live at a set time | No. RT-09 | Later | Must | Must |
| Count by section, waste reasons | Short counts daily, waste with a reason | Partly. Full count with approval, no reasons or sections. RT-11 | Later | Must | Must |
| Supplier returns | From the receipt, with a debit note | Yes. Procurement returns. PR-06 and PR-07 still open | Later | Must | Must |
| Reorder by sales speed | Proposal from sales and delivery time [12] | Partly. Fixed level over all warehouses. WD-06 | Later | Must | Must |
| Branch transfers, branch view | Sent, on the way, received with differences; managers see own branch | Partly. Transfer is one step, tills and stock are not split by branch. WD-02, ID-07 | - | Later | Must |
| Central buying; rebates and consignment | Head office orders and shares goods; rebates claimed on time | No. RT-13, RT-12 | - | Later | Must |
| Bakery, butchery | Recipe in, loaves or cuts out, loss shown | No. FD-08 | - | Later | Must |

## 2.4 What the market runs on
| Who | What we found |
|---|---|
| Naivas | Named years ago with Microsoft Dynamics AX for Retail [16]. Now rolling out a new ERP [17]. Vendor not named, so we do not know it. Carrefour, Quickmart and Chandarana: not confirmed |
| Small and mid-size shops | Many local products. Two that publish their features: one from KSh 2,000 a month (offline, scale labels, offers, shelf labels, M-Pesa by code, eTIMS **not yet** approved) [14]; one from KSh 1,200 a month (batches, scheduled discounts, loyalty, scale labels) [15] |
| Odoo, ERPNext | Odoo is on KRA's list of approved integrators of 26 November 2026 [7]. Till, loyalty, scales, shelf labels and offline [8]. ERPNext posts stock and ledger when the shift closes, as we do [13] |
| Microsoft, LS Central | Built for chains: local database per till, shift types, replenishment, self-checkout [10][11][12] |

What this means: at KSh 1,200 to 4,500 a month we will not win a small shop on price or on till features alone. Our strong point is one system for shop, full accounts, payroll, purchasing and approvals. That fits **a business with a few branches that has outgrown a till program**. Live eTIMS would set us apart from at least one of the two local products above.

# 3. What the law asks
| Rule | What it means for the till | Source, date |
|---|---|---|
| Electronic tax invoice for everybody in business | No legal sale without it. PINs, time, number, item code, quantity, unit, tax rate, totals, system and invoice identifiers, QR code | EY on Legal Notice 64 of 2024 [3]; KRA draft of the same rules, 2023 [4] |
| Two ways to connect our own software | **OSCU:** hosted by KRA, always online. **VSCU:** a KRA program on a local web server, made for bulk and for shops not always online | KRA page and specification 2.0, April 2023 [1][2] |
| Offline limit | VSCU stops giving receipt numbers after 24 hours without internet | VSCU specification 2.2 [2] |
| **No receipt before the VSCU or OSCU has answered** | A browser till alone can never print a legal receipt offline. It must reach a VSCU inside the shop | Specification for our side (TIS), point 10 [1] |
| **No receipt when stock is too low** | Selling more than the system has is not allowed. Real shops do it daily, because the stock figure is wrong | TIS point 6.29 [1] |
| Refund | A credit note that names the original receipt. An original can be cancelled once only. Reprints are marked COPY | TIS 6.16, 11 and 14, Regulations [1][3] |
| Daily X and Z report, item report, cash in and out, stock on a past date | Checked at certification. We lack most of the prescribed fields | TIS 6.5, 6.10, 6.11, 6.30, 15 to 18 [1] |
| System down | Tell KRA in writing within 24 hours, record sales another way, enter them later | Regulations [3] |
| Tax classes | A exempt, B 16%, C 0%, D not VAT, E 8%. Exempt and zero rated are **not** the same: both charge nothing, but input VAT can be claimed only for zero rated. The tax class belongs to the item, never to the cashier | VSCU specification 4.1 [2] |
| Examples of both | Zero rated: ordinary bread, milk, maize and wheat flour, LPG. Exempt: fresh vegetables, fruit, meat, eggs, milled rice, sanitary towels. Load the KRA list, do not type it from here | KRA list, July 2026 [6] |
| Stock records | In, out, transfer and adjustment must be right in eTIMS. KRA began forums in September 2026 on its stock function. No start date found | KRA notice, 7 September 2026 [18] |
| Income and costs checked against eTIMS | Tax returns are compared from 1 January 2026. A shop loses costs whose supplier gave no eTIMS invoice | KPMG, 2026 [5] |
| Finance Act 2026 | Mostly from 1 July 2026. VAT may be shown only on taxable goods. Fees for payment processing now carry 16% VAT. Input VAT on unsold goods that become exempt must be paid back. Penalty for no e-invoice, after a notice: the higher of 5% of the tax and KSh 100,000 (company) or 10,000 (person) | KRA and EY, July 2026 [19][20] |
| Shelf price is till price | False price claims are unlawful (Competition Act, section 55). The authority says: one total price, tax included, and a **price per unit** on grocery shelf labels. In "was / now" offers the old price must have been real. In 2026 it was looking into Naivas, Carrefour, Quickmart and Magunas | Authority guidelines [21]; Business Daily, 20 July 2026 [22] |
| Scales | Inspectors check instruments used for trade, as a rule once a year. The scale is stamped, not our software. Short weight is an offence. A printed ticket with a total price must also show the price per unit. Bread: fixed loaf weights, marked with baker, weight and last sale date | Weights and Measures Act and rules, 2012 text [23] |
| Supplier terms | One-sided rebates, listing fees and late payment can be abuse of buyer power. Carrefour was fined about KSh 1.1 billion in 2023 (an appeal was announced, result not found) | The Standard, December 2023 [24] |
| Customer data | Register with the ODPC, unless turnover is below KSh 5 million **and** staff below 10. That relief falls away for some purposes, among them CCTV for security and mainly direct marketing. Loyalty needs consent and a way to leave | Regulations 2021, rule 13 and Third Schedule [25] |

**Neighbours (TX-12).** Uganda's EFRIS allows up to 5 days offline, except on the web portal [26]. Tanzania and Rwanda also need a certified connection, but we read no primary source on their offline rules. So the offline limit must be a setting per country.

# 4. The Retail pack
No new industry module. The till and shared stock do the work, as the industry plan says. The pack is a preset: roles (cashier, supervisor, shelf staff, buyer, branch manager), KRA tax classes on items, item groups, accounts, labels and demo data.

**Where things go.** Inventory: FD-01, FD-02, scale label rules, waste reasons, counts by section. Sales: price lists, FD-06 promotions, price change lists. Point of sale: the till, cash, refunds, offline, devices, vouchers, loyalty. Procurement: WD-06, central buying, rebates, consignment. Tax: live eTIMS, till receipts, stock reports to KRA. New: the shop box (RT-07).

## 4.1 New gap rows
Built on 2026-12-30 on both backends and the screens: RT-01, RT-18 and the scanning part of RT-05. The state of each row is kept in the gap register, not here.

| ID | Gap | Size | Depends on |
|---|---|---|---|
| RT-01 | Till sales in the VAT return and the eTIMS queue | M | |
| RT-02 | Fixed price and tax class per item at the till; change only with a right or a supervisor's PIN, logged | M | FD-01 |
| RT-03 | Oversold item: block only that line, let a supervisor correct the stock with a reason, post the rest | M | Decision on TIS 6.29 |
| RT-04 | Hold and recall a sale; free a till and count it later | S | |
| RT-05 | Till speed and safe scanning: exact match only for scans, sound and clear message, no full reload after each sale | M | |
| RT-06 | Scale labels: weight or price inside the barcode, rules per client | S | FD-01 |
| RT-07 | Shop box: VSCU, direct printing, drawer, customer display, scale | L | Hardware to test, KRA |
| RT-08 | M-Pesa at the till: request to the phone, match incoming payments, refuse a used code, compare M-Pesa and card totals at close | L | Safaricom account per client |
| RT-09 | Price change list, shelf labels with price per unit, "label printed" check | M | FD-06 |
| RT-10 | Vouchers and gift cards with a balance in the ledger | M | KRA view on vouchers |
| RT-11 | Waste reasons, counts by section, shrinkage report | S | FD-01 |
| RT-12 | Supplier rebates and consignment stock | L | Accountant |
| RT-13 | Central buying and sharing goods over branches | L | WD-02, WD-06, ID-07 |
| RT-14 | X, Z and item reports with KRA's fields; margin by item, group, hour, cashier | M | RT-01 |
| RT-15 | GS1 2D codes: item, batch, expiry in one scan | S | FD-02 |
| RT-16 | Card machine connected | M | Bank or processor |
| RT-17 | Stock movements and supplier invoices exchanged with eTIMS | M | TX-01, KRA |
| RT-18 | Hide float and cash taken from the cashier until the count is entered | S | |

Sizes are rough: S = small, M = medium, L = large, for both backends and screens.

## 4.2 Waves, by value
| Wave | What | Then we can serve | Waits for outsiders |
|---|---|---|---|
| 1. Honest till | RT-01, RT-02, RT-03, RT-05, RT-18, FD-01, PS-01, PS-02, RT-04, PS-04, PS-05, PS-06 | Canteens and small shops that keep a KRA tool beside ZEN36 | No |
| 2. Legal till | TX-01 for till receipts and credit notes, PS-08, RT-14, RT-07 (VSCU, printer, drawer), RT-08 | **Small shop, hardware shop, as the only system** | KRA certification, Safaricom, a printer |
| 3. Mini-market | PS-07 offline, FD-02, FD-06, RT-06, RT-09, RT-11, RT-17, PS-10 | **Mini-market, chemist (with PH-01 to PH-03)** | A scale to test |
| 4. Chain | WD-02, WD-06, RT-13, ID-07, PS-03, RT-10, RT-12, RT-16, FD-08 | Supermarket with branches | Bank, accountant |
| 5. On demand | RT-15, self-checkout and electronic shelf labels (L, no row yet), neighbours (TX-12) | Larger chains | Tax offices |

Start the KRA application during wave 1. It is the longest wait we do not control, and KRA publishes steps but no duration that we could find [1].

Difference from the industry plan: offline tills stand in its stage 9. We advise moving PS-07 forward to stage 3, with the mini-market.

# 5. Design notes for the hard parts
## 5.1 Offline till
**The rule first:** offline from the internet is possible, offline from the shop's own network is not, because the receipt needs the VSCU. So the design is till, then shop box, then server.

- **Till:** an installed web app. A service worker keeps the program, IndexedDB keeps items, prices, promotions, open shift and unsent sales. Ask the browser for lasting storage. Safari can clear a normal website's storage after 7 days without use; an installed app is treated better [27]. So we support Chrome or Edge on Windows or Android first.
- **Shop box:** a small service on one computer: VSCU, printer, drawer, scale. One box per shop is simple, but it is a single point of failure. Plan a spare.
- **Numbers:** each till gets its own series, for example `T03-000123`, given at registration. Today `RCPT` is one row lock for the whole company, which no offline till can use. The KRA number stays a second number.
- **Sending:** the till's own reference already stops double sales. Add a batch call that answers per sale. Send in order.
- **Conflicts:**

| Case | Rule |
|---|---|
| Price changed while offline | The price on the receipt stands. Show it on a list |
| Stock too low when sent | The sale is never refused, goods have left. It goes to a correction list (RT-03) |
| Shift closed, or item switched off, before the sale arrives | A till cannot close with unsent sales; a switched-off item is accepted and flagged. Today the server refuses both |
| Cashier's right withdrawn | Offline sign-in is valid for a set number of hours only |
| Refund, voucher, loyalty spending, M-Pesa request | Online only, or with a supervisor. Double use cannot be checked offline |

- **Time limit:** show a clock from the last contact. Warn at 12 hours, stop at KRA's 24 hours.

## 5.2 Speed
- Goal to test, our own number: scan to line below 100 ms with 20,000 items, and a sale finished below 1 second.
- Today the till loads every item, and `done()` marks all POS data as old after **each** sale, so the full list and the shifts load again. The 90-day price search runs each time too. Send only changes instead.
- Keep a map from barcode to item in memory. Search by name stays separate from scanning.
- Keep the running totals of a shift, do not add up all sales (PS-10). Test with 20 tills selling together. One local product says it did [14].

## 5.3 Printer, drawer, scanner, scale
| Way | Good | Bad |
|---|---|---|
| Normal print window | Works everywhere | A click per receipt, no drawer control of our own |
| Browser speaks to the device (Web Serial, WebUSB) | No program to install | WebUSB not in Firefox or Safari. Web Serial in Chrome, Edge and, since version 151, desktop Firefox, not in Safari [28] |
| **Shop box (our advice)** | Any browser, shared printer, needed for the VSCU anyway | We must install and update it |

- Receipt printers use a common command set (ESC/POS). The drawer hangs on the printer and opens with a command. Log each opening without a sale.
- A scanner acts as a keyboard: tell a scan by its speed and the Enter at the end. For scales, start with label scales (RT-06). A scale wired to the till comes later: stamping rules apply.

## 5.4 Weight barcodes
- In-store codes are EAN-13 and begin with 20 to 29. Each GS1 country office sets its own rules for them [9].
- Common pattern: 2 digits prefix, 5 digits item, 5 digits weight or price, 1 check digit. Odoo uses 21 for weight and 23 for price [9]. Keep it as a setting, never fixed in code.
- With a price inside, work out the weight from today's price and warn when the label is older than the last price change.
- GS1 wants tills to read 2D codes by the end of 2027. It is an industry goal, not a law, and the old barcode stays [29]. Buy 2D scanners from now on.

## 5.5 Promotions (FD-06)
- One engine, used by Sales and the till. Pure function: basket, date, customer in; lines with discounts out. The same test cases run in .NET, Java and the browser, because the till must also work it out offline.
- Kinds to start with: percent or amount off, N for a price, buy X get Y, mix and match over a group, hours of the day.
- Rules: best price for the customer, no line in two offers unless marked, a fixed order when two are equal.
- Spread the discount over the lines, so VAT per class is right when a set mixes 16% and exempt goods. Store the offer on each line, so a refund gives back what was really paid.

# 6. Sources, all read on 30 December 2026
- **[1]** KRA: [system integration](https://www.kra.go.ke/business/etims-electronic-tax-invoice-management-system/learn-about-etims/etims-system-to-system-integration), [TIS specification 2.0](https://www.kra.go.ke/images/publications/TIS-for-OSCU--VSCU-Technical-Specifications-v2.0.pdf)  **[2]** KRA: [VSCU specification 2.0](https://www.kra.go.ke/images/publications/VSCU_Specification_Document_v2.0.pdf), [eTIMS questions](https://www.kra.go.ke/helping-tax-payers/faqs/learn-about-etims)
- **[3, 4]** [EY on Legal Notice 64 of 2024](https://www.ey.com/en_gl/technical/tax-alerts/kenya-gazettes-tax-procedures-electronic-tax-invoice-regulations-2024); [KRA draft of the rules, 2023](https://www.kra.go.ke/images/publications/Draft-Tax-Procedures-Electronic-Tax-Invoice-Regulations-2023_compressed.pdf)  **[5, 6]** [KPMG on eTIMS checks, 2026](https://assets.kpmg.com/content/dam/kpmgsites/ke/pdf/thought_leaderships/tax/2026/eTIMS.pdf.coredownload.inline.pdf); [KRA list of exempt and zero rated goods, July 2026](https://www.kra.go.ke/images/publications/List-of-Goods-and-Services-Listed-in-First-and-Second-Schedule-of-the-VAT-Act-TIMS---July-2026.pdf)
- **[7, 8]** [KRA approved integrators, 26 November 2026](https://www.kra.go.ke/images/publications/List-of-Approved-eTIMS-3rd-Party-Integrators-as-at-26th-November-2026.pdf); Odoo 19: [till](https://www.odoo.com/documentation/19.0/applications/sales/point_of_sale.html), [use](https://www.odoo.com/documentation/19.0/applications/sales/point_of_sale/use.html), [printers](https://www.odoo.com/documentation/19.0/applications/sales/point_of_sale/hardware_network/receipt_printers.html)  **[9]** [Odoo barcode rules](https://www.odoo.com/documentation/17.0/applications/inventory_and_mrp/barcode/operations/barcode_nomenclature.html); [GS1 on in-store numbers](https://www.gs1.org/docs/barcodes/GSCN-23-006-RCN.pdf) (search extract only)
- **[10, 11]** Microsoft: [offline till](https://learn.microsoft.com/en-us/dynamics365/commerce/pos-offline-functionality), [shifts and drawer](https://learn.microsoft.com/en-us/dynamics365/commerce/shift-drawer-management)  **[12, 13]** [LS Retail grocery](https://www.lsretail.com/industries/retail/grocery-pos-and-retail-software/); [ERPNext till](https://docs.frappe.io/erpnext/pos-workflows) (search extract only)
- **[14, 15]** Ndovu Retail: [home](https://ndovuretail.co.ke/), [supermarkets](https://ndovuretail.co.ke/for/supermarkets/); [Siniam supermarkets](https://app.siniam.com/ke/industries/supermarkets). Their own claims  **[16, 17]** [Business Daily on retail systems](https://www.businessdailyafrica.com/bd/corporate/technology/retail-apps-drive-efficiency-with-seamless-interactive-shopping--2129668) (old, undated); [Naivas results 2025](https://www.foodbusinessmea.com/naivas-posts-us16-1m-profit-in-fy2025-as-revenue-hits-us751m/). Search extracts only
- **[18, 19]** KRA: [stock notice, 7 September 2026](https://www.kra.go.ke/news-center/public-notices/2390-implementation-of-the-stock-management-functionality-for-electronic-invoicing), [Finance Act 2026](https://www.kra.go.ke/finance-act-2026-what-it-means-for-you)  **[20, 21]** [EY on the Finance Act 2026](https://taxnews.ey.com/news/2026-1445-kenya-enacts-finance-act-2026); [Competition Authority guidelines](https://cak.go.ke/arch/sites/default/files/guidelines/consumer-protection/Consumer%20Protection%20Guidelines.pdf), points 14 and 28 to 37
- **[22, 23]** [Business Daily, 20 July 2026](https://www.businessdailyafrica.com/bd/economy/cak-probes-supermarkets-over-misleading-price-tags-5532774); [Weights and Measures Act, Cap. 513, 2012 text](https://www.aca.go.ke/images/downloads/weights-and-measures-laws-or-cap-513.pdf)  **[24, 25]** [The Standard on the Carrefour fine](https://www.standardmedia.co.ke/business/amp/counties/article/2001487543/carrefour-supermarket-fined-sh11bn-for-unfair-treatment-of-suppliers) (search extract only); [ODPC registration rules 2021](https://www.odpc.go.ke/wp-content/uploads/2024/03/THE-DATA-PROTECTION-REGISTRATION-OF-DATA-CONTROLLERS-AND-DATA-PROCESSORS-REGULATIONS-2021.pdf)
- **[26, 27]** [Uganda EFRIS handbook 2026/27](https://ura.go.ug/storage/2026/08/EFRIS-HANDBOOK-FY-2026-27.pdf); [web.dev on browser storage](https://web.dev/articles/storage-for-the-web) (search extract only)  **[28, 29]** [Mozilla on Web Serial](https://hacks.mozilla.org/2026/05/web-serial-support-in-firefox/), [caniuse WebUSB](https://caniuse.com/webusb); [Keyence on GS1 2027](https://www.keyence.com/blog/gs1-sunrise-2027-explained-requirements-timeline-and-preparation.jsp). The last two are search extracts only

**Not confirmed. Check before we promise anything:**

- The gazetted text of Legal Notice 64 of 2024, the Competition Act and changes to Cap. 513 after 2012: Kenya Law pages gave us no text. We read EY, KRA's draft, the Authority's guidelines and an older copy.
- Whether KRA still uses specification 2.0 of April 2023, and whether it enforces "no receipt without stock" (6.29) in supermarkets. **Ask KRA first: it decides RT-03.**
- Whether one VSCU may serve several tills, or run on our server instead of in the shop. Also the time and cost of certification.
- Safaricom's own pages showed no technical text. RT-08 rests on third-party guides: check till support, matching of incoming payments and fees with Safaricom.
- GS1 Kenya's own rules for in-store codes, any Kenyan date for 2D codes, and the systems of Quickmart, Carrefour and Chandarana, and the new one at Naivas. Square and Lightspeed: we found only marketing comparisons, so they are left out.
- No real shop was asked. The plan's own rule stands: one talk with a mini-market owner before wave 1 starts.
