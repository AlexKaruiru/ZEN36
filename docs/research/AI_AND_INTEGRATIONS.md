---
title: ZEN36 - AI and integrations
subtitle: What the market does, what the law asks, and what we build in which order
prepared_for: The ZEN36 team
classification: Internal
version: 1.0
date: 29 December 2026
output_name: ZEN36_AI_and_Integrations
---

# 1. The short answer

- **Build one safe door, then many connections.** Keys for outside apps, messages when something happens, and one log of every call. M-Pesa, banks, a shop, a parents' app and AI all use the same door.
- **AI drafts, a person approves.** We already have the hard part: every important record needs a second person. For AI that is not only wise: Kenya's data regulator now asks for it.
- **Start with the work that takes hours:** typing supplier bills, matching bank lines, answering "how much did we...". Not with a chat window that can do everything.
- **AI is a module the client switches on**, with a list of what may be sent out, a monthly limit in money, and a full record.

# 2. What others do

| Who | What | What we learn |
|---|---|---|
| Microsoft Business Central [1] | A door for AI agents (an MCP server). Out of the box it only **reads**, with the rights of the person signed in. An administrator opens writing per kind of record | The right model. Copy the idea, not the code |
| Business Central agents [2][3] | Agents for sales orders and payables | Payables is where the time is |
| SAP Joule [4] | Explains electronic invoice errors in plain words; agents under one governance | Explaining an eTIMS or iTax refusal is cheap to build and loved |
| Odoo [3] | An assistant inside the apps; the client chooses the AI provider | Do not tie clients to one provider |
| OWASP list for AI, 2026 [5] | Hidden instructions in documents are risk number one; too much power for the AI rose to third place | Text in a supplier's PDF is data, never an order. Few tools, few rights |

The dates and scope of other vendors' agents come partly from trade press. Check the vendor's page before using them in a sales talk.

# 3. What Kenya asks

The Data Commissioner's **Guidance Note on Artificial Intelligence** (November 2026) [6][7] is guidance on how the existing Data Protection Act applies. As reported:

| It asks | In ZEN36 |
|---|---|
| **A question sent to an AI hosted abroad is a transfer of personal data abroad**, to be assessed and recorded | Names, phones, ID and account numbers are replaced before sending; what was sent is recorded; some modules can never send |
| **A documented human approval before an agent does something important or final**: a payment, giving out personal data, stopping a service, changing what somebody is entitled to | Our approval by a second person. AI never approves |
| A complete log of actions, tools, data and approvals that cannot be changed quietly | A new log, protected like the ledger |
| Limits that the agent cannot pass; a way to stop it at once and undo | Permissions, a money limit, one switch for all AI |
| A register of AI in use, with somebody responsible | A page under Settings |
| An impact assessment first, for choosing job applicants, credit scoring or watching staff | **We do not build those.** If a client asks: assessment first |
| No important decision about a person by a machine alone | No AI on payroll, leave, marks, diagnoses or fees beyond a draft or an explanation |
| The provider may not train on the data without written permission; 72 hours to report a leak | In the contract with the provider |

An **AI Bill, 2026** was published in June [8]; it is not law yet. The guidance on transfers abroad [9] also asks for a notice to the Commissioner. A lawyer must confirm both before the first client switches AI on.

# 4. Where AI saves work

Value and risk are our own judgement. **No time saving was measured yet**: we measure it at the first pilot instead of promising it.

| No. | What | For whom | How it works | Value | Risk |
|---|---|---|---|---|---|
| AI-01 | **Read a supplier's bill** | Accounts | PDF or photo becomes a **draft** bill with supplier, number, lines and VAT; doubtful fields are marked; the file stays attached | High | Low: approved by two people |
| AI-02 | **Suggest bank matches** | Accounts | Fixed rules first (amount, reference, date). AI only for what is left, with its reason | High | Low |
| AI-03 | **Ask your figures** | Managers | "Which customers owe more than 90 days?" AI chooses one of **our reports** and its filters; the figures come from the report, never from the AI | High | Low |
| AI-04 | **Explain a refusal** | Everybody | An eTIMS, posting or matching error in plain words, with the next step | Medium | Very low |
| AI-05 | **Help inside the system** | Everybody | "How do I return goods?" answered from the [user guide](../USER_GUIDE.md) with the chapter | Medium | Very low |
| AI-06 | **Draft a text** | Sales, legal, school | A reminder, a reply, remarks on a report card; a person reads and sends | Medium | Medium: names |
| AI-07 | **Unusual entries** | Auditors | Same amount twice, a new bank account just before a payment, work at night. Mostly fixed rules; AI words it | High | Low |
| AI-08 | **Forecast cash and stock** | Managers | Ordinary statistics, no language model needed | Medium | Low |
| AI-09 | **Read contracts** | Legal | Dates, notice and value into a draft contract | Medium | Low |
| AI-10 | **The client's own assistant** | Larger clients | Their AI connects through our door (MCP), reads with that person's rights, writes only drafts | High | Medium |
| AI-11 | **Answer parents and customers** on WhatsApp or by phone | Schools, shops | Balances, dates, opening hours; hands over to a person | High | High: strangers. Last |

**Not** on the list on purpose: choosing applicants, scoring people, diagnosing, approving anything, paying anything.

> "It will replace staff" is not a promise to make. What we can say: "It does the typing, your people do the checking."

# 5. How it is built

One module `ai`, in both servers, in this order:

