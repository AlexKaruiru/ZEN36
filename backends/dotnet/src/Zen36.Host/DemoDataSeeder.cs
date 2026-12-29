using System.Net.Http.Json;
using System.Text.Json;
using Zen36.Infrastructure.Common.Security;
using Zen36.SharedKernel;

namespace Zen36.Host;

/// <summary>
/// Demo business data for Development (`Zen36.Host seed-demo`), put in through the real API so every rule, approval and
/// journal applies: the demo users do the work (accountant creates, approver approves). Matches the account codes in
/// appsettings.Development.json. Skipped when the chart of accounts already has 1010, so it runs once per database.
/// </summary>
public sealed class DemoDataSeeder(Func<string, HttpClient> clientFor, Action<string> log)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>A client acting as a demo user through the Development user header.</summary>
    public static Func<string, HttpClient> DevClients(Func<HttpClient> create) => user =>
    {
        var client = create();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, user);
        return client;
    };

    private async Task<JsonElement> Send(string user, HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, "/api/v1/" + path) { Content = body is null ? null : JsonContent.Create(body, options: Json) };
        using var response = await clientFor(user).SendAsync(request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"{user} {method} {path}: {(int)response.StatusCode} {text}");
        }

        return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private Task<JsonElement> Post(string user, string path, object? body, CancellationToken ct) => Send(user, HttpMethod.Post, path, body, ct);

    private Task<JsonElement> Put(string user, string path, object? body, CancellationToken ct) => Send(user, HttpMethod.Put, path, body, ct);

    private Task Approve(string path, CancellationToken ct) => Post("approver", path + "/approve", new { remarks = "Demo data" }, ct);

    /// <summary>Returns false when the data is already there.</summary>
    public async Task<bool> SeedAsync(CancellationToken ct)
    {
        var accounts = await Send("accountant", HttpMethod.Get, "ledger/accounts", null, ct);
        if (accounts.EnumerateArray().Any(a => a.GetProperty("code").GetString() == "1010"))
        {
            return false;
        }

        await LedgerAsync(ct);
        await AssetsAsync(ct);
        await StockAndPosAsync(ct);
        await PeopleAsync(ct);
        await ProjectsAsync(ct);
        await TaxAsync(ct);
        await CustomersAsync(ct);
        await LegalAsync(ct);
        await BankingAsync(ct);
        await SchoolAsync(ct);
        await HospitalAsync(ct);
        return true;
    }

    private async Task LedgerAsync(CancellationToken ct)
    {
        log("Finance: currency, periods, chart of accounts, VAT, bank, customers, suppliers, opening balance, invoices");
        const string a = "accountant";
        await Post(a, "ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true }, ct);
        for (var month = new DateOnly(2026, 1, 1); month.Year < 2028; month = month.AddMonths(1))
        {
            await Post("admin", "ledger/periods", new { code = $"{month:yyyy-MM}", startDate = month, endDate = month.AddMonths(1).AddDays(-1) }, ct);
        }

        (string Code, string Name, string Type)[] chart =
        [
            ("1010", "Bank - KCB", "Asset"), ("1020", "Cash on hand", "Asset"), ("1030", "M-Pesa float", "Asset"), ("1100", "Trade receivables", "Asset"),
            ("1200", "Inventory", "Asset"), ("1300", "VAT input", "Asset"), ("1500", "Equipment", "Asset"), ("1590", "Accumulated depreciation", "Asset"),
            ("2100", "Trade payables", "Liability"), ("2150", "Goods received not invoiced", "Liability"), ("2200", "VAT output", "Liability"),
            ("2300", "Net pay due", "Liability"), ("2310", "Pension payable", "Liability"), ("2320", "PAYE payable", "Liability"), ("2330", "Staff loans payable", "Liability"),
            ("3000", "Capital", "Equity"), ("3200", "Revaluation reserve", "Equity"),
            ("4000", "Sales", "Income"), ("4500", "Shop sales", "Income"), ("4600", "Consultation fees", "Income"), ("4610", "Laboratory fees", "Income"),
            ("4620", "Pharmacy sales", "Income"), ("4630", "Ward fees", "Income"), ("4700", "Project income", "Income"), ("4800", "School fees", "Income"),
            ("5100", "Cost of sales", "Expense"), ("5800", "Cash over/short", "Expense"), ("5900", "Stock adjustments", "Expense"),
            ("6000", "Salaries", "Expense"), ("6010", "Allowances", "Expense"), ("6020", "Employer pension", "Expense"), ("6100", "Rent", "Expense"),
            ("6200", "Electricity", "Expense"), ("6300", "Legal fees", "Expense"), ("6500", "Depreciation", "Expense"), ("6590", "Gain or loss on assets sold", "Expense"),
        ];
        var ids = new Dictionary<string, Guid>();
        foreach (var (code, name, type) in chart)
        {
            ids[code] = (await Post(a, "ledger/accounts", new { code, name, type }, ct)).GetProperty("id").GetGuid();
        }

        await Post(a, "ledger/tax-codes", new { code = "V16", name = "VAT 16%", rate = 16m, outputAccountCode = "2200", inputAccountCode = "1300" }, ct);
        await Approve("ledger/tax-codes/V16", ct);
        await Post(a, "ledger/bank/accounts", new { code = "KCB", name = "KCB current", bankName = "KCB", accountNumberLast4 = "1234", glAccountCode = "1010" }, ct);
        await Post(a, "ledger/journals", new
        {
            entryDate = "2026-01-02", description = "Opening capital",
            lines = new object[] { new { accountId = ids["1010"], debit = 2_000_000m, credit = 0m }, new { accountId = ids["3000"], debit = 0m, credit = 2_000_000m } },
        }, ct);

        foreach (var (code, name) in new[] { ("C001", "Lakeside Hotel"), ("C002", "Ministry of Works"), ("C003", "Sunrise Traders") })
        {
            await Post(a, "ledger/ar/customers", new { code, name, currencyCode = "KES", receivableAccountCode = "1100", paymentTermsDays = 30, creditLimit = (decimal?)1_000_000m, taxNumber = (string?)null }, ct);
        }

        foreach (var (code, name) in new[] { ("S001", "Office Supplies Ltd"), ("S002", "Kenya Power"), ("S003", "Fresh Drinks Distributors"), ("S004", "Wanjiku & Partners Advocates") })
        {
            await Post(a, "ledger/ap/suppliers", new { code, name, currencyCode = "KES", payableAccountCode = "2100", paymentTermsDays = 30, taxNumber = (string?)null }, ct);
        }

        var approved = await Post(a, "ledger/ar/invoices", new
        {
            customerCode = "C001", invoiceDate = "2026-12-05", reference = "LPO-101", description = "Conference catering",
            lines = new[] { new { description = "Catering, 50 guests", incomeAccountCode = "4000", quantity = 50m, unitPrice = 1_500m, taxCode = "V16" } },
        }, ct);
        await Approve($"ledger/ar/invoices/{approved.GetProperty("id").GetGuid()}", ct);
        await Post(a, "ledger/ar/invoices", new // left pending: something in the approver's queue
        {
            customerCode = "C002", invoiceDate = "2026-12-20", reference = "LPO-202", description = "Site survey",
            lines = new[] { new { description = "Survey days", incomeAccountCode = "4000", quantity = 4m, unitPrice = 25_000m, taxCode = "V16" } },
        }, ct);
    }

    private async Task AssetsAsync(CancellationToken ct)
    {
        log("Fixed assets: two categories, a delivery van in use, a laptop waiting for approval");
        const string a = "accountant";
        foreach (var (code, name, method, life, rate) in new[]
                 {
                     ("COMPUTERS", "Computers", "StraightLine", (int?)36, (decimal?)null), ("VEHICLES", "Motor vehicles", "ReducingBalance", null, 25m),
                 })
        {
            await Post("admin", "fa/categories", new
            {
                code, name, method, usefulLifeMonths = life, annualRatePercent = rate, assetAccountCode = "1500",
                accumulatedDepreciationAccountCode = "1590", depreciationExpenseAccountCode = "6500", disposalAccountCode = "6590",
            }, ct);
        }

        Task<JsonElement> Buy(string categoryCode, string name, string location, string serialNumber, string date, decimal cost) =>
            Post(a, "fa/assets", new
            {
                categoryCode, name, location, serialNumber,
                terms = new { acquisitionDate = date, cost, residualValue = 0m, fundingAccountCode = "1010", openingAccumulatedDepreciation = 0m },
            }, ct);
        var van = await Buy("VEHICLES", "Delivery van", "Nairobi", "KDA 123A", "2026-11-20", 480_000m);
        await Approve($"fa/assets/{van.GetProperty("id").GetGuid()}", ct);
        await Buy("COMPUTERS", "Accounts laptop", "Head office", "LT-0042", "2026-12-15", 90_000m);
    }

    private async Task StockAndPosAsync(CancellationToken ct)
    {
        log("Stock and shop: warehouses, items, opening stock, payment methods, till");
        const string s = "store";
        foreach (var (code, name) in new[] { ("MAIN", "Main store"), ("SHOP", "Shop floor"), ("PHARM", "Pharmacy") })
        {
            await Post(s, "inv/warehouses", new { code, name }, ct);
        }

        (string Code, string Name, string Unit, string Warehouse, decimal Qty, decimal Cost)[] items =
        [
            ("SODA", "Soda 500ml", "btl", "SHOP", 200m, 60m), ("BREAD", "Bread 400g", "pc", "SHOP", 50m, 55m),
            ("PAPER", "Printing paper A4", "ream", "MAIN", 40m, 450m), ("AMOX", "Amoxicillin 500mg", "cap", "PHARM", 500m, 10m),
        ];
        foreach (var (code, name, unit, _, _, _) in items)
        {
            await Post(s, "inv/items", new { code, name, unit, inventoryAccountCode = "1200", adjustmentAccountCode = "5900", reorderLevel = (decimal?)10m }, ct);
        }

        foreach (var warehouse in items.Select(i => i.Warehouse).Distinct())
        {
            var doc = await Post(s, "inv/stock-documents", new
            {
                kind = "Receipt", date = "2026-12-01", warehouseCode = warehouse, toWarehouseCode = (string?)null, contraAccountCode = (string?)"3000",
                reference = "OPENING", notes = (string?)"Opening stock",
                lines = items.Where(i => i.Warehouse == warehouse).Select(i => new { itemCode = i.Code, quantity = i.Qty, unitCost = (decimal?)i.Cost }).ToArray(),
            }, ct);
            await Approve($"inv/stock-documents/{doc.GetProperty("id").GetGuid()}", ct);
        }

        await Post("admin", "pos/payment-methods", new { code = "CASH", name = "Cash", kind = "Cash", accountCode = (string?)null }, ct);
        await Post("admin", "pos/payment-methods", new { code = "MPESA", name = "M-Pesa", kind = "Mobile", accountCode = (string?)"1030" }, ct);
        await Post("admin", "pos/tills", new { code = "T1", name = "Till 1", warehouseCode = "SHOP", cashAccountCode = "1020" }, ct);
    }

    private async Task PeopleAsync(CancellationToken ct)
    {
        log("HR and CRM: employees, pay items, a payroll, leads");
        (string Code, string Name, string Department, string Title, decimal Basic)[] staff =
        [
            ("E001", "Achieng Otieno", "Finance", "Accountant", 120_000m), ("E002", "Brian Mwangi", "Stores", "Storekeeper", 45_000m),
            ("E003", "Cynthia Wanjiru", "Shop", "Cashier", 35_000m), ("E004", "David Kiprono", "School", "Teacher", 60_000m),
            ("E005", "Esther Nduta", "Clinic", "Doctor", 250_000m),
        ];
        foreach (var (code, name, department, title, basic) in staff)
        {
            await Post("hrofficer", "hr/employees", new { code, name, department, jobTitle = title, hireDate = "2025-01-06", exitDate = (string?)null, basicSalary = basic }, ct);
        }

        // Rates for trying payroll, not to be relied on: check the law before using them for real.
        await PayItem("HOUSE", "House allowance", "Earning", "Fixed", "Basic", taxable: true, false, false, 1, "6010", null, null, ct);
        await PayItem("PENS", "Pension", "Deduction", "Percent", "Gross", false, reducesTaxable: true, appliesToAll: true, 1, null, "2310",
            new { effectiveFrom = "2026-01-01", rate = (decimal?)6m, cap = (decimal?)6_480m }, ct);
        await PayItem("PENSER", "Pension (employer)", "EmployerCost", "Percent", "Gross", false, false, appliesToAll: true, 2, "6020", "2310",
            new { effectiveFrom = "2026-01-01", rate = (decimal?)6m, cap = (decimal?)6_480m }, ct);
        await PayItem("PAYE", "Income tax (PAYE)", "Deduction", "Bands", "Taxable", false, false, appliesToAll: true, 1, null, "2320", new
        {
            effectiveFrom = "2026-01-01", relief = (decimal?)2_400m,
            bands = new[] { new { from = 0m, rate = 10m }, new { from = 24_000m, rate = 25m }, new { from = 32_333m, rate = 30m }, new { from = 500_000m, rate = 32.5m }, new { from = 800_000m, rate = 35m } },
        }, ct);
        await PayItem("LOAN", "Staff loan", "Deduction", "Fixed", "Basic", false, false, false, 3, null, "2330", null, ct);
        await Put("hrofficer", "hr/employees/E001/pay-items", new
        {
            items = new[] { new { payItemCode = "HOUSE", amount = 30_000m }, new { payItemCode = "LOAN", amount = 5_000m } },
        }, ct);
        var run = await Post("hrofficer", "hr/payroll-runs", new { period = "2026-11-01", payDate = "2026-11-28" }, ct);
        await Approve($"hr/payroll-runs/{run.GetProperty("id").GetGuid()}", ct);

        foreach (var (name, company, value) in new[] { ("Jane Wambui", "Lakeside Hotel", 500_000m), ("Paul Odhiambo", "Kisumu Motors", 250_000m) })
        {
            await Post("admin", "crm/leads", new
            {
                fullName = name, company, email = $"{name.Split(' ')[0].ToLowerInvariant()}@demo.zen36.test", phone = "+254700000001", source = "Website", owner = "admin",
                estimatedValue = (decimal?)value,
            }, ct);
        }
    }

    private async Task PayItem(
        string code, string name, string kind, string method, string basis, bool taxable, bool reducesTaxable, bool appliesToAll, int sequence,
        string? expenseAccountCode, string? liabilityAccountCode, object? rate, CancellationToken ct)
    {
        await Post("hrofficer", "hr/pay-items", new { code, name, kind, method, basis, taxable, reducesTaxable, appliesToAll, sequence, expenseAccountCode, liabilityAccountCode }, ct);
        if (rate is not null)
        {
            await Post("hrofficer", $"hr/pay-items/{code}/rates", rate, ct);
        }
    }

    /// <summary>The usual Kenyan taxes from November 2026 on, and VAT a customer withheld in that month.</summary>
    private async Task TaxAsync(CancellationToken ct)
    {
        log("Tax: the usual Kenyan taxes from November 2026, one withholding certificate");
        const string a = "accountant";
        await Post(a, "tax/obligations/kenya-defaults?startsOn=2026-11-01", null, ct);
        await Post(a, "tax/certificates", new { direction = "Received", kind = "Vat", certificateNo = "WHV-0001", date = "2026-11-28", partyPin = "P051234567A", partyName = "Lakeside Hotel", grossAmount = 87_000m, taxWithheld = 1_500m }, ct);
    }

    private async Task ProjectsAsync(CancellationToken ct)
    {
        log("Projects: a website billed by the hour, an office fit-out billed by milestones");
        const string pm = "manager";
        await Post(pm, "prj/projects", new { code = "WEB", name = "Customer website", manager = pm, billing = "TimeAndMaterials", startDate = "2026-12-01", endDate = "2027-02-28", customerCode = "C001", contractValue = 0m, incomeAccountCode = "4700", taxCode = "V16" }, ct);
        await Post(pm, "prj/projects/WEB/tasks", new { code = "DESIGN", name = "Design", budgetHours = 40m, budgetCost = 60_000m }, ct);
        await Post(pm, "prj/projects/WEB/tasks", new { code = "BUILD", name = "Build", budgetHours = 120m, budgetCost = 180_000m }, ct);
        await Put(pm, "prj/projects/WEB/members", new { userName = pm, role = "Project manager", costRate = 2_000m, billRate = 5_000m }, ct);
        await Put(pm, "prj/projects/WEB/members", new { userName = "member", role = "Designer", costRate = 1_200m, billRate = 3_500m }, ct);
        await Time("member", "DESIGN", "2026-12-02", 8m, "First sketches", pm, ct);
        await Time("member", "DESIGN", "2026-12-03", 6.5m, "Second round after comments", pm, ct);
        await Time(pm, "DESIGN", "2026-12-03", 2m, "Meeting with the customer", "approver", ct);
        await Time("member", "BUILD", "2026-12-04", 7m, "Home page", null, ct);
        await Post(pm, "prj/projects/WEB/costs", new { taskCode = "BUILD", date = "2026-12-04", type = "Expense", description = "Hosting for a year", amount = 15_000m, billable = true, markupPercent = 10m }, ct);

        await Post(pm, "prj/projects", new { code = "FITOUT", name = "Office fit-out", manager = pm, billing = "FixedPrice", startDate = "2026-12-01", customerCode = "C002", contractValue = 900_000m, incomeAccountCode = "4700", taxCode = "V16" }, ct);
        await Post(pm, "prj/projects/FITOUT/tasks", new { code = "WORKS", name = "Works", budgetHours = 0m, budgetCost = 600_000m }, ct);
        await Post(pm, "prj/projects/FITOUT/milestones", new { name = "Deposit", dueDate = "2026-12-05", amount = 300_000m }, ct);
        var project = await Post(pm, "prj/projects/FITOUT/milestones", new { name = "Handover", dueDate = "2027-01-31", amount = 600_000m }, ct);
        await Post(pm, $"prj/projects/FITOUT/milestones/{project.GetProperty("milestones")[0].GetProperty("id").GetGuid()}/reach", null, ct);
    }

    /// <summary>Hours sent for approval on WEB; without an approver they wait.</summary>
    private async Task Time(string person, string taskCode, string date, decimal hours, string description, string? approver, CancellationToken ct)
    {
        var id = (await Post(person, "prj/time", new { projectCode = "WEB", taskCode, date, hours, description, billable = true }, ct)).GetProperty("id").GetGuid();
        await Post(person, $"prj/time/{id}/submit", null, ct);
        if (approver is not null)
        {
            await Post(approver, $"prj/time/{id}/approve", null, ct);
        }
    }

    private async Task CustomersAsync(CancellationToken ct)
    {
        log("Customers (CRM): accounts, contacts, leads, opportunities, activities, tickets");
        const string m = "salesmanager", s = "sales";
        var today = BusinessTime.DayOf(DateTimeOffset.UtcNow);
        async Task<Guid> Id(string user, string path, object body) => (await Post(user, path, body, ct)).GetProperty("id").GetGuid();
        var hotel = await Id(m, "crm/accounts", new { name = "Lakeside Hotel", industry = "Hospitality", email = "info@lakeside.test", phone = "+254700100100", owner = "sales", customerCode = "C001" });
        var clinic = await Id(m, "crm/accounts", new { name = "Baraka Clinics", industry = "Health", email = "office@baraka.test", phone = "+254700200200", owner = "salesmanager" });
        var mary = await Id(s, "crm/contacts", new { accountId = hotel, fullName = "Mary Akinyi", jobTitle = "Front office manager", email = "mary@lakeside.test", phone = "+254700100101" });
        await Post(m, "crm/contacts", new { accountId = clinic, fullName = "Dr. Samuel Kiptoo", jobTitle = "Director", phone = "+254700200201" }, ct);

        var lead = await Id(s, "crm/leads", new { fullName = "Joyce Muthoni", company = "Green Valley School", email = "joyce@greenvalley.test", phone = "+254700300300", source = "Website", owner = "sales", estimatedValue = 350_000m });
        await Post(s, "crm/leads", new { fullName = "Hassan Ali", company = "Coast Hardware", phone = "+254700400400", source = "Referral", owner = "sales", estimatedValue = 120_000m }, ct);
        await Post(s, $"crm/leads/{lead}/qualify", null, ct);

        var booking = await Id(s, "crm/opportunities", new { accountId = hotel, title = "Booking and point of sale", amount = 850_000m, currencyCode = "KES", stage = "Proposal", expectedClose = today.AddDays(30), owner = "sales" });
        await Post(s, "crm/opportunities", new { accountId = hotel, title = "Staff training", amount = 90_000m, currencyCode = "KES", stage = "Prospecting", expectedClose = today.AddDays(60), owner = "sales" }, ct);
        await Post(m, "crm/opportunities", new { accountId = clinic, title = "Pharmacy stock control", amount = 1_200_000m, currencyCode = "KES", stage = "Negotiation", expectedClose = today.AddDays(14), owner = "salesmanager" }, ct);

        await Post(s, "crm/activities", new { kind = "Call", subject = "Ask how many campuses they have", dueOn = today.AddDays(2), assignedTo = "sales", leadId = lead }, ct);
        await Post(s, "crm/activities", new { kind = "Meeting", subject = "Show the booking screens", dueOn = today.AddDays(5), assignedTo = "sales", opportunityId = booking }, ct);
        await Post(m, "crm/activities", new { kind = "Note", subject = "Board decides in January", accountId = clinic }, ct);
        await Post(s, "crm/tickets", new { accountId = hotel, contactId = mary, subject = "Receipt printer offline", description = "At the front desk since this morning.", category = "Hardware", priority = "High", assignedTo = "sales" }, ct);
    }

    private async Task BankingAsync(CancellationToken ct)
    {
        log("Banking: role and account maps, access requests from HR, two days of core banking totals");
        const string b = "banking";
        foreach (var (job, roles) in new[] { ("Accountant", new[] { "GL-VIEW", "REPORTS" }), ("Cashier", ["TELLER", "ENQUIRY"]), ("Storekeeper", ["ENQUIRY"]) })
        {
            await Put(b, "bnk/maps/roles", new { jobTitle = job, roles }, ct);
        }

        foreach (var (core, account) in new[] { ("10001", "1020"), ("10050", "1010"), ("40001", "4000") })
        {
            await Put(b, "bnk/maps/gl", new { coreAccount = core, accountCode = account }, ct);
        }

        await Post(b, "bnk/access/users", new { staffCode = "E003", name = "Cynthia Wanjiru", coreUserId = "CWANJIRU", coreBranchCode = "001", roles = new[] { "TELLER" } }, ct); // the sync asks for ENQUIRY too
        var raised = (await Post(b, "bnk/access/sync", null, ct)).GetProperty("raised").EnumerateArray().First(r => r.GetProperty("staffCode").GetString() == "E001");
        await Post("approver", $"bnk/access/requests/{raised.GetProperty("number").GetString()}/approve", null, ct);
        await Post("approver", "bnk/access/process", null, ct); // the others wait for the approver

        object Line(string coreAccount, string name, decimal debit, decimal credit) => new { coreAccount, name, debit, credit };
        await Post(b, "bnk/gl", new { businessDate = "2026-12-21", lines = new[] { Line("10001", "Vault cash", 84_500m, 0m), Line("10050", "Nostro KCB", 0m, 72_000m), Line("40001", "Account fees", 0m, 12_500m) } }, ct);
        await Post(b, "bnk/gl/2026-12-21/post", null, ct);
        await Post(b, "bnk/gl", new { businessDate = "2026-12-22", lines = new[] { Line("10001", "Vault cash", 51_300m, 0m), Line("20100", "Savings deposits", 0m, 51_300m) } }, ct); // 20100 has no ledger account yet
    }

    private async Task LegalAsync(CancellationToken ct)
    {
        log("Legal and documents: contracts, a case with a lawyer's invoice, obligations, folders");
        const string l = "legal";
        var today = BusinessTime.DayOf(DateTimeOffset.UtcNow);
        async Task<Guid> Id(string path, object body) => (await Post(l, path, body, ct)).GetProperty("id").GetGuid();
        await Approve($"legal/contracts/{await Id("legal/contracts", new
        {
            title = "Office lease, Riverside Plaza", counterparty = "Riverside Properties Ltd", contractType = "Lease", owner = "legal", value = 1_800_000m, currencyCode = "KES",
            startDate = today.AddMonths(-11), endDate = today.AddMonths(1).AddDays(20), noticeDays = 30, autoRenew = true, renewalTermMonths = 12,
        })}", ct);
        await Approve($"legal/contracts/{await Id("legal/contracts", new
        {
            title = "Internet and phones", counterparty = "Savanna Networks", contractType = "Service", owner = "legal", value = 240_000m, currencyCode = "KES",
            startDate = today.AddMonths(-3), endDate = today.AddMonths(21), noticeDays = 60, autoRenew = false,
        })}", ct);
        await Post(l, "legal/contracts", new // left waiting for the approver
        {
            title = "Security guards", counterparty = "Simba Guards Ltd", contractType = "Service", owner = "legal", value = 960_000m, currencyCode = "KES",
            startDate = today.AddDays(10), endDate = today.AddDays(10).AddYears(1), noticeDays = 30, autoRenew = false,
        }, ct);

        var dispute = await Id("legal/cases", new
        {
            title = "Unpaid delivery claim", caseType = "Commercial", forum = "Milimani Commercial Court", courtReference = "MCCC/E101/2026", opposingParty = "Coastline Haulage Ltd",
            ourRole = "Defendant", counsel = "Wanjiku & Partners Advocates", exposure = 650_000m, openedOn = today.AddMonths(-2),
        });
        await Post(l, $"legal/cases/{dispute}/events", new { eventDate = today.AddDays(-20), description = "Defence filed", nextActionOn = today.AddDays(12), nextAction = "Mention before the magistrate" }, ct);
        await Post(l, "legal/fees", new { caseId = dispute, supplierCode = "S004", supplierInvoiceNumber = "WPA-2041", invoiceDate = "2026-12-10", description = "Drafting the defence", amount = 85_000m, taxCode = "V16" }, ct);

        await Post(l, "legal/obligations", new { title = "Business permit", authority = "County government", owner = "legal", frequency = "Annually", firstDueDate = today.AddDays(25) }, ct);
        await Post(l, "legal/obligations", new { title = "Annual company return", authority = "Registrar of Companies", owner = "legal", frequency = "Annually", firstDueDate = today.AddDays(-4) }, ct);

        var folder = await Id("edms/folders", new { name = "Legal" });
        await Post(l, "edms/folders", new { name = "Leases", parentId = folder }, ct);
        await Post(l, "edms/folders", new { name = "Policies" }, ct);
    }

    private async Task SchoolAsync(CancellationToken ct)
    {
        log("School: term, grade, streams, subjects, teacher, students");
        const string a = "admin";
        await Post(a, "edu/terms", new { code = "2026-T3", year = 2026, number = 3, name = "Term 3 2026", startDate = "2026-09-01", endDate = "2026-12-31" }, ct);
        await Post(a, "edu/grades", new { code = "G7", name = "Grade 7", level = 7 }, ct);
        await Post(a, "edu/streams", new { code = "7E", gradeCode = "G7", name = "7 East", campus = (string?)null }, ct);
        await Post(a, "edu/streams", new { code = "7W", gradeCode = "G7", name = "7 West", campus = (string?)null }, ct);
        foreach (var (code, name, department) in new[] { ("MAT", "Mathematics", "Sciences"), ("ENG", "English", "Languages"), ("SCI", "Integrated science", "Sciences") })
        {
            await Post(a, "edu/subjects", new { code, name, department }, ct);
        }

        // The demo user "teacher" is class teacher of 7E and teaches Mathematics there.
        await Post(a, "edu/teachers", new { year = 2026, streamCode = "7E", subjectCode = (string?)null, staffNo = "E004", teacherName = "David Kiprono", userName = (string?)"teacher" }, ct);
        await Post(a, "edu/teachers", new { year = 2026, streamCode = "7E", subjectCode = (string?)"MAT", staffNo = "E004", teacherName = "David Kiprono", userName = (string?)"teacher" }, ct);

        (string No, string Stream, string First, string Last, string Gender)[] students =
        [
            ("A001", "7E", "Amina", "Hassan", "F"), ("A002", "7E", "Brian", "Kip", "M"), ("A003", "7E", "Faith", "Chebet", "F"),
            ("A004", "7W", "Carol", "Njeri", "F"), ("A005", "7W", "Dennis", "Omondi", "M"), ("A006", "7W", "Grace", "Mutua", "F"),
        ];
        foreach (var (no, stream, first, last, gender) in students)
        {
            await Post(a, "edu/students", new
            {
                admissionNo = no, streamCode = stream, year = 2026, admittedOn = "2026-09-01", firstName = first, lastName = last, otherNames = (string?)null, gender,
                dateOfBirth = (string?)"2014-03-01", guardianName = "Parent", guardianPhone = "+254700000000", guardianEmail = (string?)null,
            }, ct);
        }

        const string s = "school";
        (string Stream, string? Subject, string No, string Name)[] teachers =
        [
            ("7W", null, "T101", "Mary Wanjiku"), ("7W", "MAT", "E004", "David Kiprono"), ("7E", "ENG", "T101", "Mary Wanjiku"),
            ("7W", "ENG", "T101", "Mary Wanjiku"), ("7E", "SCI", "T102", "John Kariuki"), ("7W", "SCI", "T102", "John Kariuki"),
        ];
        foreach (var (stream, subject, no, name) in teachers)
        {
            await Post(s, "edu/teachers", new { year = 2026, streamCode = stream, subjectCode = subject, staffNo = no, teacherName = name, userName = no == "E004" ? "teacher" : null }, ct);
        }

        await Post(s, "edu/grading-scales", new
        {
            code = "STD", name = "Standard", bands = new[]
            {
                new { min = 80, grade = "A", points = 12, remark = "Excellent" }, new { min = 65, grade = "B", points = 9, remark = "Good" },
                new { min = 50, grade = "C", points = 6, remark = "Fair" }, new { min = 35, grade = "D", points = 3, remark = "Below average" }, new { min = 0, grade = "E", points = 1, remark = "Needs help" },
            },
        }, ct);
        await Post(s, "edu/boarding/dormitories", new { code = "ELGON", name = "Elgon", gender = (string?)"F", capacity = 20, campus = (string?)null }, ct);
        await Post(s, "edu/boarding/allocations", new { admissionNo = "A001", termCode = "2026-T3", dormitoryCode = "ELGON", bedNo = (string?)"1" }, ct);
        await Put(s, "edu/fees/structures", new
        {
            termCode = "2026-T3", gradeCode = "G7", lines = new[]
            {
                new { description = "Tuition", incomeAccountCode = "4800", amount = 18_000m, boardersOnly = false, optional = false },
                new { description = "Boarding", incomeAccountCode = "4800", amount = 14_000m, boardersOnly = true, optional = false },
                new { description = "Transport", incomeAccountCode = "4800", amount = 6_500m, boardersOnly = false, optional = true },
            },
        }, ct);
        await Put(s, "edu/fees/options", new { termCode = "2026-T3", admissionNo = "A002", items = new[] { "Transport" } }, ct);
        await Post(s, "edu/fees/bursaries", new { termCode = "2026-T3", admissionNo = "A005", name = "County bursary", percent = 50m, amount = (decimal?)null }, ct);

        // The opener has every mark but is not published; the teacher can still correct Mathematics.
        await Post(s, "edu/exams", new { code = "OPEN-T3", name = "Opener exam", termCode = "2026-T3", satOn = "2026-09-18", outOf = 50m, scaleCode = "STD" }, ct);
        foreach (var (subject, add) in new[] { ("MAT", 0), ("ENG", 4), ("SCI", -3) })
        {
            await Post(s, "edu/exams/OPEN-T3/marks", new { subjectCode = subject, streamCode = "7E", marks = new[] { Mark("A001", 41 + add), Mark("A002", 29 + add), Mark("A003", 35 + add) } }, ct);
            await Post(s, "edu/exams/OPEN-T3/marks", new { subjectCode = subject, streamCode = "7W", marks = new[] { Mark("A004", 33 + add), Mark("A005", 24 + add), Mark("A006", 44 + add) } }, ct);
        }

        await Post(s, "edu/timetables", new
        {
            code = "TT-2026-T3", name = "Term 3 timetable", termCode = "2026-T3", daysPerWeek = 5, periodsPerDay = 6, maxSubjectPerDay = 2, teacherMaxPerDay = 6,
            requirements = new[] { "7E", "7W" }.SelectMany(st => new[] { "MAT", "ENG", "SCI" }.Select(sub => new { streamCode = st, subjectCode = sub, lessonsPerWeek = 5 })).ToArray(),
        }, ct);
        await Post(s, "edu/timetables/TT-2026-T3/publish", new { }, ct);

        static object Mark(string admissionNo, int score) => new { admissionNo, score };
    }

    private async Task HospitalAsync(CancellationToken ct)
    {
        log("Hospital: payers, services, ward, patients");
        const string a = "admin";
        await Post(a, "hms/payers", new { code = "CASH", name = "Cash patients", kind = "Cash", coPayPercent = 0m, requiresPreAuth = false }, ct);
        await Post(a, "hms/payers", new { code = "INS1", name = "Afya Insurance", kind = "Insurer", coPayPercent = 10m, requiresPreAuth = false }, ct);
        await Post(a, "hms/payers", new { code = "SHA", name = "Social Health Authority", kind = "Scheme", coPayPercent = 0m, requiresPreAuth = true }, ct);
        (string Code, string Name, string Department, string Income, decimal Price, string? Item)[] services =
        [
            ("CONS", "Consultation", "Consultation", "4600", 1_000m, null), ("FBC", "Full blood count", "Laboratory", "4610", 800m, null),
            ("XRAY", "Chest X-ray", "Imaging", "4610", 2_500m, null), ("DRESS", "Wound dressing", "Procedure", "4600", 600m, null),
            ("AMOX", "Amoxicillin", "Pharmacy", "4620", 50m, "AMOX"), ("BED", "General ward bed", "Ward", "4630", 3_000m, null),
        ];
        foreach (var (code, name, department, income, price, item) in services)
        {
            await Post(a, "hms/services", new { code, name, department, incomeAccountCode = income, price, itemCode = item }, ct);
        }

        await Post(a, "hms/wards", new { code = "GEN", name = "General ward", gender = (string?)null, bedCount = 6, bedServiceCode = "BED", branch = (string?)null }, ct);
        await Post(a, "hms/patients", new
        {
            patientNo = "P001", firstName = "Grace", lastName = "Atieno", gender = "F", dateOfBirth = (string?)"1990-05-01", nationalId = (string?)"12345678",
            phone = (string?)"+254711000000", nextOfKinName = (string?)"Tom Atieno", nextOfKinPhone = (string?)"+254722000000",
        }, ct);
        await Post(a, "hms/patients", new
        {
            patientNo = "P002", firstName = "Peter", lastName = "Ouma", gender = "M", dateOfBirth = (string?)"1985-11-12", nationalId = (string?)null,
            phone = (string?)null, nextOfKinName = (string?)null, nextOfKinPhone = (string?)null,
        }, ct);
        await Put(a, "hms/patients/P001/cover", new { payerCode = "INS1", memberNo = "AFYA-7788", validTo = (string?)"2027-12-31" }, ct);

        // One patient waits for the doctor, the other has a blood count to be done in the laboratory.
        const string doctor = "doctor";
        var insured = await Post(a, "hms/visits", new { patientNo = "P001", payerCode = "INS1" }, ct);
        await Post(doctor, $"hms/visits/{insured.GetProperty("visitNo").GetString()}/vitals", new { temperatureC = 37.2m, pulse = 78, systolic = 122, diastolic = 80, weightKg = 64m, heightCm = 165m }, ct);
        var cash = $"hms/visits/{(await Post(a, "hms/visits", new { patientNo = "P002" }, ct)).GetProperty("visitNo").GetString()}";
        await Post(doctor, $"{cash}/vitals", new { temperatureC = 38.6m, pulse = 96, systolic = 130, diastolic = 84 }, ct);
        await Post(doctor, $"{cash}/notes", new { kind = "Complaint", text = "Fever and headache for three days." }, ct);
        await Post(doctor, $"{cash}/orders", new { serviceCode = "CONS" }, ct);
        await Post(doctor, $"{cash}/orders", new { serviceCode = "FBC", instructions = "Fasting not needed" }, ct);
    }
}
