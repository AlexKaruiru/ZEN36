---
title: ZEN36 - Users, roles and settings
subtitle: Module guide
prepared_for: People who use or show this part of ZEN36
classification: For clients and staff
version: 1.0
date: 29 December 2026
output_name: ZEN36_Guide_core
---

# What it is for

Who may sign in, what each person may see and do, and how the system behaves for this client.

**Module code:** `core`. **Works together with:** every module.

# Who uses it

| Person | Does | Demo user |
|---|---|---|
| Administrator | Users, roles, settings | `admin` |
| Second administrator | Approves the changes of the first | `approver` or a second administrator |

# Set up once, in this order

1. **Organisation**: the company's name, logo and KRA PIN (they appear on every paper), then branches and departments.
2. **Roles**: tick the permissions. A role is what a job needs, not a person.
3. **Users**: add each person with one or more roles; they change the first password themselves.
4. **System settings**: what each module needs, such as accounts, limits and approval rules.

# Daily work

## A new colleague

1. Users, New user: name, sign-in name, e-mail and roles.
2. Somebody else approves the user.
3. Give the first password in person. It must be changed at the first sign-in.

## Somebody leaves

1. Open the user and choose Disable. All sessions end.
2. The history keeps their name.

## Somebody forgot the password

1. Open the user, Reset password.
2. The user is asked for a new one at the next sign-in.

# What the system makes sure of

- Whoever enters something cannot approve it. A correction makes the corrector the maker.
- Three wrong passwords lock the user (setting).
- Passwords are kept as hashes only and cannot be read by anybody.
- A session ends after 30 idle minutes (setting).
- Every change is written to an audit log with the old and the new value.
- A setting that matters is approved by a second person before it counts.

# Papers, lists and reports

- Security events: sign-ins, refusals, locks and resets, by person and period.
- Sent emails: what was sent, to whom, and what failed.

# Not there yet

- A "forgot password" link by e-mail and two-step sign-in.
- Changing the name or e-mail address of an existing user.

> The full list of open points, with their numbers, is in the Gap register (`.claude/notes/STATE.md`). Do not promise anything from "Not there yet".
