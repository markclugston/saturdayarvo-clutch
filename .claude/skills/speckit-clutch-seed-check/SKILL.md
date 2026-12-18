---
name: speckit-clutch-seed-check
description: Check the seed script after a database schema change
compatibility: Requires spec-kit project structure with .specify/ directory
metadata:
  author: saturdayarvo-clutch
  source: extension:clutch
user-invocable: true
disable-model-invocation: false
---

# Clutch Seed Check Skill

# Seed Data Check

1. Decide whether the current feature changed the database schema: any committed, uncommitted or untracked change on this feature under `src/Clutch.API/Infrastructure/Persistence/Migrations/`. If none, report "Seed data check: no schema change" and stop. If unsure, run the check.
2. Run `.\.specify\tools\test-seed-data.ps1`.
3. If the seed script fails, correct `testdata/seed-data.sql` (UTF-16; keep its encoding and its `USE [Clutch]` line) and run the check again until it passes. Never change a migration to make it pass.
4. Report the result. If the check cannot run or still fails, say so and do not report the implementation as complete.
