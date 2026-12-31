# CVPilot — Roadmap

> **Vision:** Upload your CV and a job description; get back a tailored,
> ATS-ready CV in seconds — with a score that proves the fit.

This roadmap is a living document. Horizons are relative (**Now / Next /
Later**), not calendar dates. Effort: `S` ≤ a few days, `M` ≈ 1–2 weeks,
`L` ≈ a month+ (rough, solo-dev estimates).

## Goal & strategy

- **Primary goal: client / business use.** Reliability, data trust, and a
  polished client-facing experience outrank speed.
- **Timeline: no deadline.** Quality gates over calendar pressure — a phase
  is done when it's solid, not when a date arrives.
- **Monetization: charge later.** Free while the product matures, but design
  for billing from day one: persisted runs and per-user quotas (Phase 1) are
  the metering foundation paid plans will sit on (Phase 4).

## Where the project stands today

**Done ✅**

- Monorepo with three tiers: Angular frontend, .NET 10 API, Python AI service (Dockerized)
- Full auth lifecycle: OTP-verified registration, login, refresh-token rotation
  with theft detection, logout/logout-all, forgot/reset password, account deletion
- User settings: profile, S3 avatar, password change, session management
- End-to-end optimization (stateless v1): upload `.docx`/`.tex`/`.tax` + job
  description → multi-agent workflow (Analyser → Optimizer ↔ Critic → Parser)
  → score, summary, critiques, downloadable LaTeX
- Redesigned optimize page (drag-&-drop, steps, progress, score gauge), Swagger
  fixed with JWT scheme, `Program.cs` refactored into `Extensions/`, root README

**Not there yet ❌**

- Optimizations are **not saved** — no history, no re-download, nothing persisted
- The AI call is **synchronous** (up to minutes); the FastAPI handler blocks its
  event loop while agents run
- **No tests** for the .NET API, only a default spec for Angular (AI service has 14)
- **No CI**, no root `docker-compose` (API needs a hand-set-up SQL Server),
  no health endpoints, default logging only
- No rate limiting / usage quotas on the (paid-LLM) optimize endpoint
- No production deployment story for the AI service yet

## Phase 0 — Land what exists **(Now)**

Ship the current feature branch as the first usable MVP.

- [ ] Open PR `feature/cv-optimization` → `master`; review & merge
- [ ] Manual smoke checklist: register → verify email → optimize (docx + tex)
      → download → settings (avatar/password/sessions) → logout
- [ ] Decide & verify production hosting for all three tiers:
  Angular (Firebase, configured), API (runasp.net, configured), AI service
  (container host TBD — set `AiService:BaseUrl` in prod API config accordingly)
- [ ] Tag `v0.1.0-mvp`

## Phase 1 — Make it reliable **(Next)**

Hardening so the MVP survives real usage. Highest leverage first.

| # | Item | Effort | Why |
|---|---|---|---|
| 1.1 | Run `agents_wrapper` in a threadpool in FastAPI (`run_in_threadpool`) | S | ✅ Done — `run_in_threadpool` in `agent_call`; event loop stays responsive during optimizations |
| 1.2 | Async optimization jobs: `POST` returns a job id, client polls (or SSE) for progress/completion | L | ✅ Done — `POST` returns 202 with the run; Angular polls every 3s; background worker processes Pending runs; completion email sent |
| 1.3 | Persist optimization runs (`OptimizationRun`: user, job description, score, inputs/outputs in S3) + history page with re-download/delete | L | ✅ Done — `OptimizationRuns` + `OptimizationRunJobs` tables (migration `AddOptimizationRuns`), S3 staging/results, History section on /optimize with open/delete; account deletion cleans runs |
| 1.4 | Rate limiting + per-user optimization quota on `POST /api/cv-optimizations` | M | ✅ Done — fixed-window rate limiter partitioned by user (fallback IP) + daily run quota (`AiService:MaxRunsPerUserPerDay`, default 20) checked in `StartAsync` |
| 1.5 | Health endpoints (`/health` on API + AI) + structured logging (e.g. Serilog) | S | ✅ Done — API `/health` (DbContext check, JSON payload) + AI `/health`; Serilog console structured logging with request logging (config section in `Config.json.example`) |
| 1.6 | Test safety net: API tests (auth flows + optimize proxy against a stub AI), Angular tests for optimize/auth flows | M | ✅ Done (partial scope) — 6 xUnit service tests (start/quota/process/get-ownership/delete) + 3 Angular service specs; auth-flow API tests still TODO |
| 1.7 | GitHub Actions CI: build + test all three tiers, build AI image | S | ✅ Done — `.github/workflows/ci.yml` (dotnet build/test, Angular build/test, Python unit tests + Docker build) |
| 1.8 | Root `docker-compose.yml`: API + AI + SQL Server, one-command local stack | M | ✅ Done — root compose (SQL Server healthy-wait + AI + API multi-stage Dockerfile); Angular stays `npm start` for hot reload. Validated `docker compose config`; full stack boot not run end-to-end |

## Phase 2 — Product depth **(Next → Later)**

Features that make the product feel complete and retain users.