1. **The person asks** or drops a file on a screen.
2. **The gate** checks: is AI on for this client, may this person use it, is this module allowed to send, is there money left this month?
3. **The cleaner** replaces names, phones, e-mails, ID, PIN and account numbers by marks ("PERSON-1"); it puts them back in the answer.
4. **The provider** answers in a fixed form that we check like any input from a stranger.
5. **A draft** is made with that person's rights, marked "prepared with AI", waiting for approval.
6. **The log** keeps who, when, what for, which model, what was sent, what came back, the cost, and what the person changed.

Rules for the code:

- **Text from files is data.** The AI that reads a stranger's PDF gets no tools at all; it can only fill in a form.
- **The AI never writes to the database and never writes SQL.** It chooses from our reports and our own functions.
- **Figures come from ZEN36**, never from the model.
- **The provider can be changed** behind one interface: Claude, another one, a model on the client's own server for those who may send nothing abroad, or the **simulator** for tests and demos.
- **It works without AI.** If the provider is down, one types as today.
- **Measured before it is trusted:** 100 real bills with known answers (names removed); a new model or text is only used when it is at least as good.

## What it costs to run

List prices of one provider, per million tokens (a token is roughly three quarters of a word), in December 2026:

| Model | In | Out | For |
|---|---|---|---|
| Claude Opus 5.6 | $4 | $20 | Our default: best at reading difficult papers |
| Claude Sonnet 5.6 | $2 | $10 | If the test shows it is as good |
| Claude Haiku 5.5 | $0.10 | $0.50 | Large numbers of simple questions, if the test allows |

**Example, estimated and not measured:** a bill of two pages, 5,000 tokens in and 1,000 out, costs about $0.04 with Opus 5.6, so 500 bills a month cost about $20. The client sees the cost and sets the limit. The provider keeps data for a time (30 days for Opus 5.6): that belongs in the contract and in the transfer record.

# 6. Integrations: the same door

The full list with states is in [Continuous improvement](../CONTINUOUS_IMPROVEMENT.md) (IG-01 to IG-19). What this research adds:

| Piece | What | Why first |
|---|---|---|
| **Connected apps** | A key per outside app, with chosen permissions, an end date, a limit per minute and allowed addresses. Shown once, kept as a hash | Without it every connection invents its own security |
| **Events out (webhooks)** | "Invoice approved", "payment received", "stock low" sent signed, tried again when it fails, visible and repeatable | Shops, Power BI, parents' apps, automation tools |
| **Inbox for messages** | Every message from outside is stored first, handled once even if it comes twice, and can be handled again | M-Pesa sends the same message twice and sometimes never |
| **Connection page** | State, last message, failures per connection | "Is M-Pesa working?" answered by the client |

**M-Pesa.** Daraja 3.0 (November 2025) brought registration without waiting and standing orders (Ratiba); by a developer's account the known difficulties stayed [10]. So we do not believe a message alone: each payment is checked with a question back to Safaricom, and once a day the list is compared with the statement.

**Electronic tax invoices, bank files, SHA**: as in the improvement document; each waits for somebody outside.

# 7. Order

| Step | What | Needs from outside | State |
|---|---|---|---|
| 1 | Connected apps: keys, permissions, limits, log | nothing | next |
| 2 | Events out, and the inbox | nothing | |
| 3 | M-Pesa in, against a simulator first | a Daraja test account | |
| 4 | The `ai` module: gate, cleaner, limit, log, simulator | nothing | |
| 5 | AI-01 bills, AI-04 refusals, AI-05 help | a provider account and one package per server | |
| 6 | AI-02 matching, AI-03 ask your figures | as 5 | |
| 7 | AI-10 the client's own assistant | nothing | |
| 8 | AI-06, AI-07, AI-08, AI-09; AI-11 last | WhatsApp provider for AI-11 | |

# 8. What the owner must decide

1. **Which provider first**, and who pays: the client with their own key, or we with a price per use. Advice: the client's own key at first, no risk for us.
2. **May the packages of the provider be downloaded** into the two servers?
3. **Who is responsible for AI** at ZEN36 (the regulator asks for a name)?
4. **A lawyer** for the transfer abroad and the text for clients.

# Sources

1. [Microsoft: configure the Business Central MCP server](https://learn.microsoft.com/en-us/dynamics365/business-central/dev-itpro/ai/configure-mcp-server)
2. [AIMultiple: agentic AI in ERP](https://aimultiple.com/agentic-ai-erp)
3. [TechnologyAdvice: AI in ERP](https://technologyadvice.com/blog/accounting/ai-in-erp/)
4. [SAP: Business AI release highlights, Q1 2026](https://news.sap.com/2026/04/sap-business-ai-release-highlights-q1-2026/)
5. [Cloud Security Alliance: the OWASP Top 10 for LLM applications 2026](https://cloudsecurityalliance.org/blog/2026/10/21/the-owasp-top-10-for-llm-applications-2026-what-changed-and-why-it-matters)
6. [TechTrends Kenya: the data regulator's AI guidance](https://techtrendske.co.ke/2026/12/02/kenyas-data-regulator-issues-ai-guidance/)
7. [PPC Land: AI agents need human approval before paying](https://ppc.land/kenyas-privacy-regulator-says-ai-agents-need-human-approval-before-paying/)
8. [EY: Kenya publishes the Artificial Intelligence Bill, 2026](https://globaltaxnews.ey.com/news/2026-1293-kenya-publishes-artificial-intelligence-bill-2026-proposing-a-formal-framework-for-ai-governance)
9. [Inside Privacy: Kenya's guidance on transfers abroad](https://www.insideprivacy.com/cross-border-transfers/kenya-issues-new-cross-border-data-transfer-guidance-familiar-concepts-but-important-local-differences/)
10. [What Daraja 3.0 changed for developers](https://dev.to/ronnyabuto/what-daraja-30-actually-changed-for-developers-and-what-it-did-not-3ek4)
