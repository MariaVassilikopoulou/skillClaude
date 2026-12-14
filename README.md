# skillClaude — Ghostbill Skill Validation Project

## What is this?

This repository is a **prompt-engineering experiment** designed to answer a specific question:

> If the knowledge and constraints from a complex software project are distilled into Claude Code *skills* (structured prompt files), can a fresh Claude instance reproduce the original application — identically, from scratch?

The **original project** is `GhostbillApp`, a fullstack web application built through an iterative prompting process. From that process, three Claude Code skills were extracted and placed in this workspace. The goal of `skillClaude` is to feed those skills to Claude and verify that the output matches the original.

---

## The Hypothesis

A well-written skill prompt should capture:
- The full architectural intent
- Implementation constraints and frozen behaviors
- Tech stack choices and their rationale
- Edge cases and error contracts

If that's true, the resulting application should be **functionally identical** to the one built in the main project — same API shape, same parsing behavior, same UI, same classification logic.

---
## Result

I compared this rebuild with a Codex rebuild (skillCodex) and the original app (GHOSTBILLAPP), using 32 behaviour checks on 5 sample bank files.

- Neither rebuild was identical to the original.
- Codex matched more checks (18 of 32) than Claude Code (14 of 32).
- Both reproduced the core recurring-charge detection, but API structure and some logic differed.
- Limitations: small sample set, and the skills in the rebuild repos differ from the originals.

Original app: https://github.com/MariaVassilikopoulou/GHOSTBILLAPP
Codex rebuild: https://github.com/MariaVassilikopoulou/skillCodex

## Skills Tested

Three skills were extracted from the GhostbillApp prompts and live in `.claude/skills/`:

| Skill | Scope |
|-------|-------|
| `ghostbill-fullstack` | Complete end-to-end implementation (backend + frontend) |
| `ghostbill-backend` | ASP.NET Core API only — parsing pipeline, analysis logic |
| `ghostbill-frontend` | React/TypeScript UI only — upload, display, state management |

---

## What Was Built

**Ghostbill v2** — a tool that identifies forgotten recurring charges (subscriptions, bills) by analyzing bank transaction files.

### Tech Stack

| Layer | Technology |
|-------|-----------|
| Backend | ASP.NET Core (.NET 10), C# |
| File parsing | CSV (custom), XLSX (ClosedXML), JSON, PDF (PdfPig) |
| Frontend | React 18, TypeScript, Vite |
| Styling | Plain CSS (no UI frameworks) |

### Core Features

- **Multi-format upload**: CSV, XLSX, JSON, PDF (text-based bank statements)
- **Ghost detection**: recurring charges with consistent amount and interval (≥3 occurrences, amount variance ≤3%, interval variance ≤5 days)
- **Regular detection**: expected recurring charges with some variation
- **Annual cost projection** per ghost merchant
- **Dismiss with undo**, persistent across sessions (localStorage)
- **"New this scan"** and **"may be a trial"** badges for newly detected ghosts
- **Export to CSV** for ghost charges

### Architecture

```
File upload → Parser (by extension) → List<Transaction> → AnalysisService → AnalysisResult
                                                                                    ↓
                                                                          React UI (App.tsx)
```

---

## How to Run

### Backend

```bash
cd backend
dotnet run --project src/Ghostbill.Api
# API available at http://localhost:5000
```

### Frontend

```bash
cd frontend/ghostbill-ui
npm install
npm run dev
# UI available at http://localhost:5173
```

### Run backend tests

```bash
cd backend
dotnet test
```

---

## Project Structure

```
skillClaude/
├── .claude/
│   └── skills/
│       ├── ghostbill-backend/SKILL.md      # Backend skill prompt
│       ├── ghostbill-frontend/SKILL.md     # Frontend skill prompt
│       └── ghostbill-fullstack/SKILL.md    # Full-stack skill prompt
├── backend/
│   ├── src/Ghostbill.Api/                  # ASP.NET Core Web API
│   └── tests/Ghostbill.Api.Tests/          # Unit tests
└── frontend/
    └── ghostbill-ui/                       # React + TypeScript app
```

---

## Relationship to GhostbillApp

| | GhostbillApp | skillClaude |
|--|--|--|
| Role | Origin project | Skill validation |
| Built via | Iterative prompting | Skills extracted from GhostbillApp prompts |
| Purpose | Production application | Verify skill fidelity |
| Source of truth | Yes | Derived |