- [ ] **PDF output**: compile the optimized LaTeX to PDF (e.g. `latexmk` inside
      the AI container) + in-browser preview; keep `.tex` download — `M`
- [ ] **PDF input**: allow `.pdf` uploads (MarkItDown already supports it;
      extend allowlists in API/UI) — `S`
- [ ] **CV library**: save base CVs per user, pick one per optimization instead
      of re-uploading — `M` (builds on 1.3 storage)
- [ ] **Job description from URL**: paste a link, fetch + extract the posting
      text server-side (with SSRF guards) — `M`
- [ ] **Edit before download**: let users tweak the optimized text (source view)
      before saving/downloading — `M/L` (scope carefully: raw LaTeX editing is sharp-edged)
- [ ] **Notifications**: email when an async job finishes (needs 1.2) — `S`
- [ ] **Sample/demo mode**: try the optimizer on a sample CV without an account
      (strictly rate-limited) to grow the funnel — `M`

## Phase 3 — Launch readiness **(Later)**

For opening the doors publicly.

- [ ] Legal basics: privacy policy + terms pages (CVs are personal data;
      retention/deletion story is already half-built — account deletion works,
      uploaded files are transient today, persisted runs need a retention policy)
- [ ] Security pass: stronger password policy decision, Swagger only in
      Development (or authenticated), secrets audit, dependency vuln scanning in CI
- [ ] Observability: uptime checks, error tracking (e.g. Sentry free tier),
      token/cost dashboards per optimization run
- [ ] Landing polish: conversion copy, before/after example, FAQ; basic SEO
      (per-route titles done; add meta/OG tags) — `S/M`
- [ ] Accessibility pass (keyboard flow on upload, focus states, contrast) — `S`
- [ ] Roadmap decision: i18n + Arabic RTL UI (audience-dependent) — `L`

## Phase 4 — Growth **(Later)**

- [ ] **Monetization**: free-tier credits → paid plans (Stripe), usage metering
      on top of 1.3/1.4 (decision made: charge later — foundations land in Phase 1) — `L`
- [ ] **Quality loop**: golden CV/JD test pairs scored in CI to catch prompt/
      model regressions; track score distribution per model version — `M`
- [ ] **Cost controls**: token accounting per run, model routing (cheap model
      for critic, stronger for optimizer), caching of JD analyses — `M`
- [ ] **Public API**: API keys for third parties once the internal API is stable — `L`

## Feature wishlist — prioritized

**Must-have next (the gaps users will hit first)**

1. **Saved optimizations + history page** — persist every run (JD, score,
   summary, files); re-download or delete anytime. Today everything is
   one-shot and lost on refresh. *(Phase 1.3)*
2. **PDF output + in-browser preview** — most users can't use a `.tex` file;
   the download should be the PDF they'd actually send to an employer. *(Phase 2)*
3. **Async jobs with progress + "done" email** — a real CV can take minutes;
   users shouldn't have to babysit a tab. *(Phase 1.2)*
4. **Explainable score** — keyword match/missing list and per-section scores
   behind the single number, so users see *why* and trust the result.
5. **Cover letter generator** — same CV + job description in, tailored cover
   letter out. A natural, monetizable sibling of the core feature.

**Second tier (differentiators)**

- PDF as an input format; job description imported from a URL
- CV library (save multiple base CVs, reuse without re-uploading)
- Before/after diff view of what the AI changed
- Edit the optimized CV before downloading; choice of output templates/styles
- No-account demo with a sample CV (conversion funnel)
- Google sign-in alongside email/password

**Platform (not user-visible, but required to sell it)**

- Admin dashboard: users, runs, LLM cost per run, abuse flags
- Per-user usage quotas → paid plans (Stripe) — *charge-later decision*
- User analytics (runs, average score trend) on the settings/dashboard area

## Explicitly parked (not now)

- Mobile apps, browser extension, LinkedIn import (OAuth/ToS risk)
- Word `.docx` **output** (LaTeX templating is the current design center)
- Real-time collaboration / team accounts

## Risks & tech debt to keep in mind

- **LLM cost per run is unbounded by default** — critic loop (max 3 iterations)
  × long documents; quotas (1.4) and cost tracking (Phase 4) mitigate.
- **Provider lock-in is mild**: the client is OpenAI-compatible via `BASE_URL`,
  but prompts/models are tuned per provider — golden-set evals (Phase 4) de-risk swaps.
- **Sync AI call** (see 1.1/1.2) is the biggest architectural wart today.
- **Secrets live in `Env/Config.json`** locally — fine untracked, but prod must
  use host env vars (`CvAi_*`); never commit them.
- **No automated tests on the API** means every refactor is manual-smoke-only
  until 1.6 lands.

## Decisions & open questions (owner)

**Decided**

1. **Primary goal** — client / business use
2. **Timeline** — no deadline; quality over speed
3. **Monetization** — charge later (build quota/metering foundations now)

**Still open**

4. **AI hosting** — where will the AI container run in production, and what's
   the acceptable LLM cost per optimization?
5. **Audience/language** — English-only, or Arabic (RTL) from the start?
